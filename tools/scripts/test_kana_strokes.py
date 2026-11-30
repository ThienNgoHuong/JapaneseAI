import json
import unittest
from pathlib import Path
from fetch_kana_strokes import extract
from kana_catalog import catalog

ROOT = Path(__file__).resolve().parents[2] / 'japaneseai-web/public/kana-strokes'


class KanaStrokeTests(unittest.TestCase):
    def test_all_current_kana_have_valid_local_source_and_geometry(self):
        _, characters = catalog()
        self.assertEqual(142, len(characters))
        for item in characters:
            symbol = item['symbol']
            path = str(ord(symbol))
            source = (ROOT / 'original' / (path + '.svg')).read_bytes()
            expected = extract(source, symbol)
            actual = json.loads((ROOT / (path + '.json')).read_text(encoding='utf-8'))
            self.assertEqual(expected, actual)

    def test_split_shapes_are_grouped_by_physical_stroke(self):
        a = extract((ROOT / 'original/12354.svg').read_bytes(), 'あ')
        self.assertEqual(3, len(a['strokes']))
        self.assertEqual(2, len(a['strokes'][2]['segments']))
        pa = extract((ROOT / 'original/12497.svg').read_bytes(), 'パ')
        self.assertEqual(3, len(pa['strokes']))

    def test_rejects_source_for_different_character(self):
        with self.assertRaises(ValueError):
            extract((ROOT / 'original/12354.svg').read_bytes(), 'ア')


if __name__ == '__main__':
    unittest.main()
