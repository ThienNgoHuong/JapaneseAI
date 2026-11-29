# JapaneseAI — Bàn giao coding agent R14

**Ngày đối chiếu** 14/11/2026 
**Repo** `E:\PROJECTS\JapaneseAI` · nhánh `main` · Git HEAD quan sát được `74b72cc` 
**Bắt đầu từ** R14.15 — xác minh luồng `SaveAsync`, thiết kế xác thực nguồn gốc AI Review tại điểm ghi và kiểm thử concurrency C# trên PostgreSQL test.

## 1. Phạm vi và quy tắc an toàn

- **Không ghi lên `japanese_ai_db` trong đợt R14.15.** Mọi truy vấn đối chiếu database chính phải dùng phiên PostgreSQL read-only. Xác minh tên DB thực tế và `SHOW transaction_read_only` trước khi đọc dữ liệu. Không chạy migration apply, restore, seed, reset, replay hay sửa audit trên database chính.
- **Giữ các cờ `ENABLE_DB_WRITE`, `ENABLE_BATCH_SAVE`, `ENABLE_AI_REVIEW_WRITE` tắt.** Không thay đổi cấu hình, cờ hoặc code để vượt fail-closed. Không đổi `IsTrustedProvenanceCommitEnabled()` thành `true`, không thay lớp xác thực bằng biến môi trường và không nối nhánh ghi của saver vào luồng thường khi chưa được chủ dự án cho phép.
- **Không thực hiện `COMMIT` ghi dữ liệu, kể cả trên DB test, khi chưa được cho phép rõ đích và phạm vi.** Chuẩn bị harness và test trước. Khi có phép chạy ghi test, buộc đích `japanese_ai_test_db` tại runtime, dùng fixture cô lập, dùng kết nối riêng cho từng tác vụ và dọn đúng fixture được phép. `SELECT ... FOR UPDATE` cần phiên có khả năng khóa dòng, nên chạy harness đó trên test DB theo phạm vi đã được duyệt. Dùng truy vấn `SELECT` thông thường cho lượt xác minh read-only.
- **Không auto-approve Human Review.** AI `Approved` là giá trị của `AIQualityStatus`. Quyết định người duyệt là dữ liệu nghiệp vụ riêng và chỉ đi qua workflow với quyết định do người được phép thực hiện. Luồng AI phải giữ nguyên `ReviewStatus` và `KanjiMeanings`. Không dùng JSON báo cáo, kết quả mô phỏng hoặc dữ liệu AI để dựng quyết định người duyệt.
- **Không gọi Gemini thật trong lượt xác minh R14.15 ban đầu.** Unit test dùng HTTP giả; code đường chạy Worker mặc định có thể gọi Gemini. Không in token, mật khẩu, API key hay connection string. Kiểm tra cấu hình bằng tên đích và cờ đã rút gọn.
- **Không Git commit, push, bật tự phê duyệt công cụ hay thay quyền** khi chưa được yêu cầu rõ ràng. Giữ thay đổi hiện có của người dùng. Chạy `git status --short --branch` và xem diff trong repo khi có quyền thích hợp. Phiên bàn giao đọc được HEAD và nhánh, nhưng lệnh status chưa trả trạng thái working tree.
- Repo gốc và thư mục `sources/` của bản mirror được dùng để tra cứu cho tài liệu này.

## 2. Tiến độ và bằng chứng R14.1–R14.14

Các mục có nhãn được đối chiếu với mã nguồn, trích đoạn chat hoặc lịch sử **lệnh**. Lịch sử lệnh có thể chứa cả nhánh in PASS và FAIL. Kết quả chạy từng mốc chỉ được công nhận khi có đầu ra tương ứng. Những nhãn thiếu lịch sử gốc được ghi rõ để agent tránh khôi phục sai thứ tự.

