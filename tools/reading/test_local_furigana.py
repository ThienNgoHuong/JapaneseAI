import unittest
from local_furigana import LocalFurigana, split_reading


class LocalFuriganaTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = LocalFurigana()

    def test_okurigana_alignment(self):
        parts = split_reading("食べる", "タベル")
        self.assertEqual([dict(text="食", reading="た", readingOrigin="local"), dict(text="べる")], parts)

    def test_exact_text_reconstruction_whitespace_and_punctuation(self):
        text = " 私は学校へ行きます。\n日本語を勉強する。  ABC 123！"
        values = self.engine.text(text)
        self.assertEqual(text, ''.join(r['text'] for r in values))
        self.assertTrue(any(r.get('reading') for r in values))
        self.assertTrue(all(not r.get('reading') for r in values if r['text'].strip() in ('ABC', '123')))

    def test_preserves_source_reading_even_when_dictionary_disagrees(self):
        values = [dict(text='私', reading='わたくし'), dict(text='は学校へ行く。')]
        enriched = self.engine.runs(values)
        self.assertEqual(dict(text='私', reading='わたくし', readingOrigin='source'), enriched[0])
        self.assertTrue(any(r.get('readingOrigin') == 'local' for r in enriched[1:]))
        self.assertEqual(enriched, self.engine.runs(enriched))

    def test_article_lists_tables_and_idempotent_hash(self):
        article = dict(contentHash='old', sections=[dict(blocks=[
            dict(kind='paragraph', runs=[dict(text='日本語')]),
            dict(kind='list', items=[[dict(text='学校')]]),
            dict(kind='table', rows=[[[dict(text='京都')]]]),
            dict(kind='image', mediaKey='untouched')])])
        enriched = self.engine.article(article)
        self.assertEqual(enriched, self.engine.article(enriched))
        self.assertEqual('old', article['contentHash'])
        self.assertEqual('untouched', enriched['sections'][0]['blocks'][-1]['mediaKey'])


if __name__ == '__main__':
    unittest.main()
