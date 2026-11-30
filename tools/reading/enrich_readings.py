import argparse
import json
from pathlib import Path
from local_furigana import LocalFurigana


def main():
    parser = argparse.ArgumentParser(description="Add local furigana to a Reading manifest. No database/network access.")
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    manifest = json.loads(args.manifest.read_text(encoding="utf-8"))
    engine = LocalFurigana()
    manifest["articles"] = [engine.article(a) for a in manifest["articles"]]
    output = args.output or args.manifest
    temp = output.with_suffix(".tmp")
    temp.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    temp.replace(output)
    print("Local furigana enriched:", len(manifest["articles"]), "articles; source text/ruby preserved.")


if __name__ == "__main__":
    main()
