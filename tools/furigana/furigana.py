
import json
import sys

import MeCab
import unidic
import csv


tagger = MeCab.Tagger(f'-d "{unidic.DICDIR}"')


def to_hiragana(text):
    result = []

    for char in text:
        code = ord(char)

        if 0x30A1 <= code <= 0x30F6:
            result.append(chr(code - 0x60))
        else:
            result.append(char)

    return "".join(result)


def is_kanji(char):
    code = ord(char)

    return (
        0x3400 <= code <= 0x4DBF
        or 0x4E00 <= code <= 0x9FFF
        or 0xF900 <= code <= 0xFAFF
        or code == 0x3005
    )


def split_furigana(surface, reading):
    reading = to_hiragana(reading)

    if not any(is_kanji(c) for c in surface):
        return [{"text": surface, "reading": None}]

    if all(is_kanji(c) for c in surface):
        return [{"text": surface, "reading": reading}]

    groups = []

    for char in surface:
        kanji = is_kanji(char)

        if groups and groups[-1]["kanji"] == kanji:
            groups[-1]["text"] += char
        else:
            groups.append({"text": char, "kanji": kanji})

    from functools import lru_cache

    @lru_cache(None)
    def align(group_index, reading_index):
        if group_index == len(groups):
            return [()] if reading_index == len(reading) else []

        group = groups[group_index]
        text = group["text"]

        if not group["kanji"]:
            if reading.startswith(text, reading_index):
                return [
                    ({"text": text, "reading": None},) + rest
                    for rest in align(
                        group_index + 1,
                        reading_index + len(text)
                    )
                ][:2]

            return []

        matches = []

        for end in range(reading_index + 1, len(reading) + 1):
            for rest in align(group_index + 1, end):
                matches.append(
                    (
                        {
                            "text": text,
                            "reading": reading[reading_index:end]
                        },
                    ) + rest
                )

                if len(matches) >= 2:
                    return matches

        return matches

    matches = align(0, 0)

    if len(matches) == 1:
        return list(matches[0])

    return [{"text": surface, "reading": reading}]


def correct_reading(text, surface, position, reading):
    if surface == "私" and reading == "ワタクシ":
        return "ワタシ"

    # Chỉ sửa 日本 khi nằm trong từ 日本語.
    if (
        surface == "日本"
        and text[position:].startswith("語")
    ):
        return "ニホン"

    return reading

def generate_furigana(text):
    result = []
    node = tagger.parseToNode(text)
    position = 0

    while node:
        surface = node.surface

        # Bỏ qua node BOS/EOS.
        if not surface:
            node = node.next
            continue

        # Giữ lại ký tự MeCab bỏ qua, ví dụ khoảng trắng.
        index = text.find(surface, position)

        if index == -1:
            raise ValueError(
                f"Không tìm thấy token {surface!r} "
                f"từ vị trí {position}"
            )

        if index > position:
            result.append({
                "text": text[position:index],
                "reading": None
            })

        position = index + len(surface)

        features = next(csv.reader([node.feature]))

        # UniDic: cách đọc của dạng xuất hiện.
        reading = (
            features[20]
            if len(features) > 20 and features[20] != "*"
            else None
        )

        if reading:
            reading = correct_reading(
                text, surface, position, reading
    )


        if not reading:
            result.append({
                "text": surface,
                "reading": None
            })
        else:
            result.extend(split_furigana(surface, reading))

        node = node.next

    # Giữ lại ký tự cuối câu mà MeCab bỏ qua.
    if position < len(text):
        result.append({
            "text": text[position:],
            "reading": None
        })

    return result


if __name__ == "__main__":
    text = (
        sys.argv[1]
        if len(sys.argv) > 1
        else "私は毎日学校へ行きます。"
    )

    parts = generate_furigana(text)

    reconstructed = "".join(
        part["text"] for part in parts
    )

    print(json.dumps(parts, ensure_ascii=False))

    if reconstructed == text:
        print("MATCH: Nội dung khớp 100%")
    else:
        print("MISMATCH!")
        print("Original:     ", repr(text))
        print("Reconstructed:", repr(reconstructed))

        for i, (a, b) in enumerate(
            zip(text, reconstructed)
        ):
            if a != b:
                print(f"Khác tại vị trí {i}:")
                print(
                    f"  Original: {repr(a)} "
                    f"U+{ord(a):04X}"
                )
                print(
                    f"  Result:   {repr(b)} "
                    f"U+{ord(b):04X}"
                )
                break

        print("Độ dài gốc:", len(text))
        print(
            "Độ dài kết quả:",
            len(reconstructed)
        )