| Mốc | Tiến độ có căn cứ |
| --- | --- |
| **R14.1** | Có lệnh build solution in kết quả theo nhãn `R14.1 BUILD`. Repo hiện có các thành phần Human Review dry-run và DB workflow. Log build tại mốc này chưa có. |
| **R14.2** | Chưa xác minh nội dung đúng nhãn. Các thành phần liên quan còn hiện diện gồm `KanjiHumanReviewDatabaseWorkflow` và suite EF InMemory có tám test về quyết định, report, audit và nguồn hiện hành. |
| **R14.3** | Có lần build riêng và đã xác minh entry point `--verify-human-review-readonly` trong `Program.cs`. Chặn cờ ghi đang là `YES`, ép PostgreSQL read-only, in kết quả với nhãn `R14.3 RESULT` rồi thoát. |
| **R14.4** | Lịch sử lệnh có lần gọi verifier read-only và kiểm tra exit code. Kịch bản database chính kiểm tra ID 1 và 6, kỳ vọng hai lần từ chối vì thiếu AI Review đã persist đủ điều kiện. Snapshot khớp dữ liệu đầu vào của kịch bản. Kết quả chạy lịch sử chưa có. |
| **R14.5** | Chưa xác minh nội dung đúng nhãn. Có dấu vết lệnh liệt kê EF migrations sau lượt verifier. Snapshot có hai migration phần audit và AI Review. |
| **R14.6** | Chưa xác minh nội dung đúng nhãn. Repo có hai archive PostgreSQL và có thể đọc danh mục của cả hai. |
| **R14.7** | Chưa xác minh nội dung đúng nhãn. Lịch sử lệnh cho thấy bước chuẩn bị connection test và kiểm tra target. |
| **R14.8** | Có lệnh đọc tên DB từ `ConnectionStrings__DefaultConnection`, đặt bản cấu hình phiên làm việc sang `japanese_ai_test_db`, xác minh đích rồi mới tiếp tục. Đây là bằng chứng về quy trình kiểm tra target. |
| **R14.9** | Chưa xác minh nội dung đúng nhãn. Lệnh `pg_restore --list` nằm giữa phần kiểm tra target R14.8 và R14.10. Đã đọc lại archive để phân biệt bản chứa data và bản schema-only. |
| **R14.10** | Có lệnh kiểm tra target và cấu hình kết nối test, build Worker, chạy verifier read-only và kiểm tra exit code. Code kỳ vọng ID 1 và kết quả 1/1 với lý do thiếu AI Review đã persist đủ điều kiện. Chưa có output lịch sử để xác nhận PASS hay trạng thái test DB hiện tại. |
| **R14.11** | Chưa xác minh nội dung đúng nhãn từ lịch sử hiện có. |
| **R14.12** | Chưa xác minh nội dung đúng nhãn từ lịch sử hiện có. |
| **R14.13** | Chưa xác minh nội dung đúng nhãn hoặc transcript concurrency SQL. Handoff trong chat đi tiếp đến kiểm tra source tại R14.14, rồi yêu cầu kiểm thử concurrency ở tầng C#. |
| **R14.14** | Đã đối chiếu code thật và trích đoạn chat. `FOR UPDATE`, transaction `Serializable`, các guard audit và source freshness, rollback và xóa tracking đều có trong source. `CommitReviewUpdateAsync` có code ghi nhưng fail-closed. Chưa có automatic retry hoặc bằng chứng kiểm thử concurrency qua C# trên PostgreSQL. |

## 3. Kết quả kiểm thử và cách chạy lại

| Kiểm tra | Kết quả |
| --- | --- |
| Build từ bản sao source hiện tại của DAL, TranslationWorker và TranslationWorker.Tests | **Thành công, 0 lỗi, 2 cảnh báo.** `CS0162` tại `KanjiQualityReviewSaver.cs:60` do code sau `return false`. `CS8602` tại `KanjiHumanReviewAuditValidator.cs:62` do khả năng dereference null. |
| xUnit trên DLL vừa build, chạy trong cùng tiến trình bằng xUnit framework | **208 ca đạt, 0 fail, 0 skip, 0 lỗi runner.** DLL có sẵn trước đó cũng cho kết quả 208/208. |
| Chạy thường `dotnet test --no-build --no-restore` | VSTest hủy vì không kết nối được testhost sau 90 giây. Dùng lượt chạy xUnit cùng tiến trình ở trên để xác nhận kết quả từ build mới. |
| PostgreSQL live | Phiên này bị từ chối kết nối TCP cục bộ. Chưa tái xác minh database chính hoặc test DB live. |
| R14.14 review mã nguồn | Đạt ở phạm vi đọc source đối với row lock, isolation, guard, dry-run rollback và fail-closed. Chưa có kết quả concurrency C# hoặc commit thử. |

Các nhóm test sẵn có trong `JapaneseAI.TranslationWorker.Tests/` gồm `KanjiAIReviewFailClosedTests`, `KanjiAIReviewAuditEligibilityTests`, `KanjiAIReviewEvidenceTests`, `KanjiReviewSourceFreshnessTests`, các test payload, report và coverage, `KanjiGeminiHttpPipelineTests`, `KanjiGeminiReviewReceiptTests`, `KanjiReviewProvenanceTests`, `KanjiTrustedReviewIntegrityTests`, `KanjiValidatedReviewPipelineTests` và các test Human Review. Human Review DB workflow dùng EF Core InMemory. Các test HTTP Gemini dùng `HttpMessageHandler` giả. Hai cơ chế này không kiểm thử khóa dòng hay SQLSTATE của PostgreSQL.

Chạy từ repo gốc trong môi trường được cấp quyền build. Lệnh này chạy test project, không khởi động Worker:

