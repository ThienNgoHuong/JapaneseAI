"""Fetch a curated Reading pilot. No database access. Keep downloads outside Git."""
import argparse
import csv
import hashlib
import io
import json
import re
import time
import unicodedata
import warnings
import zipfile
from pathlib import Path
from urllib.parse import quote, unquote, urlencode, urljoin, urlparse

import requests
from bs4 import BeautifulSoup, Comment, NavigableString, Tag
from PIL import Image, ImageOps

HOSTS = {"www.aozora.gr.jp", "www.digital.go.jp", "ja.wikipedia.org", "commons.wikimedia.org", "upload.wikimedia.org", "thumb.wikimedia.org"}
SOURCES = [
    dict(key="aozora", name="Aozora Bunko", website="https://www.aozora.gr.jp/", license="Public domain in Japan (catalog-verified)", licenseUrl="https://www.aozora.gr.jp/guide/kijyunn.html"),
    dict(key="digital-agency", name="Digital Agency", website="https://www.digital.go.jp/", license="PDL 1.0", licenseUrl="https://www.digital.go.jp/copyright-policy"),
    dict(key="wikipedia", name="Japanese Wikipedia", website="https://ja.wikipedia.org/", license="CC BY-SA 4.0", licenseUrl="https://creativecommons.org/licenses/by-sa/4.0/")
]
MAX_BYTES = 15 * 1024 * 1024
Image.MAX_IMAGE_PIXELS = 25_000_000


def digest(data):
    return hashlib.sha256(data).hexdigest()


def checked_url(url):
    p = urlparse(url)
    if p.scheme != "https" or p.hostname not in HOSTS or p.username or p.password or p.port not in (None, 443):
        raise ValueError("URL outside approved HTTPS sources")
    return url


class Downloader:
    def __init__(self, cache, refresh=False, offline=False, event=None):
        self.refresh = refresh
        self.offline = offline
        self.event = event or (lambda event: None)
        self.cache = Path(cache)
        self.cache.mkdir(parents=True, exist_ok=True)
        self.session = requests.Session()
        self.session.headers["User-Agent"] = "JapaneseAI-Reading/0.1 (local educational reader; source attribution retained)"
        self.last_request = 0
        self.cooldowns = {}

    def notify(self, phase, url, optional, **extra):
        self.event(dict(phase=phase, host=urlparse(url).hostname, optionalImage=optional, **extra))

    @staticmethod
    def retry_seconds(value, default=120):
        if str(value).isdigit():
            return max(1, int(value))
        if value:
            from email.utils import parsedate_to_datetime
            try:
                return max(1, int(parsedate_to_datetime(value).timestamp() - time.time()))
            except (ValueError, TypeError, OverflowError):
                pass
        return default

    def get(self, url, optional=False):
        checked_url(url)
        target = self.cache / (digest(url.encode()) + ".bin")
        if target.exists() and not self.refresh and time.time() - target.stat().st_mtime < 86400:
            return target.read_bytes()
        if self.offline:
            raise ValueError("Not in local response cache; retry Fetch without --offline")
        host = urlparse(url).hostname
        remaining = self.cooldowns.get(host, 0) - time.time()
        if remaining > 0:
            if optional:
                self.notify('ImageDeferred', url, True, retryAt=self.cooldowns[host], waitSeconds=int(remaining))
                raise requests.HTTPError('Image host cooling down after HTTP 429; retry later (metadata retained)')
            self.notify('WaitingRetry', url, False, retryAt=self.cooldowns[host], waitSeconds=int(remaining))
            time.sleep(remaining)
        attempts = 1 if optional else 3
        for attempt in range(attempts):
            try:
                current = url
                deadline = time.monotonic() + (45 if optional else 90)
                for _ in range(5):
                    checked_url(current)
                    time.sleep(max(0, 1.1 - (time.monotonic() - self.last_request)))
                    self.last_request = time.monotonic()
                    self.notify('Downloading', current, optional, attempt=attempt + 1)
                    if time.monotonic() >= deadline:
                        raise requests.Timeout('Reading request exceeded its total time budget')
                    with self.session.get(current, timeout=(10, 15 if optional else 25), stream=True, allow_redirects=False) as response:
                        if response.is_redirect:
                            current = urljoin(current, response.headers["Location"])
                            continue
                        if response.status_code == 429:
                            delay = self.retry_seconds(response.headers.get('Retry-After'))
                            self.cooldowns[urlparse(current).hostname] = time.time() + delay
                            self.notify('ImageDeferred' if optional else 'WaitingRetry', current, optional,
                                        statusCode=429, waitSeconds=delay, retryAt=time.time() + delay)
                        response.raise_for_status()
                        body = bytearray()
                        for chunk in response.iter_content(65536):
                            if time.monotonic() >= deadline:
                                raise requests.Timeout('Reading response exceeded its total time budget')
                            body.extend(chunk)
                            if len(body) > MAX_BYTES:
                                raise ValueError("Response exceeds 15 MB")
                        data = bytes(body)
                        temp = target.with_suffix(".tmp")
                        temp.write_bytes(data)
                        temp.replace(target)
                        return data
                raise ValueError("Too many redirects")
            except requests.RequestException as exc:
                if isinstance(exc, requests.HTTPError) and exc.response is not None and exc.response.status_code not in (408, 429) and exc.response.status_code < 500:
                    raise
                if attempt == attempts - 1:
                    raise
                header = exc.response.headers.get('Retry-After', '') if getattr(exc, 'response', None) is not None else ''
                delay = self.retry_seconds(header, default=2 ** attempt)
                self.notify('WaitingRetry', url, optional, waitSeconds=delay, retryAt=time.time() + delay)
                time.sleep(delay)

    def api(self, host, params, optional=False):
        return json.loads(self.get("https://" + host + "/w/api.php?" + urlencode({"format": "json", "formatversion": 2, **params}), optional=optional))

