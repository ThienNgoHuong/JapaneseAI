from pathlib import Path
import urllib.request, bz2, shutil, hashlib, json, datetime
r=Path(__file__).resolve().parents[1]; d=r/'data/tatoeba'/('english-'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d')); d.mkdir(parents=True,exist_ok=True)
manifest=[]
for name in ['eng-jpn_links.tsv','eng_sentences.tsv']:
    url='https://downloads.tatoeba.org/exports/per_language/eng/'+name+'.bz2'
    archive=d/(name+'.bz2'); temp=d/(name+'.download')
    print('Downloading '+name,flush=True)
    with urllib.request.urlopen(url,timeout=60) as response, temp.open('wb') as target:
        modified=response.headers.get('Last-Modified'); shutil.copyfileobj(response,target)
    temp.replace(archive)
    with bz2.open(archive,'rb') as source, (d/(name+'.tmp')).open('wb') as target: shutil.copyfileobj(source,target)
    (d/(name+'.tmp')).replace(d/name)
    manifest.append(dict(url=url,lastModified=modified,sha256=hashlib.sha256(archive.read_bytes()).hexdigest(),bytes=archive.stat().st_size))
    print('Ready '+name+' '+str(archive.stat().st_size)+' bytes',flush=True)
(d/'manifest.json').write_text(json.dumps(dict(downloadedAt=datetime.datetime.now(datetime.timezone.utc).isoformat(),sources=manifest),indent=2),encoding='utf-8')
with (d/'eng-jpn_links.tsv').open(encoding='utf-8') as f: print('Pair sample: '+f.readline().strip())