```powershell
Set-Location 'E:\PROJECTS\JapaneseAI'
dotnet test '.\JapaneseAI.TranslationWorker.Tests\JapaneseAI.TranslationWorker.Tests.csproj'
```

## 4. Kiến trúc và đường dẫn

Các đường dẫn dưới đây tính từ `E:\PROJECTS\JapaneseAI`.

| Đường dẫn | Vai trò |
| --- | --- |
| `JapaneseAI.slnx` | Solution .NET 10 gồm Api, BLL, DAL, TranslationWorker, TranslationWorker.Tests. |
| `JapaneseAI.Api/Program.cs`, `JapaneseAI.Api/Controllers/` | ASP.NET Core, cấu hình DI và PostgreSQL. Controller hiện có cho Kanji, từ vựng, ví dụ. Chưa thấy endpoint quản trị cho workflow R14. |
| `JapaneseAI.BLL/Services/`, `JapaneseAI.DAL/Repositories/` | Nghiệp vụ từ điển và truy cập dữ liệu của API. |
| `japaneseai-web/` | React, TypeScript, Vite và Vitest. Chưa thấy UI quản trị Human Review của R14. |
| `JapaneseAI.DAL/Context/JapaneseAIDbContext.cs`, `JapaneseAI.DAL/Entities/AITranslationRecord.cs` | EF Core/Npgsql, entity audit và mapping. Index unique trên `(EntityType, EntityId, TargetLanguage)`. |
| `JapaneseAI.DAL/Migrations/` | `20261113130728_AddAITranslationRecords` và `20261113150504_AddAIQualityReviewFields`. |
| `JapaneseAI.TranslationWorker/Program.cs`, `Data/JapaneseAIDbContextFactory.cs` dưới Worker | Entry point CLI, verifier và các nhánh thử nghiệm. Factory EF đọc `ConnectionStrings__DefaultConnection`. |
| `JapaneseAI.TranslationWorker/Services/KanjiTranslationSaver.cs` | Luồng lưu bản dịch Kanji tiếng Việt và audit dịch. Đây là đường ghi riêng với AI Review. |
| `JapaneseAI.TranslationWorker/Services/KanjiTranslationReviewer.cs` | Pipeline Gemini và các API `ReviewWithProvenanceAsync`, `ReviewWithReceiptAsync`, `ReviewValidatedAsync`. |
| `JapaneseAI.TranslationWorker/Models/KanjiGeminiReviewReceipt.cs`, `Models/KanjiAIReviewProvenance.cs`, `Models/KanjiTrustedReviewResult.cs` dưới Worker | Receipt, metadata nguồn gốc và kết quả review. |
| `JapaneseAI.TranslationWorker/Services/KanjiGeminiReviewReceiptValidator.cs`, `KanjiAIReviewProvenanceValidator.cs`, `KanjiTrustedReviewIntegrityValidator.cs` dưới cùng thư mục | Kiểm tra input hash, review hash, provenance và tính nhất quán nội dung. Receipt nội bộ ràng buộc kết quả với đầu vào. Code reviewer ghi rõ receipt chưa xác thực danh tính Google bằng chữ ký mật mã. |
| `JapaneseAI.TranslationWorker/Services/KanjiQualityReviewSaver.cs` | Kiểm tra audit, dry-run payload, transaction rehearsal và nhánh commit bị khóa. |
| `JapaneseAI.TranslationWorker/Services/KanjiHumanReviewDatabaseWorkflow.cs`, `KanjiHumanReviewWorkflow.cs`, `KanjiHumanReviewDryRunService.cs`, `KanjiHumanReviewPostgresVerificationRunner.cs` dưới cùng thư mục | Kiểm tra quyết định và report, đọc snapshot DB bằng `AsNoTracking`, đối chiếu audit/nghĩa hiện hành và chỉ trả dry-run. Runner PostgreSQL từ chối khi thiếu AI Review đã persist hoặc cần quyết định của người duyệt. |
| `JapaneseAI.TranslationWorker/Reports/kanji-batch-review.json` | Artifact dry-run có ID 1 và 6, dùng làm tham chiếu luồng report. |
| `R11-5-AuditVerification.sql` | Script `BEGIN TRANSACTION READ ONLY`, truy vấn audit Kanji ID 1 và 6, sau đó rollback. |

Luồng hiện tại: dữ liệu Kanji và nghĩa `eng`/ `vie` → audit dịch `AITranslationRecords` → Gemini reviewer và kiểm tra receipt → kết quả legacy/record/payload → đối chiếu audit và dry-run AI Review. Nhánh Human Review nhận quyết định độc lập, report và audit đã persist đủ điều kiện, rồi đối chiếu với Kanji và nghĩa sống trước khi trả preview. Một report dry-run tự nó không tạo điều kiện duyệt.

