# Kanji JLPT — Hanabira (2026-12-01)

## Đã hoàn thành

- Japanese Scripts → Kanji: `/scripts/kanji`, chọn N5–N1, tìm trong cấp độ bằng chữ/nghĩa/âm đọc, sắp theo thứ tự nguồn hoặc số nét, đổi nghĩa/âm đọc.
- N5: 79; N4: 166; N3: 367; N2: 367; N1: 1.232. Tổng 2.211 chữ duy nhất, các nhóm không trùng nhau.
- Mỗi lần tải tối đa 80 chữ, nhấn **Xem thêm Kanji** mới tải trang tiếp theo. Cấp độ/tìm kiếm/sắp xếp được giữ trên URL.
- Nhấn chữ mở trang chi tiết Kanji hiện có: nghĩa Việt/Anh, Hán Việt, On/Kun/Nanori, nét viết.
- Card **Từ vựng chứa …** nằm trước câu ví dụ: 10 từ/lần, nhấn xem thêm; có âm đọc và nghĩa Việt/Anh, mở được chi tiết từ vựng. Tìm cả `Word` và mọi `VocabularyKanjiForms`, kể cả dạng viết phụ.
- Ưu tiên entry JMdict thông dụng theo `ke_pri`/`nf` từ XML local hiện có, sau đó JLPT dễ hơn và thứ tự ổn định. Không dùng ID từ điển làm giả số đo tần suất. Những chữ chưa có ưu tiên nguồn dùng thứ tự dự phòng; đây chưa phải danh sách từ được biên tập thủ công.

## Nguồn và kiến trúc

- Danh sách thực tế: https://hanabira.org/kanji . Trang nguồn nói phân cấp dựa trên https://www.tanos.co.uk/jlpt/kanji/ . Đây là cách phân nhóm của nguồn, không phải danh sách chính thức do JLPT công bố.
- Repo GitHub Hanabira công khai hiện chứa trang Kanji cũ, không trùng bảng 2.211 chữ trên website. Vì vậy snapshot được lấy từ các section công khai `h-N5` … `h-N1` của trang hiện tại.
- Chỉ giữ **chữ, cấp, thứ tự**, URL, thời điểm và SHA-256 của nội dung nguồn. Không sao chép nghĩa, audio, hình ảnh, câu mẫu hay khóa học trả phí của Hanabira; không gán giấy phép MIT của repo cho nội dung website.
- `JapaneseAI.BLL/Data/hanabira-kanji.json`: snapshot được đưa vào assembly BLL bằng EmbeddedResource. API không tải Hanabira lúc chạy. Hash snapshot: `9ecf64d9bf8263d316f35e0bc140f7b8cb0ac8859a20940206fccd86b5b547d4`.
- `tools/kanji/fetch_hanabira.py`: tải lại thủ công, từ chối sai số lượng, chữ không hợp lệ, trùng chữ/cấp. Cần review thay đổi nguồn và build/test lại trước khi dùng snapshot mới.
- `JapaneseAI.DAL/Data/kanji-vocabulary-priority.json`: chỉ số entry ID phổ biến cho 2.060 chữ, tạo từ `data/JMdict_e`; không chứa văn bản giải nghĩa. Nguồn JMdict: https://www.edrdg.org/jmdict/j_jmdict.html . Metadata giữ SHA-256 file XML.
- `tools/kanji/build_vocabulary_priority.py`: tạo lại chỉ số từ XML local; không gọi LLM hoặc ghi DB.
- Hai snapshot trên được ngoại lệ `.gitignore` và là đầu vào build. Audio/cache/audit vẫn bị ignore.
- `KanjiStudyRepository` dùng `JapaneseAIDbContext`/`DefaultConnection` để đọc từ điển đang có. Không thêm bảng/migration, không đổi `ScriptsConnection`, không trộn dữ liệu Kana vào DB chính.
- `HanabiraKanjiCatalog`, `KanjiStudyService`, `KanjiStudyController`: kiểm tra snapshot, bổ sung dữ liệu canonical, lọc/sắp xếp/phân trang. Chữ không có trong DB vẫn hiện trong lộ trình nhưng không tạo link chi tiết lỗi.

## Quy tắc ghi JLPT đã được người dùng cho phép

