"""Resumable external Reading library job. Does not call any AI provider.

Only the separate, test-database-only ReadingImporter can write to the database.
"""
import argparse
import collections
import contextlib
import hashlib
import json
import os
from pathlib import Path
import subprocess
import time
import uuid
import threading
from urllib.parse import urlparse
import xml.etree.ElementTree as ET

from fetch_readings import Downloader, SOURCES, aozora, aozora_catalog, digital, wikipedia
from local_furigana import LocalFurigana

CATEGORIES = ["日本の食文化", "哺乳類", "鳥類", "果物", "野菜", "花卉", "日本の祭り", "日本の城", "日本の鉄道", "日本の観光地", "スポーツ", "楽器", "天文学", "地理学", "日本の伝統工芸", "年中行事", "日本の文学作品", "都道府県", "料理", "日本の世界遺産"]


HEARTBEAT_SECONDS = 5


def atomic_json(path, data):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_name(path.name + "." + str(os.getpid()) + "." + uuid.uuid4().hex + ".tmp")
    try:
        temp.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")
        for attempt in range(12):
            try:
                temp.replace(path)
                break
            except PermissionError:
                # Windows readers/antivirus can briefly deny delete/replace sharing.
                # Never truncate the existing checkpoint to get around the lock.
                if attempt == 11:
                    raise
                time.sleep(min(0.05 * (2 ** attempt), 0.5))
    finally:
        if temp.exists():
            temp.unlink()


def article_key(article):
    return article["source"] + ":" + article["sourceKey"]


def candidate_key(candidate):
    return candidate["source"] + ":" + str(candidate["seed"])


def record_path(directory, key):
    return directory / (hashlib.sha256(key.encode()).hexdigest() + ".json")