def clean_text(node):
    return re.sub(r"\s+", " ", node.get_text(" ", strip=True)).strip()


def runs(node):
    """Structured text and ruby only; source HTML and attributes never reach React."""
    result = []
    def add(text, reading=None):
        text = text.replace("\r", "")
        if not text:
            return
        if reading:
            result.append(dict(text=text, reading=reading))
        elif result and "reading" not in result[-1]:
            result[-1]["text"] += text
        else:
            result.append(dict(text=text))
    def walk(n):
        if isinstance(n, Comment):
            return
        if isinstance(n, NavigableString):
            add(str(n)); return
        if isinstance(n, Tag) and n.name == "img":
            if "gaiji" in n.get("class", []):
                add(n.get("alt", ""))
            return
        if not isinstance(n, Tag) or n.name in ("script", "style", "rt", "rp", "sup"):
            return
        if n.name == "ruby":
            base = "".join(str(t) for t in n.find_all(string=True) if not t.find_parent(["rt", "rp"]))
            reading = "".join(t.get_text() for t in n.find_all("rt"))
            add(base, reading or None); return
        if n.name == "br":
            add("\n"); return
        for child in n.children:
            walk(child)
    walk(node)
    return result


def file_title(img, url):
    resource = img.get("resource", "")
    if resource and ("ファイル:" in resource or "File:" in resource):
        return "File:" + unquote(resource.split(":", 1)[1])
    parts = unquote(urlparse(url).path).split("/")
    name = parts[-2] if "/thumb/" in url else parts[-1]
    return "File:" + name


def plain_html(value):
    text = str(value) if value is not None else ""
    return BeautifulSoup(text, "html.parser").get_text(" ", strip=True) if "<" in text else text


def wiki_image_info(downloader, img, url):
    data = downloader.api("commons.wikimedia.org", dict(action="query", prop="imageinfo", titles=file_title(img, url), iiprop="url|extmetadata|mime", iiurlwidth=1400), optional=True)
    pages = data.get("query", {}).get("pages", [])
    info = next((p["imageinfo"][0] for p in pages if p.get("imageinfo")), None)
    if not info:
        raise ValueError("No Commons image license metadata")
    meta = {k: plain_html(v.get("value", "")) for k, v in info.get("extmetadata", {}).items()}
    license_name = meta.get("LicenseShortName", "")
    if not (license_name.startswith(("CC BY", "CC0", "Public domain", "PDM")) or meta.get("Copyrighted") == "False"):
        raise ValueError("Image license not in supported public-domain/CC allowlist")
    author = meta.get("Artist") or meta.get("Credit")
    if not author:
        raise ValueError("Image author metadata missing")
    return dict(url=info.get("thumburl") or info["url"], author=author, license=license_name or "Public domain",
                licenseUrl=meta.get("LicenseUrl") or "https://commons.wikimedia.org/wiki/Commons:Licensing",
                descriptionUrl=info.get("descriptionurl", ""))