## 5. Database chính, database test và snapshot

| Database | Quan sát được |
| --- | --- |
| **`japanese_ai_db`** | Tên xác nhận từ cấu hình cục bộ của API. Trong archive data, có **2 audit Kanji/vie**. Audit `Id=2` cho `EntityId=1` (亜), audit `Id=1` cho `EntityId=6` (愛). Cả hai `Status=Completed`, `ReviewStatus=PendingReview`, `AIQualityStatus=NotReviewed`. Cả `AIReviewJson`, `AIReviewedAt`, `AIReviewSourceHash` đều NULL. Archive có cả hai migration audit. Đây là snapshot file ngày 14/11/2026 14:37, chưa xác minh trạng thái live. |
| **`japanese_ai_test_db`** | Đích test được mã hóa trong verifier và được kiểm tra trong lệnh R14.8/R14.10. Fixture verifier kỳ vọng Kanji ID 1 có audit nhưng chưa có AI Review đủ điều kiện. Chưa xác minh live số dòng, migration đã áp dụng hoặc dữ liệu restore/seed thực tế. |
| **`japanese_ai_schema.backup`** | Dù tên có chữ `schema`, archive này có các mục `TABLE DATA`, gồm `AITranslationRecords`, `Kanjis`, `KanjiMeanings` và `__EFMigrationsHistory`. |
| **`japanese_ai_schema_only.backup`** | Archive schema có bảng, sequence, constraint và index audit. Đọc danh mục bằng `pg_restore --list` mà không restore. |

Verifier trong `Program.cs:10–139` chạy trước đoạn lấy Gemini API key. Nó ép `Options = "-c default_transaction_read_only=on"`. Với test DB, kỳ vọng `1/1` cho ID 1. Với mọi tên DB khác, code chọn ID 1 và 6, kỳ vọng `2/2`, nên cần xác minh đích trước khi gọi. Một ca đạt khi `DryRunRejected`, `IsAccepted=false`, `DatabaseWritten=false` và có lý do `Audit has no persisted eligible AI review.`. Cuối lượt chương trình in `Gemini calls: 0`, `Database writes requested: 0` và trạng thái read-only.

Dùng connection string read-only được cấp cho đúng đích. Với snapshot đã áp dụng schema, dùng script R11.5 hoặc lệnh sau để xác minh workflow. Chạy từ repo sau khi kiểm tra tên DB, tắt cờ ghi và build Worker:

```powershell
dotnet run --no-build --project '.\JapaneseAI.TranslationWorker\JapaneseAI.TranslationWorker.csproj' -- --verify-human-review-readonly
```

## 6. KanjiQualityReviewSaver — hành vi đã xác minh

File `JapaneseAI.TranslationWorker/Services/KanjiQualityReviewSaver.cs`. Số dòng theo working copy đã đọc.

| Vị trí | Hành vi thực tế |
| --- | --- |
| `SaveAsync`, 20–124 | Xác thực payload và ID, tính hash. Với `dryRun=true` in log rồi trả `true`, không truy cập DB. Với `dryRun=false` luôn trả `false` tại dòng 57. Có lời gọi `CommitReviewUpdateAsync` tại 118 sau `return false`, nên lời gọi không thể chạy. `SaveAsync` hiện không gọi Prepare. |
| `CheckAuditAsync`, 125–252 | Preflight read-only với `AsNoTracking`. Kiểm tra định danh, trạng thái audit, JSON bản dịch và dữ liệu sống. Có thể dùng trước dry-run. Kiểm tra này không lấy row lock. |
| `FindAuditForUpdateAsync`, 255–396 | Khóa đúng hàng `Kanji/<id>/vie`. Sau khi lấy lock, yêu cầu `Completed` / `NotReviewed` / `PendingReview`, so khớp `TranslationJson`, đọc literal và nghĩa `eng` theo ID, so sánh hash `Ordinal`, đọc lại nghĩa `vie` và gọi freshness validator. |
| `PrepareReviewUpdateAsync`, 400–447 | Mở `Serializable`, gọi Find, gán bốn trường AI lên entity đang track, rollback cả khi tìm thấy lẫn không tìm thấy audit đủ điều kiện. Không gọi `SaveChangesAsync`. `finally` luôn clear tracking. |
| `TestReviewTransactionAsync`, 451–469 | Kiểm tra input rồi gọi Prepare. Đây là entry point cho rehearsal có khóa dòng và rollback. |
| `CommitReviewUpdateAsync`, 473–556 | Gate provenance đứng trước kiểm tra cờ ghi. Sau hai gate mới mở `Serializable`, kiểm tra audit dưới lock, cập nhật bốn trường AI và `UpdatedAt`, gọi save và commit. Không gán `ReviewStatus`. Bắt `PostgresException` trực tiếp cho `40001` và `40P01`, trả `false`, không retry, clear tracking trong `finally`. Nhánh này chưa chạy được qua đường gọi hiện tại. |
| `IsTrustedProvenanceCommitEnabled`, 559–564 | Trả `false` vô điều kiện. Cờ môi trường không thay được lớp chặn này. |

