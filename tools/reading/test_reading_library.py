import argparse
import json
from pathlib import Path
import tempfile
import threading
import time
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from reading_library import atomic_json, job_lock, run


def article(key):
    return dict(source='wikipedia', sourceKey=key, title=key, contentHash=key, characterCount=500, sections=[], media=[])


class LibraryTests(unittest.TestCase):
    def test_atomic_json_retries_temporary_windows_sharing_violation(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)/'progress.json'
            atomic_json(path, dict(status='old'))
            original_replace = Path.replace
            attempts = []
            def replace(source, target):
                attempts.append(source)
                self.assertEqual('old', json.loads(path.read_text())['status'])
                if len(attempts) < 3:
                    raise PermissionError('simulated WinError 5')
                return original_replace(source, target)
            with patch.object(Path, 'replace', replace), patch('reading_library.time.sleep'):
                atomic_json(path, dict(status='new'))
            self.assertEqual(3, len(attempts))
            self.assertEqual('new', json.loads(path.read_text())['status'])
            self.assertEqual([], list(Path(temp).glob('*.tmp')))

    def test_atomic_json_keeps_previous_checkpoint_if_lock_persists(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)/'checkpoint.json'
            atomic_json(path, dict(committed=320))
            with patch.object(Path, 'replace', side_effect=PermissionError('locked')), patch('reading_library.time.sleep'):
                with self.assertRaises(PermissionError):
                    atomic_json(path, dict(committed=330))
            self.assertEqual(320, json.loads(path.read_text())['committed'])
            self.assertEqual([], list(Path(temp).glob('*.tmp')))

    def test_heartbeat_updates_during_blocking_import(self):
        with tempfile.TemporaryDirectory() as temp:
            root=Path(temp)
            atomic_json(root/'data/readings/manifest.json',dict(articles=[article('pilot')]))
            importer=root/'context/reading-library-importer/JapaneseAI.ReadingImporter.dll'
            importer.parent.mkdir(parents=True);importer.touch()
            targets=dict(aozora=10,wikipedia=10,**{'digital-agency':10})
            atomic_json(root/'data/readings/library/plan.json',dict(targets=targets,candidates=[]))
            args=argparse.Namespace(repo=root,aozora=10,wikipedia=10,digital=10,batch_size=10,max_images=1,offline=True,plan_only=True,max_new=0,retry_failed=False)
            writers=[]
            def write(path,data):
                if Path(path).name=='progress.json':writers.append(threading.current_thread().name)
                return atomic_json(path,data)
            def slow_import(*args,**kwargs):
                time.sleep(.08)
                return SimpleNamespace(returncode=0,stdout='accepted')
            with patch.dict('os.environ',{'JAPANESEAI_TEST_CONNECTION':'fake-test-only'}),patch('reading_library.LocalFurigana',return_value=SimpleNamespace(article=lambda a:a)),patch('reading_library.aozora_catalog',return_value=[]),patch('reading_library.HEARTBEAT_SECONDS',.01),patch('reading_library.atomic_json',side_effect=write),patch('reading_library.subprocess.run',side_effect=slow_import):
                run(args)
            self.assertIn('ReadingHeartbeat',writers)
            self.assertEqual('PlanReady',json.loads((root/'data/readings/library/progress.json').read_text())['status'])

    def test_progress_file_failure_does_not_abort_durable_import(self):
        with tempfile.TemporaryDirectory() as temp:
            root=Path(temp)
            atomic_json(root/'data/readings/manifest.json',dict(articles=[article('pilot')]))
            importer=root/'context/reading-library-importer/JapaneseAI.ReadingImporter.dll'
            importer.parent.mkdir(parents=True);importer.touch()
            targets=dict(aozora=10,wikipedia=10,**{'digital-agency':10})
            atomic_json(root/'data/readings/library/plan.json',dict(targets=targets,candidates=[]))
            args=argparse.Namespace(repo=root,aozora=10,wikipedia=10,digital=10,batch_size=10,max_images=1,offline=True,plan_only=True,max_new=0,retry_failed=False)
            def write(path,data):
                if Path(path).name=='progress.json':raise PermissionError('busy telemetry file')
                return atomic_json(path,data)
            with patch.dict('os.environ',{'JAPANESEAI_TEST_CONNECTION':'fake-test-only'}),patch('reading_library.LocalFurigana',return_value=SimpleNamespace(article=lambda a:a)),patch('reading_library.aozora_catalog',return_value=[]),patch('reading_library.atomic_json',side_effect=write),patch('reading_library.subprocess.run',return_value=SimpleNamespace(returncode=0,stdout='accepted')),patch('builtins.print'):
                run(args)
            checkpoint=json.loads((root/'data/readings/library/checkpoint.json').read_text())
            self.assertEqual('pilot',checkpoint['imported']['wikipedia:pilot'])

    def test_exclusive_lock_releases_after_failure(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)/'job.lock'
            with job_lock(path):
                with self.assertRaises(RuntimeError):
                    with job_lock(path):
                        pass
            with job_lock(path):
                pass

    def test_resume_does_not_refetch_committed_articles(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            atomic_json(root/'data/readings/manifest.json', dict(articles=[article('pilot')]))
            importer = root/'context/reading-library-importer/JapaneseAI.ReadingImporter.dll'
            importer.parent.mkdir(parents=True); importer.touch()
            targets = dict(aozora=10, wikipedia=10, **{'digital-agency':10})
            atomic_json(root/'data/readings/library/plan.json', dict(targets=targets, candidates=[dict(source='wikipedia',seed='new1'),dict(source='wikipedia',seed='new2')]))
            args = argparse.Namespace(repo=root, aozora=10, wikipedia=10, digital=10, batch_size=10, max_images=1, offline=True, plan_only=False, max_new=1, retry_failed=False)
            engine = SimpleNamespace(article=lambda a:a)
            with patch.dict('os.environ', {'JAPANESEAI_TEST_CONNECTION':'fake-test-only'}), patch('reading_library.LocalFurigana', return_value=engine), patch('reading_library.aozora_catalog',return_value=[]), patch('reading_library.wikipedia',side_effect=lambda d,s,r,b:article(s)) as fetch, patch('reading_library.subprocess.run',return_value=SimpleNamespace(returncode=0,stdout='accepted')) as db:
                run(args)
                self.assertEqual(1, fetch.call_count)
                run(args)
                self.assertEqual(2, fetch.call_count)
                self.assertEqual('new2', fetch.call_args.args[1])
                checkpoint=json.loads((root/'data/readings/library/checkpoint.json').read_text())
                self.assertEqual(3,len(checkpoint['imported']))
                self.assertEqual(3,db.call_count)

    def test_failed_import_is_not_marked_committed(self):
        with tempfile.TemporaryDirectory() as temp:
            root=Path(temp)
            atomic_json(root/'data/readings/manifest.json',dict(articles=[article('pilot')]))
            importer=root/'context/reading-library-importer/JapaneseAI.ReadingImporter.dll'
            importer.parent.mkdir(parents=True);importer.touch()
            args=argparse.Namespace(repo=root,aozora=10,wikipedia=10,digital=10,batch_size=10,max_images=1,offline=True,plan_only=False,max_new=1,retry_failed=False)
            with patch.dict('os.environ',{'JAPANESEAI_TEST_CONNECTION':'fake-test-only'}),patch('reading_library.LocalFurigana',return_value=SimpleNamespace(article=lambda a:a)),patch('reading_library.subprocess.run',return_value=SimpleNamespace(returncode=1,stdout='failed')):
                with self.assertRaises(RuntimeError):run(args)
            progress=json.loads((root/'data/readings/library/progress.json').read_text())
            self.assertEqual('Failed',progress['status'])
            self.assertEqual({},progress['imported'])


if __name__ == '__main__':
    unittest.main()