def local_image(data, root, source):
    with warnings.catch_warnings():
        warnings.simplefilter("error", Image.DecompressionBombWarning)
        with Image.open(io.BytesIO(data)) as image:
            if image.format not in ("JPEG", "PNG", "WEBP"):
                raise ValueError("Only JPEG, PNG and WebP images are imported")
            image.load()
            width, height = image.size
            if width < 90 or height < 60:
                raise ValueError("Small decorative image")
            extension, mime = {"JPEG": ("jpg", "image/jpeg"), "PNG": ("png", "image/png"), "WEBP": ("webp", "image/webp")}[image.format]
            sha = digest(data)
            storage = source + "/" + sha + "/original." + extension
            thumb_key = source + "/" + sha + "/thumb.webp"
            target = Path(root) / storage
            target.parent.mkdir(parents=True, exist_ok=True)
            if not target.exists():
                temp = target.with_suffix(".tmp"); temp.write_bytes(data); temp.replace(target)
            thumb = ImageOps.exif_transpose(image).convert("RGB")
            thumb.thumbnail((640, 420))
            thumb_path = Path(root) / thumb_key
            if not thumb_path.exists():
                temp = thumb_path.with_suffix(".tmp"); thumb.save(temp, format="WEBP", quality=82); temp.replace(thumb_path)
            return dict(storageKey=storage, thumbnailKey=thumb_key, hash=sha, bytes=len(data), width=width, height=height, contentType=mime)


