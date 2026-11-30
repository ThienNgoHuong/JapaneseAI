# Reading — furigana local và thư viện mở rộng

## Đã triển khai

- Furigana chạy local bằng MeCab/fugashi + UniDic-lite, trong môi trường **tools/reading/.venv** riêng.
- Không gọi Gemini/LLM, không tiêu token. Không sửa công cụ `tools/furigana` cũ hoặc môi trường worker Vocabulary.
- 30 bài mẫu đã được bổ sung furigana và cập nhật vào **japanese_ai_test_db**.
- Giữ nguyên chữ, dấu câu và khoảng trắng. Furigana nguồn không bị ghi đè; chỉ bổ sung chỗ thiếu. Tách okurigana khi căn chỉnh được, nếu mơ hồ thì giữ ruby cho cả từ.
- Có provenance `readingOrigin: source|local` ở từng run. UI ghi chú phần bổ sung tự động có thể sai, và tooltip khi rê vào ruby tự động.
- Xử lý nội dung đoạn văn, danh sách và bảng. Tiêu đề/mục lục dạng chuỗi và chữ nằm trong ảnh chưa được tạo furigana. Tên riêng, từ cổ, ngoại tự và từ chưa có trong từ điển vẫn có thể thiếu hoặc sai cách đọc.
- Import lại không tạo bài trùng; hash thay đổi khi nội dung/ruby thay đổi.

## Job mở rộng

Chạy độc lập với worker AI, ưu tiên CPU **BelowNormal** và request tuần tự. Import bằng `JapaneseAI.ReadingImporter` riêng chỉ tham chiếu DAL; không khởi chạy API hoặc TranslationWorker.

Mục tiêu tổng số bài (bao gồm 30 bài ban đầu):

| Nguồn | Mục tiêu |
|---|---:|
| Aozora Bunko | 300 |
| Japanese Wikipedia | 500 |
| Digital Agency | Tối đa 100 bài phù hợp |

Aozora lấy từ catalog có cờ hết bản quyền, chữ/kana hiện đại và nhóm văn học/tiểu luận. Wikipedia chọn bài theo nhiều nhóm chủ đề. Digital Agency lấy các trang HTML chính sách từ sitemap, không tải PDF làm bài đọc. Có danh sách dự phòng để thay bài lỗi, quá ngắn hoặc quá dài; nếu không đủ bài phù hợp thì báo `CompletedWithShortfall`, không báo giả đủ mục tiêu.

Mỗi batch tối đa **10 bài**, mỗi bài thử xử lý tối đa **6 ảnh** theo chính sách quyền ảnh hiện tại. Ảnh tiếp tục lưu local, được Git ignore. Không yêu cầu xác nhận từng batch.

## Theo dõi trực tiếp

Chạy trong CMD hoặc PowerShell:

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\watch-reading-library.ps1
```

Hoặc xem một lần:

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\reading.ps1 -Action Status
```

Các số `imported` trong progress là những bài batch importer đã báo thành công. `staged` bao gồm cả bài chuẩn bị xong nhưng chưa ghi DB. `failed` là ứng viên bị bỏ qua/lỗi, không phải số lỗi của worker dịch AI.

```text
data/readings/library/progress.json       Trạng thái/PID/số đã import
data/readings/library/plan.json           Danh sách bài và mục tiêu cố định
data/readings/library/checkpoint.json     Hash đã ghi, ứng viên xong/lỗi
data/readings/library/articles/*.json     Bài chuẩn hóa có furigana
data/readings/library/batches/*.json      Manifest từng batch
data/readings/library/logs/*.log          Log từng lần chạy
```

Tất cả nằm trong `data/` đã ignore Git. Không sửa checkpoint khi job đang chạy.

## Tiếp tục khi gián đoạn

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\start-reading-library.ps1
```

Lệnh kiểm tra job đang chạy và không khởi tạo bản trùng. OS file lock là lớp bảo vệ thứ hai. Tiếp tục từ checkpoint, không tải/import lại các bài đã hoàn tất. Nếu DB đã commit nhưng tiến trình chưa kịp lưu checkpoint, batch chạy lại an toàn nhờ SourceKey/ContentHash.

Sau khi job dừng, muốn thử lại các ứng viên lỗi:

```powershell
powershell -NoProfile -File E:\PROJECTS\JapaneseAI\tools\start-reading-library.ps1 -RetryFailed
```

Không cần dừng worker AI để dùng các lệnh này. Không chạy hai tiến trình Reading cùng lúc. Lỗi ghi DB dừng job và giữ checkpoint để kiểm tra; không tự đổi sang database khác.

## Chạy furigana cho manifest mẫu

```powershell
cd E:\PROJECTS\JapaneseAI
powershell -NoProfile -File tools/reading.ps1 -Action Setup
powershell -NoProfile -File tools/reading.ps1 -Action Furigana
powershell -NoProfile -File tools/reading.ps1 -Action Validate
powershell -NoProfile -File tools/reading.ps1 -Action Import
```

Các bài Fetch mới được bổ sung furigana ngay trong pipeline. Không chạy các lệnh Import thủ công đồng thời với job thư viện nếu không cần thiết. Cấu hình connection dùng API User Secrets `ConnectionStrings:ReadingConnection`; factory và importer từ chối DB khác `japanese_ai_test_db`.

## Kiểm tra web

Tải lại trang Readings để nhận dữ liệu mới. Chọn Digital Agency/Wikipedia và mở bài; bật/ẩn furigana để xem phần tự bổ sung. Aozora giữ cách đọc đã có từ nguồn. Số lượng bài trong từng nguồn tăng sau các batch commit; reload trang để cập nhật cache.

## Kiểm thử

- 15 Python tests qua: bảo toàn chữ/ruby, okurigana, idempotency, ảnh, checkpoint/resume, khóa chạy trùng và không đánh dấu commit khi importer lỗi.
- Build ReadingImporter và frontend thành công; 45 test frontend qua.
- Đã áp dụng furigana cho 30 bài trên DB test và xác minh batch đầu của job import lại an toàn.
- Không commit/push; không sửa autoapprove; không thay connection/config/trạng thái của worker AI đang chạy.

Nguồn công cụ local: https://github.com/polm/fugashi và https://github.com/polm/unidic-lite . Các bản quyền/attribution của bài và ảnh được giữ riêng theo từng nguồn như `context/Reading_Practice_MVP.md`.

## 2026-11-30 checkpoint reliability fix

The Reading process exited after WinError 5 during atomic replacement of progress.json at 03:46. Added unique temporary files and bounded retry without truncating the existing checkpoint. The watcher now reads UTF-8 with FileShare.Delete and detects exited Python processes using Get-Process without WMI command-line permissions. Resume recovered the pending articles and continued the same plan/checkpoint; the AI translation worker was not changed. Five library/checkpoint regression tests passed.


## 2026-11-30 source-wait visibility and image throttling

The second apparent stall was a live process waiting on repeated Wikimedia HTTP 429 responses for images. Reading now writes a heartbeat every five seconds, exposes the current network host/activity and Retry-After countdown, and bounds streamed-response duration. Optional images use a single network attempt and a per-host cooldown after 429; their source metadata remains available for a later retry while article text continues. Required text still respects server retry delays. Status-file write failure is nonfatal telemetry; durable checkpoint/import failures remain fatal. Twenty-two Python regression tests passed, including network throttling, heartbeat during a blocking import, and durable import with unavailable progress output. Restart the watch script to load the new display.

