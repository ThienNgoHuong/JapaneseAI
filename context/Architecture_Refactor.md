# JapaneseAI — Chuẩn hóa ba tầng, một DbContext và một project test

Ngày hoàn tất: 2026-12-08.

## Kiến trúc hiện tại

Luồng API: **Controller → BLL Service → DAL Repository/Identity Store → JapaneseAIDbContext**.

- Flashcards: `IFlashcardService` xử lý validation, trùng thẻ và nghiệp vụ; `IFlashcardRepository` chứa EF query/persistence/concurrency. DTO chuyển vào BLL/DTOs/Flashcards.
- User/Account/Auth: `IAccountService` điều phối đăng ký, kiểm tra mật khẩu, xác nhận/reset email và lấy account; `IAccountRepository` dùng Identity UserManager trong DAL. API chỉ bind request, map HTTP response và lấy user ID từ claims.
- CookieAccountSession trong API là adapter HTTP của SignInManager; email SMTP/local cũng là adapter cho interface BLL. CSRF, cookie và quyền vẫn ở API, không đưa HttpContext vào nghiệp vụ.
- `GET /api/account/me` được thêm; `GET /api/auth/me` giữ tương thích. Không có endpoint đọc tùy ý tài khoản khác và không tự cấp Admin khi signup.
- Reading/Scripts: API media/audio lấy metadata qua Service; Repository không còn được inject vào Controller. API vẫn chịu trách nhiệm kiểm tra path và stream PhysicalFile.
- Admin review: Controller gọi `IReviewService`, repository xử lý snapshot/transaction/row lock; các validator thuần được đưa vào BLL/Translation để API và worker dùng chung. API không còn reference executable TranslationWorker.
- Các guard cũ vẫn giữ: Admin + Development + loopback; ghi human review chỉ được phép với flag rõ ràng trên DB test. Không bật autoapprove hoặc chạy lại worker.

## Một context và connection cho mỗi môi trường

- Chỉ còn **JapaneseAIDbContext**, kế thừa IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>. File Factory là công cụ tạo instance cho EF/tests, không phải context thứ hai.
- Identity giữ schema `auth`; dữ liệu học tập/Flashcards giữ bảng public, tên bảng/cột, ID, hash mật khẩu và token/cookie configuration.
- Runtime API chỉ dùng `ConnectionStrings:DefaultConnection`, hiện trỏ **japanese_ai_db**. Toàn bộ module trong một phiên chạy đều dùng cùng database.
- `ConnectionStrings:TestConnection` trỏ **japanese_ai_test_db**, dùng cho tests/importers/setup. Không còn AuthConnection/ReadingConnection/... riêng trong cấu hình runtime.
- appsettings.json vẫn local/ignored; file example chỉ có placeholder. Không quay lại đọc User Secrets.

## Dữ liệu đã chuyển theo yêu cầu

Đã backup cả hai DB bằng pg_dump custom format trước khi thay đổi, lưu tại:

- `data/database-backups/20261207T214653Z/`: trước chuyển dữ liệu/reset card.
- `data/database-backups/20261207T215610Z/`: sau merge, trước ghi nhận migration audit.

DB thật được bổ sung 20 bảng còn thiếu. Bản ghi nguồn giữ nguyên ID; `ON CONFLICT DO NOTHING` bỏ qua trùng primary/unique key, không UPDATE dữ liệu thật đang có. Merge chạy trong transaction; nguồn test dùng snapshot read-only.

Các số liệu chính sau chuyển:

| Dữ liệu DB thật | Số bản ghi |
|---|---:|
| Vocabulary | 219.054 |
| Kanji | 13.108 |
| AITranslationRecords | 264.368 |
| Grammar / ví dụ | 828 / 3.310 |
| Reading / section / media | 900 / 7.163 / 3.025 |
| Kana / sound key | 142 / 71 |
| Flashcard | 0 sau reset và dọn QA |

Số bản ghi từ điển/audit thật được đối chiếu trước/sau và không giảm. Đã chuyển 15.577 bản ghi mới; bỏ qua 12 bản ghi test trùng trong bảng từ điển/audit.

Theo quyền cho phép hiện tại, đã xóa 1 card ở DB test sau backup; DB thật chưa có card trước merge. Không xóa bộ thẻ, tài khoản hoặc dữ liệu học khác. Các lần merge tương lai **không tự reset hoặc bỏ qua card**; reset là thao tác một lần của đợt này.

