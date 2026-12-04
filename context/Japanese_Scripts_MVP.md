> Cập nhật 2026-12-04: đã thay đủ audio sang kana-quiz-sounds/audio/2. Xem [Kana_Audio_Folder2.md](Kana_Audio_Folder2.md) để biết trạng thái hiện tại; phần dưới là ghi chép lần triển khai ban đầu.

# Japanese Scripts — Hiragana/Katakana audio MVP

## Phần đã triển khai

- Sidebar **Japanese Scripts** với Hiragana, Katakana và Kanji.
- Hiragana/Katakana: **142 ô chữ** = 71 chữ mỗi bảng, gồm 46 âm cơ bản, 20 âm đục và 5 âm bán đục.
- Chọn ô để xem chữ và nghe, bật/tắt romaji, đổi nhóm âm, điều khiển phát audio. Chỉ phát sau thao tác người dùng, dừng audio cũ khi chuyển chữ hoặc rời trang.
- Hai hệ chữ dùng chung 71 sound key/file audio; không nhân bản file cho あ và ア.
- Audio thực từ Wikimedia Commons, lưu bản nguồn và MP3 local. Kiểm tra mapping bằng mô tả tiếng Nhật và giấy phép từng file; chỉ nhập public domain/CC0 cho đợt này.
- Metadata/renderer có hỗ trợ trạng thái chưa có audio. File tải được được nhập từng đợt; các ô còn thiếu hiện rõ đang bổ sung.
- **Các file audio chưa tải đủ.** Commons áp HTTP 429/Retry-After dài cho một số file; job chạy nền chờ đúng yêu cầu nguồn, giữ cache và tiếp tục tải/import. Xem trạng thái thực tế bằng lệnh bên dưới.
- Các bản thu giữ `QualityStatus=PendingHumanReview`; kiểm tra kỹ thuật/mapping không thay thế việc nghe duyệt của con người.

## Cách mở web

1. Restart API trong Visual Studio để nạp controller mới: Stop Debugging API đang chạy rồi F5. Không mở thêm instance cùng cổng 7161.
2. Frontend đang chạy Vite thì Ctrl+F5; nếu chưa chạy, `cd japaneseai-web` rồi `npm run dev`.
3. Chọn Japanese Scripts → Hiragana/Katakana hoặc vào `/scripts/hiragana`, `/scripts/katakana`.
4. Chọn một ô có biểu tượng loa để nghe. Các ô chưa có bản thu vẫn xem được chữ/romaji và ghi rõ audio đang bổ sung. Trang hiển thị số âm đã có audio; reload để cập nhật sau các batch.
5. Có nút nghe lại, audio controls, các nhóm âm và bật/tắt romaji. Nguồn/tác giả/giấy phép nằm trong “Nguồn audio”.

Tab Kanji hiện là điểm vào cho lộ trình sẽ làm tiếp, có link sang từ điển Kanji hiện có. Chưa import chương trình Kanji Hanabira trong đợt audio này.

Âm ghép như きゃ, しゅ, ちょ; chữ nhỏ っ/ッ và dấu ー sẽ ở bài tiếp theo. Không ghép hai file âm rời để giả làm một âm ghép.

## Nơi lưu file và metadata

```text
data/script-audio/originals/{sha256}.oga|ogg
data/script-audio/playback/{sha256}.mp3
data/script-audio/source-cache/*.bin
data/script-audio/manifest.json
data/script-audio/progress.json
data/script-audio/errors.json
data/script-audio/logs/*.log
```

- Tất cả nằm trong data đã được Git ignore; có thêm quy tắc riêng `/data/script-audio/`.
- Môi trường downloader/converter: `tools/scripts/.venv`, tách biệt khỏi worker AI và Reading, cũng được ignore.
- File nguồn giữ nguyên; MP3 mono 44.1 kHz/96 kbps để phát trên web. Không cắt/ghép hoặc tự tạo giọng đọc thay cho bản nguồn.
- Lưu hash nguồn/MP3, kích thước, thời lượng, source file/revision, tác giả, giấy phép và trạng thái nghe duyệt trong DB.
- API chỉ phục vụ playback MP3 theo audio ID, không lộ đường dẫn filesystem. Có Range/206 cho trình phát và URL có version hash để tránh cache file cũ.
- Nếu deploy phải mang theo thư mục audio hoặc cấu hình nơi lưu khác; DB không chứa binary audio.

## Database

- Đã migrate **japanese_ai_test_db**, chưa đụng DB chính.
- `ScriptsDbContext`: ScriptAudios, KanaCharacters, ScriptImportRuns.
- Lịch sử riêng `__ScriptsMigrationsHistory`; migration ở `JapaneseAI.DAL/Migrations/Scripts`.
- API User Secrets: `ConnectionStrings:ScriptsConnection` = DB test, `Scripts:AudioRoot` = `E:\PROJECTS\JapaneseAI\data\script-audio`.
- Factory và importer chỉ chấp nhận `japanese_ai_test_db`; runtime import cũng kiểm tra tên DB.
- Unique SoundKey, unique (Script, Symbol). AudioId nullable khi bản thu chưa tải được. Import lại không nhân bản chữ/âm; manifest có ít file hơn không xóa các bản đã nhập.
- Không tự đánh dấu audio đã nghe duyệt, không commit/push hoặc sửa autoapprove.

## Theo dõi job tải audio

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\watch-scripts-audio.ps1
```

Xem một lần:

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\watch-scripts-audio.ps1 -Once
```

