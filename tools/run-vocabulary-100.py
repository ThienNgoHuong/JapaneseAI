"""One authorized run: at most five batches of 20 attempts; no automatic new run."""
import argparse, datetime, json, os, re, subprocess, msvcrt
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
WORKER=ROOT/'JapaneseAI.TranslationWorker'
parser=argparse.ArgumentParser(description='Fixed run: at most 100 attempts, five batches of 20.')
parser.add_argument('--run-id',default='')
options=parser.parse_args()
if options.run_id and not re.fullmatch(r'[A-Za-z0-9_-]{1,32}',options.run_id):
    parser.error('run-id must contain only 1-32 letters, numbers, underscores or hyphens.')
RUN=ROOT/'context'/('vocabulary-run-100'+('-'+options.run_id if options.run_id else ''))
RUN.mkdir(parents=True,exist_ok=True)
lock=(RUN.parent/'vocabulary-run-100.lock').open('a+b');lock.write(b'0');lock.flush();lock.seek(0)
try: msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
except OSError: raise SystemExit('This run is already active.')
logfile=(RUN/'worker.log').open('a',encoding='utf-8',buffering=1)
path=RUN/'status.json'
state=json.loads(path.read_text(encoding='utf-8')) if path.exists() else {
    'database':'japanese_ai_db','maximumAttempts':100,'maximumWrites':100,'batchSize':20,
    'nextBatch':1,'cursor':0,'reservedAttempts':0,'savedSenses':0,'errors':0,'phase':'Ready'}

def save(**changes):
    state.update(changes,pid=os.getpid(),updatedAt=datetime.datetime.now(datetime.timezone.utc).isoformat())
    tmp=path.with_suffix('.tmp');tmp.write_text(json.dumps(state,indent=2),encoding='utf-8');os.replace(tmp,path)
def log(line):
    text=f"{datetime.datetime.now(datetime.timezone.utc).isoformat()} {line}"
    logfile.write(text+'\n');print(text,flush=True)
def env(write=False):
    secret=Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/c2f6b6cf-9e0f-4276-ada8-43fd82ae3927/secrets.json'
    settings=json.loads(secret.read_text(encoding='utf-8-sig'))
    connection=settings.get('ConnectionStrings:DefaultConnection') or settings.get('ConnectionStrings',{}).get('DefaultConnection')
    if not connection or not re.search(r'(?i)(^|;)\s*Database\s*=\s*japanese_ai_db\s*(;|$)',connection):
        raise RuntimeError('Unexpected target database.')
    result=os.environ.copy();result['ConnectionStrings__DefaultConnection']=connection
    result.pop('ENABLE_VOCABULARY_DB_WRITE',None)
    if write: result['ENABLE_VOCABULARY_DB_WRITE']='YES'
    elif not result.get('GEMINI_API_KEY'): raise RuntimeError('Missing Gemini key.')
    return result
def command(args,write=False):
    summary=None
    with subprocess.Popen(['dotnet',str(WORKER/'bin/Debug/net10.0/JapaneseAI.TranslationWorker.dll'),
            '--vocabulary',*args],cwd=WORKER,env=env(write),stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,text=True,encoding='utf-8') as child:
        save(childPid=child.pid)
        for line in child.stdout:
            line=line.rstrip();log(line);save(lastMessage=line)
            if line.startswith('SUMMARY '): summary=line
        code=child.wait()
    save(childPid=None)
    if summary is None or (write and code!=0): raise RuntimeError('Worker failed; inspect log before resuming.')
    return summary

try:
    if state.get('status')=='Completed':
        log('Already completed this fixed run. No new translations or writes.');raise SystemExit(0)
    if state['phase']=='Translating':
        raise RuntimeError('Previous translation was interrupted. No automatic retransmission; inspect its report first.')
    save(status='Running')
    log('START fixed run: at most 100 sense attempts / 100 writes; batchSize=20; no autoapproval; no second scan.')
    while state['nextBatch']<=5:
        if (RUN/'STOP').exists(): save(status='Stopped');log('Stopped between batches.');break
        number=state['nextBatch'];report=RUN/f'batch-{number:02d}.jsonl'
        if state['phase']=='Ready':
            if state['reservedAttempts']+20>100: raise RuntimeError('Total attempt cap reached.')
            if report.exists(): raise RuntimeError('Unexpected report; refusing to overwrite or replay translations.')
            save(phase='Translating',reservedAttempts=state['reservedAttempts']+20)
            summary=command(['--after',str(state['cursor']),'--limit','20','--report',str(report)])
            match=re.fullmatch(r'SUMMARY translated=(\d+); failed=(\d+); resumed=(\d+); lastSenseId=(\d+); DB writes=0',summary)
            if not match: raise RuntimeError('Unexpected translation summary.')
            translated,failed,resumed,cursor=map(int,match.groups())
            if translated+failed>20: raise RuntimeError('Unexpected attempt count.')
            rows=[json.loads(x) for x in report.read_text(encoding='utf-8').splitlines()]
            if len(rows)>20: raise RuntimeError('Unexpected report size.')
            save(phase='Applying',pendingCursor=cursor,pendingErrors=failed,pendingTranslated=translated)
        if report.exists() and report.stat().st_size:
            summary=command(['--apply','--report',str(report),'--max-writes','20'],True)
            saved=int(re.search(r'savedSenses=(\d+)',summary).group(1))
        else: saved=0
        save(phase='Ready',cursor=state['pendingCursor'],savedSenses=state['savedSenses']+saved,
             errors=state['errors']+state['pendingErrors'],nextBatch=number+1)
        log(f"BATCH {number}/5 finished; savedTotal={state['savedSenses']}/100; errors={state['errors']}")
        if state['pendingTranslated']==0:
            save(status='Completed');log('No successful translations in batch; stopping rather than consuming more free quota.');break
    else: save(status='Completed');log('DONE: fixed run cap reached; no further batch will start.')
except SystemExit: raise
except BaseException as error:
    save(status='Failed',error=type(error).__name__)
    log('FAILED '+type(error).__name__+'; checkpoint preserved; no automatic new run.')
    raise SystemExit(1)
finally:
    logfile.close();lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_UNLCK,1);lock.close()
