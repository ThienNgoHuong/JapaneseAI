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
- Model hiện có **40 bảng**; DB chính và DB test đều đã áp dụng migration WritingPractice ngày 2026-12-09 (giờ Việt Nam). Hai DB **không cùng dữ liệu**: test chỉ có fixtures, không phải bản sao đầy đủ của DB chính.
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

- Đăng nhập bằng email/mật khẩu đã đăng ký và xác nhận email; Admin có thể được tạo lần đầu từ AdminBootstrap; không có mật khẩu hardcode. API hiện lưu account trong DB chính.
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

- Người dùng đã cho phép coding agent **ghi DB chính `japanese_ai_db`** để triển khai chức năng dự án, cập nhật dữ liệu cần thiết và áp dụng migration; quyền này tiếp tục có hiệu lực cho các lần làm việc sau, không cần xin lại cho từng lần ghi trong phạm vi công việc được giao. Trước migration hoặc thay đổi dữ liệu thật vẫn xác minh target, backup và phạm vi thay đổi.
- Quyền ghi DB chính không tự cấp quyền drop/truncate/reset hoặc xóa hàng loạt dữ liệu, bật worker AI, autoapprove, cấp Admin, commit hay push; các hành động này cần chỉ dẫn riêng. Giữ guard Auth/CSRF và guard human review test-only hiện có.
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


## Personal learning — 2026-12-08

- New model: **39 application-mapped tables** (previous 32 + 7). Migration `20261208144415_PersonalLearning` has been applied to **both japanese_ai_db and japanese_ai_test_db**, explicitly authorized by the user on 2026-12-08. Both schemas were verified with 39 mapped tables; their data is still different.
- New public tables: `LearningSettings` (OwnerId PK, daily goal/new-card limit/timezone/version), `NotebookEntry` (unique OwnerId+Key, source snapshot, Learning/Known), `PersonalReading` (unique OwnerId+ArticleId, bookmark, anchor, revision, current/max progress, cycle), `SrsState` (unique OwnerId+CardId, stage/due/paused/version), `SrsReview` (operation UUID PK, immutable card/grade/schedule/local-date snapshot), `QuizSession` (owner, question/answer snapshots in jsonb, status/version), `StudyActivity` (unique OwnerId+Key, recorded local date).
- All use the same `JapaneseAIDbContext`, configured through `Context/LearningModel.cs`; no additional context. API feature controllers → BLL `I*Service`/`*Service` → DAL `I*Repository`/`*Repository`; the former Learning aggregate has been removed. Owner always comes from claims.
- PostgreSQL mutations serialize per owner with a transaction advisory lock. SRS submission also locks the card row against concurrent edits/deletes. Version checks remain required. Operation IDs make retries idempotent; do not regenerate on retry.
- Historical review/activity snapshots survive deletion of source cards/notebook items. Do not infer Known from Quiz/SRS, and do not mark Reading complete from scroll percentage.
- Dashboard is the default authenticated home; explicit safe return URLs remain supported. First Dashboard visit initializes untouched settings from browser timezone; fallback Asia/Ho_Chi_Minh. Recorded local dates never change retroactively.
- UI decisions: `context/Learning_UX.md`; usage, verification and rollout: `context/PersonalLearning.md`. Reviewed SQL: `context/PersonalLearning.sql` (migration applied to main). Pre-migration backup: `data/database-backups/20261208T151142Z/` (ignored local custom-format dumps for main/test). Existing worker/write/auth guards remain unchanged.
- Backend tests can use `tools/test.ps1 -Category All -IncludePersistence -Configuration Release` while Visual Studio holds Debug assemblies. Never stop the user's API merely to build.


## Vocabulary JLPT-only worker

- Implemented command `--vocabulary-jlpt`; operator entry points `tools/run-vocabulary-jlpt.cmd` and `tools/watch-vocabulary-jlpt.cmd`. Read `context/Vocabulary_JLPT_Worker.md` before use.
- Gemini configuration: ignored `JapaneseAI.Api/appsettings.json` -> `Gemini:ApiKey` / `Gemini:Model`, via `WorkerConfiguration`. Do not use old User Secrets/Windows registry resume wrappers for this job.
- Only rows with null/0 JLPT are selected; conditional transactional updates preserve nonmissing levels and all meanings/readings. DAL `VocabularyJlptRepository`, BLL `VocabularyJlptPolicy`, Worker `VocabularyJlptCommand`; no new context/schema.
- Default 200 words/request, configurable 1–500, continuous until done, with bounded invalid-response splitting and quota stop/resume. Apply makes a local backup first. Pending receipts/progress/journal/heartbeats are under ignored `data/vocabulary-jlpt/`; isolated build under ignored `context/jlpt-worker/`.
- Existing AITranslationRecords audit uses EntityType VocabularyJlpt / TargetLanguage jlpt and marks levels as estimated. No autoapprove or review-write flags are enabled.
- User requested scripts to run themselves: coding agent has performed inventory/read-only probes and test-DB fixtures only, not started a paid Gemini run. Main-DB write permission does not imply automatic permission to start AI workers.


