# Reading Practice MVP — JapaneseAI

> Cập nhật 2026-11-30: đã có furigana local và job mở rộng thư viện. Xem [Reading_Library_Local_Furigana.md](Reading_Library_Local_Furigana.md) và `data/readings/library/progress.json` để biết trạng thái hiện tại. Con số 30 bài/46 ảnh bên dưới là bộ mẫu ban đầu.

## Trạng thái hiện tại

- Đã triển khai phần nguồn ngoài, chưa triển khai sinh bài/câu hỏi JLPT bằng LLM.
- **30 bài**: Aozora Bunko 10, Digital Agency 10, Japanese Wikipedia 10.
- **46 ảnh đã tải** gắn với bài đọc, kèm thumbnail WebP và metadata nguồn/giấy phép.
- Bài không có ảnh được trình bày dạng chữ, không tạo ảnh thay thế.
- Dữ liệu ở **japanese_ai_test_db**. Không migrate/import vào DB chính và không thay đổi worker Vocabulary.
- API User Secrets có `ConnectionStrings:ReadingConnection` trỏ DB test và `Reading:MediaRoot` trỏ `E:\PROJECTS\JapaneseAI\data\reading-media`.

## Cách mở và test web

1. Nếu API đang chạy trong Visual Studio, Stop Debugging rồi F5 để nạp controller mới. Không mở hai API cùng cổng 7161. Không dừng worker Vocabulary.
2. Frontend: terminal tại `japaneseai-web`, chạy `npm run dev` nếu chưa chạy.
3. Chọn **Readings** trên sidebar, hoặc mở `/readings`.
4. Chọn một nguồn, lọc độ dài, tìm theo tên bài/tác giả tiếng Nhật, chuyển trang.
5. Mở bài: xem ảnh và credit, nội dung nguyên bản, mục lục, thay cỡ chữ, bật/tắt furigana nếu nguồn có sẵn.
6. Bôi đen từ trong nội dung: hiện nút **Tra từ** nhỏ cạnh vùng chọn. Nhấn nút để xem card nghĩa Anh/Việt ngay trong bài; chưa nhấn thì không gọi API tra từ. Escape, nút × hoặc nhấn ra ngoài để đóng. Cuộn trang sẽ đóng popup; cuộn bên trong card vẫn đọc được nghĩa.
7. Chọn Aozora và mở `走れメロス` để kiểm tra ruby. Chọn Wikipedia và mở `サクラ` để kiểm tra ảnh trong bài. Digital Agency có ảnh tại bài `マイナンバーカードとは`.

Nút quay về thư viện giữ source, từ khóa, độ dài và số trang trong URL. Chưa có tài khoản/tiến độ đọc, dịch Việt tự động, câu hỏi hoặc đánh giá JLPT. Furigana nguồn được giữ nguyên và đã có bước bổ sung bằng từ điển local; tên riêng và từ khó có thể sai cách đọc.

## Ảnh local và Git

```text
data/reading-media/{source}/{sha256}/original.jpg|png|webp
data/reading-media/{source}/{sha256}/thumb.webp
data/reading-sources/{request-url-sha256}.bin
data/readings/manifest.json
data/readings/fetch-progress.json
data/readings/fetch-errors.json
```

- `.gitignore` có quy tắc riêng cho `reading-media`, `reading-sources`, `readings`, ngoài quy tắc `data/` đã có.
- Môi trường Python riêng ở `tools/reading/.venv` cũng được ignore.
- Không lưu ảnh binary vào PostgreSQL và không đưa ảnh/bản nguồn vào Git.
- File cùng nội dung trong một nguồn dùng cùng đường dẫn hash. DB vẫn giữ metadata riêng của ảnh ở từng bài.
- API phục vụ ảnh bằng media ID; không phục vụ nguyên thư mục cache hoặc chấp nhận đường dẫn file từ người dùng.
- Bản gốc được giữ lại; thumbnail tối đa 640×420, giữ tỷ lệ. Chỉ nhận JPEG/PNG/WebP, tối đa 15 MB/response và giới hạn 25 triệu pixel.
- Khi deploy phải mang theo thư mục ảnh hoặc chuyển sang object storage. Chỉ chuyển DB sẽ thiếu ảnh.

## Chính sách nhập ảnh của bộ mẫu