Các file ảnh/audio là local dùng chung, không cần đổi StorageKey; HTTP thực đã kiểm tra phát audio sau chuyển. Test DB tiếp tục giữ fixture riêng, không tự nhân bản toàn bộ từ điển thật; hai DB cùng model/schema ứng dụng 32 bảng.

## Migration thống nhất

- Migrations/Legacy lưu nguyên nội dung migration/snapshot lịch sử dưới dạng `.cs.txt`, không compile. Cách này cũng ngăn EF scaffold nhầm snapshot lưu trữ là snapshot hiện tại.
- Migration active nằm trong Migrations/Unified: **UnifiedBaseline** và **TrackHumanReviewAudit**. Chỉ có một snapshot active cho JapaneseAIDbContext.
- Dùng history **public.__JapaneseAIMigrationsHistory**. Các history cũ được giữ để đối chiếu, không dùng cho migration mới và không bị xóa.
- Trước adopt baseline đã kiểm tra tên bảng/cột, data type, nullable, PK/FK và index. Không replay CREATE TABLE lên các bảng từ điển đã tồn tại.
- HumanReviewJson vốn là cột audit ngoài model; nay được map shadow property. Migration dùng ADD COLUMN IF NOT EXISTS; Down giữ lại dữ liệu audit cũ. Database mới tạo bằng migrations cũng có cột này.
- Cả main/test đã ghi nhận 2 migration active, model/snapshot khớp; kiểm tra schema không có mismatch.

```powershell
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action Inspect
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action Check
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action MigrateTest
```

Không dùng các module context cũ hoặc bật EF history mặc định để update schema. Factory setup/test từ chối target khác japanese_ai_test_db. Công cụ merge/main-migrate cần lệnh --apply rõ ràng và tự backup trước; không tự chạy lúc API startup.

## Một project test

Chỉ còn **JapaneseAI.Tests**, giữ toàn bộ test cũ, nhóm theo Unit/Integration và module. Namespace cũ được giữ để lọc theo chức năng. Đã gỡ 7 project/folder test cũ và FlashcardsSetup riêng khỏi solution.

```powershell
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category Unit
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category Integration
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category All -IncludePersistence
```

`IncludePersistence` chỉ bật test-write trong tiến trình test, kiểm tra DB test và dọn fixture; không bật ghi/autoapprove cho API hay worker.

Kết quả:

- **321 backend tests pass, 0 skipped**, gồm Auth, Flashcards, Reading, Grammar, Scripts, worker, concurrent writes và architecture guards.
- **107 frontend tests pass**; frontend production build pass.
- Solution build: **0 warnings, 0 errors**.
- Architecture tests kiểm tra chỉ một production context, Controllers không inject DAL/DbContext/Identity managers, DAL/BLL không reference tầng trên, API không reference worker và snapshot không lệch model.
- HTTP smoke trên DB thật: register → email local → confirm → login → account/me; Kanji/Grammar/Reading/audio; tạo/lưu Flashcards; cấp Admin rõ ràng cho tài khoản QA, đọc queue; logout. Tài khoản/deck/card/email QA được dọn đúng prefix, không xóa tài khoản khác.
- Backup archive đã được tạo thành công; chưa diễn tập restore toàn bộ sang một database thứ ba.

## Dùng sau refactor

Restart API đang debug rồi Ctrl+F5 web. Không chạy thêm API trùng cổng 7161. Đăng ký/login và email local giữ như trước; Auth:FrontendUrl mặc định vẫn localhost:5173.

Vì API nay dùng DB thật, cấp Admin cho tài khoản đã xác nhận bằng target rõ ràng:

```powershell
powershell -ExecutionPolicy Bypass -File tools/auth.ps1 -Action GrantAdmin -Target Main -Email "your-email@example.com"
```

Đăng xuất/login lại để nhận quyền. Default Target của công cụ vẫn là Test; migrate/check qua auth tool vẫn test-only. Các importer mặc định cũng vẫn được giới hạn ở Test; việc đưa dữ liệu mới lên Main cần bước apply rõ ràng.

Không commit/push trong đợt này. Không khởi động lại worker; dữ liệu mới không tự ghi đè hoặc autoapprove bản dịch cũ.
