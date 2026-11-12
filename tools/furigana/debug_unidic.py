from furigana import tagger

text = "日本一の選手です。"
node = tagger.parseToNode(text)

while node:
    if node.surface:
        features = node.feature.split(",")

        print(f"\nToken: {node.surface}")

        for i, value in enumerate(features):
            print(f"  [{i}] {value}")

    node = node.next