- Mặc định tối đa **6 ảnh đủ kích thước được thử xử lý mỗi bài**; số tải thành công có thể thấp hơn. Tăng bằng `-MaxImages`.
- Bỏ logo/icon nhỏ. Ảnh chưa tải được, quá budget hoặc chưa rõ quyền được lưu trạng thái và không hiển thị ảnh hỏng trong nội dung.
- Wikipedia: lấy metadata từng ảnh từ Commons, chỉ hỗ trợ các giấy phép CC BY/CC BY-SA/CC0/public domain được bộ import nhận diện; giữ tác giả, giấy phép và trang mô tả ảnh.
- Digital Agency: chỉ bật tải ảnh cho trang mẫu đã kiểm tra `/policies/mynumber/pros-and-safety`; các trang khác giữ trạng thái chờ kiểm tra quyền ảnh, dù nội dung chữ vẫn được nhập.
- Aozora: chọn tác phẩm có cờ hết bản quyền trong catalog và bản chữ/kana hiện đại. Bộ mẫu chưa bật nhập tranh minh họa chưa xác định được quyền riêng. Giữ ruby, credits và chú thích ký tự ngoại tự.
- Một số request ảnh Commons trả 429 trong lần tải mẫu. Ảnh đã tải vẫn dùng local; ảnh lỗi có thể thử lại bằng Fetch online sau. Không cần tải lại nguồn khi mở web.

## Chạy importer từ thư mục gốc repo

```powershell
# Xem trạng thái
powershell -NoProfile -File tools/reading.ps1 -Action Status

# Tải bộ bài được chọn và ảnh về local; không kết nối DB
powershell -NoProfile -File tools/reading.ps1 -Action Fetch

# Chỉ dựng lại nội dung từ cache, không dùng mạng
powershell -NoProfile -File tools/reading.ps1 -Action Fetch -Offline

# Lấy lại dữ liệu bỏ qua cache 24 giờ
powershell -NoProfile -File tools/reading.ps1 -Action Fetch -Refresh

# Có thể chọn riêng nguồn hoặc tăng số ảnh thử xử lý
powershell -NoProfile -File tools/reading.ps1 -Action Fetch -Source wikipedia -MaxImages 12

# Kiểm tra manifest và hash file ảnh; mặc định không kết nối DB
powershell -NoProfile -File tools/reading.ps1 -Action Validate

# Migration và ghi dữ liệu: CHỈ DB test
powershell -NoProfile -File tools/reading.ps1 -Action Migrate
powershell -NoProfile -File tools/reading.ps1 -Action Import

# Python unit tests + .NET service/importer/PostgreSQL integration tests
powershell -NoProfile -File tools/reading.ps1 -Action Test
```

Schema và dữ liệu đã được tạo; không cần chạy Fetch/Migrate/Import để mở web.

Các bài mẫu được chọn trong `tools/reading/sources.json`; không crawl toàn bộ website. Fetch chỉ ghi manifest chính khi toàn bộ các bài được yêu cầu thành công; lỗi bài ghi vào manifest.partial.json và fetch-errors.json, giữ manifest chính trước đó. Fetch riêng một nguồn tạo manifest của nguồn đó; Import không xóa bài của các nguồn khác.

HTTP tải từ danh sách domain HTTPS cụ thể, kiểm tra lại từng redirect, giới hạn dung lượng, retry và có cache 24 giờ. Không dùng Gemini. Import DB là thao tác riêng, dry-run mặc định, ghi cần `--apply`.

## Database và cơ chế cập nhật

- `ReadingDbContext` chỉ quản lý 5 bảng: ReadingSources, ReadingArticles, ReadingSections, ReadingMedia, ReadingImportRuns.
- Migration: `JapaneseAI.DAL/Migrations/Reading`, history riêng `__ReadingMigrationsHistory`.
- Factory/importer từ chối database khác `japanese_ai_test_db`.
- Unique bài theo SourceId + SourceKey, không theo tiêu đề.
- Cùng ContentHash: skip. Nội dung thay đổi: thay sections/media trong cùng transaction, giữ ID bài.
- Bài không có trong manifest mới không bị xóa. File ảnh cũ chưa được tự động dọn để tránh xóa file đang dùng.
- ReadingSections lưu JSON có cấu trúc: đoạn văn/ruby, list, bảng, tham chiếu ảnh. React render text/node; không render HTML nguồn bằng dangerouslySetInnerHTML.
- Giữ revision Wikipedia, hash nguồn, URL, attribution và credits. Bỏ navigation, script và comment chẩn đoán khỏi bản đọc.

## API chỉ đọc

```text
GET /api/readings/sources
GET /api/readings?source=wikipedia&q=&length=&page=1&pageSize=20
GET /api/readings/{id}
GET /api/readings/media/{mediaId}/thumbnail
GET /api/readings/media/{mediaId}/original
```