Các đoạn trích nguyên văn nằm ở phụ lục. `Program.cs` dùng `SaveAIReviewWithLimitAsync` với mặc định dry-run. Các lời gọi `dryRun:false` quan sát được thuộc nhánh kiểm thử guard. Nhánh batch đi qua `ReviewValidatedAsync` → `CheckAuditAsync` → `SaveAsync(dryRun:true)`, và có thể gọi rehearsal riêng `TestReviewTransactionAsync`. Tại ranh giới saver, tham số hiện là `KanjiQualityReviewRecord`. Pipeline đã có thành phần kiểm tra receipt, nhưng kết quả legacy trả từ `ReviewValidatedAsync` không mang receipt tới commit.

## 7. R14.15 — các bước giao cho agent

1. **Chốt đường gọi và baseline.** Việc đọc `SaveAsync` dòng 1–244 theo yêu cầu chat đã được đối chiếu. Kiểm tra lại trên working tree giao cho agent. Liệt kê call sites của `SaveAsync`, `SaveAIReviewWithLimitAsync`, `TestReviewTransactionAsync`, `CommitReviewUpdateAsync` và `ReviewValidatedAsync`. Ghi kết quả build/test mới và xác định trường hợp nào dùng payload-only dry-run, preflight hoặc rehearsal.
2. **Thiết kế hợp đồng trusted provenance tại điểm ghi.** Tái sử dụng receipt/validator hiện có. Xác định bên phát hành tin cậy và cách saver xác minh receipt độc lập, gắn với execution ID, Kanji ID/literal, thứ tự nghĩa tiếng Anh và tiếng Việt, model/provider, kết quả review và hash. Xác minh lại dữ liệu sống dưới row lock. Bác receipt thiếu, mô phỏng, sửa input, sửa kết quả, không đúng nguồn hoặc replay sai phạm vi. Hash tự tính lại trên dữ liệu do caller cung cấp không đủ để cấp quyền ghi. Giữ public saver fail-closed cho đến khi có thiết kế được rà soát và lệnh mở ghi riêng.
3. **Thiết kế retry transaction có giới hạn.** Chỉ xem xét `40001` (`serialization_failure`) và `40P01` (`deadlock_detected`), gồm lỗi PostgreSQL trực tiếp và lỗi được EF bọc ở điểm lưu. Mỗi lần thử dùng transaction mới, context mới hoặc tracking được cô lập đúng cách, lấy lại row lock, đọc lại audit và xác minh nguồn/receipt. Có giới hạn lần thử, thời gian chờ và cancellation. Dừng nếu audit đã xử lý, Human Review đổi trạng thái, source đổi, provenance không hợp lệ hoặc lỗi vĩnh viễn. Khi kết quả commit không rõ, đọc lại trạng thái theo định danh/idempotency trước khi cân nhắc chạy lại. Chỉ retry đoạn DB, không gọi lại Gemini hoặc sinh receipt khác trong vòng retry. Kiểm tra riêng cơ chế đếm attempt tại `MAX_AI_REVIEW_WRITES` (mặc định 1, hợp lệ 1–10) và quy tắc quota của từng lần ghi logic.
4. **Chuẩn bị integration test PostgreSQL ở tầng C#.** Kiểm tra tên DB và fixture. Mỗi worker dùng DbContext/kết nối riêng. Đồng bộ điểm tranh chấp bằng signal/barrier với timeout. Chốt cách xác nhận trạng thái cuối từ context mới. Kiểm thử rehearsal/rollback trên test DB trong phạm vi được phép, tách nhóm test commit fixture để chạy sau khi được cấp phép. Log SQLSTATE và số lần thử, không log credential hay payload nhạy cảm.
5. **Báo lại trước khi bật persistence.** Bàn giao diff, build/test count, SQLSTATE thực tế nếu đã chạy, tên DB đã kiểm tra, trạng thái hàng trước/sau, giới hạn retry và những ca còn chờ phép. Giữ đường chạy thường fail-closed.

### Ma trận nghiệm thu R14.15