- Khớp bằng `Literal`; có cấp hợp lệ trong Hanabira → cập nhật trực tiếp `Kanjis.JlptLevel` (N5 = 5, N1 = 1), kể cả giá trị AI đã có.
- Không có trong Hanabira → giữ nguyên cấp hiện có, kể cả null.
- Không tự tạo Kanji mới, không sửa nghĩa, Hán Việt, On/Kun/Nanori, số nét, Grade hoặc Frequency.
- Importer riêng: `JapaneseAI.KanjiJlptImporter`; không có endpoint ghi trên web và không thay đổi logic/config của worker đang chạy.
- Mặc định preview; `--apply` mới ghi. Chỉ nhận DB test, hoặc DB chính khi chỉ rõ `--main`. Connection chỉ lấy từ env, không in credentials.
- Transaction, khóa hàng phù hợp với timeout, kiểm tra giá trị cũ trước UPDATE, kiểm tra hash bảo toàn tất cả cột ngoài phạm vi và toàn bộ Kanji ngoài danh sách, kiểm tra lại tất cả cấp trước COMMIT.
- Lưu audit và SQL rollback trước khi ghi. Rollback kiểm tra đúng database và giá trị hiện tại; có xung đột sẽ hủy toàn bộ rollback. Nếu chương trình dừng sau COMMIT nhưng trước cập nhật trạng thái audit, cần chạy Preview để xác nhận; không suy trạng thái DB chỉ từ chữ `prepared` trong file.

## Trạng thái database sau thực thi

DB test `japanese_ai_test_db` chỉ có 3 Kanji fixture: khớp 1, cập nhật 1; 2 chữ ngoài danh sách giữ nguyên. Chạy lại: changed = 0. Không sao chép toàn bộ từ điển chính vào test.

DB chính `japanese_ai_db`, áp dụng ngày **2026-12-01 khoảng 01:43 (Asia/Saigon)**:

- Khớp đủ **2.211/2.211** chữ; missing = 0.
- **628** chữ cập nhật JLPT; **1.583** chữ đã đúng.
- **10.897** chữ ngoài danh sách giữ nguyên.
- Preview sau COMMIT: changed = 0, unchanged = 2.211.
- Audit: `data/hanabira/kanji/audit/20261130T184312454Z-japanese_ai_db.json`.
- Rollback: cùng thư mục, `20261130T184312454Z-japanese_ai_db-rollback.sql`. Tên file dùng UTC; không chạy rollback thường xuyên hay chạy nhầm DB.

## API và cách test web

```text
GET /api/kanji-study?level=5&q=&sort=common&offset=0&limit=80
GET /api/kanji-study?level=1&sort=strokes&offset=80&limit=80
GET /api/kanji-study/日/vocabulary?offset=0&limit=10
```

Chỉ GET; level ngoài 1–5, sort không hợp lệ hoặc literal không phải một Kanji trả 400. Limit Kanji giới hạn 100, từ vựng 10. Search hiện hỗ trợ chữ, nghĩa Anh/Việt và âm đọc có trong DB; chưa chuyển romaji sang kana.

1. Stop **riêng API trong Visual Studio** rồi F5 một lần để chạy code mới. Không khởi động hai API trên cổng 7161. Giữ nguyên terminal/job worker dịch, Reading và audio.
2. Chạy frontend như hiện tại và Ctrl+F5 trình duyệt.
3. Sidebar → Japanese Scripts → Kanji; mặc định N5 có 79 chữ.
4. Chọn N1, nhấn Xem thêm: 80 → 160; thử tìm nghĩa/âm đọc và sắp theo số nét.
5. Mở chữ 日: JLPT N5; xem card từ vựng và nhấn Xem thêm: 10 → 20.

Các lệnh bảo trì từ repo root (không cần chạy lại sau lần apply đã hoàn tất):

```powershell
powershell -NoProfile -File tools/kanji-jlpt.ps1 -Action Preview -Target Main
powershell -NoProfile -File tools/kanji-jlpt.ps1 -Action Preview -Target Test
```

`-Action Apply` chỉ dùng cho lần cập nhật được chủ dự án cho phép. Script lấy connection theo target từ API user-secrets và build importer vào output riêng `context/kanji-jlpt-build`, không khởi động worker/API.

SQL xem dữ liệu mẫu trong DB chính:

