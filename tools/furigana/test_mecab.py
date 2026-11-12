import MeCab
import unidic

tagger = MeCab.Tagger(f'-d "{unidic.DICDIR}"')

text = "私は毎日学校へ行きます。"

node = tagger.parseToNode(text)

while node:
    if node.surface:
        print(
            f"Text: {node.surface} | "
            f"Features: {node.feature}"
        )

    node = node.next