| Ca | Điều cần chứng minh |
| --- | --- |
| Dry-run, cờ tắt và cờ `YES` | Payload hợp lệ có thể đi qua dry-run. Đường ghi thường trả blocked khi chưa có trusted provenance, kể cả khi biến môi trường là `YES` trong test đã cô lập. |
| Audit không đủ điều kiện | Không có audit, `Status` khác `Completed`, AI đã xử lý, Human Review rời `PendingReview`, hoặc translation JSON lệch → từ chối. |
| Source hoặc receipt stale | Literal/EN/VI khác, kết quả receipt bị sửa hoặc receipt không hợp lệ → từ chối sau khi đọc trạng thái hiện hành. |
| Hai worker cùng hàng | Quan sát row lock và hành vi cạnh tranh qua C#. Với commit fixture đã được phép, tối đa một cập nhật logic, bên còn lại không overwrite; `ReviewStatus` và nghĩa `vie` giữ nguyên. |
| Serialization/deadlock | Tạo xung đột có kiểm soát trong test DB. Xác minh mã SQLSTATE, retry hữu hạn với transaction mới và kiểm tra lại guard, kể cả khi EF bọc lỗi. |
| Lỗi, cancellation, rollback | Không ghi nửa chừng hoặc để entity đã sửa trong tracking. Kiểm tra lại bằng DbContext mới. Hủy không chuyển thành một lần ghi khác. |
| Kết quả commit không rõ | Gắn với idempotency/định danh. Xác định outcome đã lưu trước khi lặp, tránh ghi trùng. |

## 8. Roadmap sau R14.15

1. **AI Review Persistence.** Hoàn tất hợp đồng provenance và kiểm thử PostgreSQL với cờ ghi vẫn tắt. Sau khi được phép riêng, rollout một fixture/canary có quota và log audit. Giữ đúng phạm vi ghi các trường AI và `UpdatedAt`.
2. **Human Review Persistence.** Dựa trên `KanjiHumanReviewDatabaseWorkflow` và preview hiện có. Hỗ trợ quyết định do người được phép xác nhận, actor/audit trail, ràng buộc dữ liệu nguồn còn mới, chống ghi trùng và kiểm thử đồng thời. Tách việc áp dụng nghĩa đã duyệt theo quy tắc nghiệp vụ được xác nhận.
3. **API quản trị.** Danh sách/phân trang hàng chờ, chi tiết audit và evidence, preview và gửi quyết định. Xác thực, phân quyền vai trò, phản hồi lỗi stale/conflict và kiểm thử tích hợp.
4. **Giao diện quản trị.** Hiển thị Kanji, nghĩa EN/VI, nhận xét AI, nguồn evidence, preview quyết định và hành động xác nhận của người duyệt. Thể hiện trạng thái stale hoặc xung đột để reviewer tải lại dữ liệu.
5. **Kiểm chứng end-to-end và phát hành.** Chạy từ audit dịch đến AI Review và Human Review trên test DB đã cô lập. Báo số ca, đo đường ghi, kiểm tra audit trail, phương án rollback và điều kiện mở ghi. Chỉ triển khai ghi theo phép của chủ dự án.

## Phụ lục — trích đoạn code đã đối chiếu

### A. SaveAsync và nhánh commit không thể chạy

Dòng 20–124 của `KanjiQualityReviewSaver.cs`.

```csharp
public async Task<bool> SaveAsync(KanjiQualityReviewRecord review, bool dryRun = true, CancellationToken cancellationToken = default)
{
    ArgumentNullException.ThrowIfNull(review);

    // Validate review status and payload consistency before any save path.
    var validatedPayload =
        KanjiQualityReviewPayloadBuilder.Build(review);

    if (review.KanjiId <= 0)
    {
        throw new ArgumentException(
            "KanjiId must be greater than zero.",
            nameof(review));
    }

    var sourceHash = KanjiReviewHashHelper.Compute(
        review.Kanji,
        review.EnglishMeanings,
        review.VietnameseMeanings);

    if (dryRun)
    {
        Console.WriteLine($"REVIEW DRY-RUN: Kanji {review.KanjiId}, " +
                            $"Status={validatedPayload.Status}, " +
                            $"Hash={validatedPayload.SourceHash}");

        return true;
    }


    // Temporary fail-closed safety gate.
    // Real AI review writes remain disabled until
    // trusted review provenance is implemented and verified.
    Console.WriteLine(
        $"REVIEW WRITE BLOCKED: Kanji {review.KanjiId}. " +
        "Trusted AI review provenance is not implemented.");

    return false;


    var audit = await _dbContext.Set<AITranslationRecord>()
        .AsNoTracking()
        .SingleOrDefaultAsync(
            x => x.EntityType == "Kanji"
                && x.EntityId == review.KanjiId
                && x.TargetLanguage == "vie",
            cancellationToken);

    if (audit is null)
    {
        Console.WriteLine(
            $"REVIEW SKIPPED: Kanji {review.KanjiId} has no audit record.");

        return false;
    }

    if (audit.Status != "Completed")
    {
        Console.WriteLine(
            $"REVIEW SKIPPED: Kanji {review.KanjiId} " +
            $"has status {audit.Status}.");

        return false;
    }

    if (!KanjiTranslationContentComparer.Matches(
            audit.TranslationJson,
            review.VietnameseMeanings))
    {
        Console.WriteLine(
            $"REVIEW SKIPPED: Kanji {review.KanjiId} " +
            "translation content does not match the database.");

        return false;
    }




    Console.WriteLine(
        $"REVIEW CHECK PASSED: Kanji {review.KanjiId}, " +
        $"AuditId={audit.Id}, Hash={sourceHash}");

    var enableAIReviewWrite =
        string.Equals(
            Environment.GetEnvironmentVariable("ENABLE_AI_REVIEW_WRITE"),
            "YES",
            StringComparison.Ordinal);

    if (!enableAIReviewWrite)
    {
        Console.WriteLine(
            $"REVIEW WRITE BLOCKED: Kanji {review.KanjiId}. " +
            "ENABLE_AI_REVIEW_WRITE is not YES.");

        return false;
    }

    return await CommitReviewUpdateAsync(
        review,
        cancellationToken);



}
```

