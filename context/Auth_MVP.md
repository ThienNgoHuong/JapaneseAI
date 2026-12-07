> Cập nhật kiến trúc 2026-12-08: đã gộp JapaneseAIDbContext, JapaneseAI.Tests và chuyển các module sang DB thật. Xem [Architecture_Refactor.md](Architecture_Refactor.md); cấu hình runtime chỉ còn DefaultConnection và TestConnection. Các mục bên dưới ghi lại giai đoạn trước refactor.

# JapaneseAI — Login/Signup và cấu hình backend

Ngày triển khai: 2026-12-08.

## Trạng thái

- ASP.NET Core Identity: đăng ký email/mật khẩu, xác nhận email, gửi lại xác nhận, đăng nhập, ghi nhớ phiên, đăng xuất, quên/đặt lại mật khẩu.
- User/Admin; đăng ký luôn là User, không có tài khoản Admin hoặc mật khẩu mặc định.
- Toàn bộ trang học và API dữ liệu yêu cầu đăng nhập. Route Admin và API duyệt Kanji yêu cầu Admin; điều kiện Development/loopback và các guard ghi database hiện có vẫn giữ nguyên.
- Cookie HttpOnly/SameSite Lax, Secure ngoài Development; phiên thường 8 giờ, ghi nhớ tối đa 14 ngày. Security stamp kiểm tra mỗi 5 phút; reset mật khẩu/cấp Admin vô hiệu phiên cũ trong tối đa 5 phút.
- Chặn CSRF cho yêu cầu thay đổi dữ liệu, giới hạn API xác thực 15 lần/phút/IP, API email 5 lần/phút/IP. Đăng nhập sai 5 lần khóa 15 phút.
- Identity hash mật khẩu; không lưu token đăng nhập trong localStorage. Token xác nhận email 24 giờ, token reset 1 giờ; reset đã dùng hoặc email đã xác nhận không sử dụng lại link cũ.
- Flashcards lấy owner từ tài khoản thật. Cookie UUID thử nghiệm cũ không cấp quyền. Không xóa hoặc tự gán lại bộ thẻ cũ.
- Chỉ tạo schema `auth` và `__AuthMigrationsHistory` trong `japanese_ai_test_db`. Không migrate DB chính, không chạy worker.

## Cấu hình đã chuyển

File **`JapaneseAI.Api/appsettings.json`** là cấu hình runtime. Đã chuyển và đối chiếu đúng 7 khóa User Secrets cũ; giữ bản User Secrets làm dự phòng nhưng API không còn `UserSecretsId` nên không tự đọc bản đó.

- Các connection string: DefaultConnection, GrammarConnection, ReadingConnection, ScriptsConnection, FlashcardsConnection; thêm AuthConnection trỏ DB test.
- Giữ Reading:MediaRoot và Scripts:AudioRoot hiện tại.
- Thêm Auth:FrontendUrl, Auth:DataProtectionRoot; Mail:Mode, PickupDirectory, FromAddress, FromName, SmtpHost/Port/Username/Password/Security.
- Thứ tự ghi đè: appsettings.json → appsettings theo environment → environment variables → tham số dòng lệnh của API. Script dùng cấu hình JSON tương ứng và environment variables, vẫn giữ các biến kết nối riêng cho importer.
- `appsettings.json` đã gỡ khỏi Git tracking trước khi điền secret và được ignore. Git status hiển thị `D` là xóa khỏi index, **file local vẫn tồn tại**. Không add/force-add file này lại.
- `appsettings.example.json` là file mẫu được theo dõi, chỉ chứa placeholder. Clone mới cần copy file mẫu thành appsettings.json và tự cấu hình.
- Sáu launcher/importer PowerShell đã đổi sang `tools/configuration.ps1`; không đọc User Secrets trực tiếp nữa.
- Không đưa cấu hình backend sang frontend hoặc commit bản publish. Bản publish chứa cấu hình runtime của máy build, phải chỉnh trước khi host.

## Thử ngay trên web

1. Stop API đang debug rồi F5 lại trong Visual Studio để nạp code mới. Chỉ chạy một API trên port 7161.
2. Frontend ở `japaneseai-web`: `npm run dev -- --host localhost --port 5173 --strictPort`. Nếu đang chạy thì Ctrl+F5.
3. Mở `http://localhost:5173/signup`. Nhập tên, email, mật khẩu (ít nhất 10 ký tự, có chữ hoa/thường, số và ký tự đặc biệt).
4. Hiện mặc định **Mail:Mode = Local**. Email chưa gửi ra Gmail/Outlook; mở file `.eml` mới nhất tại `data/auth-mail/` bằng trình đọc mail hoặc Notepad. Copy đường link nguyên vẹn trong phần text/plain vào trình duyệt.
5. Nhấn **Xác nhận email**, sau đó đăng nhập. Trước xác nhận sẽ không đăng nhập được.
6. Thử tạo bộ Flashcards, đăng xuất, đăng nhập lại. Dữ liệu thuộc tài khoản; tài khoản khác không thấy bộ đó. Các bộ thuộc hồ sơ thử nghiệm cũ chưa hiện trên tài khoản mới.
7. Thử Quên mật khẩu, mở email reset mới trong cùng thư mục và đặt mật khẩu mới. Link chỉ dùng một lần.