class Extractor:
    def __init__(self, downloader, media_root, source, base_url, max_images, allow_source_images=False, image_author=""):
        self.downloader, self.media_root, self.source, self.base_url = downloader, media_root, source, base_url
        self.max_images = max_images
        self.allow_source_images, self.image_author = allow_source_images, image_author
        self.media = {}
        self.sections = [dict(heading="", blocks=[])]

    def image(self, img):
        raw = img.get("src") or img.get("data-src")
        if not raw:
            return
        width = str(img.get("width", "")).replace("px", "")
        height = str(img.get("height", "")).replace("px", "")
        if width.isdigit() and height.isdigit() and (int(width) < 90 or int(height) < 60):
            return
        url = urljoin(self.base_url, raw)
        if url in self.media:
            self.sections[-1]["blocks"].append(dict(kind="image", mediaKey=self.media[url]["key"]))
            return
        # Icons and external logos do not belong in reading content.
        if any(x in url.lower() for x in ["/icons/", "logo", "wikimedia-button", "poweredby", "external-ltr"]):
            return
        parent = img.find_parent(["figure", "div"])
        caption = parent.select_one("figcaption, .thumbcaption") if parent else None
        media = dict(key=digest(url.encode()), sourceUrl=url, descriptionUrl=self.base_url, altText=img.get("alt", ""),
                     caption=img.get("data-reading-caption", clean_text(caption) if caption else ""), author="", license="", licenseUrl="",
                     status="Skipped", error="", storageKey="", thumbnailKey="", contentType="", hash="", bytes=0, width=0, height=0)
        self.media[url] = media
        try:
            if len(self.media) > self.max_images:
                raise ValueError("Per-article image budget reached; increase --max-images to retry")
            if self.source == "wikipedia":
                metadata = wiki_image_info(self.downloader, img, url)
            elif self.allow_source_images:
                # Explicitly reviewed pilot pages only. Other source pages need a separate image rights review.
                metadata = dict(url=url, author=self.image_author, license="PDL 1.0" if self.source == "digital-agency" else "Public domain in Japan (reviewed work)",
                                licenseUrl=next(s["licenseUrl"] for s in SOURCES if s["key"] == self.source), descriptionUrl=self.base_url)
            else:
                raise ValueError("Image rights not reviewed for this source article")
            checked_url(metadata["url"])
            media.update({k: v for k, v in metadata.items() if k != "url"})
            media.update(local_image(self.downloader.get(metadata["url"], optional=True), self.media_root, self.source))
            media["status"] = "Downloaded"
        except (ValueError, requests.RequestException, OSError, Image.DecompressionBombError, Image.DecompressionBombWarning) as exc:
            media["error"] = str(exc)[:250]
            media["status"] = "Error" if isinstance(exc, requests.RequestException) else "Skipped"
        if len(self.media) <= self.max_images:
            print("  IMAGE", self.source, len(self.media), media["status"], media.get("error", "")[:100], flush=True)
        self.sections[-1]["blocks"].append(dict(kind="image", mediaKey=media["key"]))

    def extract(self, root):
        # Preserve captions before regrouping/moving inline nodes into paragraph buffers.
        for image in root.find_all("img"):
            container = image.find_parent(["figure", "div"])
            caption = container.select_one("figcaption, .thumbcaption") if container else None
            if caption:
                image["data-reading-caption"] = clean_text(caption)
        for comment in root.find_all(string=lambda text: isinstance(text, Comment)):
            comment.extract()
        for node in root.select("script, style, nav, aside, form, button, .mw-editsection, .reflist, .navbox, .metadata, .noprint, .toc, .breadcrumb, .article__header, .article__footer, .reference, .anchor-link, .hatnote, .ambox, .sistersitebox"):
            node.decompose()
        def paragraph(inline):
            values = runs(inline)
            if any(v["text"].strip() for v in values):
                self.sections[-1]["blocks"].append(dict(kind="paragraph", runs=values))
        def walk(node):
            if isinstance(node, NavigableString):
                if str(node).strip():
                    paragraph(node)
                return
            if not isinstance(node, Tag):
                return
            if re.fullmatch("h[2-6]", node.name or ""):
                heading = clean_text(node)
                if heading:
                    self.sections.append(dict(heading=heading, blocks=[]))
                return
            if node.name == "img":
                self.image(node); return
            if node.name in ("p", "blockquote"):
                paragraph(node)
                for img in node.find_all("img"):
                    self.image(img)
                return
            if node.name in ("ul", "ol"):
                items = [runs(li) for li in node.find_all("li", recursive=False)]
                if items:
                    self.sections[-1]["blocks"].append(dict(kind="list", ordered=node.name == "ol", items=items))
                for img in node.find_all("img"):
                    self.image(img)
                return
            if node.name == "table":
                if "infobox" not in node.get("class", []):
                    rows = [[runs(cell) for cell in row.find_all(["td", "th"], recursive=False)] for row in node.find_all("tr")]
                    if rows:
                        self.sections[-1]["blocks"].append(dict(kind="table", rows=rows))
                for img in node.find_all("img"):
                    self.image(img)
                return
            if node.name in ("figcaption", "rt", "rp", "h1") or "thumbcaption" in node.get("class", []):
                return
            # Aozora paragraphs often consist of text/ruby separated by <br>, without <p>.
            if node.name == "div" and "main_text" in node.get("class", []):
                chunk = BeautifulSoup("<p></p>", "html.parser").p
                for child in list(node.children):
                    if isinstance(child, Tag) and child.name == "br":
                        paragraph(chunk); chunk = BeautifulSoup("<p></p>", "html.parser").p
                    elif isinstance(child, Tag) and child.name in ("div", "h2", "h3", "img"):
                        paragraph(chunk); chunk = BeautifulSoup("<p></p>", "html.parser").p; walk(child)
                    else:
                        chunk.append(child.extract())
                paragraph(chunk); return
            if node.name == "ruby":
                paragraph(node); return
            # Group adjacent inline nodes. A link or span is not its own paragraph.
            block_tags = {"div", "p", "h1", "h2", "h3", "h4", "h5", "h6", "table", "ul", "ol", "blockquote", "img", "figure", "section", "article", "main", "dl", "picture"}
            chunk = BeautifulSoup("<p></p>", "html.parser").p
            def flush():
                paragraph(chunk)
                for image in chunk.find_all("img"):
                    self.image(image)
            for child in list(node.children):
                if isinstance(child, Tag) and child.name in block_tags:
                    flush(); chunk = BeautifulSoup("<p></p>", "html.parser").p
                    walk(child)
                else:
                    chunk.append(child.extract())
            flush()
        walk(root)
        return [s for s in self.sections if s["blocks"]]