## Web API layer refactor — 2026-12-09

- Completed split into Dashboard, LearningSettings, Notebook, PersonalReading, Srs and Quiz controllers/services/repositories. Use interface injection, conventional constructors and private readonly `_service`/`_repository` fields; do not reintroduce primary constructors for these web-facing dependencies.
- Removed production LearningService/LearningRepository/LearningData and callback queries. Request/response DTOs live in BLL/DTOs/Learning; services must not return Task<object> or serialize DAL entities directly.
- IStudyUnitOfWork/StudyUnitOfWork owns EF transaction/save/rollback and per-owner locking. SrsRepository owns card row locking; service methods retain business rules and version checks. IStudyActivityRepository and IStudyDictionaryRepository serve cross-feature needs without loading all private data.
- The test-only LearningTestClient composes feature services and is not an application service. Reference context/Backend_Layer_Refactor.md for final architecture. No schema migration was required; workers/importers are outside this refactor.

- Refactor verification milestone: 366 backend tests (including test-DB persistence) and 129 frontend tests pass; model snapshot unchanged, no migration. Re-run relevant checks after future changes.


## Tatoeba bilingual examples — 2026-12-09

- ExampleTranslations uses Text and Language (`vie` / `eng`); BilingualTatoebaExamples renames VietnameseText without deleting existing data. Keep the unique sentence/translation Tatoeba ID pair. No rollback after English import without exporting/handling English rows first (legacy schema has no language).
- ExampleSentenceService returns separate VietnameseTranslations and EnglishTranslations arrays. Shared ExampleSentences on Vocabulary/Kanji detail renders one nonempty translation in header language, with fallback to the other language; keep furigana, highlight and Tatoeba attribution.
- `--import-tatoeba-english <directory>` enriches existing Japanese sentences only, using official eng_sentences.tsv and directional eng-jpn_links.tsv, in batches of 500; reruns update English text and skip duplicates. Never infer translations via indirect links. See context/Tatoeba_English.md. Downloaded data/manifests/logs/backups stay ignored.


## Writing practice — 2026-12-09

- Scripts pages have Learn / Writing modes (`?practice=1`, optional `symbol` for resume). Both authenticated users and guests can visit `/scripts/:script`. Only the existing read-only GETs `/api/scripts/kana/{script}`, `/api/scripts/audio/{id}` and the Kanji-study list are public; other private endpoints retain authorization and writes retain CSRF.
- `WritingPracticeController → IWritingPracticeService/WritingPracticeService → IWritingPracticeRepository/WritingPracticeRepository`; constructor DI in Program. One shared JapaneseAIDbContext, migration `WritingPractice`, new public `WritingAttempt` table: unique OwnerId+OperationId, index OwnerId+Script+CompletedAt. No drawing coordinates or images stored.
- Authenticated completion calls `POST /api/me/writing-practice/attempts`; `GET .../progress?script=...` is owner-scoped. Retry IDs are idempotent and conflicting payload reuse returns 409. StudyUnitOfWork wraps attempt and Writing activity atomically; activity counts toward streak, not SRS reviews. Geometry checking runs locally and is not a trusted achievement/ranking score.
- Kana models use the first physical median per stroke (extra AnimCJK segments are clipping variants), Kanji uses viewBox plus composed ancestor transforms. Pointer traces are normalized and filtered for jitter while retaining deliberate backtracking. No AI or new AI worker involved.
- Main/test schemas verified at 40 tables. Backup before main migration: `data/database-backups/20261208T201558Z/` (UTC directory timestamp). Details, endpoints, thresholds, tests and usage: `context/Writing_Practice.md`.
- Verification: 377 backend tests (including PostgreSQL persistence), 142 frontend tests; API/frontend builds pass. Browser mouse/touch emulation across 3 scripts at 1440/390px, actual Kana medians and 日 KanjiVG fixture; 419 Kana stroke jitter probes passed. Physical-device usability still needs hands-on testing.


## Action UI — 2026-12-09

- Reuse `japaneseai-web/src/components/ActionButton.tsx` (ActionButton/ActionLink), ActionIcon.tsx and ActionButton.css for labeled actions. Keep icons explicitly selected by action, aria-hidden, with text labels. Do not add icons to every quiz answer, JLPT filter or character tile. Keep existing icon-only controls accessible.
- Shared buttons preserve native submit type and forward handlers/ref/ARIA; use type="button" for form actions that must not submit. pending exposes aria-busy and prevents duplicate clicks. Existing tokens/palette/font stay authoritative.
- Writing board cursor asset is `/cursors/writing-brush.svg`, hotspot 2 30; data-writing-enabled=false restores default cursor. Do not alter pointer geometry to implement the cursor.
- context/Action_UI_Refresh.md records UX decisions, 145 passing frontend tests and browser checks across main routes plus writing save states. No API/schema/DB changes in this UI refresh.


