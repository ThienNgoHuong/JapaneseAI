# JapaneseAI — hướng dẫn cho coding agent

Cập nhật: 2026-12-08. Repo: `E:\PROJECTS\JapaneseAI`.

## Kiến trúc bắt buộc

- Luồng nghiệp vụ: API Controller → BLL Service → DAL Repository/Identity Store → database. Controller không inject repository hoặc DbContext trực tiếp.
- Cookie, claims, CSRF, HTTP response và stream file thuộc API; nghiệp vụ thuộc BLL; EF/query/transaction thuộc DAL.
- Chỉ dùng **JapaneseAIDbContext**, kế thừa `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. Không tạo lại context riêng cho Auth, Grammar, Reading, Scripts hoặc Flashcards. Factory không phải context thứ hai.
- Chỉ có một project test backend: `JapaneseAI.Tests`, nhóm Unit/Integration theo chức năng.

## Database và cấu hình

- PostgreSQL, DB chính: `japanese_ai_db`; DB kiểm thử: `japanese_ai_test_db`.
- API runtime dùng `ConnectionStrings:DefaultConnection` cho **tất cả module**, hiện trỏ DB chính. `ConnectionStrings:TestConnection` dành cho test/setup/importer.
- Hai DB cùng model/schema ứng dụng **32 bảng**, nhưng **không cùng dữ liệu**: test chỉ có fixtures, không phải bản sao đầy đủ của DB chính.
- Cấu hình runtime nằm trong `JapaneseAI.Api/appsettings.json`, local và ignored khỏi Git. `appsettings.example.json` chỉ chứa placeholder. Không ghi secrets vào AGENTS.md/log/chat, không force-add cấu hình thật. API không tự đọc User Secrets nữa.
- Nguồn chuẩn cho cột, kiểu dữ liệu, FK/index: `JapaneseAI.DAL/Context/JapaneseAIDbContext.cs`, `JapaneseAI.DAL/Entities/`, snapshot active trong `JapaneseAI.DAL/Migrations/Unified/`. Đọc các file này trước khi thay đổi schema; không suy đoán từ tài liệu cũ.

## Danh sách bảng và quan hệ chính

Tên bảng PostgreSQL phân biệt hoa/thường: khi viết SQL dùng schema và dấu nháy kép, ví dụ `public."Kanjis"`.

| Schema | Nhóm           | Bảng và quan hệ                                                                                                                                                                                                                                                                  |
| ------ | -------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| public | Vocabulary (5) | `Vocabularies`; `VocabularyReadings`, `VocabularyKanjiForms`, `VocabularySenses` tham chiếu VocabularyId; `VocabularyGlosses` tham chiếu VocabularySenseId. Gloss lưu nghĩa theo Language. JmdictEntryId unique.                                                                 |
| public | Kanji (3)      | `Kanjis`; `KanjiReadings`, `KanjiMeanings` tham chiếu KanjiId. Literal unique; Reading phân loại bằng Type, Meaning phân loại bằng Language.                                                                                                                                     |
| public | Ví dụ (3)      | `ExampleSentences`; `ExampleTranslations`, `ExampleSentenceIndices` tham chiếu ExampleSentenceId. Chỉ mục BaseForm hỗ trợ tra ví dụ.                                                                                                                                             |
| public | AI audit (1)   | `AITranslationRecords`: unique (EntityType, EntityId, TargetLanguage); lưu TranslationJson, trạng thái dịch/AI quality/human review. HumanReviewJson là shadow property kiểu text, nullable. Không coi mọi bản ghi Completed là đã duyệt.                                        |
| public | Grammar (3)    | `GrammarPoints`, `GrammarExamples` (GrammarPointId), `GrammarImportRuns`. SourceKey unique; JlptLevel 1–5; ví dụ unique (GrammarPointId, SortOrder).                                                                                                                             |
| public | Reading (5)    | `ReadingSources`, `ReadingArticles` (ReadingSourceId), `ReadingSections`, `ReadingMedia` (ReadingArticleId), `ReadingImportRuns`. Article unique (ReadingSourceId, SourceKey); BlocksJson và ManifestJson là jsonb.                                                              |
| public | Scripts (3)    | `KanaCharacters`, `ScriptAudios`, `ScriptImportRuns`. Kana AudioId → ScriptAudios; unique (Script, Symbol); Script là hiragana/katakana; audio Key unique.                                                                                                                       |
| public | Flashcards (2) | `FlashcardDecks` có OwnerId của người dùng; `Flashcards` có DeckId → deck, cascade delete. Unique (DeckId, Fingerprint); Version là concurrency token. Luôn giới hạn truy cập theo account từ claims, không nhận owner tùy ý từ client.                                          |
| auth   | Identity (7)   | `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`. User/Role dùng Guid; NormalizedEmail unique; DisplayName tối đa 80 ký tự. Dùng Identity để xử lý mật khẩu/token/quyền, không sửa hash thủ công. |

Ảnh Reading và audio lưu file local; DB giữ metadata/storage key. Không nhét media binary vào DB hoặc commit media/backup/secrets.

## Migration

- Active: `Migrations/Unified`, một snapshot; history **public."\_\_JapaneseAIMigrationsHistory"**.
- Baseline hiện có: `20261207214412_UnifiedBaseline`, `20261207215527_TrackHumanReviewAudit`.
- Migration cũ lưu trong `Migrations/Legacy` dạng `.cs.txt`; không compile hoặc khôi phục thành migration active. Các history cũ chỉ để đối chiếu.
- DB hiện hữu đã adopt baseline sau đối chiếu schema; không replay CREATE TABLE của baseline lên DB đã có dữ liệu.
- Không đổi sang history EF mặc định. Không tự migrate DB chính lúc API startup.
- Factory/test dùng `JAPANESEAI_TEST_CONNECTION` và giới hạn chính xác DB test.

## Trạng thái dữ liệu đã xác minh ngày 2026-12-08

- Theo yêu cầu người dùng, đã chuyển test → main: thêm 15.577 bản ghi, bỏ qua 12 bản ghi trùng bằng ON CONFLICT DO NOTHING; không update dữ liệu chính đang có.
- DB chính lúc bàn giao: Vocabulary 219.054; Kanji 13.108; AI audit 264.368; Grammar 828/ví dụ 3.310; Reading 900/sections 7.163/media 3.025; Kana 142/audio 71. Đây là số liệu lịch sử, không phải assertion bất biến.
- Đã xóa một card test theo quyền cho phép **một lần** của đợt refactor, giữ decks. Quyền này không cho phép tự xóa card hoặc tài khoản ở các lần sau. Công cụ merge hiện không tự reset card.
- Backup trước merge: `data/database-backups/20261207T214653Z/`; trước migration audit: `data/database-backups/20261207T215610Z/`. Backup ignored, chưa diễn tập restore đầy đủ.

## Auth và kiểm tra

- Đăng nhập bằng email/mật khẩu đã đăng ký và xác nhận email; không có Admin/mật khẩu mặc định. API hiện lưu account trong DB chính.
- Mail local: mở file .eml trong `data/auth-mail/` để lấy link confirm/reset; không đưa token vào log/chat.
- `/api/account/me` và `/api/auth/me` đọc chính account đang đăng nhập. Cookie adapter ở API, AccountService ở BLL, AccountRepository ở DAL.
- Lệnh chạy từ repo root:

```powershell
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action Inspect
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action Check
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category Unit
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category All -IncludePersistence
```

IncludePersistence chỉ bật ghi fixtures trong tiến trình test, kiểm tra target test và cleanup. Không bật flag cho API/worker.

## An toàn khi làm tiếp

- Không tự bật worker, ghi DB chính, autoapprove, cấp Admin, commit hoặc push khi chưa được người dùng cho phép trong task hiện tại. Ưu tiên kiểm tra read-only và test DB.
- Human review vẫn giữ Admin + Development + loopback; ghi review bị giới hạn DB test với flag rõ ràng. Không gỡ guard để thử trên DB chính.
- Trước thay đổi dữ liệu thật: xác minh target, backup, phạm vi và xử lý trùng; không drop/truncate/reset dữ liệu người dùng dựa vào quyền xóa card một lần trước đây.
- Không dừng API/worker của người dùng tùy tiện; chỉ một API trên cổng 7161 để tránh address already in use.
- Bàn giao chi tiết: `context/Architecture_Refactor.md`. `Auth_MVP.md` và `Flashcards_MVP.md` chứa lịch sử trước refactor; hướng dẫn nhiều context/connection trong đó đã lỗi thời.
- Mốc kiểm thử refactor: 321 backend + 107 frontend tests pass, build/publish thành công. Khi đổi code phải chạy kiểm tra phù hợp, không xem kết quả cũ là kết quả của code mới.

## UI

Quy trình UI bắt buộc: đọc [DESIGN.md](japaneseai-web/DESIGN.md) và [tokens.css](japaneseai-web/src/styles/tokens.css), sau đó dùng hai skill theo thứ tự:

1. [ui-ux-pro-max](japaneseai-web/.agents/skills/ui-ux-pro-max/SKILL.md) phân tích và quyết định UX: phân cấp thông tin, layout đề xuất, accessibility và loading/empty/error. Chỉ tham khảo dữ liệu skill; không ghi đè tokens.css hoặc đổi palette/font.
2. [design-taste-frontend](japaneseai-web/.agents/skills/design-taste-frontend/SKILL.md) viết/sửa component và bố cục triển khai theo quyết định UX, dùng token hiện có và tự kiểm tra trước bàn giao. Không dùng phần landing page: hero marketing, scroll animation, GSAP hoặc landing-page finish gate cho trang học/form.

Ưu tiên khi mâu thuẫn: AGENTS.md và DESIGN.md → tokens hiện hữu + quyết định UX của ui-ux-pro-max → cách code/bố cục triển khai của design-taste-frontend. Không tạo design system thay thế từ skill. Ghi quyết định UX trước khi code; audit hiện tại ở `context/UI_UX_Review.md`.

Đường dẫn trên tính từ repo root. Với cwd `japaneseai-web`, đọc `DESIGN.md`, `src/styles/tokens.css` và `.agents/skills/<skill>/SKILL.md`. Tokens import một lần từ main.tsx; không khai báo lại palette trong JapaneseTheme.css. Font-face và asset nguồn giữ literal theo DESIGN.md.

## Ngôn ngữ UI và nghĩa từ

- Bộ chọn Việt/Anh có cờ local nằm bên phải header, dùng chung cho UI và nghĩa từ.
- UI copy: `japaneseai-web/src/i18n/messages.ts`; store/hook/translate: `src/i18n/language.ts`. Component dùng `useUiLanguage()` để cập nhật khi chọn ngôn ngữ và `translate` cho text UI, aria-label, placeholder, thông báo.
- Giữ nguyên routes, role IDs, source keys, nội dung người dùng và dữ liệu học tập. Không dịch tên deck, bài đọc hoặc ví dụ bằng catalog UI. Nội dung chỉ có một ngôn ngữ giữ nguyên.
- Nghĩa Anh/Việt dùng `useMeaningLanguage()` / `selectMeanings`, fallback theo từng sense nếu thiếu ngôn ngữ được chọn; không ghi lại DB khi đổi ngôn ngữ.
- Preference dùng localStorage `ohlajapa.meaning-language`; đổi ngôn ngữ không remount form hoặc làm mất input, không tự fetch lại dữ liệu.