@contextlib.contextmanager
def job_lock(path):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("a+b") as stream:
        if stream.tell() == 0:
            stream.write(b"0"); stream.flush()
        stream.seek(0)
        try:
            if os.name == "nt":
                import msvcrt
                msvcrt.locking(stream.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(stream.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError:
            raise RuntimeError("Another Reading library job already owns this checkpoint. Do not start a duplicate.")
        try:
            yield
        finally:
            stream.seek(0)
            if os.name == "nt":
                msvcrt.locking(stream.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(stream.fileno(), fcntl.LOCK_UN)


def discover(downloader, catalog, pilot, targets):
    """Persist deterministic candidates; a bounded reserve replaces unavailable articles."""
    pools = {source: [] for source in targets}
    seen = {source: set() for source in targets}
    def add(source, seed, **extra):
        if seed not in seen[source]:
            seen[source].add(seed)
            pools[source].append(dict(source=source, seed=seed, **extra))
    for a in pilot:
        if a['source'] == 'aozora':
            add('aozora', a['sourceKey'], title=a['title'])
        elif a['source'] == 'wikipedia':
            add('wikipedia', a['title'])
        else:
            add('digital-agency', a['sourceKey'])

    eligible = [r for r in catalog if r['作品著作権フラグ'] == 'なし' and r['人物著作権フラグ'] == 'なし' and r['役割フラグ'] == '著者'
                and r['文字遣い種別'] == '新字新仮名' and r['XHTML/HTMLファイルURL'] and any(n in r['分類番号'] for n in ('913', '914'))]
    authors = collections.defaultdict(list)
    for row in sorted(eligible, key=lambda r: (len(r['作品名']), r['作品ID'])):
        authors[row['姓'] + row['名']].append(row)
    while any(authors.values()) and len(pools['aozora']) < targets['aozora'] + 100:
        for author in sorted(authors):
            if authors[author]:
                row = authors[author].pop(0)
                add('aozora', row['作品ID'], title=row['作品名'])
            if len(pools['aozora']) >= targets['aozora'] + 100:
                break

    pending, visited = collections.deque(('Category:' + name, 0) for name in CATEGORIES), set()
    while pending and len(pools['wikipedia']) < targets['wikipedia'] + 100 and len(visited) < 80:
        category, depth = pending.popleft()
        if category in visited:
            continue
        visited.add(category)
        data = downloader.api('ja.wikipedia.org', dict(action='query', list='categorymembers', cmtitle=category,
                              cmtype='page|subcat', cmlimit=100, cmprop='ids|title|type'))
        if 'error' in data:
            raise RuntimeError('Wikipedia category discovery failed: ' + str(data['error']))
        members = data.get('query', {}).get('categorymembers', [])
        # Round-robin root categories before following subcategories gives a varied library.
        pages = [m for m in members if m.get('ns') == 0]
        for member in pages[:35 if depth == 0 else 50]:
            add('wikipedia', member['title'])
        if depth < 1:
            pending.extend((m['title'], depth + 1) for m in members if m.get('type') == 'subcat')

    sitemap = ET.fromstring(downloader.get('https://www.digital.go.jp/sitemap.xml'))
    locs = [n.text for n in sitemap.iter() if n.tag.endswith('}loc')]
    pages = []
    if sitemap.tag.endswith('sitemapindex'):
        for location in locs[:10]:
            tree = ET.fromstring(downloader.get(location))
            pages.extend(n.text for n in tree.iter() if n.tag.endswith('}loc'))
    else:
        pages = locs
    paths = sorted({urlparse(url).path.rstrip('/') for url in pages if urlparse(url).hostname == 'www.digital.go.jp'
                    and urlparse(url).path.startswith('/policies/') and '.' not in urlparse(url).path.split('/')[-1]})
    # Spread across policy families rather than filling the collection from a single prefix.
    families = collections.defaultdict(list)
    for path in paths:
        families[path.split('/')[2]].append(path)
    while any(families.values()) and len(pools['digital-agency']) < targets['digital-agency'] + 50:
        for family in sorted(families):
            if families[family]:
                add('digital-agency', families[family].pop(0))
            if len(pools['digital-agency']) >= targets['digital-agency'] + 50:
                break
    candidates = []
    while any(pools.values()):
        for source in ('aozora', 'wikipedia', 'digital-agency'):
            if pools[source]:
                candidates.append(pools[source].pop(0))
    return dict(version=1, targets=targets, candidates=candidates)


def run(args):
    root = args.repo.resolve()
    directory = root / 'data/readings/library'
    directory.mkdir(parents=True, exist_ok=True)
    records = directory / 'articles'
    records.mkdir(exist_ok=True)
    progress_file = directory / 'progress.json'
    checkpoint_file = directory / 'checkpoint.json'
    importer = root / 'context/reading-library-importer/JapaneseAI.ReadingImporter.dll'
    if not importer.exists():
        raise RuntimeError('Build the isolated ReadingImporter before starting the library job.')
    if not os.environ.get('JAPANESEAI_TEST_CONNECTION'):
        raise RuntimeError('Missing JAPANESEAI_TEST_CONNECTION. No database operations were attempted.')
    targets = dict(aozora=args.aozora, wikipedia=args.wikipedia, **{'digital-agency': args.digital})
    with job_lock(directory / 'job.lock'):
        checkpoint = json.loads(checkpoint_file.read_text(encoding='utf-8')) if checkpoint_file.exists() else dict(imported={}, candidates={}, failures={}, batches=0)
        articles = {article_key(a): a for a in (json.loads(p.read_text(encoding='utf-8')) for p in records.glob('*.json'))}
        progress_lock = threading.Lock()
        stop_heartbeat = threading.Event()
        snapshot = {}
        terminal_statuses = {'Completed', 'CompletedWithShortfall', 'Failed', 'Interrupted', 'StoppedAtLimit', 'PlanReady'}
        def write_status(value):
            try:
                atomic_json(progress_file, value)
            except OSError as error:
                # Telemetry must never abort a batch; durable checkpoint failures remain fatal.
                print('WARNING: progress file busy; work continues: ' + str(error), flush=True)
        def progress(status, current=None, error=None, network=None):
            counts = collections.Counter(a['source'] for k,a in articles.items() if checkpoint['imported'].get(k) == a['contentHash'])
            with progress_lock:
                snapshot.clear()
                snapshot.update(dict(status=status, pid=os.getpid(), updatedAt=time.strftime('%Y-%m-%dT%H:%M:%S%z'),
                        heartbeatAt=time.strftime('%Y-%m-%dT%H:%M:%S%z'), heartbeatEpoch=time.time(),
                        targets=targets, imported=dict(counts), staged=len(articles), batches=checkpoint['batches'],
                        failed=len(checkpoint['failures']), current=current, error=error, network=network))
                write_status(dict(snapshot))
            if status in terminal_statuses:
                stop_heartbeat.set()
        def heartbeat():
            while not stop_heartbeat.wait(HEARTBEAT_SECONDS):
                with progress_lock:
                    if snapshot and snapshot.get('status') not in terminal_statuses:
                        snapshot['heartbeatAt'] = time.strftime('%Y-%m-%dT%H:%M:%S%z')
                        snapshot['heartbeatEpoch'] = time.time()
                        write_status(dict(snapshot))
        def network_event(event):
            current = snapshot.get('current')
            progress('WaitingRetry' if event['phase'] == 'WaitingRetry' else 'Fetching', current=current, network=event)
        heartbeat_thread = threading.Thread(target=heartbeat, name='ReadingHeartbeat', daemon=True)
        heartbeat_thread.start()
        def save_checkpoint():
            atomic_json(checkpoint_file, checkpoint)
        def commit_pending():
            pending = [a for key,a in articles.items() if checkpoint['imported'].get(key) != a['contentHash']]
            for start in range(0, len(pending), args.batch_size):
                batch = pending[start:start + args.batch_size]
                manifest = directory / 'batches' / ('batch-%06d.json' % (checkpoint['batches'] + 1))
                atomic_json(manifest, dict(version=1, sources=SOURCES, articles=batch))
                progress('Importing', current=str(manifest.name))
                # Direct argv, no shell, no API host/TranslationWorker entry point.
                result = subprocess.run(['dotnet', str(importer), str(manifest), str(root/'data/reading-media'), '--apply'],
                                        cwd=str(root), creationflags=getattr(subprocess, 'BELOW_NORMAL_PRIORITY_CLASS', 0), stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', errors='replace')
                print(result.stdout, flush=True)
                if result.returncode:
                    raise RuntimeError('Reading batch import failed; checkpoint retained, DB transaction rolled back or safely retryable.')
                for article in batch:
                    checkpoint['imported'][article_key(article)] = article['contentHash']
                checkpoint['batches'] += 1
                save_checkpoint(); progress('Running')
        try:
            progress('Preparing')
            pilot = json.loads((root/'data/readings/manifest.json').read_text(encoding='utf-8'))['articles']
            engine = LocalFurigana()
            for article in pilot:
                key = article_key(article)
                seed = article['title'] if article['source'] == 'wikipedia' else article['sourceKey']
                checkpoint['candidates'][article['source'] + ':' + seed] = key
                if key not in articles:
                    article = engine.article(article)
                    articles[key] = article
                    atomic_json(record_path(records, key), article)
            commit_pending()
            downloader = Downloader(root/'data/reading-sources', offline=args.offline, event=network_event)
            catalog = aozora_catalog(downloader)
            plan_file = directory/'plan.json'
            if plan_file.exists():
                plan = json.loads(plan_file.read_text(encoding='utf-8'))
                if plan['targets'] != targets:
                    raise RuntimeError('Existing plan targets differ. Preserve the checkpoint and explicitly review a new plan before changing targets.')
            else:
                progress('Discovering')
                plan = discover(downloader, catalog, pilot, targets)
                atomic_json(plan_file, plan)
            if args.plan_only:
                progress('PlanReady')
                return
            processed = 0
            for candidate in plan['candidates']:
                counts = collections.Counter(a['source'] for a in articles.values())
                source = candidate['source']
                if counts[source] >= targets[source]:
                    continue
                key = candidate_key(candidate)
                if checkpoint['candidates'].get(key) in articles:
                    continue
                if key in checkpoint['failures'] and not args.retry_failed:
                    continue
                progress('Fetching', current=candidate)
                print('FETCH', source, candidate['seed'], flush=True)
                try:
                    if source == 'aozora':
                        article = aozora(downloader, candidate['title'], catalog, root/'data/reading-media', args.max_images, work_id=candidate['seed'])
                    elif source == 'wikipedia':
                        article = wikipedia(downloader, candidate['seed'], root/'data/reading-media', args.max_images)
                    else:
                        article = digital(downloader, candidate['seed'], root/'data/reading-media', args.max_images)
                    if not 200 <= article['characterCount'] <= 80000:
                        raise ValueError('Outside library reading length range (200-80000 characters)')
                    actual_key = article_key(article)
                    checkpoint['candidates'][key] = actual_key
                    checkpoint['failures'].pop(key, None)
                    if actual_key not in articles:
                        articles[actual_key] = article
                        atomic_json(record_path(records, actual_key), article)
                    save_checkpoint()
                    print('STAGED', source, len(articles), article['title'], flush=True)
                except Exception as error:
                    checkpoint['failures'][key] = str(error)[:500]
                    save_checkpoint()
                    print('SKIP', source, candidate['seed'], str(error)[:200], flush=True)
                processed += 1
                pending = sum(checkpoint['imported'].get(k) != a['contentHash'] for k,a in articles.items())
                if pending >= args.batch_size:
                    commit_pending()
                if args.max_new and processed >= args.max_new:
                    commit_pending(); progress('StoppedAtLimit')
                    return
            commit_pending()
            counts = collections.Counter(a['source'] for a in articles.values())
            status = 'Completed' if all(counts[s] >= targets[s] for s in targets) else 'CompletedWithShortfall'
            progress(status)
            print(status, json.dumps(dict(counts)), flush=True)
        except BaseException as error:
            try:
                progress('Interrupted' if isinstance(error, KeyboardInterrupt) else 'Failed', error=str(error)[:500])
            except OSError as progress_error:
                print('ERROR: could not update status after failure: ' + str(progress_error), flush=True)
            raise
        finally:
            stop_heartbeat.set()
            heartbeat_thread.join(timeout=2)


def main():
    if os.name == "nt":
        import ctypes
        if not ctypes.windll.kernel32.SetPriorityClass(ctypes.c_void_p(-1), 0x4000):
            print("WARNING: could not lower Reading process priority", flush=True)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo', type=Path, required=True)
    parser.add_argument('--aozora', type=int, default=300)
    parser.add_argument('--wikipedia', type=int, default=500)
    parser.add_argument('--digital', type=int, default=100)
    parser.add_argument('--batch-size', type=int, default=10)
    parser.add_argument('--max-images', type=int, default=6)
    parser.add_argument('--max-new', type=int, default=0, help='Optional bounded smoke run; zero runs the complete plan')
    parser.add_argument('--plan-only', action='store_true')
    parser.add_argument('--retry-failed', action='store_true')
    parser.add_argument('--offline', action='store_true')
    args = parser.parse_args()
    if not 1 <= args.batch_size <= 25 or not 1 <= args.max_images <= 100 or any(n < 10 or n > 2000 for n in (args.aozora,args.wikipedia,args.digital)):
        parser.error('Invalid batch/image budget or targets (each 10-2000)')
    run(args)


if __name__ == '__main__':
    main()
