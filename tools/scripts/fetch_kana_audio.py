"""Download licensed Commons kana recordings and create local MP3 playback assets."""
import argparse
import os
import sys
import hashlib
import html
import json
from pathlib import Path
import re
import subprocess
import time
from urllib.parse import urlencode,urlparse,urljoin
import requests
import imageio_ffmpeg
from kana_catalog import catalog

HOSTS={'commons.wikimedia.org','upload.wikimedia.org'}
MAX_BYTES=4*1024*1024


def sha(data):return hashlib.sha256(data).hexdigest()
def plain(value):return html.unescape(re.sub('<[^>]+>','',str(value or ''))).strip()
def write_json(path,data):
    path.parent.mkdir(parents=True,exist_ok=True)
    temp=path.with_suffix('.tmp')
    temp.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    for attempt in range(12):
        try:temp.replace(path);break
        except PermissionError:
            if attempt==11:raise
            time.sleep(min(.05*2**attempt,.5))


class Downloads:
    def __init__(self,cache,offline=False,event=None,not_before=0):
        self.not_before=not_before
        self.offline=offline;self.event=event or (lambda info:None)
        self.cache=cache;cache.mkdir(parents=True,exist_ok=True)
        self.session=requests.Session()
        self.session.headers['User-Agent']='JapaneseAI-Kana/0.1 (local educational project; attribution retained; one-time original audio import)'
        self.last=0
    def get(self,url):
        path=self.cache/(sha(url.encode())+'.bin')
        if path.exists():return path.read_bytes()
        if self.offline:raise FileNotFoundError("Audio not in local cache yet")
        if urlparse(url).hostname=='upload.wikimedia.org':
            while time.time()<self.not_before:
                self.event(dict(status='WaitingForSource',host='upload.wikimedia.org',retryAt=self.not_before,heartbeat=time.strftime('%Y-%m-%dT%H:%M:%S%z')))
                time.sleep(min(5,max(0,self.not_before-time.time())))
        for attempt in range(4):
            current=url
            try:
                for redirect in range(5):
                    parsed=urlparse(current)
                    if parsed.scheme!='https' or parsed.hostname not in HOSTS or parsed.username or parsed.password or parsed.port not in (None,443):raise ValueError('Unapproved audio source URL')
                    time.sleep(max(0,1.5-(time.monotonic()-self.last)));self.last=time.monotonic()
                    with self.session.get(current,timeout=(10,30),stream=True,allow_redirects=False) as response:
                        if response.is_redirect:current=urljoin(current,response.headers['Location']);continue
                        if response.status_code==429:
                            wait=response.headers.get('Retry-After','60');wait=int(wait) if wait.isdigit() else 60
                            print('SOURCE COOLDOWN',parsed.hostname,wait,'seconds',flush=True)
                            self.not_before=time.time()+wait
                            if attempt==3:response.raise_for_status()
                            deadline=time.time()+wait
                            while time.time()<deadline:
                                self.event(dict(status='WaitingForSource',host=parsed.hostname,retryAt=deadline,heartbeat=time.strftime('%Y-%m-%dT%H:%M:%S%z')))
                                time.sleep(min(5,max(0,deadline-time.time())))
                            break
                        response.raise_for_status()
                        data=bytearray()
                        for chunk in response.iter_content(65536):
                            data.extend(chunk)
                            if len(data)>MAX_BYTES:raise ValueError('Audio/source response exceeds 4 MB')
                        temp=path.with_suffix('.tmp');temp.write_bytes(data);temp.replace(path)
                        return bytes(data)
                else:raise ValueError('Too many audio redirects')
            except requests.RequestException:
                if attempt==3:raise
                time.sleep(2**attempt)
        raise RuntimeError('Source rate limit persisted; cached successful downloads retained')
    def metadata(self,titles):
        params=dict(action='query',prop='imageinfo',titles='|'.join(titles),redirects=1,iiprop='url|extmetadata|size|mime|timestamp',format='json',formatversion=2)
        data=json.loads(self.get('https://commons.wikimedia.org/w/api.php?'+urlencode(params)))
        if 'error' in data:raise ValueError(str(data['error']))
        pages={p['title']:p for p in data.get('query',{}).get('pages',[])}
        aliases={p['from']:p['to'] for p in data.get('query',{}).get('redirects',[])}
        return {title:pages.get(aliases.get(title,title)) for title in titles}


