import tempfile
from pathlib import Path
import unittest
from unittest.mock import MagicMock, patch
import requests
from fetch_readings import Downloader, digest


def response(status, data=b'ok', retry_after=None):
    value=MagicMock()
    value.__enter__.return_value=value
    value.__exit__.return_value=False
    value.is_redirect=False
    value.status_code=status
    value.headers={'Retry-After':retry_after} if retry_after else {}
    value.iter_content.return_value=[data]
    if status>=400:
        value.raise_for_status.side_effect=requests.HTTPError(str(status),response=value)
    return value


class ReadingNetworkTests(unittest.TestCase):
    def test_optional_429_does_not_wait_and_cools_down_the_host(self):
        with tempfile.TemporaryDirectory() as temp:
            events=[]
            d=Downloader(temp,event=events.append)
            d.session.get=MagicMock(return_value=response(429,retry_after='120'))
            with patch('fetch_readings.time.sleep') as sleep:
                with self.assertRaises(requests.HTTPError):d.get('https://commons.wikimedia.org/a',optional=True)
                with self.assertRaises(requests.HTTPError):d.get('https://commons.wikimedia.org/b',optional=True)
            self.assertEqual(1,d.session.get.call_count)
            self.assertTrue(all(call.args[0]<2 for call in sleep.call_args_list))
            self.assertTrue(any(e['phase']=='ImageDeferred' for e in events))
            # Existing cache can still be read while network requests are deferred.
            url='https://commons.wikimedia.org/cached'
            (Path(temp)/(digest(url.encode())+'.bin')).write_bytes(b'cached')
            self.assertEqual(b'cached',d.get(url,optional=True))

    def test_required_text_honors_retry_after_and_reports_wait(self):
        with tempfile.TemporaryDirectory() as temp:
            events=[]
            d=Downloader(temp,event=events.append)
            d.session.get=MagicMock(side_effect=[response(429,retry_after='7'),response(200)])
            with patch('fetch_readings.time.sleep') as sleep:
                self.assertEqual(b'ok',d.get('https://ja.wikipedia.org/text'))
            sleep.assert_any_call(7)
            self.assertEqual(2,d.session.get.call_count)
            self.assertTrue(any(e['phase']=='WaitingRetry' and e['waitSeconds']==7 for e in events))

    def test_slow_stream_has_total_deadline_and_never_caches_partial_body(self):
        with tempfile.TemporaryDirectory() as temp:
            d=Downloader(temp)
            clock=[0]
            r=response(200)
            def chunks(*args):
                clock[0]=1000
                yield b'partial'
            r.iter_content.side_effect=chunks
            d.session.get=MagicMock(return_value=r)
            with patch('fetch_readings.time.monotonic',side_effect=lambda:clock[0]),patch('fetch_readings.time.sleep'):
                with self.assertRaises(requests.Timeout):d.get('https://upload.wikimedia.org/a.jpg',optional=True)
            self.assertEqual([],list(Path(temp).glob('*.bin')))


if __name__=='__main__':unittest.main()