def finalize(article, extractor, sections):
    article["sections"] = sections
    article["media"] = list(extractor.media.values())
    texts = []
    for s in sections:
        for b in s["blocks"]:
            if b["kind"] == "paragraph":
                texts.append("".join(r["text"] for r in b["runs"]))
            elif b["kind"] == "list":
                texts.extend("".join(r["text"] for r in item) for item in b["items"])
            elif b["kind"] == "table":
                texts.extend("".join(r["text"] for r in cell) for row in b["rows"] for cell in row)
    text = "\n".join(texts)
    if len(text.strip()) < 100:
        raise ValueError("Extracted article is empty or too short")
    article["characterCount"] = len(re.sub(r"\s", "", text))
    article["summary"] = re.sub(r"\s+", " ", text)[:180]
    article["contentHash"] = digest(json.dumps(article, ensure_ascii=False, sort_keys=True).encode())
    from local_furigana import LocalFurigana
    global _furigana_engine
    if "_furigana_engine" not in globals():
        _furigana_engine = LocalFurigana()
    return _furigana_engine.article(article)


def wikipedia(downloader, title, root, budget):
    parsed = downloader.api("ja.wikipedia.org", dict(action="parse", page=title, redirects=1, prop="text|revid|displaytitle"))
    if "parse" not in parsed:
        raise ValueError(str(parsed.get("error", {})))
    data = parsed["parse"]
    html = data["text"]
    soup = BeautifulSoup(html, "html.parser")
    content = soup.select_one(".mw-parser-output")
    if content is None:
        raise ValueError("Wikipedia content selector missing")
    url = "https://ja.wikipedia.org/w/index.php?" + urlencode(dict(title=data["title"], oldid=data["revid"]))
    extractor = Extractor(downloader, root, "wikipedia", "https://ja.wikipedia.org/", budget)
    article = dict(source="wikipedia", sourceKey=str(data["pageid"]), title=data["title"], author="Wikipedia contributors", topic="知識・文化",
                   sourceUrl=url, revision=str(data["revid"]), attribution="Japanese Wikipedia contributors · CC BY-SA 4.0. Layout adapted by JapaneseAI; source revision linked.",
                   credits="Contributor history: https://ja.wikipedia.org/w/index.php?" + urlencode(dict(title=data["title"], action="history")))
    return finalize(article, extractor, extractor.extract(content))


def digital(downloader, path, root, budget):
    url = "https://www.digital.go.jp" + path
    raw = downloader.get(url)
    soup = BeautifulSoup(raw, "html.parser")
    content = soup.select_one("article")
    if content is None or soup.h1 is None:
        raise ValueError("Digital Agency article selector missing")
    title = clean_text(soup.h1)
    extractor = Extractor(downloader, root, "digital-agency", url, budget,
                          allow_source_images=path in ("/policies/mynumber/pros-and-safety",), image_author="Digital Agency, Government of Japan")
    article = dict(source="digital-agency", sourceKey=path, title=title, author="デジタル庁", topic="暮らし・行政",
                   sourceUrl=url, revision=digest(raw), attribution="出典：デジタル庁（原文リンク参照）。JapaneseAI が読書用にレイアウトを加工。",
                   credits="Text/layout adapted for reading. Source images are imported only for explicitly reviewed pilot pages; other images remain excluded pending rights review.")
    return finalize(article, extractor, extractor.extract(content))


def aozora_catalog(downloader):
    raw = downloader.get("https://www.aozora.gr.jp/index_pages/list_person_all_extended_utf8.zip")
    archive = zipfile.ZipFile(io.BytesIO(raw))
    return list(csv.DictReader(io.StringIO(archive.read("list_person_all_extended_utf8.csv").decode("utf-8-sig"))))


