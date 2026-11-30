"""Capture only Kanji literals, level assignments and order from the public grid.

No meanings, readings, examples, images or paid course content are copied.
The snapshot is pinned in BLL so builds and API requests need no network.
"""
import argparse
import hashlib
import json
from datetime import datetime, timezone
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import unquote
from urllib.request import Request, urlopen

SOURCE = "https://hanabira.org/kanji"
EXPECTED = {5: 79, 4: 166, 3: 367, 2: 367, 1: 1232}


class GridParser(HTMLParser):
    def __init__(self):
        super().__init__()
        self.level = None
        self.rows = []
        self.ranks = {}

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "h2":
            section = attrs.get("id", "")
            self.level = int(section[-1]) if section in {"h-N" + str(n) for n in EXPECTED} else None
        if tag == "a" and self.level and attrs.get("href", "").startswith("/kanji/"):
            literal = unquote(attrs["href"][len("/kanji/"):])
            if len(literal) != 1 or not (0x3400 <= ord(literal) <= 0x9FFF or 0x20000 <= ord(literal) <= 0x323AF):
                raise ValueError("Unexpected Kanji link: " + attrs["href"])
            self.ranks[self.level] = self.ranks.get(self.level, 0) + 1
            self.rows.append({"literal": literal, "level": self.level, "order": self.ranks[self.level]})


def parse(raw):
    parser = GridParser()
    parser.feed(raw.decode("utf-8"))
    if parser.ranks != EXPECTED:
        raise ValueError("Source counts changed; review before import: " + str(parser.ranks))
    if len({r["literal"] for r in parser.rows}) != sum(EXPECTED.values()):
        raise ValueError("Duplicate or conflicting Kanji assignments")
    return parser.rows


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    with urlopen(Request(SOURCE, headers={"User-Agent": "JapaneseAI source snapshot/1.0"}), timeout=60) as response:
        raw = response.read(8_000_000)
    rows = parse(raw)
    payload = {"sourceUrl": SOURCE, "upstreamBasisUrl": "https://www.tanos.co.uk/jlpt/kanji/",
               "retrievedAt": datetime.now(timezone.utc).isoformat(),
               "sourceSha256": hashlib.sha256(raw).hexdigest(), "items": rows}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print("Pinned", len(rows), "unique Kanji:", parser_counts(rows))


def parser_counts(rows):
    return {n: sum(r["level"] == n for r in rows) for n in EXPECTED}


if __name__ == "__main__":
    main()
