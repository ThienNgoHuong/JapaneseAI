import io
import tempfile
import unittest
from pathlib import Path

from bs4 import BeautifulSoup
from PIL import Image
from fetch_readings import Extractor, checked_url, local_image, plain_html, runs


class ReadingFetchTests(unittest.TestCase):
    def test_denies_non_source_urls_and_credentials(self):
        for url in ['http://www.digital.go.jp/a', 'https://localhost/a', 'https://127.0.0.1/a',
                    'https://www.digital.go.jp.evil.example/a', 'https://user:pass@www.digital.go.jp/a', 'https://www.digital.go.jp:444/a']:
            with self.assertRaises(ValueError):
                checked_url(url)
        self.assertEqual('https://upload.wikimedia.org/a.jpg', checked_url('https://upload.wikimedia.org/a.jpg'))

    def test_ruby_preserved_without_script_or_event_attributes(self):
        soup = BeautifulSoup('<p>私は<ruby>日本<rp>(</rp><rt>にほん</rt><rp>)</rp></ruby>にいます。<script>alert(1)</script><img src="x" onerror="evil()"></p>', 'html.parser')
        value = runs(soup.p)
        self.assertEqual([{'text': '私は'}, {'text': '日本', 'reading': 'にほん'}, {'text': 'にいます。'}], value)

    def test_layout_retains_paragraph_list_table_and_caption(self):
        html = '<article><nav>REMOVE</nav><h2>Heading</h2><p>Body</p><ul><li>One</li></ul><table><tr><td>Cell</td></tr></table></article>'
        extractor = Extractor(None, '.', 'digital-agency', 'https://www.digital.go.jp/test', 1)
        sections = extractor.extract(BeautifulSoup(html, 'html.parser').article)
        self.assertEqual('Heading', sections[0]['heading'])
        self.assertEqual(['paragraph', 'list', 'table'], [b['kind'] for b in sections[0]['blocks']])
        self.assertNotIn('REMOVE', str(sections))

    def test_aozora_br_and_ruby_do_not_split_every_character(self):
        soup = BeautifulSoup('<div class="main_text">first<ruby>日本<rt>にほん</rt></ruby>line<br>second line<br></div>', 'html.parser')
        e = Extractor(None, '.', 'aozora', 'https://www.aozora.gr.jp/test', 1)
        blocks = e.extract(soup.div)[0]['blocks']
        self.assertEqual(2, len(blocks))
        self.assertEqual('first日本line', ''.join(r['text'] for r in blocks[0]['runs']))

    def test_image_storage_is_deduplicated_and_creates_real_thumbnail(self):
        buf = io.BytesIO()
        Image.new('RGB', (1200, 800), 'blue').save(buf, format='PNG')
        with tempfile.TemporaryDirectory() as directory:
            one = local_image(buf.getvalue(), directory, 'wikipedia')
            two = local_image(buf.getvalue(), directory, 'wikipedia')
            self.assertEqual(one, two)
            self.assertEqual(2, len(list(Path(directory).rglob('*.*'))))
            with Image.open(Path(directory) / one['thumbnailKey']) as thumb:
                self.assertEqual('WEBP', thumb.format)
                self.assertLessEqual(thumb.width, 640)
                self.assertLessEqual(thumb.height, 420)
            with self.assertRaises(Exception):
                local_image(b'<svg onload="evil()"></svg>', directory, 'wikipedia')

    def test_unreviewed_source_image_is_not_downloaded(self):
        soup = BeautifulSoup('<div><a><img src="/image.png" alt="test"></a><div class="thumbcaption">Original caption</div></div>', 'html.parser')
        e = Extractor(None, '.', 'aozora', 'https://www.aozora.gr.jp/test', 1)
        e.extract(soup.div)
        image = list(e.media.values())[0]
        self.assertEqual('Original caption', image['caption'])
        self.assertEqual('Skipped', image['status'])
        self.assertEqual('', image['storageKey'])

    def test_adjacent_inline_nodes_stay_in_one_paragraph(self):
        soup = BeautifulSoup('<div><!-- parser diagnostics must not become reading text -->Read <a href="x">this</a> and <span>that</span>.</div>', 'html.parser')
        e = Extractor(None, '.', 'wikipedia', 'https://ja.wikipedia.org/', 1)
        blocks = e.extract(soup.div)[0]['blocks']
        self.assertEqual(1, len(blocks))
        self.assertEqual('Read this and that.', ''.join(r['text'] for r in blocks[0]['runs']))

    def test_numeric_commons_metadata_is_supported(self):
        self.assertEqual('1.2', plain_html(1.2))
        self.assertEqual('Author', plain_html('<a href="x">Author</a>'))


if __name__ == '__main__':
    unittest.main()