### B. Khóa dòng và kiểm tra audit, nguồn hiện hành

Dòng 255–396 của `KanjiQualityReviewSaver.cs`.

```csharp
private async Task<AITranslationRecord?> FindAuditForUpdateAsync(KanjiQualityReviewRecord review,  CancellationToken cancellationToken)
{

    var audit = await _dbContext.Set<AITranslationRecord>()
        .FromSqlInterpolated($"""
    SELECT *
    FROM "AITranslationRecords"
    WHERE "EntityType" = {"Kanji"}
      AND "EntityId" = {review.KanjiId}
      AND "TargetLanguage" = {"vie"}
    FOR UPDATE
    """)
        .SingleOrDefaultAsync(cancellationToken);


    if (audit is null)
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            "- audit not found.");

        return null;
    }

    if (audit.Status != "Completed")
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            "- translation is not completed.");

        return null;
    }

    if (audit.AIQualityStatus != "NotReviewed")
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            $"- AI quality already processed ({audit.AIQualityStatus}).");

        return null;
    }


    if (audit.ReviewStatus != "PendingReview")
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            $"- human review status is {audit.ReviewStatus}.");

        return null;
    }



    if (!KanjiTranslationContentComparer.Matches(
            audit.TranslationJson,
            review.VietnameseMeanings))
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            "- translation content changed.");

        return null;
    }

    var sourceKanji = await _dbContext.Kanjis
        .AsNoTracking()
        .Where(k => k.Id == review.KanjiId)
        .Select(k => new
        {
            k.Literal,
            EnglishMeanings = k.Meanings
                .Where(m => m.Language == "eng")
                .OrderBy(m => m.Id)
                .Select(m => m.Meaning)
                .ToList()
        })
        .SingleOrDefaultAsync(cancellationToken);

    if (sourceKanji is null ||
        sourceKanji.EnglishMeanings.Count == 0)
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            "- source Kanji or English meanings not found.");

        return null;
    }

    var databaseHash = KanjiReviewHashHelper.Compute(
        sourceKanji.Literal,
        sourceKanji.EnglishMeanings,
        review.VietnameseMeanings);

    var reviewedHash = KanjiReviewHashHelper.Compute(
        review.Kanji,
        review.EnglishMeanings,
        review.VietnameseMeanings);

    if (!string.Equals(
            databaseHash,
            reviewedHash,
            StringComparison.Ordinal))
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            "- source Kanji or English meanings changed.");

        return null;
    }


    // R11.2: Verify live Vietnamese meanings before update.
    // This method runs within the caller's transaction.
    var currentVietnamese = await _dbContext.KanjiMeanings
        .AsNoTracking()
        .Where(m => m.KanjiId == review.KanjiId &&
                    m.Language == "vie")
        .OrderBy(m => m.Id)
        .Select(m => m.Meaning)
        .ToListAsync(cancellationToken);

    var freshnessErrors =
        KanjiReviewSourceFreshnessValidator.Validate(
            review,
            sourceKanji.Literal,
            sourceKanji.EnglishMeanings,
            currentVietnamese);

    if (freshnessErrors.Count > 0)
    {
        Console.WriteLine(
            $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
            "- current source has changed.");

        foreach (var error in freshnessErrors)
            Console.WriteLine($"  {error}");

        return null;
    }
    return audit;
}
```

### C. Rehearsal bằng Serializable, rollback và clear tracking

Dòng 400–469 của `KanjiQualityReviewSaver.cs`.