Tiếp tục khi job đã thoát:

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\start-scripts-audio.ps1
```

Job có file lock chống chạy trùng, dùng cache đã tải, chạy BelowNormal và import bằng console ScriptsImporter riêng. `WaitingForSource` có heartbeat/cooldown; không liên quan token Gemini. Cần tôn trọng thời gian Retry-After đang có nếu phải khởi động lại ngay giữa lúc chờ.

## Các lệnh từ repo root

```powershell
powershell -NoProfile -File tools/scripts.ps1 -Action Setup
powershell -NoProfile -File tools/scripts.ps1 -Action Status
powershell -NoProfile -File tools/scripts.ps1 -Action Fetch
powershell -NoProfile -File tools/scripts.ps1 -Action Fetch -Offline
powershell -NoProfile -File tools/scripts.ps1 -Action Validate
powershell -NoProfile -File tools/scripts.ps1 -Action Import
powershell -NoProfile -File tools/scripts.ps1 -Action Test
```

Không chạy Fetch/Import thủ công đồng thời với downloader nền. Schema và các file đã tải đã được nhập; không cần chạy migration lại để test web.

## API

```text
GET /api/scripts/kana/hiragana
GET /api/scripts/kana/katakana
GET /api/scripts/audio/{id}?v={playbackHashPrefix}
```

Không có endpoint ghi trên web. Script không hợp lệ trả 400; audio không có trả 404.

## SQL kiểm tra (DB test)

```sql
SELECT current_database();
SELECT * FROM "__ScriptsMigrationsHistory";
SELECT "Script", "Group", count(*) FROM "KanaCharacters"
GROUP BY "Script", "Group" ORDER BY "Script", "Group";
SELECT count(*) AS ready_audio FROM "ScriptAudios";
SELECT "Key", "SourceFile", "Author", "License", "QualityStatus", "PlaybackKey"
FROM "ScriptAudios" ORDER BY "Id";
SELECT * FROM "ScriptImportRuns" ORDER BY "Id" DESC LIMIT 10;
```

## Kiểm tra

- Build API/frontend thành công; 4 Python tests và 8 .NET tests (gồm PostgreSQL) qua. Test frontend có các luồng phát, đổi nhóm, audio lỗi, attribution, audio pending và rời trang.
- HTTP thực: 71 chữ mỗi hệ, dùng chung AudioId, MP3 thực với Range 206 và đúng Content-Type, kiểm tra 400/404.
- Chrome thực tế: click phát MP3, currentTime tăng và không có media decode error. Desktop 1440px/mobile 390px không tràn ngang; menu con hiển thị đúng.
- Không dừng hoặc thay cấu hình worker dịch AI/Reading đang có. API QA riêng dùng mọi connection ở chế độ read-only DB test.

## Nguồn

- Bộ audio Commons: https://commons.wikimedia.org/wiki/Category:Audio_files_of_hiragana_(set_by_Hakatanoshio117117)
- Bổ sung hai file ngoài category: https://commons.wikimedia.org/wiki/File:Ja-Ka.oga và https://commons.wikimedia.org/wiki/File:Ja-So.oga .
- Metadata mapping nguyên bản của dự án: `tools/scripts/kana_catalog.py`.
- Thư viện chuyển mã: imageio-ffmpeg (https://github.com/imageio/imageio-ffmpeg). Giấy phép binary FFmpeg nằm trong package cài đặt, không đưa binary lên Git.

Phần cần làm tiếp: nghe duyệt các bản thu, bổ sung từ minh họa và audio cho âm ghép/âm mở rộng bằng nguồn được phép sử dụng; sau đó mới làm lộ trình Kanji theo kế hoạch đã thống nhất.

## Hanabira Kanji JLPT import policy (2026-12-01)

User-approved precedence for the upcoming Kanji import:

- Match Hanabira entries to existing Kanji records by Literal.
- For a match with a valid Hanabira N1-N5 level, overwrite Kanji.JlptLevel with that level (N5 = 5, N1 = 1), including an existing AI estimate.
- For a Kanji absent from the Hanabira list, preserve its existing JlptLevel, including null. Missing or invalid source levels must never clear a value.
- Update only JlptLevel; preserve meanings, readings, Sino-Vietnamese, and other existing fields.
- Validate the source list and reject conflicting duplicate levels before writing. Produce a preview of changed, unchanged, and unmatched entries, and retain previous values for rollback.
- Implement this in the dedicated Hanabira import path. Do not change or restart the running AI translation or reading workers.

Status: policy recorded; the Hanabira Kanji importer and database update have not been implemented or executed yet.

## Kanji implementation completed (2026-12-01)

The earlier placeholder/policy-only status is superseded by context/Kanji_JLPT_Hanabira.md. The N5-N1 grid and related vocabulary are implemented, and 628 JLPT values have been updated in the main database under the approved Hanabira precedence rule. All 2,211 matched values now agree with the source; 10,897 outside-list records are preserved. See that handoff for audit/rollback paths, tests and web instructions.


## Kana writing completed (2026-12-01)

Stroke-order playback is now available locally for all 71 Hiragana and 71 Katakana, including voiced/semi-voiced forms. See context/Kana_Writing.md for controls, upstream revision, LGPL source assets and test evidence. The previous absence of Kana writing is superseded by this implementation. No database or worker changes were required.


## Database-wide Kanji grid (2026-12-01)

The user's newer instruction supersedes the Hanabira-only display rule: both Kanji grids now read all 13,108 database characters grouped by their stored JLPT level, with 1,007 unclassified. The Hanabira importer remains separate. See context/Kanji_Scripts_Database.md for counts, database-side pagination, tests and restart instructions.

