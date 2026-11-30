"""Build a small Kanji -> common JMdict entry-ID index from the existing local XML.
Only numeric entry IDs are retained, not dictionary prose or audio.
"""
import argparse
import hashlib
import json
import xml.etree.ElementTree as ET
from pathlib import Path


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument('jmdict', type=Path)
    cli.add_argument('catalog', type=Path)
    cli.add_argument('output', type=Path)
    args = cli.parse_args()
    literals = {x['literal'] for x in json.loads(args.catalog.read_text(encoding='utf-8'))['items']}
    candidates = {literal: {} for literal in literals}
    root = None
    for event, entry in ET.iterparse(args.jmdict, events=('start', 'end')):
        if root is None:
            root = entry
        if event != 'end' or entry.tag != 'entry':
            continue
        entry_id = int(entry.findtext('ent_seq'))
        for form in entry.findall('k_ele'):
            text = form.findtext('keb') or ''
            tags = [tag.text or '' for tag in form.findall('ke_pri')]
            frequencies = [int(tag[2:]) for tag in tags if tag.startswith('nf') and tag[2:].isdigit()]
            if not frequencies and not any(tag in tags for tag in ('news1', 'ichi1', 'spec1', 'gai1')):
                continue
            score = min(frequencies, default=49)
            for literal in set(text) & literals:
                rank = (score, len(text), entry_id)
                previous = candidates[literal].get(entry_id)
                if previous is None or rank < previous:
                    candidates[literal][entry_id] = rank
        entry.clear()
        root.clear()
    result = {literal: [entry_id for entry_id, _ in sorted(rows.items(), key=lambda pair: pair[1])[:30]]
              for literal, rows in sorted(candidates.items()) if rows}
    payload = {'source': 'JMdict', 'sourceUrl': 'https://www.edrdg.org/jmdict/j_jmdict.html',
               'sourceSha256': hashlib.sha256(args.jmdict.read_bytes()).hexdigest(),
               'ranking': 'ke_pri nf ascending, then form length, then entry ID; priority-1 fallback', 'items': result}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(payload, ensure_ascii=False, separators=(',', ':')) + '\n', encoding='utf-8')
    print('Pinned common-word entry IDs for', len(result), 'Kanji; no database writes.')


if __name__ == '__main__':
    main()
