# OhlaJapa — JapaneseAI

Ứng dụng web học tiếng Nhật kết hợp từ điển, ngữ pháp, luyện đọc, flashcard và AI. Nội dung học hỗ trợ tiếng Việt/tiếng Anh tùy dữ liệu, cùng giao diện chuyển đổi hai ngôn ngữ.

## Chức năng

- **Từ điển:** tra từ vựng và Kanji, cách đọc, nghĩa Việt/Anh, câu ví dụ và nội dung liên quan.
- **Ngữ pháp:** học theo cấp độ JLPT N5–N1.
- **Hệ chữ:** Hiragana, Katakana và Kanji; audio Kana, thứ tự nét và luyện viết.
- **Luyện đọc:** thư viện từ Aozora Bunko, Wikipedia tiếng Nhật và Digital Agency; furigana, tra từ bằng popup, lưu bài và tiến độ.
- **AI Dokkai:** tạo bài theo JLPT, dạng bài và chủ đề; luyện random từ kho bài, lưu nháp, chấm điểm, giải thích và lịch sử làm lại.
- **Flashcard:** tạo bộ thẻ cá nhân, thêm nội dung từ các trang học và ôn tập ngắt quãng SRS.
- **Sổ từ cá nhân và Quiz:** lưu nội dung muốn học, luyện tập và theo dõi hoạt động trên Dashboard.
- **Tài khoản:** đăng ký, xác nhận email, đăng nhập, đặt lại mật khẩu và phân quyền User/Admin.
- **Admin:** quản lý tài khoản, xem hàng chờ bản dịch AI, quản lý Dokkai, report, cấu hình AI và token usage.

## Công nghệ và kiến trúc

| Thành phần | Công nghệ |
|---|---|
| Backend | C# / .NET 10, ASP.NET Core Web API |
| Persistence | EF Core, PostgreSQL, ASP.NET Core Identity |
| Frontend | React 19, TypeScript, Vite, React Router |
| AI | Gemini Developer API qua provider riêng |
| Kiểm thử | xUnit, PostgreSQL integration tests, Vitest, Testing Library |

Luồng backend: **API Controller → BLL Service → DAL Repository → PostgreSQL**. Các module sử dụng chung `JapaneseAIDbContext`. Database chính và database test tách biệt, không mặc định có cùng dữ liệu.

```text
JapaneseAI.Api/                HTTP API, auth, DI, Gemini adapter và scheduler
JapaneseAI.BLL/                Nghiệp vụ, DTO, interfaces và validation
JapaneseAI.DAL/                Entities, repositories, DbContext và migrations
JapaneseAI.Tests/              Backend unit/integration tests
japaneseai-web/                React frontend
JapaneseAI.TranslationWorker/  Các worker dịch và ước lượng JLPT
JapaneseAI.*Importer/          Các công cụ nhập dữ liệu
tools/                        Script kiểm thử và database
context/                      Tài liệu triển khai theo module
data/                         Dữ liệu/media/backup local, phần lớn được ignore
```

## Chạy local

### Yêu cầu

- .NET SDK 10.
- Node.js phù hợp với Vite 8; môi trường phát triển đã dùng Node.js 24.
- PostgreSQL và công cụ `pg_dump` nếu sử dụng quy trình backup/migrate chính.
- PowerShell để chạy các script trong `tools/`.

### 1. Cấu hình backend

Từ repo root, sao chép cấu hình mẫu **nếu chưa có cấu hình local**:

```powershell
Copy-Item JapaneseAI.Api/appsettings.example.json JapaneseAI.Api/appsettings.json
dotnet restore
dotnet tool restore
```

Điền trong `JapaneseAI.Api/appsettings.json`:

| Cấu hình | Mục đích |
|---|---|
| `ConnectionStrings:DefaultConnection` | DB ứng dụng, tên local `japanese_ai_db` |
| `ConnectionStrings:TestConnection` | DB kiểm thử riêng `japanese_ai_test_db` |
| `Auth:FrontendUrl` | URL frontend, mặc định local `http://localhost:5173` |
| `Mail` | Gửi email hoặc ghi email local |
| `DokkaiAi:ApiKey` | Key Gemini cho Dokkai |
| `DokkaiAi:AllowedModels` | Danh sách model Dokkai được server cho phép |
| `Gemini:ApiKey` / `Gemini:Model` | Cấu hình riêng của translation/JLPT worker |

Ví dụ connection string dùng placeholder:

```text
Host=localhost;Port=5432;Database=japanese_ai_db;Username=YOUR_USER;Password=YOUR_PASSWORD
```

`appsettings.json` được ignore Git. Không commit key, mật khẩu, email token hoặc dữ liệu backup. Không dùng chung DB thật cho integration tests.

### 2. Chuẩn bị database và dữ liệu

Repo dùng unified migrations và history `__JapaneseAIMigrationsHistory`; API không tự migrate khi startup.

```powershell
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action Inspect
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action MigrateTest
```

