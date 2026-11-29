"""Reload the Windows User key, repair unresolved IDs and resume the SAME approved job."""
import ctypes, datetime, json, msvcrt, os, re, subprocess, sys, time, winreg
from ctypes import wintypes
from pathlib import Path
from vocabulary_job_support import ROOT, RUN, connection_string, plan_hash, present_ids, atomic_json as write_atomic_json

EXPECTED_HASH='3bd8ab495a5eff7d881091cefbf135e077e3b198fe8e95f9eac0f63edb206577'

def atomic_json(path, data):
    write_atomic_json(path,data)

def process_alive(pid):
    if not pid: return False
    kernel=ctypes.WinDLL('kernel32',use_last_error=True)
    kernel.OpenProcess.argtypes=[wintypes.DWORD,wintypes.BOOL,wintypes.DWORD]
    kernel.OpenProcess.restype=wintypes.HANDLE
    kernel.GetExitCodeProcess.argtypes=[wintypes.HANDLE,ctypes.POINTER(wintypes.DWORD)]
    kernel.CloseHandle.argtypes=[wintypes.HANDLE]
    handle=kernel.OpenProcess(0x1000,False,pid)
    if not handle: return ctypes.get_last_error()!=87
    try:
        code=wintypes.DWORD()
        if not kernel.GetExitCodeProcess(handle,ctypes.byref(code)): return True
        return code.value==259
    finally: kernel.CloseHandle(handle)

def reconcile(plan, state, receipts):
    index=state['nextBatch'];ids=plan['senseIds']
    if not 0<=index<=(len(ids)+69)//70: raise ValueError('Invalid batch checkpoint.')
    processed=min(index*70,len(ids))
    pending=len(ids[index*70:(index+1)*70]) if state['phase'] in ('Translating','Applying') else 0
    if state['phase'] not in ('Ready','Translating','Applying') or state['reservedDistinctSenses']!=processed+pending:
        raise ValueError('Reserved scope does not match checkpoint; refusing reset.')
    if len(receipts)!=index: raise ValueError('Missing processed-batch receipt.')
    present=unresolved=writes=0
    rows=[]
    for number,receipt in enumerate(receipts,1):
        allowed=set(ids[(number-1)*70:number*70])
        have=set(receipt['presentIds']);missing=set(receipt['unresolvedIds'])
        if set(receipt['ids'])!=allowed or have & missing or have|missing!=allowed:
            raise ValueError('Receipt does not match its frozen source batch.')
        present+=len(have);unresolved+=len(missing);writes+=receipt['writesReported']
        if missing: rows.append({'batch':number,'senseIds':sorted(missing)})
    result=dict(state,processedSenses=processed,presentSenses=present,unresolvedSenses=unresolved,writesReported=writes)
    return result,rows

def validate_report(path, allowed):
    entries=[json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()] if path.exists() else []
    ids=[entry['Source']['SenseId'] for entry in entries]
    if len(ids)!=len(set(ids)) or not set(ids)<=set(allowed):
        raise ValueError('Recovery report has duplicate or out-of-scope IDs.')
    return entries

