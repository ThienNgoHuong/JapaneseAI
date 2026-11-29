"""One finite snapshot of remaining source-backed senses; requires full-scope launch approval."""
import datetime, json, msvcrt, os, re, subprocess
from pathlib import Path
from vocabulary_job_support import ROOT, RUN, connection_string, plan_hash, present_ids, atomic_json

BATCH_SIZE=70
REQUEST_SIZE=50

def chunks(ids):
    if len(ids)!=len(set(ids)) or any(not isinstance(i,int) or i<=0 for i in ids):
        raise ValueError('Manifest contains duplicate/invalid IDs.')
    return [ids[i:i+BATCH_SIZE] for i in range(0,len(ids),BATCH_SIZE)]

def report_rows(path, allowed):
    if not path.exists(): return []
    rows=[json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()]
    ids=[row['Source']['SenseId'] for row in rows]
    if len(ids)!=len(set(ids)) or not set(ids)<=set(allowed):
        raise ValueError('Report IDs exceed or duplicate the frozen batch scope.')
    return rows

def reserve(state, allowed):
    if state['phase']=='Ready':
        if state['reservedDistinctSenses']+len(allowed)>state['maximumDistinctSenses']:
            raise ValueError('Frozen job cap exceeded.')
        state.update(phase='Translating',reservedDistinctSenses=state['reservedDistinctSenses']+len(allowed))
    elif state['phase'] not in ('Translating','Applying'):
        raise ValueError('Unknown checkpoint phase.')

def main():
    plan=json.loads((RUN/'plan.json').read_text(encoding='utf-8'))
    ids=plan['senseIds'];batches=chunks(ids);fingerprint=plan_hash(ids)
    if plan['planHash']!=fingerprint or plan['maximumDistinctSenses']!=len(ids) or plan['database']!='japanese_ai_db':
        raise ValueError('Frozen manifest failed integrity checks.')
    lock=(RUN.parent/'vocabulary-run-100.lock').open('a+b');lock.write(b'0');lock.flush();lock.seek(0)
    try: msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
    except OSError: raise SystemExit('Another Vocabulary runner is already active.')
    log_file=(RUN/'worker.log').open('a',encoding='utf-8',buffering=1)
    state_path=RUN/'status.json'
    state=json.loads(state_path.read_text(encoding='utf-8')) if state_path.exists() else {
        'database':'japanese_ai_db','planHash':fingerprint,'maximumDistinctSenses':len(ids),
        'requestSize':REQUEST_SIZE,'saveBatchSize':BATCH_SIZE,'nextBatch':0,
        'reservedDistinctSenses':0,'processedSenses':0,'presentSenses':0,'writesReported':0,'unresolvedSenses':0,'phase':'Ready'}
    if state['planHash']!=fingerprint or state['maximumDistinctSenses']!=len(ids): raise ValueError('Checkpoint scope mismatch.')

    def save(**updates):
        state.update(updates,pid=os.getpid(),updatedAt=datetime.datetime.now(datetime.timezone.utc).isoformat())
        atomic_json(state_path,state)
    def log(line):
        text=f"{datetime.datetime.now(datetime.timezone.utc).isoformat()} {line}"
        log_file.write(text+'\n');print(text,flush=True)
    def command(args,write=False):
        env=os.environ.copy();env['ConnectionStrings__DefaultConnection']=connection_string()
        env.pop('ENABLE_VOCABULARY_DB_WRITE',None)
        if write: env['ENABLE_VOCABULARY_DB_WRITE']='YES'
        elif not env.get('GEMINI_API_KEY'): raise RuntimeError('Missing Gemini key.')
        summary=None
        with subprocess.Popen(['dotnet',str(ROOT/'context/vocabulary-worker-full50/JapaneseAI.TranslationWorker.dll'),
                '--vocabulary',*args],cwd=ROOT/'JapaneseAI.TranslationWorker',env=env,stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,text=True,encoding='utf-8') as child:
            save(childPid=child.pid)
            for line in child.stdout:
                line=line.rstrip();log(line);save(lastMessage=line)
                if line.startswith('SUMMARY '): summary=line
            code=child.wait()
        save(childPid=None)
        if summary is None or (write and code!=0): raise RuntimeError('Worker failed before a usable summary.')
        return summary

    try:
        if state.get('status') in ('Completed','CompletedWithUnresolved'):
            log('Snapshot already processed. No new scope or second scan will start.');return
        save(status='Running',requestSize=REQUEST_SIZE)
        log(f'START full snapshot: maximum {len(ids)} distinct senses; requestSize=50; saveBatch=70; no autoapproval')
        while state['nextBatch']<len(batches):
            if (RUN/'STOP').exists(): save(status='Stopped');log('Stopped between batches.');return
            index=state['nextBatch'];allowed=batches[index];report=RUN/f'batch-{index+1:05d}.jsonl'
            reserve(state,allowed);save()
            report_rows(report,allowed)
            if state['phase']=='Translating':
                summary=command(['--sense-ids',','.join(map(str,allowed)),'--limit',str(len(allowed)),
                    '--request-size',str(REQUEST_SIZE),'--report',str(report)])
                match=re.fullmatch(r'SUMMARY translated=(\d+); failed=(\d+); resumed=(\d+); lastSenseId=(\d+); DB writes=0',summary)
                if not match: raise ValueError('Unexpected summary.')
                translated,failed,resumed,_=map(int,match.groups())
                rows=report_rows(report,allowed)
                if translated+failed>len(allowed): raise ValueError('Attempt count exceeds frozen batch.')
                if failed>0 and not rows:
                    save(status='StoppedOnErrors');log('No successful results; stopping. Resume same checkpoint when quota/errors are resolved.');return
                save(phase='Applying')
            rows=report_rows(report,allowed)
            writes=0
            if rows:
                summary=command(['--apply','--report',str(report),'--max-writes',str(len(allowed))],True)
                writes=int(re.search(r'savedSenses=(\d+)',summary).group(1))
            present=present_ids(allowed)
            missing=sorted(set(allowed)-present)
            receipt={'batch':index+1,'ids':allowed,'presentIds':sorted(present),'unresolvedIds':missing,'writesReported':writes}
            (RUN/f'batch-{index+1:05d}-receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8')
            if missing:
                with (RUN/'unresolved.jsonl').open('a',encoding='utf-8') as out:
                    out.write(json.dumps({'batch':index+1,'senseIds':missing})+'\n')
            save(phase='Ready',nextBatch=index+1,processedSenses=state['processedSenses']+len(allowed),
                 presentSenses=state['presentSenses']+len(present),writesReported=state['writesReported']+writes,
                 unresolvedSenses=state['unresolvedSenses']+len(missing))
            log(f"BATCH {index+1}/{len(batches)} complete; present={state['presentSenses']}/{len(ids)}; unresolved={state['unresolvedSenses']}")
        save(status='CompletedWithUnresolved' if state['unresolvedSenses'] else 'Completed')
        log('SNAPSHOT COMPLETE. Unresolved source/translation gaps are recorded; no automatic new job.')
    except BaseException as error:
        save(status='Failed',error=type(error).__name__)
        log('FAILED '+type(error).__name__+'; same checkpoint and reports preserved.')
        raise SystemExit(1)
    finally:
        log_file.close();lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_UNLCK,1);lock.close()

if __name__=='__main__': main()