def convert(original,target):
    if not target.exists():
        temp=target.with_suffix('.tmp')
        result=subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-nostdin','-hide_banner','-loglevel','error','-i',str(original),'-vn','-ac','1','-ar','44100','-codec:a','libmp3lame','-b:a','96k','-map_metadata','-1','-f','mp3',str(temp),'-y'],capture_output=True,timeout=30)
        if result.returncode:raise ValueError('Audio conversion failed: '+result.stderr.decode(errors='replace')[:300])
        temp.replace(target)
    probe=subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-nostdin','-hide_banner','-i',str(target),'-f','null','-'],capture_output=True,timeout=30)
    info=probe.stderr.decode(errors='replace')
    match=re.search(r'Duration: (\d+):(\d+):(\d+\.\d+)',info)
    if probe.returncode or not match:raise ValueError('Converted MP3 is not decodable')
    duration=int(match[1])*3600+int(match[2])*60+float(match[3])
    if not .1<=duration<=12:raise ValueError('Unexpected audio duration')
    return duration


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--repo',type=Path,required=True);parser.add_argument('--offline',action='store_true');parser.add_argument('--apply',action='store_true');parser.add_argument('--until-complete',action='store_true');parser.add_argument('--not-before',type=float,default=0);args=parser.parse_args()
    root=args.repo.resolve();media=root/'data/script-audio';download=Downloads(media/'source-cache',offline=args.offline,not_before=args.not_before)
    sounds,characters=catalog();metadata={}
    for start in range(0,len(sounds),40):metadata.update(download.metadata([s['title'] for s in sounds[start:start+40]]))
    audios=[];errors=[]
    previous=json.loads((media/'manifest.json').read_text(encoding='utf-8')) if (media/'manifest.json').exists() else {'audios':[]}
    available={a['key']:a for a in previous['audios'] if (media/a['originalKey']).is_file() and (media/a['playbackKey']).is_file()}
    active={}
    def event(info):
        write_json(media/'progress.json',dict(pid=os.getpid(),current=active.get('key'),downloaded=len(available),failed=len(errors),total=len(sounds),**info))
    download.event=event
    def publish():
        write_json(media/'manifest.json',dict(version=1,characters=characters,audios=[available[s['key']] for s in sounds if s['key'] in available]))
    def apply():
        if not args.apply or not audios:return
        if not os.environ.get('JAPANESEAI_TEST_CONNECTION'):raise RuntimeError('Missing JAPANESEAI_TEST_CONNECTION')
        result=subprocess.run(['dotnet',str(root/'context/scripts-importer-build/JapaneseAI.ScriptsImporter.dll'),str(media/'manifest.json'),str(media),'--apply'],cwd=str(root),capture_output=True,encoding='utf-8',errors='replace')
        print(result.stdout,flush=True)
        if result.returncode:raise RuntimeError('Audio test-database import failed: '+result.stderr[:300])
    for sound in sounds:
        active['key']=sound['key']
        write_json(media/'progress.json',dict(pid=os.getpid(),status='Downloading',current=sound['key'],downloaded=len(available),failed=len(errors),total=len(sounds)))
        try:
            page=metadata.get(sound['title'])
            if not page or not page.get('imageinfo'):raise ValueError('Commons audio file missing')
            info=page['imageinfo'][0];meta={k:plain(v.get('value')) for k,v in info.get('extmetadata',{}).items()}
            license_name=meta.get('LicenseShortName','')
            if meta.get('Copyrighted')!='False' and license_name not in ('Public domain','CC0'):raise ValueError('Audio is not confirmed public domain/CC0')
            if sound['hira'] not in meta.get('ImageDescription',''):raise ValueError('Source description does not identify the expected kana')
            author=meta.get('Artist','')
            if not author:raise ValueError('Missing audio author')
            data=download.get(info['url']);original_hash=sha(data)
            extension='.oga' if info.get('mime') in ('audio/ogg','application/ogg') else Path(urlparse(info['url']).path).suffix.lower()
            if extension not in ('.oga','.ogg'):raise ValueError('Unsupported original audio format')
            original_key='originals/'+original_hash+extension
            playback_key='playback/'+original_hash+'.mp3'
            original=media/original_key;playback=media/playback_key
            original.parent.mkdir(parents=True,exist_ok=True);playback.parent.mkdir(parents=True,exist_ok=True)
            if not original.exists():original.write_bytes(data)
            duration=convert(original,playback)
            audios.append(dict(key=sound['key'],originalKey=original_key,playbackKey=playback_key,originalHash=original_hash,
                playbackHash=sha(playback.read_bytes()),bytes=playback.stat().st_size,duration=duration,sourceUrl=info.get('descriptionurl') or 'https://commons.wikimedia.org/wiki/'+page['title'].replace(' ','_'),
                sourceFile=page['title'],sourceRevision=info.get('timestamp',''),author=author,license=license_name or 'Public domain',
                licenseUrl=meta.get('LicenseUrl') or 'https://commons.wikimedia.org/wiki/Commons:Public_domain',qualityStatus='PendingHumanReview'))
            available[sound['key']]=audios[-1]
            publish()
            if not args.offline and len(audios)%5==0:apply()
            print('READY',sound['key'],page['title'],round(duration,2),'s',flush=True)
        except Exception as error:
            errors.append(dict(key=sound['key'],error=str(error),retryable=isinstance(error,requests.RequestException)));print('ERROR',sound['key'],str(error)[:200],flush=True)
    manifest=dict(version=1,characters=characters,audios=audios)
    if available:
        publish()
        apply()
    else:
        write_json(media/'manifest.partial.json',manifest)
    write_json(media/'errors.json',errors)
    write_json(media/'progress.json',dict(pid=os.getpid(),status='Completed' if not errors else 'CompletedWithErrors',downloaded=len(available),failed=len(errors),total=len(sounds)))
    print('Kana characters:',len(characters),'Audio files:',len(audios),'Errors:',len(errors),flush=True)
    return 0 if not errors or (args.offline and audios) else 1 if all(error["retryable"] for error in errors) else 2


if __name__=='__main__':
    if os.name=='nt':
        import ctypes
        ctypes.windll.kernel32.SetPriorityClass(ctypes.c_void_p(-1),0x4000)
    # Lock is released by the OS if the job exits; never run two downloaders together.
    repo=Path(sys.argv[sys.argv.index('--repo')+1])
    lock_path=repo/'data/script-audio/job.lock';lock_path.parent.mkdir(parents=True,exist_ok=True)
    with lock_path.open('a+b') as lock:
        if lock.tell()==0:lock.write(b'0');lock.flush()
        lock.seek(0)
        if os.name=='nt':
            import msvcrt
            msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
        while True:
            code=main()
            if code!=1 or '--until-complete' not in sys.argv:break
            print('Retrying remaining network failures in 60 seconds; completed assets remain cached.',flush=True)
            time.sleep(60)
    raise SystemExit(code)
