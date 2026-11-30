"""Local reading enrichment: MeCab + UniDic-lite. No network/API calls."""
import copy
import hashlib
import json
import re
from functools import lru_cache

ENGINE = "mecab-unidic-lite-1.0.8-reading-v1"
KANJI = re.compile(r"[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\U00020000-\U0003134f々]")


def hiragana(text):
    return "".join(chr(ord(c) - 0x60) if "ァ" <= c <= "ヶ" else c for c in text)


def split_reading(surface, reading):
    """Align okurigana; ambiguous alignment keeps a whole-word ruby."""
    reading = hiragana(reading)
    groups = []
    for c in surface:
        kanji = bool(KANJI.fullmatch(c))
        if groups and groups[-1][1] == kanji:
            groups[-1][0] += c
        else:
            groups.append([c, kanji])

    @lru_cache(None)
    def align(i, start):
        if i == len(groups):
            return [()] if start == len(reading) else []
        text, kanji = groups[i]
        if not kanji:
            kana = hiragana(text)
            if not reading.startswith(kana, start):
                return []
            return [(dict(text=text),) + tail for tail in align(i + 1, start + len(kana))][:2]
        matches = []
        for end in range(start + 1, len(reading) + 1):
            for tail in align(i + 1, end):
                matches.append((dict(text=text, reading=reading[start:end], readingOrigin="local"),) + tail)
                if len(matches) == 2:
                    return matches
        return matches

    matches = align(0, 0) if len(surface) <= 64 else []
    return list(matches[0]) if len(matches) == 1 else [dict(text=surface, reading=reading, readingOrigin="local")]


class LocalFurigana:
    def __init__(self):
        import fugashi
        import unidic_lite
        # This dictionary belongs to the Reading venv, independent of any worker environment.
        self.tagger = fugashi.Tagger('-d "' + unidic_lite.DICDIR + '"')

    def text(self, text):
        result, position = [], 0
        for token in self.tagger(text):
            surface = token.surface
            start = text.find(surface, position)
            if start < 0:
                raise ValueError("Tokenizer changed source text")
            if start > position:
                result.append(dict(text=text[position:start]))
            reading = getattr(token.feature, "kana", None)
            if KANJI.search(surface) and reading and re.fullmatch(r"[ァ-ヶぁ-ゖー]+", reading):
                result.extend(split_reading(surface, reading))
            else:
                result.append(dict(text=surface))
            position = start + len(surface)
        if position < len(text):
            result.append(dict(text=text[position:]))
        if "".join(r["text"] for r in result) != text:
            raise ValueError("Furigana enrichment must not modify source text")
        return result

    def runs(self, values):
        # Keep source ruby intact, regenerate local ruby to make reruns idempotent.
        result, plain = [], []
        def flush():
            if plain:
                result.extend(self.text("".join(plain)))
                plain.clear()
        for value in values:
            if value.get("reading") and value.get("readingOrigin") != "local":
                flush()
                result.append({**value, "readingOrigin": "source"})
            else:
                plain.append(value["text"])
        flush()
        if "".join(r["text"] for r in result) != "".join(r["text"] for r in values):
            raise ValueError("Source reconstruction mismatch")
        return result

    def article(self, article):
        article = copy.deepcopy(article)
        for section in article["sections"]:
            for block in section["blocks"]:
                if block["kind"] == "paragraph":
                    block["runs"] = self.runs(block["runs"])
                elif block["kind"] == "list":
                    block["items"] = [self.runs(item) for item in block["items"]]
                elif block["kind"] == "table":
                    block["rows"] = [[self.runs(cell) for cell in row] for row in block["rows"]]
        article["furiganaEngine"] = ENGINE
        payload = {k: v for k, v in article.items() if k != "contentHash"}
        article["contentHash"] = hashlib.sha256(json.dumps(payload, ensure_ascii=False, sort_keys=True).encode()).hexdigest()
        return article