```csharp
private async Task<bool> PrepareReviewUpdateAsync(
    KanjiQualityReviewRecord review,
    CancellationToken cancellationToken)
{
    try
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        var audit = await FindAuditForUpdateAsync(
            review,
            cancellationToken);

        if (audit is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var payload = KanjiQualityReviewPayloadBuilder.Build(review);

        audit.AIQualityStatus = payload.Status;
        audit.AIReviewJson = payload.ReviewJson;
        audit.AIReviewedAt = payload.ReviewedAt;
        audit.AIReviewSourceHash = payload.SourceHash;

        Console.WriteLine(
            $"REVIEW UPDATE PREPARED: Kanji {review.KanjiId}, " +
            $"Status={audit.AIQualityStatus}, " +
            $"Hash={audit.AIReviewSourceHash}");

        Console.WriteLine(
            $"REVIEW TRANSACTION CHECK PASSED: " +
            $"Kanji {review.KanjiId}, AuditId={audit.Id}");

        await transaction.RollbackAsync(cancellationToken);

        return true;
    }
    finally
    {
        // Rollback does not restore tracked entity values.
        // Clear tracking even when validation or database operations fail.
        _dbContext.ChangeTracker.Clear();
    }
}



public async Task<bool> TestReviewTransactionAsync(KanjiQualityReviewRecord review, CancellationToken cancellationToken = default)
{
    ArgumentNullException.ThrowIfNull(review);

    if (review.KanjiId <= 0 ||
        string.IsNullOrWhiteSpace(review.Kanji) ||
        review.VietnameseMeanings is null ||
        review.VietnameseMeanings.Count == 0 ||
        review.VietnameseMeanings.Any(
            meaning => string.IsNullOrWhiteSpace(meaning)))
    {
        Console.WriteLine("REVIEW TRANSACTION TEST: INVALID INPUT");
        return false;
    }

    return await PrepareReviewUpdateAsync(
        review,
        cancellationToken);
}
```

### D. Commit bị chặn và điều kiện môi trường

Dòng 473–564 của `KanjiQualityReviewSaver.cs`.

```csharp
private async Task<bool> CommitReviewUpdateAsync(KanjiQualityReviewRecord review, CancellationToken cancellationToken)
{


    // Temporary fail-closed gate.
    // No AI review may be committed until trusted
    // provenance verification is implemented.
    if (!IsTrustedProvenanceCommitEnabled())
    {
        Console.WriteLine(
            $"REVIEW COMMIT BLOCKED: Kanji {review.KanjiId}. " +
            "Trusted AI review provenance is not implemented.");

        return false;
    }


    if (!string.Equals(
            Environment.GetEnvironmentVariable("ENABLE_AI_REVIEW_WRITE"),
            "YES",
            StringComparison.Ordinal))
    {
        Console.WriteLine(
            $"REVIEW COMMIT BLOCKED: Kanji {review.KanjiId}. " +
            "AI Review database writes are disabled.");

        return false;
    }

    // Safety: This method is not called by SaveAsync yet.
    var payload = KanjiQualityReviewPayloadBuilder.Build(review);

    try
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        var audit = await FindAuditForUpdateAsync(
            review,
            cancellationToken);

        if (audit is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        audit.AIQualityStatus = payload.Status;
        audit.AIReviewJson = payload.ReviewJson;
        audit.AIReviewedAt = payload.ReviewedAt;
        audit.AIReviewSourceHash = payload.SourceHash;
        audit.UpdatedAt = DateTime.UtcNow;

        // Do not change human ReviewStatus.
        await _dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        Console.WriteLine(
            $"REVIEW SAVED: Kanji {review.KanjiId}, " +
            $"Status={payload.Status}, Hash={payload.SourceHash}");


        return true;
    }
    catch (PostgresException ex)
        when (ex.SqlState == PostgresErrorCodes.SerializationFailure ||
              ex.SqlState == PostgresErrorCodes.DeadlockDetected)
    {
        Console.WriteLine(
            $"REVIEW TRANSACTION BLOCKED: Kanji {review.KanjiId}, " +
            $"PostgreSQL SQLSTATE={ex.SqlState}. " +
            "No automatic retry.");

        return false;
    }
    finally
    {
        _dbContext.ChangeTracker.Clear();
    }

}


private static bool IsTrustedProvenanceCommitEnabled()
{
    // Intentionally fail closed.
    // Do not replace with an environment variable.
    return false;
}
```

## Nguồn đối chiếu

- [Thiết kế nền tảng học Nhật AI](chatgpt-conversation://6af2b9a4-3cc8-83ec-892e-5a4ea10af851), phần đọc saver R14.14 và kế hoạch R14.15.
- Repo cục bộ, bộ test, báo cáo dry-run và các archive được nêu ở trên.
- Lịch sử lệnh PowerShell liên quan JapaneseAI cho các mốc có nhãn. Chưa có transcript đầy đủ của từng mốc R14.1–R14.13.
