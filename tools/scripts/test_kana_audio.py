import tempfile
from pathlib import Path
import unittest
from kana_catalog import catalog
from fetch_kana_audio import convert,plain
import imageio_ffmpeg
import subprocess


class KanaAudioTests(unittest.TestCase):
    def test_catalog_coverage_and_shared_sound_keys(self):
        sounds,characters=catalog()
        self.assertEqual(71,len(sounds));self.assertEqual(142,len(characters))
        self.assertEqual(71,len({s['key'] for s in sounds}))
        for script in ('hiragana','katakana'):
            selected=[c for c in characters if c['script']==script]
            self.assertEqual(46,sum(c['group']=='basic' for c in selected))
            self.assertEqual(20,sum(c['group']=='voiced' for c in selected))
            self.assertEqual(5,sum(c['group']=='semivoiced' for c in selected))
        for sound in sounds:
            pairs=[c for c in characters if c['soundKey']==sound['key']]
            self.assertEqual(2,len(pairs))
            self.assertEqual(0x60,ord(pairs[1]['symbol'])-ord(pairs[0]['symbol']))

    def test_special_readings_keep_spelling_distinctions(self):
        _,characters=catalog()
        hira={c['symbol']:c for c in characters if c['script']=='hiragana'}
        self.assertEqual('ji',hira['ぢ']['romaji'])
        self.assertNotEqual(hira['ぢ']['soundKey'],hira['じ']['soundKey'])
        self.assertEqual('o (wo)',hira['を']['romaji'])
        self.assertTrue(hira['ん']['note'])

    def test_metadata_is_plain_text(self):
        self.assertEqual('Name & credit',plain('<a href="x">Name &amp; credit</a>'))

    def test_mp3_conversion_is_decodable_and_reuses_existing_asset(self):
        # Synthetic test tone tests the codec only; never part of teaching content.
        with tempfile.TemporaryDirectory() as temp:
            source=Path(temp)/'test.wav';target=Path(temp)/'test.mp3'
            result=subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-nostdin','-loglevel','error','-f','lavfi','-i','sine=frequency=440:duration=0.3',str(source)],capture_output=True)
            self.assertEqual(0,result.returncode)
            length=convert(source,target)
            self.assertGreater(length,.1);self.assertLess(length,1)
            original=target.read_bytes()
            self.assertEqual(length,convert(source,target))
            self.assertEqual(original,target.read_bytes())


if __name__=='__main__':unittest.main()