Hai DB cần được tạo và tài khoản kết nối cần có quyền phù hợp trước khi chạy. Với DB chính, xem quy trình trong `JapaneseAI.DatabaseSetup` và tài liệu module; xác minh target và backup trước khi migrate. Không replay baseline lên DB cũ đã có schema.

Migrations tạo cấu trúc, không cung cấp toàn bộ từ điển/thư viện/media. Clone repo mới cần nhập hoặc khôi phục các dataset tương ứng bằng importer. Database và media local không được đóng gói trong Git.

### 3. Chạy backend

```powershell
dotnet dev-certs https --trust
dotnet run --project JapaneseAI.Api --launch-profile https
```

API HTTPS: `https://localhost:7161`. Chỉ chạy một instance trên cổng này để tránh lỗi `address already in use`.

### 4. Chạy frontend

Mở terminal khác:

```powershell
cd japaneseai-web
npm ci
npm run dev
```

Mở `http://localhost:5173`. Vite chuyển tiếp `/api` đến backend local cổng 7161.

## Tài khoản và Admin

- Đăng ký và xác nhận email trước khi đăng nhập.
- Với `Mail:Mode = Local`, email được ghi thành file `.eml` tại thư mục pickup cấu hình; dùng link trong file để xác nhận/reset mật khẩu.
- Để tạo Admin lần đầu, điền `AdminBootstrap:Email`, `DisplayName`, `Password` và bật `Enabled` trong cấu hình local.
- Bootstrap chỉ tạo tài khoản lần đầu; không tự đổi mật khẩu tài khoản đã có hoặc nâng quyền một tài khoản User trùng email.
- Truy cập `/admin` bằng tài khoản Admin; không có mật khẩu mặc định trong repo.

## AI Dokkai

Trang học: `/readings/jlpt`. Quản lý: `/admin/dokkai`. Thống kê AI: `/admin/ai`.

- Hỗ trợ các dạng phù hợp từng cấp độ: đoản văn, trung văn, trường văn, hiểu chủ đề và đối chiếu hai văn bản.
- User mặc định có 3 bài tạo thành công/ngày theo giờ Việt Nam; Admin miễn giới hạn theo tài khoản. Quota provider và hàng chờ chung vẫn áp dụng.
- Tạo bài qua job lưu DB; popup hiển thị tiến trình trạng thái. Hủy trước khi lưu thành công không lưu bài và không tính lượt.
- Chỉ hiện đáp án sau khi nộp toàn bài. Bài lỗi có thể report cho Admin.
- Nội dung có nhãn AI, không phải đề JLPT chính thức. Validation kiểm tra cấu trúc, độ dài, đoạn và dẫn chứng; không bảo đảm tuyệt đối độ khó hoặc chất lượng sư phạm.
- Các lần gọi AI thật có thể tiêu thụ quota/token. Automated tests sử dụng mock provider.

Chi tiết: [AI Dokkai](context/Dokkai.md).

## Kiểm thử và build

```powershell
# Backend unit tests
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category Unit -Configuration Release

# Toàn bộ backend, cho phép ghi fixtures vào DB test
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category All -IncludePersistence -Configuration Release

# Backend build
dotnet build JapaneseAI.Api -c Release

# Frontend
cd japaneseai-web
npm test -- --maxWorkers=2
npm run build
```

Integration tests yêu cầu DB test đã migrate. Các cờ cho phép ghi fixture chỉ dành cho tiến trình test, không bật cho API/worker thật.

## Nguồn dữ liệu và tài liệu

Dự án sử dụng hoặc nhập dữ liệu từ JMdict, KANJIDIC, Tatoeba, Hanabira, Aozora Bunko, Wikipedia tiếng Nhật, Digital Agency, KanjiVG/AnimCJK và nguồn audio Kana. Giữ attribution và tuân thủ giấy phép của từng dataset/asset; giấy phép các nguồn không mặc nhiên áp dụng cho toàn bộ codebase.

- [Kiến trúc backend](context/Backend_Layer_Refactor.md)
- [Auth và cấu trúc Admin](context/Admin_MVP.md)
- [Chức năng học cá nhân](context/PersonalLearning.md)
- [Luyện viết](context/Writing_Practice.md)
- [Ví dụ Tatoeba song ngữ](context/Tatoeba_English.md)
- [Worker ước lượng JLPT từ vựng](context/Vocabulary_JLPT_Worker.md)
- [Quy tắc giao diện và design tokens](japaneseai-web/DESIGN.md)

Xem hướng dẫn từng worker/importer trước khi chạy; không tự bật worker chỉ để khởi động ứng dụng web.

## Frontend environment

Copy japaneseai-web/.env.example to japaneseai-web/.env (ignored). Configure VITE_API_BASE_URL=/api and DEV_API_PROXY_TARGET for local development. VITE_* values are public build-time settings: never put API keys or passwords there. Restart Vite after changes; rebuild for production. See [environment and pre-demo checks](context/Frontend_Environment.md).
