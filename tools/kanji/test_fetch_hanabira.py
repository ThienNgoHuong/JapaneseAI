import unittest
from fetch_hanabira import EXPECTED, parse


def fixture():
    code = 0x4E00
    parts = []
    for level, count in EXPECTED.items():
        parts.append('<h2 id="h-N{}">Level</h2>'.format(level))
        for _ in range(count):
            parts.append('<a href="/kanji/{}">not imported</a>'.format(chr(code)))
            code += 1
    parts.append('<h2 id="about">About</h2><a href="/kanji/日">Outside grid</a>')
    return ''.join(parts)


class ParserTests(unittest.TestCase):
    def test_exact_counts_levels_and_section_boundaries(self):
        result = parse(fixture().encode('utf-8'))
        self.assertEqual(2211, len(result))
        self.assertEqual({'literal': '一', 'level': 5, 'order': 1}, result[0])
        self.assertNotIn('not imported', str(result))

    def test_rejects_changed_counts(self):
        with self.assertRaises(ValueError):
            parse(fixture().replace('<a href="/kanji/一">not imported</a>', '').encode('utf-8'))

    def test_rejects_conflicting_duplicates(self):
        with self.assertRaises(ValueError):
            parse(fixture().replace('/kanji/丁', '/kanji/一').encode('utf-8'))


if __name__ == '__main__':
    unittest.main()
