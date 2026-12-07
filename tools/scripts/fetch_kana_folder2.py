"""Install the user-selected kana-quiz-sounds/audio/2 recordings locally."""
import argparse
from datetime import datetime, timezone
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
import subprocess
import zipfile
import requests
from kana_catalog import catalog
from fetch_kana_audio import sha, write_json, convert

REVISION='85b04001d6c45ac0c68a4e78b0493460e275cd1a'
REPO='Kuuuube/kana-quiz-sounds'
ALIASES={'di':'ji','du':'zu'}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo',type=Path,required=True)
    parser.add_argument('--apply',action='store_true')
    args=parser.parse_args()
    root=args.repo.resolve();media=root/'data/script-audio'
    media.mkdir(parents=True,exist_ok=True)
    # Share the existing downloader's OS lock so two sources cannot race.
    with (media/'job.lock').open('a+b') as lock:
        if lock.tell()==0:lock.write(b'0');lock.flush()
        lock.seek(0)
        import msvcrt
        msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
        sounds,characters=catalog()
        def progress(status,count):
            write_json(media/'progress.json',dict(pid=os.getpid(),status=status,downloaded=count,failed=0,total=71,source='kana-quiz-sounds/audio/2'))
        progress('Downloading',0)
        cache=media/'source-cache'/('kana-quiz-sounds-'+REVISION+'.zip')
        cache.parent.mkdir(parents=True,exist_ok=True)
        if not cache.exists():
            with requests.get('https://codeload.github.com/'+REPO+'/zip/'+REVISION,timeout=(15,60),stream=True) as response:
                response.raise_for_status();data=bytearray()
                for chunk in response.iter_content(65536):
                    data.extend(chunk)
                    if len(data)>30*1024*1024:raise ValueError('Source archive exceeds limit')
                cache.write_bytes(data)
        archive=zipfile.ZipFile(BytesIO(cache.read_bytes()))
        prefix='kana-quiz-sounds-'+REVISION+'/'
        source=media/'sources'/('kana-quiz-sounds-'+REVISION);source.mkdir(parents=True,exist_ok=True)
        for name in ('LICENSE','audio/README.md'):
            (source/Path(name).name).write_bytes(archive.read(prefix+name))
        audios=[]
        for sound in sounds:
            key=sound['key'];filename=ALIASES.get(key,key)+'.mp3';source_file='audio/2/'+filename
            entry=archive.getinfo(prefix+source_file)
            if not 100<=entry.file_size<=4*1024*1024:raise ValueError('Unexpected source audio size')
            data=archive.read(entry);digest=sha(data)
            original_key='originals/'+digest+'.mp3';playback_key='playback/'+digest+'.mp3'
            for relative in (original_key,playback_key):
                path=media/relative;path.parent.mkdir(parents=True,exist_ok=True)
                if not path.exists():path.write_bytes(data)
            # The selected MP3 remains byte-for-byte unchanged; decode to verify duration.
            duration=convert(media/original_key,media/playback_key)
            audios.append(dict(key=key,originalKey=original_key,playbackKey=playback_key,originalHash=digest,playbackHash=digest,bytes=len(data),duration=duration,
                sourceUrl='https://github.com/'+REPO+'/blob/'+REVISION+'/'+source_file,sourceFile=source_file,sourceRevision=REVISION,
                author="Kuuuube / Let's Dango (voice artist unspecified)",license='GPL-3.0 (repository)',
                licenseUrl='https://github.com/'+REPO+'/blob/'+REVISION+'/LICENSE',qualityStatus='PendingHumanReview'))
            progress('Validating',len(audios));print('READY',key,filename,round(duration,2),'s',flush=True)
        manifest=media/'manifest.folder2.json'
        write_json(manifest,dict(version=1,characters=characters,audios=audios))
        importer=root/'context/scripts-importer-folder2/JapaneseAI.ScriptsImporter.dll'
        command=['dotnet',str(importer),str(manifest),str(media)]
        subprocess.run(command,check=True,cwd=str(root))
        if args.apply:
            if not os.environ.get('JAPANESEAI_TEST_CONNECTION'):raise RuntimeError('Missing JAPANESEAI_TEST_CONNECTION')
            subprocess.run(command+['--apply'],check=True,cwd=str(root))
            current=media/'manifest.json'
            if current.exists():
                backup=media/('manifest.backup-'+datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%SZ')+'.json')
                shutil.copy2(current,backup)
            write_json(current,dict(version=1,characters=characters,audios=audios))
        progress('Completed' if args.apply else 'Validated',71)
        print('Complete: 71 sound mappings, 142 kana; source folder 2; di=ji and du=zu explicitly mapped.')

if __name__=='__main__':main()