def main():
    lock=(RUN.parent/'vocabulary-run-100.lock').open('a+b');lock.write(b'0');lock.flush();lock.seek(0)
    try: msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
    except OSError:
        lock.close();print('Worker is already running. No duplicate worker was started.');return 0
    try:
        state_path=RUN/'status.json'
        state=json.loads(state_path.read_text(encoding='utf-8'))
        plan=json.loads((RUN/'plan.json').read_text(encoding='utf-8'))
        if plan_hash(plan['senseIds'])!=EXPECTED_HASH or state['planHash']!=EXPECTED_HASH or plan['planHash']!=EXPECTED_HASH:
            raise ValueError('Frozen job scope mismatch.')
        if state['maximumDistinctSenses']!=len(plan['senseIds']) or state['requestSize'] not in (35,50) or state['saveBatchSize']!=70:
            raise ValueError('Unexpected job settings.')
        if process_alive(state.get('childPid')):
            raise RuntimeError('An earlier worker child may still be running. Inspect before resuming.')
        if state.get('status')=='Completed' and not state['unresolvedSenses']:
            print('This snapshot is already complete. No new run was created.');return 0
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,'Environment') as registry:
            key=winreg.QueryValueEx(registry,'GEMINI_API_KEY')[0].strip()
        if not key: raise RuntimeError('Set GEMINI_API_KEY in Windows User variables first.')
        env=os.environ.copy();env['GEMINI_API_KEY']=key
        env['ConnectionStrings__DefaultConnection']=connection_string()
        env.pop('ENABLE_VOCABULARY_DB_WRITE',None)
        stamp=datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S%fZ')
        recovery=RUN/f'key-resume-{stamp}';recovery.mkdir()
        atomic_json(recovery/'state-before.json',state)
        state['requestSize']=50
        receipts=[json.loads((RUN/f'batch-{i:05d}-receipt.json').read_text(encoding='utf-8'))
                  for i in range(1,state['nextBatch']+1)]

        def checkpoint():
            nonlocal state
            state,rows=reconcile(plan,state,receipts)
            state['updatedAt']=datetime.datetime.now(datetime.timezone.utc).isoformat()
            state['keyRefreshedAt']=state['updatedAt']
            atomic_json(state_path,state)
            tmp=RUN/'unresolved-resume.tmp'
            tmp.write_text(''.join(json.dumps(row)+'\n' for row in rows),encoding='utf-8')
            os.replace(tmp,RUN/'unresolved.jsonl')
            return rows

        rows=checkpoint()
        initial_unresolved=state['unresolvedSenses']
        with (recovery/'worker.log').open('a',encoding='utf-8',buffering=1) as log:
            def command(args,write=False):
                child_env=env.copy()
                if write: child_env['ENABLE_VOCABULARY_DB_WRITE']='YES'
                summary=None
                with subprocess.Popen(['dotnet',str(ROOT/'context/vocabulary-worker-full50/JapaneseAI.TranslationWorker.dll'),
                        '--vocabulary',*args],cwd=ROOT/'JapaneseAI.TranslationWorker',env=child_env,
                        stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,encoding='utf-8') as child:
                    for line in child.stdout:
                        log.write(line);print(line,end='',flush=True)
                        if line.startswith('SUMMARY '): summary=line.strip()
                    code=child.wait()
                if summary is None or (write and code!=0): raise RuntimeError('Recovery worker failed; inspect recovery log.')
                return summary

            for row in rows:
                number=row['batch'];targets=row['senseIds'];before=present_ids(targets)
                pending=sorted(set(targets)-before)
                saved=0;failed=0
                if pending:
                    report=recovery/f'batch-{number:05d}.jsonl'
                    summary=command(['--sense-ids',','.join(map(str,pending)),'--limit',str(len(pending)),
                                     '--request-size','50','--report',str(report)])
                    failed=int(re.search(r'failed=(\d+)',summary).group(1))
                    entries=validate_report(report,pending)
                    if entries:
                        summary=command(['--apply','--report',str(report),'--max-writes',str(len(pending))],True)
                        saved=int(re.search(r'savedSenses=(\d+)',summary).group(1))
                after=present_ids(targets)
                receipt=receipts[number-1]
                atomic_json(recovery/f'batch-{number:05d}-receipt-before.json',receipt)
                receipt['presentIds']=sorted(set(receipt['presentIds'])|after)
                receipt['unresolvedIds']=sorted(set(receipt['unresolvedIds'])-after)
                receipt['writesReported']+=saved
                atomic_json(RUN/f'batch-{number:05d}-receipt.json',receipt)
                checkpoint()
                if failed and not after:
                    raise RuntimeError('No recovery results accepted. Check the new key or quota; progress is preserved.')
        resolved=initial_unresolved-state['unresolvedSenses']
        atomic_json(recovery/'result.json',{'resolved':resolved,'remainingUnresolved':state['unresolvedSenses'],
            'nextBatch':state['nextBatch'],'reservedDistinctSenses':state['reservedDistinctSenses']})
        print(f'Recovered {resolved} unresolved senses. Saved progress: {state["presentSenses"]}.')
        if state['processedSenses']==len(plan['senseIds']):
            state['status']='CompletedWithUnresolved' if state['unresolvedSenses'] else 'Completed'
            atomic_json(state_path,state)
            print('Snapshot finished; no additional scope was started.');return 0
        stop=RUN/'STOP'
        if stop.exists(): stop.unlink()
    finally:
        lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_UNLCK,1);lock.close()

    with (recovery/'runner.stdout.log').open('wb') as out,(recovery/'runner.stderr.log').open('wb') as err:
        child=subprocess.Popen([sys.executable,'-X','utf8',str(ROOT/'tools/run-vocabulary-full-35.py')],
            cwd=ROOT,env=env,stdin=subprocess.DEVNULL,stdout=out,stderr=err,
            creationflags=subprocess.CREATE_NO_WINDOW,close_fds=True)
    for _ in range(40):
        latest=json.loads(state_path.read_text(encoding='utf-8'))
        if latest.get('pid')==child.pid and latest['status']=='Running':
            print(f'Worker resumed in background. PID={child.pid}; 50 senses/request.');return 0
        if child.poll() is not None: raise RuntimeError('Runner exited; inspect its startup log.')
        time.sleep(.25)
    raise RuntimeError('Could not confirm runner startup; inspect status.json before trying again.')

if __name__=='__main__':
    try: raise SystemExit(main())
    except Exception as error:
        print(f'Resume stopped: {type(error).__name__}: {error}',file=sys.stderr)
        raise SystemExit(1)
