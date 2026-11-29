"""Resumable local runner. Credentials remain in child environment, never in logs."""
import datetime, json, os, re, subprocess, sys, time, msvcrt
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORKER = ROOT/'JapaneseAI.TranslationWorker'
RUN = ROOT/'context/vocabulary-bulk'
RUN.mkdir(parents=True,exist_ok=True)
LOCK = (RUN/'runner.lock').open('a+b')
LOCK.seek(0); LOCK.write(b'0'); LOCK.flush(); LOCK.seek(0)
try: msvcrt.locking(LOCK.fileno(),msvcrt.LK_NBLCK,1)
except OSError: raise SystemExit('Vocabulary bulk runner already active.')
LOG = (RUN/'worker.log').open('a',encoding='utf-8',buffering=1)
STATE = RUN/'status.json'
state = json.loads(STATE.read_text(encoding='utf-8')) if STATE.exists() else {
    'pass':1,'cursor':0,'batches':0,'savedSenses':0,'translationErrors':0}
state.update(pid=os.getpid(),status='Running',database='japanese_ai_db',batchSize=50)

def stamp(): return datetime.datetime.now(datetime.timezone.utc).isoformat()
def save(**updates):
    state.update(updates,updatedAt=stamp())
    tmp=STATE.with_suffix('.tmp');tmp.write_text(json.dumps(state,indent=2),encoding='utf-8');os.replace(tmp,STATE)
def log(text): LOG.write(f'{stamp()} {text}\n')

def environment():
    secret=Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/c2f6b6cf-9e0f-4276-ada8-43fd82ae3927/secrets.json'
    settings=json.loads(secret.read_text(encoding='utf-8-sig'))
    connection=settings.get('ConnectionStrings:DefaultConnection') or settings.get('ConnectionStrings',{}).get('DefaultConnection')
    if not connection or not re.search(r'(?i)(^|;)\s*Database\s*=\s*japanese_ai_db\s*(;|$)',connection):
        raise RuntimeError('Unexpected database configuration.')
    env=os.environ.copy()
    if not env.get('GEMINI_API_KEY'): raise RuntimeError('Missing GEMINI_API_KEY.')
    env['ConnectionStrings__DefaultConnection']=connection
    env.pop('ENABLE_VOCABULARY_DB_WRITE',None)
    return env

def command(args,write=False):
    env=environment()
    if write: env['ENABLE_VOCABULARY_DB_WRITE']='YES'
    summary=None
    with subprocess.Popen(['dotnet',str(WORKER/'bin/Debug/net10.0/JapaneseAI.TranslationWorker.dll'),
            '--vocabulary',*args],cwd=WORKER,env=env,stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,text=True,encoding='utf-8',errors='strict') as child:
        save(childPid=child.pid,phase='Applying' if write else 'Translating')
        for line in child.stdout:
            line=line.rstrip();log(line)
            if line.startswith('SUMMARY '): summary=line
            save(lastMessage=line)
        code=child.wait()
    save(childPid=None)
    if summary is None: raise RuntimeError('Worker stopped without a summary; inspect log, then resume.')
    if write and code!=0: raise RuntimeError('Apply failed; checkpoint unchanged. Resume to retry safely.')
    return summary

try:
    log('BULK START target=japanese_ai_db; batchSize=50; missing-only; maximum scan passes=2; no autoapproval')
    save()
    while True:
        if (RUN/'STOP').exists(): save(status='Stopped');log('STOP requested; completed batch preserved.');break
        # Stable report path allows recovery if killed between translation, apply, and checkpoint.
        report=RUN/f"pass-{state['pass']}-after-{state['cursor']}.jsonl"
        existing=[json.loads(line) for line in report.read_text(encoding='utf-8').splitlines()] if report.exists() else []
        if len(existing)>50: raise RuntimeError('Unexpected report size; refusing to advance checkpoint.')
        if len(existing)==50:
            last=max(e['Source']['SenseId'] for e in existing)
            summary=f'SUMMARY translated=0; failed=0; resumed=50; lastSenseId={last}; DB writes=0'
        else:
            summary=command(['--after',str(state['cursor']),'--limit',str(50-len(existing)),'--report',str(report)])
        match=re.fullmatch(r'SUMMARY translated=(\d+); failed=(\d+); resumed=(\d+); lastSenseId=(\d+); DB writes=0',summary)
        if not match: raise RuntimeError('Unrecognized translation summary.')
        translated,failed,resumed,cursor=map(int,match.groups())
        if report.exists() and report.stat().st_size:
            applied=command(['--apply','--report',str(report),'--max-writes','50'],write=True)
            saved=int(re.search(r'savedSenses=(\d+)',applied).group(1))
        else: saved=0
        save(cursor=cursor,batches=state['batches']+1,savedSenses=state['savedSenses']+saved,
             translationErrors=state['translationErrors']+failed,lastReport=str(report))
        log(f"BATCH COMPLETE pass={state['pass']} cursor={cursor} savedTotal={state['savedSenses']} errors={state['translationErrors']}")
        if translated+failed+resumed==0:
            if state['pass']==1 and state['translationErrors']>0:
                save(**{'pass':2,'cursor':0});log('RETRY PASS starting from beginning; already translated senses are skipped.');continue
            save(status='CompletedScan');log('SCAN COMPLETE. Check untranslated source gaps and unresolved failures separately.');break
        if failed>=10 and translated==0:
            save(status='StoppedOnErrors');log('Stopped after a batch with repeated failures; inspect log before resume.');break
        time.sleep(2)
except BaseException as ex:
    save(status='Failed',error=type(ex).__name__)
    log('RUNNER FAILED '+type(ex).__name__+'; inspect preceding worker messages. No secrets logged.')
    raise SystemExit(1)
finally:
    LOG.close();LOCK.seek(0);msvcrt.locking(LOCK.fileno(),msvcrt.LK_UNLCK,1);LOCK.close()