```sql
SELECT current_database();
SELECT k."Id", k."Literal", k."JlptLevel", k."StrokeCount",
       ARRAY(SELECT r."Reading" FROM "KanjiReadings" r
             WHERE r."KanjiId"=k."Id" AND r."Type"='On' ORDER BY r."Id") AS on_readings,
       ARRAY(SELECT r."Reading" FROM "KanjiReadings" r
             WHERE r."KanjiId"=k."Id" AND r."Type"='Kun' ORDER BY r."Id") AS kun_readings,
       ARRAY(SELECT r."Reading" FROM "KanjiReadings" r
             WHERE r."KanjiId"=k."Id" AND r."Type"='Nanori' ORDER BY r."Id") AS nanori,
       ARRAY(SELECT r."Reading" FROM "KanjiReadings" r
             WHERE r."KanjiId"=k."Id" AND r."Type"='SinoVietnamese' ORDER BY r."Id") AS han_viet,
       ARRAY(SELECT m."Meaning" FROM "KanjiMeanings" m
             WHERE m."KanjiId"=k."Id" AND m."Language"='vie' ORDER BY m."Id") AS vietnamese,
       ARRAY(SELECT m."Meaning" FROM "KanjiMeanings" m
             WHERE m."KanjiId"=k."Id" AND m."Language"='eng' ORDER BY m."Id") AS english
FROM "Kanjis" k WHERE k."Literal" IN ('日','一','国','漢','唖','娃')
ORDER BY k."Id";
```

Đếm toàn bộ DB theo JLPT sẽ gồm cả những chữ AI ngoài danh sách Hanabira; không so trực tiếp tổng đó với số lượng lộ trình. Dùng Preview để kiểm tra chính xác 2.211 chữ nguồn.

## Kiểm tra và giới hạn

- 3 Python tests: số lượng/section nguồn, thiếu chữ, chữ trùng.
- 9 .NET tests, không skip: nguồn/phân cấp, lọc kana chuẩn hóa và nghĩa, sort/phân trang/chữ thiếu, validation, PostgreSQL transaction/idempotency/bảo toàn cột, xung đột, dạng viết phụ và ưu tiên từ vựng. Test ghi dùng bảng TEMP trong DB test và rollback.
- 62 frontend tests qua, gồm kiểm tra mới về cấp độ/tìm kiếm/chế độ đọc, load-more, retry và từ vựng; kiểm tra request sharing đã cập nhật cho hai GET từ vựng mới.
- Build API/frontend thành công. API còn warning CS8602 có sẵn ở `KanjiHumanReviewAuditValidator.cs:62`; không sửa ngoài phạm vi.
- HTTP thực: đủ count 5 cấp, level sai trả 400. Chrome thực 1440px và 390px: N5 79 chữ, N1 80→160, từ vựng 10→20; không có alert lỗi hay tràn ngang. QA riêng dùng các connection read-only, đã đóng sau kiểm tra.
- Không dừng/restart hoặc đổi cấu hình worker dịch AI, Reading hay audio. Không commit/push, không bật autoapprove.
- Phần này dùng dữ liệu nghĩa/âm đọc hiện tại. Không tự chữa nội dung dịch sai hoặc tạo thêm audio/flashcard/quiz; các chức năng đó chưa thuộc lần triển khai này.

## UI follow-up (2026-12-01)

- `/kanji` now opens the same Hanabira-only grid as `/scripts/kanji`, replacing the former empty search prompt. Desktop uses 12 columns like the supplied reference; responsive layouts keep fewer columns.
- On `/kanji`, curriculum filtering uses `studyQ` to avoid triggering the dictionary search's automatic detail navigation via `q`.
- Hiragana/Katakana use an icon-only speaker button and hidden audio element without native controls. Clicking a tile or speaker plays the selected sound; no playback on initial load.
- 65 frontend tests passed; production build and changed-file lint passed. Verified the actual running frontend/API in Chrome: exact 79-character N5 membership/order and actual audio time advancing for both kana tabs with no visible player bar.
- No database writes or worker changes in this follow-up.

## Database-wide Kanji grid (2026-12-01)

The user's newer instruction supersedes the Hanabira-only display rule: both Kanji grids now read all 13,108 database characters grouped by their stored JLPT level, with 1,007 unclassified. The Hanabira importer remains separate. See context/Kanji_Scripts_Database.md for counts, database-side pagination, tests and restart instructions.