def aozora(downloader, title, catalog, root, budget, work_id=None):
    matches = [r for r in catalog if (r["作品ID"] == work_id if work_id else r["作品名"] == title) and r["作品著作権フラグ"] == "なし" and r["人物著作権フラグ"] == "なし" and r["役割フラグ"] == "著者" and r["文字遣い種別"] == "新字新仮名" and r["XHTML/HTMLファイルURL"]]
    if not matches:
        raise ValueError("No eligible public-domain modern-orthography work in catalog")
    row = matches[0]
    url = row["XHTML/HTMLファイルURL"].replace("http://", "https://")
    raw = downloader.get(url)
    soup = BeautifulSoup(raw.decode(row.get("XHTML/HTMLファイル符号化方式") or "shift_jis"), "html.parser")
    content = soup.select_one(".main_text")
    if content is None:
        raise ValueError("Aozora main_text selector missing")
    credits = soup.select_one(".bibliographical_information")
    author = row["姓"] + " " + row["名"]
    extractor = Extractor(downloader, root, "aozora", url, budget)
    article = dict(source="aozora", sourceKey=row["作品ID"], title=title, author=author, topic="文学",
                   sourceUrl=row["図書カードURL"].replace("http://", "https://"), revision=digest(raw),
                   attribution="青空文庫 · " + author + " · Layout adapted by JapaneseAI. Public-domain flags verified in Aozora catalog.",
                   credits=(credits.get_text("\n", strip=True) if credits else "") + "\n入力：" + row["入力者"] + "\n校正：" + row["校正者"] + "\n本文：" + url)
    return finalize(article, extractor, extractor.extract(content))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--sources", type=Path, default=Path(__file__).with_name("sources.json"))
    parser.add_argument("--source", choices=["all", "wikipedia", "digital-agency", "aozora"], default="all")
    parser.add_argument("--max-images", type=int, default=6)
    parser.add_argument("--refresh", action="store_true", help="Bypass the 24-hour source response cache")
    parser.add_argument("--offline", action="store_true", help="Rebuild only from cached responses; never use the network")
    args = parser.parse_args()
    if not 1 <= args.max_images <= 100:
        parser.error("--max-images must be between 1 and 100")
    config = json.loads(args.sources.read_text(encoding="utf-8-sig"))
    downloader = Downloader(args.repo / "data/reading-sources", refresh=args.refresh, offline=args.offline)
    root = args.repo / "data/reading-media"
    articles, errors = [], []
    catalog = None
    for source, seeds in config.items():
        if args.source not in ("all", source):
            continue
        if source == "aozora":
            catalog = aozora_catalog(downloader)
        for seed in seeds:
            print("FETCH", source, seed, flush=True)
            progress = args.repo / "data/readings/fetch-progress.json"
            progress.parent.mkdir(parents=True, exist_ok=True)
            progress.write_text(json.dumps(dict(source=source, current=seed, completed=len(articles), failed=len(errors)), ensure_ascii=False), encoding="utf-8")
            try:
                if source == "wikipedia":
                    article = wikipedia(downloader, seed, root, args.max_images)
                elif source == "digital-agency":
                    article = digital(downloader, seed, root, args.max_images)
                else:
                    article = aozora(downloader, seed, catalog, root, args.max_images)
                articles.append(article)
                downloaded = sum(m["status"] == "Downloaded" for m in article["media"])
                print("OK", source, seed, "characters=", article["characterCount"], "images=", downloaded, flush=True)
            except Exception as exc:
                errors.append(dict(source=source, seed=seed, error=str(exc)))
                print("ERROR", source, seed, str(exc)[:200], flush=True)
    output = args.repo / "data/readings"
    output.mkdir(parents=True, exist_ok=True)
    # A partial fetch is retained separately, never replacing the last complete manifest.
    filename = "manifest.json" if not errors else "manifest.partial.json"
    manifest = dict(version=1, sources=SOURCES, articles=articles)
    temp = output / (filename + ".tmp")
    temp.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    temp.replace(output / filename)
    (output / "fetch-errors.json").write_text(json.dumps(errors, ensure_ascii=False, indent=2), encoding="utf-8")
    (output / "fetch-progress.json").write_text(json.dumps(dict(status="Completed" if not errors else "CompletedWithErrors", completed=len(articles), failed=len(errors))), encoding="utf-8")
    print("Saved", len(articles), "articles; failures=", len(errors), ";", filename, flush=True)
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