## Admin MVP — 2026-12-09

- `/admin` has a dedicated layout: overview, users, existing Kanji review, AI & Usage UI preview. Admin login defaults to /admin; ordinary users default to Dashboard; safe internal returnUrl takes precedence. Admin frontend code is lazy loaded separately.
- AdminUsersController → IAdminUserService/AdminUserService → IAdminUserRepository/AdminUserRepository + Identity. List/search/page/details, rename display name, disable/enable ordinary users only. No deletion, email/password/role editing, no disabling self or any Admin account. Writes require Admin + CSRF and a concurrency Version.
- ApplicationUser.IsDisabled is persistent admin suspension, independent of temporary lockout. CheckPasswordAsync rejects disabled users; cookie validation calls service to reject disabled users or mismatching security stamps on every request. Password reset must not clear IsDisabled.
- Migration `20261209101419_AdminAccountStatus` added auth.AspNetUsers.IsDisabled, default false, to both main/test. Still 40 mapped tables. Backup before main migration: `data/database-backups/20261209T102520Z/`. Existing accounts remain enabled; no main-account seed was performed in this task.
- AdminBootstrap in ignored API appsettings: Enabled, Email, DisplayName, Password. Disabled by default; owner fills credentials and enables it to create an email-confirmed Admin once through Identity. Subsequent starts do not change password/name; collision with a normal user fails without promotion. No credentials in Git/logs/chat. User explicitly authorized this configuration-driven administrator setup; do not invent a password or silently enable it.
- AI page is disconnected UI only: no model config writes, worker startup, key exposure or invented usage data. Kanji review keeps Development/loopback/test-write guards unchanged.
- See context/Admin_MVP.md for contracts/configuration/test results. AuthFactory explicitly disables main-config bootstrap when testing; tests use isolated credentials and test database only.


## Password policy — 2026-12-09

- User requested minimum 8 characters only. Identity password creation/reset/bootstrap must not require uppercase, lowercase, digit or special character. Max length remains 128. Login still validates the stored password, not merely its length; existing passwords/hashes are unchanged. Keep lockout, cookie, CSRF and Admin bootstrap create-once behavior.


## Translation queue visibility / Kana selection — 2026-12-09

- Sidebar AI translations at `/admin/kanji-reviews` lists Completed/PendingReview vie audits of Kanji and VocabularySense, including NotReviewed. VocabularySense EntityId is a sense ID. Main read-only inventory: 10,384 Kanji and 253,984 senses. Do not confuse translation completion with AI quality evidence or autoapprove these rows.
- New read-only Admin TranslationQueue controller/service/repository, cursor paging, snapshot/current meanings detail. Never include VocabularyJlpt audits; the user's JLPT worker may still be running. No worker/code/config restart or status writes were authorized/performed in this task.
- Original Kanji quality UI moved to `/admin/kanji-quality-reviews`; original `/api/admin/kanji-reviews` API and local/test/evidence write guards remain unchanged. This does not authorize main-DB human-review writes.
- Kana default selection is empty (explicit resume symbol is supported); tile click only selects, separate speaker plays. No audio spinner when selecting. Group change clears selection. Preserve this behavior when changing Scripts UI.
- context/Translation_Queue_Visibility.md: root cause, contracts, read-only main-data probe and verification. No schema change; 382 backend and 154 frontend tests passed.


## AI Dokkai — 2026-12-09

- Controller -> DokkaiService -> DokkaiRepository, same JapaneseAIDbContext. Seven new tables, unified Dokkai migration; model now 47 tables. See context/Dokkai.md and context/Dokkai_UX.md.
- Gemini key is separate DokkaiAi:ApiKey, allowed models DokkaiAi:AllowedModels; do not change Gemini worker config. Admin /admin/ai now shows live Dokkai settings/jobs/reports/usage.
- User quota is successful jobs per Vietnam server day (default 3), not user/browser timezone. DB reservations, leases and global dispatch lock protect multi-instance concurrency. No provider calls under transaction.
- Article IDs are immutable content versions; attempts pin article ID. Pre-submit DTOs redact answer keys and explanations. Never return full ContentJson to a learning client before submission.
- No live provider call or worker restart is part of automated verification.

Admin generation exemption update: Admin bypasses daily quota AND the per-account single-active-job restriction. Ordinary users keep both restrictions. Shared queue capacity, dispatch concurrency/RPM and provider quota still apply; do not disable these global safeguards.

Generation popup update: animated local SVG kitten; success stays until manually closed; user remaining quota/Admin infinity. Closing a loading popup explicitly cancels its job (including Running), releases app quota and invalidates the worker lease. The worker polls cancellation and aborts the provider request; provider tokens already spent cannot be refunded. Completion/cancel serialize under the DB lock: cancellation after a committed success shows success instead of claiming a refund. Closing the browser tab itself still follows the existing durable-job behavior.
