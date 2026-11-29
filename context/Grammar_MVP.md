# Grammar MVP — JapaneseAI

## Trạng thái

- Đã sửa migration, tạo schema riêng và import vào **japanese_ai_test_db**.
- N5: 136 bài / 544 ví dụ; N4: 124 / 494; N3: 132 / 528; N2: 191 / 764; N1: 245 / 980.
- Tổng: **828 bài, 3.310 ví dụ**. Import lại bỏ qua 828 bài, không nhân bản ví dụ.
- Không migrate/import vào `japanese_ai_db`. Không dừng, khởi động lại hoặc sửa cấu hình worker Vocabulary.
- API User Secrets đã có `ConnectionStrings:GrammarConnection` trỏ DB test. `DefaultConnection` giữ nguyên.

## Mở và thử

1. Khởi động lại **API** trong Visual Studio để nạp controller mới. Nếu API đang chạy thì Stop Debugging trước, sau đó F5; không mở thêm instance cùng cổng 7161. Không dừng worker Vocabulary.
2. Frontend: mở terminal tại `japaneseai-web`, chạy `npm run dev` nếu chưa chạy.
3. Vào `/grammars` hoặc chọn Grammars ở sidebar.
4. Chọn N5–N1, nhập mẫu tiếng Nhật, romaji trong tiêu đề hoặc nghĩa tiếng Anh, nhấn Tìm kiếm. Mỗi trang tối đa 20 bài.
5. Chọn bài để xem cấu trúc, giải thích, ví dụ Nhật/Anh; nút Hiện romaji bật phiên âm. Quay lại giữ bộ lọc và trang.

Nội dung nguồn bằng tiếng Anh; không gọi Gemini và không dịch Việt trong module này. Tìm kiếm áp dụng cho tiêu đề, giải thích ngắn và cấu trúc; chưa tìm trong ví dụ.

## Nguyên nhân migration và cách sửa

Migration ban đầu `AddGrammarTables` chứa cả các bảng cũ. DB test đã có các bảng này nhưng lịch sử migration cũ trống, nên không thể dùng migration đó để cập nhật trực tiếp.

- Bản lỗi được chuyển vào `context/grammar-migration-backup/*.txt` để đối chiếu, không còn compile.
- `GrammarDbContext` quản lý **GrammarPoints, GrammarExamples, GrammarImportRuns**.
- Migration ở `JapaneseAI.DAL/Migrations/Grammar`, lịch sử riêng `__GrammarMigrationsHistory`.
- `JapaneseAIDbContext` và snapshot cũ không chứa entity Grammar.
- Tool EF cục bộ cố định **10.0.14**, khớp package của dự án. Không dùng global EF 11 cho thao tác này.
- Không dùng EnsureCreated, không xóa DB, không sửa lịch sử cũ để giả lập migration đã chạy.

## Lệnh từ thư mục gốc repo

```powershell
# Chỉ kiểm tra nguồn; không cần connection và không ghi DB
powershell -NoProfile -File tools/grammar.ps1 -Action Validate

# Các lệnh sau chỉ dùng DB test, factory sẽ từ chối DB khác
powershell -NoProfile -File tools/grammar.ps1 -Action Migrate
powershell -NoProfile -File tools/grammar.ps1 -Action Import
powershell -NoProfile -File tools/grammar.ps1 -Action Test
```

Migrate và Import đã chạy xong, không cần chạy lại để xem web. Script lấy connection từ `GRAMMAR_TEST_CONNECTION` nếu có, nếu không dùng API User Secrets `GrammarConnection`; không in mật khẩu và không fallback sang DB chính.

## API chỉ đọc

- `GET /api/grammars/levels`
- `GET /api/grammars?level=5&q=&page=1&pageSize=20`
- `GET /api/grammars/{id}`

Level: 1–5; page: 1–100000; pageSize: 1–50; q tối đa 100 ký tự. Sai tham số trả 400, không có bài trả 404. Không có endpoint import/update trên web.

## SQL kiểm tra — kết nối japanese_ai_test_db

```sql
SELECT current_database();
SELECT * FROM "__GrammarMigrationsHistory";
SELECT "JlptLevel", count(*) AS points
FROM "GrammarPoints" GROUP BY "JlptLevel" ORDER BY "JlptLevel" DESC;
SELECT count(*) AS examples FROM "GrammarExamples";
SELECT g."Id", g."Title", g."JlptLevel", g."ShortExplanation",
       g."Formation", e."Japanese", e."Romaji", e."EnglishTranslation"
FROM "GrammarPoints" g
LEFT JOIN "GrammarExamples" e ON e."GrammarPointId" = g."Id"
ORDER BY g."JlptLevel" DESC, g."SortOrder", e."SortOrder"
LIMIT 100;
SELECT * FROM "GrammarImportRuns" ORDER BY "Id" DESC LIMIT 10;
```

## Nguồn và import

- Nội dung: https://github.com/tristcoil/hanabira.org-japanese-content — Hanabira, https://hanabira.org.
- Giấy phép nội dung: **CC BY 4.0**, https://creativecommons.org/licenses/by/4.0/ . Attribution hiển thị ở danh sách và chi tiết.
- JSON gốc: `data/hanabira/grammar/grammar_ja_N{1..5}_full_alphabetical_0001.json`; không sửa nội dung nguồn.
- SHA256 toàn snapshot: `22539090299D44B3A5E58430E931C6ABCDFC0A0605EC45D62A926CCBF0F63F7B`.
- Import lưu hash từng file trong manifest audit; transaction Serializable; unique SourceKey theo file và vị trí bản ghi.
- Tiêu đề không unique: N3 có 3 bản ghi `～ように (〜you ni)` khác nội dung. Giữ cả 3.
- Cùng snapshot: skip những SourceKey đã tồn tại, không ghi đè chỉnh sửa. Khác revision: từ chối để yêu cầu đối chiếu nguồn trước.

## Kiến trúc và kiểm tra

- DAL: `GrammarDbContext`, entities Grammar*, `GrammarRepository`.
- BLL: `IGrammarService`, `GrammarService`, DTOs/Grammar.
- API: `GrammarController`; cấu hình riêng GrammarConnection.
- Console: `JapaneseAI.GrammarImporter`; mặc định dry-run, ghi phải có `--apply`, chỉ chấp nhận DB test.
- Web: `src/pages/GrammarPages.tsx`, CSS và `src/api/grammarApi.ts`; `/grammars`, `/grammars/:id`.
- Tests: `JapaneseAI.Grammar.Tests` và `japaneseai-web/tests/grammar.test.tsx`.
- Build API/frontend thành công. Backend 7 test qua, gồm test PostgreSQL thực tế. Frontend 39 test qua.
- Đã xem UI desktop 1440px/mobile 390px: danh sách và chi tiết không tràn ngang.
- Lint toàn frontend còn 7 lỗi sẵn có ở các file Search/Kanji/request-cache; file Grammar mới không có lỗi lint. API build còn warning nullable sẵn có ở KanjiHumanReviewAuditValidator.

## Tiếp theo

Sau khi test web ổn và worker hoàn tất, có thể lên kế hoạch migrate/import Grammar vào DB chính. Cần bổ sung cách cấp connection đích cho importer có giới hạn, kiểm tra migration chỉ tác động 3 bảng Grammar, backup và xác minh số lượng. Hiện importer chủ động chặn DB chính.

Chưa có tiến độ học, đánh dấu bài, quiz hoặc bản dịch Việt. Không thêm các phần này vào scope MVP hiện tại. Không commit/push hoặc bật autoapprove; không đụng worker đang chạy.
