"""Local read-only inventory/probes. Never return connection credentials in logs."""
import hashlib, json, os, re, subprocess, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RUN = ROOT/'context/vocabulary-full-35'

def atomic_json(path, data):
    """Retry Windows sharing violations without exposing a partial checkpoint."""
    path=Path(path)
    temporary=path.with_name(path.name+f'.{os.getpid()}.tmp')
    payload=json.dumps(data,indent=2)
    try:
        for attempt in range(12):
            try:
                temporary.write_text(payload,encoding='utf-8')
                os.replace(temporary,path)
                return
            except PermissionError:
                if attempt==11: raise
                time.sleep(min(.05*(attempt+1),.5))
    finally:
        try:
            if temporary.exists(): temporary.unlink()
        except PermissionError:
            pass  # Only this process's temporary file; never alter the existing checkpoint.

def connection_string():
    settings = json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/c2f6b6cf-9e0f-4276-ada8-43fd82ae3927/secrets.json').read_text(encoding='utf-8-sig'))
    raw = settings.get('ConnectionStrings:DefaultConnection') or settings.get('ConnectionStrings', {}).get('DefaultConnection')
    if not raw or not re.search(r'(?i)(^|;)\s*Database\s*=\s*japanese_ai_db\s*(;|$)', raw):
        raise RuntimeError('Unexpected database configuration.')
    return raw

def readonly(sql):
    values = {}
    for segment in re.split(r';(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)', connection_string()):
        key, sep, value = segment.partition('=')
        if sep: values[key.strip().lower()] = value.strip().strip('"')
    env = os.environ.copy()
    env.update(PGPASSWORD=values['password'], PGCLIENTENCODING='UTF8', PGCONNECT_TIMEOUT='10',
               PGOPTIONS='-c default_transaction_read_only=on')
    result = subprocess.run(['C:/Program Files/PostgreSQL/18/bin/psql.exe','-X','-A','-t','-v','ON_ERROR_STOP=1',
        '-h',values['host'],'-p',values.get('port','5432'),'-U',values.get('username',values.get('user id')),
        '-d','japanese_ai_db'],input=sql.encode('utf-8'),capture_output=True,env=env)
    if result.returncode: raise RuntimeError('Read-only PostgreSQL probe failed.')
    data = json.loads(result.stdout.decode('utf-8'))
    if data['database'] != 'japanese_ai_db' or data['readonly'] != 'on':
        raise RuntimeError('Probe did not use the expected read-only database.')
    return data

def plan_hash(ids):
    return hashlib.sha256(json.dumps(ids,separators=(',',':')).encode('ascii')).hexdigest()

def inventory():
    return readonly('''WITH missing AS (
      SELECT s.* FROM "VocabularySenses" s WHERE NOT EXISTS (
        SELECT 1 FROM "VocabularyGlosses" g WHERE g."VocabularySenseId"=s."Id" AND g."Language"='vie' AND btrim(g."Meaning")<>''
      )
    ), eligible AS (
      SELECT s."Id" FROM missing s WHERE CASE WHEN EXISTS (
        SELECT 1 FROM "VocabularyGlosses" g WHERE g."VocabularySenseId"=s."Id" AND g."Language"='eng' AND btrim(g."Meaning")<>''
      ) THEN EXISTS (
        SELECT 1 FROM "VocabularyGlosses" g WHERE g."VocabularySenseId"=s."Id" AND g."Language"='eng' AND g."Meaning" ~ '[[:alpha:]]'
      ) ELSE s."Language"='eng' AND s."Meaning" ~ '[[:alpha:]]' END
    ) SELECT json_build_object('database',current_database(),'readonly',current_setting('transaction_read_only'),
      'totalSenses',(SELECT count(*) FROM "VocabularySenses"),
      'missingVietnamese',(SELECT count(*) FROM missing),
      'senseIds',(SELECT coalesce(json_agg("Id" ORDER BY "Id"),'[]'::json) FROM eligible));''')

def present_ids(ids):
    if not ids or any(not isinstance(i,int) or i<=0 for i in ids): raise ValueError('Invalid source IDs.')
    joined=','.join(map(str,ids))
    data=readonly(f'''SELECT json_build_object('database',current_database(),'readonly',current_setting('transaction_read_only'),
      'presentIds',(SELECT coalesce(json_agg(DISTINCT "VocabularySenseId"),'[]'::json) FROM "VocabularyGlosses"
      WHERE "VocabularySenseId" IN ({joined}) AND "Language"='vie' AND btrim("Meaning")<>''));''')
    return set(data['presentIds'])

if __name__ == '__main__':
    RUN.mkdir(parents=True,exist_ok=True)
    path=RUN/'plan.json'
    if path.exists(): raise SystemExit('Plan already exists; refusing to replace its frozen scope.')
    old=json.loads((ROOT/'context/vocabulary-run-10000/status.json').read_text(encoding='utf-8'))
    if old['status']!='Completed' or old['savedSenses']!=10000 or old['errors']!=0:
        raise SystemExit('Previous 10000-sense job is not complete and clean.')
    data=inventory()
    ids=data['senseIds']
    data.update(maximumDistinctSenses=len(ids),requestSize=35,saveBatchSize=70,planHash=plan_hash(ids))
    path.write_text(json.dumps(data,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in data.items() if k!='senseIds'}))