Email local, key mã hóa cookie và các file QA được ignore khỏi Git. Không in token email, mật khẩu hoặc connection string vào log/chat.

## Cấp Admin

Đăng ký và xác nhận email tài khoản trước, rồi chạy từ thư mục repository:

```powershell
powershell -ExecutionPolicy Bypass -File tools/auth.ps1 -Action GrantAdmin -Email "your-email@example.com"
```

Đăng xuất và đăng nhập lại để nhận role mới. Admin thấy link duyệt Kanji ở sidebar. Công cụ này chỉ cho phép database `japanese_ai_test_db` và không xác nhận email hộ tài khoản.

Kiểm tra/setup schema trên máy test khác:

```powershell
powershell -ExecutionPolicy Bypass -File tools/auth.ps1 -Action Check
powershell -ExecutionPolicy Bypass -File tools/auth.ps1 -Action Migrate
```

Không dùng migration updater của JapaneseAIDbContext để áp schema Auth. Bản triển khai hiện tại đã migrate, Check trả 0 pending.

## SMTP thật và hosting

- Trong appsettings.json hoặc biến môi trường, đặt Mail:Mode thành `Smtp`; điền SMTP host/port, username/password và địa chỉ From đã được nhà cung cấp cho phép. SmtpSecurity nhận `StartTls` (thường port 587) hoặc `SslOnConnect` (thường 465); không tắt xác minh TLS.
- Đổi Auth:FrontendUrl sang URL frontend thật. Đường dẫn trong email không lấy từ Host header của request.
- Production bắt buộc HTTPS cho cookie. Cấu hình frontend/API cùng origin qua reverse proxy `/api`, và SPA fallback về index.html. Nếu proxy kết thúc TLS, cấu hình forwarded headers với đúng proxy được tin cậy trước UseHttpsRedirection, hoặc dùng HTTPS tới upstream.
- Chỉnh các connection string và đường dẫn Reading/Scripts trên host; upload media/audio riêng vì chúng không nằm trong Git hoặc gói frontend.
- Persist thư mục Auth:DataProtectionRoot qua các lần deploy, giới hạn quyền đọc cho tài khoản chạy service. Không đưa thư mục này vào web root. Thay/xóa keys sẽ làm phiên và token cũ hết hiệu lực.
- Local mail chỉ hoạt động trong Development. Chưa thử gửi SMTP ra dịch vụ thật vì chưa có thông tin SMTP; luồng MIME/email/link đã được kiểm thử bằng local outbox.
- `dotnet publish` đã chạy thành công và xác nhận gói có AuthConnection. Schema production chưa được áp dụng; cần bước triển khai riêng khi chọn host/database thật.

## Kiểm thử

- 7 integration tests Auth pass: đăng ký/xác nhận/login/reset/logout, riêng tư hai tài khoản, cookie thử nghiệm không cấp quyền, CSRF, token sai/hết hạn/dùng lại, email trùng, resend/rate limit, lockout/Admin và lỗi gửi mail.
- 10 tests Flashcards pass, gồm DB integration test.
- Frontend: toàn bộ 107 tests pass, gồm regression test cho session check chậm. Auth tests dùng provider/route guard thật; feature tests cũ chạy với mock phiên đã đăng nhập.
- Frontend build/lint và backend build/publish pass. Có một warning CS8602 sẵn có trong KanjiHumanReviewAuditValidator của TranslationWorker, không sửa worker trong đợt này.
- Real-host smoke: `/api/auth/csrf` trả 200; khách gọi Flashcards trả 401.
- UI đã xem ảnh desktop 1440 và mobile 390 bằng công cụ Taste; không tuyên bố landing-page finish gate PASS cho màn hình form. Chưa chạy lại đầy đủ layout-stress/performance audit.
- Tài khoản/deck/email tạo bởi integration tests đã được dọn theo ID/email QA riêng; không tạo Admin mặc định cho người dùng.

Frontend có các route công khai `/login`, `/signup`, `/check-email`, `/confirm-email`, `/forgot-password`, `/reset-password`; các route học nằm trong RequireAuth. API xác thực dưới `/api/auth`: GET me/csrf, POST register/login/logout/confirm-email/resend-confirmation/forgot-password/reset-password.