`source`: trống/aozora/digital-agency/wikipedia. `length`: trống/short (<2000)/medium (2000–5999)/long (>=6000). Tìm trên tiêu đề và tác giả, không tìm toàn nội dung. Query tối đa 100 ký tự; pageSize 1–50, UI dùng 20. Sai tham số trả 400; không có bài/ảnh trả 404. Không có endpoint ghi/import công khai.

## SQL kiểm tra — kết nối japanese_ai_test_db

```sql
SELECT current_database();
SELECT * FROM "__ReadingMigrationsHistory";
SELECT s."Key", count(a."Id") AS articles
FROM "ReadingSources" s
LEFT JOIN "ReadingArticles" a ON a."ReadingSourceId" = s."Id"
GROUP BY s."Key" ORDER BY s."Key";
SELECT "Status", count(*) FROM "ReadingMedia" GROUP BY "Status";
SELECT "Id", "Title", "Author", "CharacterCount", "SourceUrl"
FROM "ReadingArticles" ORDER BY "Id";
SELECT "Id", "ReadingArticleId", "StorageKey", "Author", "License", "DescriptionUrl"
FROM "ReadingMedia" WHERE "Status" = 'Downloaded' ORDER BY "Id";
SELECT * FROM "ReadingImportRuns" ORDER BY "Id" DESC LIMIT 10;
```

## Kiểm tra đã thực hiện

- Build API và frontend thành công.
- Python: 8 test; .NET Reading: 11 test, gồm tích hợp PostgreSQL thực tế; frontend: 44 test.
- Kiểm tra HTTP thực: số lượng từng nguồn, phân trang không trùng, filter, wildcard literal, 400/404 và dữ liệu bytes/Content-Type của ảnh gốc/thumbnail.
- Kiểm tra nhập lại không tạo trùng; thay nội dung không nhân bản section; kiểm tra hash ảnh và từ chối đường dẫn ngoài vùng lưu trữ.
- Đã xem UI desktop 1440px/mobile 390px, thumbnail, ảnh trong bài, ruby Aozora; không tràn ngang.
- Lint riêng các file Reading/route/test đã đổi sạch; các lỗi lint Search/Kanji có sẵn chưa nằm trong phạm vi này.
- API QA chạy với mọi DB connection ở chế độ chỉ đọc trỏ DB test. Không có worker tự khởi động trong API Program.cs.

## Nguồn

- Aozora: https://www.aozora.gr.jp/guide/kijyunn.html — catalog và metadata tác phẩm được giữ trong cache.
- Digital Agency: https://www.digital.go.jp/copyright-policy — PDL 1.0 và các ngoại lệ; thông báo đã điều chỉnh layout.
- Wikipedia text: https://foundation.wikimedia.org/wiki/Policy:Terms_of_Use . Ảnh có giấy phép riêng tại trang mô tả; https://commons.wikimedia.org/wiki/Commons:Reuse .

## Tiếp theo

Sau khi test web ổn: mở rộng bài được chọn, kiểm tra quyền ảnh cho các trang nguồn bổ sung, cải thiện phân loại chủ đề và tổ chức chương của tác phẩm dài. Sau đó mới xây JLPT Practice bằng LLM với bài/câu hỏi/đáp án được lưu để dùng lại.

Muốn chuyển DB chính cần bước triển khai riêng sau khi worker hoàn tất; importer hiện cố ý chặn đích đó. Không commit/push hoặc sửa autoapprove.


## Cập nhật popup tra từ và nguồn Reading

- Popup bỏ phần phiên âm ruby khỏi chuỗi tìm kiếm, không mở tab mới. Dùng API từ điển hiện có, chỉ đọc; không gọi Gemini.
- Hiện tối đa 5 mục từ phù hợp, chỉ từ và nghĩa Việt/Anh. Khi có kết quả khớp chính xác sẽ ưu tiên các mục đó. Chưa có bản dịch thì báo rõ thay vì tạo nghĩa mới.
- Khi chọn từ mới hoặc đóng popup, request cũ được hủy để không ghi đè kết quả mới.
- Vùng bôi đen dùng xanh ngọc nhạt. Popup giới hạn theo viewport desktop/mobile.
- Sidebar và tab nguồn chỉ còn Aozora Bunko, Digital Agency, Japanese Wikipedia. Không có “Tất cả” nguồn; `/readings` mặc định Aozora Bunko. Độ dài vẫn có thể không giới hạn.
- 51 frontend tests qua; đã kiểm tra bằng API thật với 日本 → Nhật Bản / Japan trên desktop 1440px và mobile 390px.
- Không thay database, không khởi động lại API hoặc các worker đang chạy.
