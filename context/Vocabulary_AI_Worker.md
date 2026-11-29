# Vocabulary AI translation worker

Worker bổ sung nghĩa tiếng Việt cho từng `VocabularySense`, lưu tại `VocabularyGlosses` với `Language = 'vie'`. Không thay đổi Kanji, cách đọc, JLPT, nghĩa tiếng Anh hay nghĩa tiếng Việt đã có. Không cần migration. API chi tiết hiện tại đã đọc các gloss tiếng Việt này.

## Chạy thử 10 nghĩa

Mở PowerShell tại `E:\PROJECTS\JapaneseAI\JapaneseAI.TranslationWorker`. Cấu hình `ConnectionStrings__DefaultConnection` vào đúng database cần đọc và `GEMINI_API_KEY` trong môi trường; worker không tự lấy connection từ API hay user-secrets. Có thể chọn model bằng `GEMINI_MODEL`, mặc định dùng model hiện tại của worker Kanji.

```powershell
dotnet run --no-launch-profile -- --vocabulary --limit 10 --report vocabulary-preview.jsonl
```

Lệnh gọi Gemini thật, nhưng kết nối PostgreSQL được đặt read-only và không ghi database. `--limit` tính theo số nghĩa (sense) thử dịch, không phải số từ. Mặc định mỗi request dịch tối đa 35 nghĩa, mỗi nghĩa mang ID, từ, cách đọc và gloss tiếng Anh riêng. Dùng --request-size 1..35 để chọn cỡ request. Nghỉ 2 giây trước mỗi request. Có retry cho lỗi HTTP/network tạm thời. Mục thiếu/lỗi nội dung được retry tối đa hai vòng thêm với request nhỏ hơn; vẫn lỗi thì ghi log, không lưu mục đó.

File JSONL chứa nguồn, hash, model và các nghĩa tiếng Việt. Mỗi dòng thành công được flush ngay. Ctrl+C dừng an toàn; chạy lại cùng lệnh/cùng file sẽ bỏ qua nguồn đã dịch thành công và còn khớp hash, thử lại phần lỗi. Không chạy đồng thời nhiều worker chung file báo cáo. Nếu file bị ghi dở do mất điện, giữ bản sao và sửa dòng cuối trước khi chạy lại; worker từ chối file lỗi.

`--after <sense-id>` bỏ qua ID trước đó; chỉ dùng khi chủ động muốn bỏ qua cả các lỗi cũ. Để retry đầy đủ, giữ mặc định `--after 0`.

## Lưu sau khi đã kiểm tra báo cáo và cho phép ghi

```powershell
$env:ENABLE_VOCABULARY_DB_WRITE = 'YES'
try {
    dotnet run --no-launch-profile -- --vocabulary --apply --report vocabulary-preview.jsonl --max-writes 10
} finally {
    Remove-Item Env:ENABLE_VOCABULARY_DB_WRITE -ErrorAction SilentlyContinue
}
```

Apply không gọi Gemini; mỗi sense được lưu trong transaction Serializable cùng audit `EntityType = 'VocabularySense'`. So lại hash nguồn hiện tại; nguồn thay đổi, sense mất hoặc đã có tiếng Việt thì bỏ qua. Chạy lại không chèn trùng. `--max-writes` là trần số sense lưu thành công cho toàn bộ lần chạy. Khi lỗi database, worker dừng; có thể chạy lại, các sense đã commit sẽ được bỏ qua. Không autoapprove: audit là `Completed / NotReviewed / PendingReview`. Đây là trạng thái audit; gloss đã lưu sẽ được API hiện tại hiển thị ngay.

Không sửa thủ công JSONL nếu chưa kiểm tra nội dung: hash bảo vệ snapshot nguồn, không chứng thực chất lượng hay tính nguyên vẹn bản dịch. Đây là báo cáo vận hành cục bộ, không phải endpoint upload công khai.

## SQL kiểm tra

```sql
SELECT v."Id" AS "VocabularyId", v."Word", v."Reading",
       s."Id" AS "SenseId", s."Order",
       (SELECT string_agg(g."Meaning", '; ' ORDER BY g."SortOrder", g."Id")
        FROM "VocabularyGlosses" g
        WHERE g."VocabularySenseId" = s."Id" AND g."Language" = 'eng') AS "English",
       (SELECT string_agg(g."Meaning", '; ' ORDER BY g."SortOrder", g."Id")
        FROM "VocabularyGlosses" g
        WHERE g."VocabularySenseId" = s."Id" AND g."Language" = 'vie') AS "Vietnamese"
FROM "Vocabularies" v
JOIN "VocabularySenses" s ON s."VocabularyId" = v."Id"
ORDER BY s."Id"
LIMIT 100;

SELECT "EntityId" AS "SenseId", "Status", "AIQualityStatus", "ReviewStatus", "CompletedAt"
FROM "AITranslationRecords"
WHERE "EntityType" = 'VocabularySense'
ORDER BY "UpdatedAt" DESC
LIMIT 100;
```

## Kiểm thử và giới hạn

Unit tests: có nghĩa tiếng Việt thì bỏ qua, thiếu nguồn tiếng Anh thì bỏ qua, fallback nguồn legacy, hash đổi khi nguồn đổi, validate bản dịch và HTTP giả lập Gemini. Bộ worker tests: 222 pass, 3 skip (PostgreSQL integration có sẵn), không có failure tại lúc triển khai. Chưa chạy Gemini hoặc apply PostgreSQL thật cho Vocabulary; cần kiểm tra nhóm nhỏ trên DB test trước khi ghi DB chính. Không commit, không tự bật write switch hoặc autoapprove.

## Pilot ng?y 27/11/2026

??c c?u h?nh k?t n?i t? user-secrets c?a API v?o bi?n m?i tr??ng c?a ri?ng ti?n tr?nh worker; kh?ng s?a c?u h?nh v? kh?ng in credentials. T?t c? l??t pilot ??u DRY RUN, DB writes=0. B?o c?o ??u c? l?i thu?t ng? v? l?n ch? Nh?t; ?? b? sung prompt, ch?n ch? Nh?t trong b?n d?ch v? b? qua ngu?n ch? c? k? hi?u. B?o c?o `vocabulary-preview-reviewed.jsonl` t?ng h?p 10 ngh?a k? hi?u sau khi d?ch l?i c?c d?ng c?n s?a. B?o c?o `vocabulary-preview-words-10.jsonl` l? nh?m th? th?m c?c sense sau ID 1000. C?c file pilot c? ???c gi? ?? ??i chi?u, kh?ng d?ng ?? apply. Kh?ng c? b?o ??m t? ??ng v? ?? ch?nh x?c ng? ngh?a; kh?ng autoapprove.

## PostgreSQL integration ? 27/11/2026

?? ch?y th?t 3/3 tests `VocabularyTranslationPostgresTests` tr?n `japanese_ai_test_db`. Harness ch?n t?n DB kh?c tr??c khi t?o d? li?u v? x?c minh `SELECT current_database()`.

- `ApplyPersistsOnlyEligibleSensesAndRespectsCapAndResume`: gi? ngh?a ti?ng Vi?t c? s?n; b? qua ngu?n thay ??i; tr?n ghi 1 sense ho?t ??ng; l?n sau ch? l?u sense c?n thi?u; ch?y l?i ti?p kh?ng ghi th?m; audit gi? `Completed / NotReviewed / PendingReview`, AttemptCount=1.
- `DatabaseFailureRollsBackGlossesAndAuditTogether`: g?y l?i ?? d?i model ? PostgreSQL; kh?ng ?? l?i gloss ho?c audit sau rollback.
- `CorruptReportFailsBeforeAnyWrite`: d?ng hash sai l?m t? ch?i to?n b? b?o c?o tr??c khi ghi d?ng ??u.

Fixture Vocabulary IDs 1, 2, 3 v? sense IDs 1?12 do harness t?o ?? ???c x?a b?ng ??ng ID v? marker ri?ng. Harness x?c nh?n kh?ng c?n vocabulary, senses ho?c glosses c?a fixture; audit thu?c ??ng sense fixture c?ng ???c x?a trong transaction cleanup. Sequence PostgreSQL c? t?ng do c?c l?n insert th?, kh?ng reset sequence.

B? ki?m th? th??ng: 222 pass; th?m 3 integration tests Vocabulary ?? ch?y v? pass ri?ng; 3 integration tests Kanji kh?ng ch?y trong l??t n?y. Kh?ng g?i Gemini trong integration tests. Kh?ng b?t switch ghi Vocabulary ? m?i tr??ng chung, kh?ng migration, kh?ng commit Git v? kh?ng ghi database ch?nh.

Ch?y l?i integration tests: ??t `JAPANESEAI_VOCABULARY_TEST_CONNECTION` tr? ??ng `japanese_ai_test_db`, r?i d?ng:

```powershell
dotnet test JapaneseAI.TranslationWorker.Tests/JapaneseAI.TranslationWorker.Tests.csproj --filter FullyQualifiedName~VocabularyTranslationPostgresTests
```

L?nh n?y c? commit d? li?u fixture t?m v? d?n l?i; ch? d?ng khi ???c ph?p ghi DB test. N?u kh?ng c? bi?n m?i tr??ng th? 3 tests n?y t? skip.

## Apply pilot DB ch?nh ? 27/11/2026

Sau khi ng??i d?ng x?c nh?n l?u nh?m 10 ngh?a v?o DB ch?nh: ?? ?p d?ng `vocabulary-main-approved-10.jsonl` v?i `--max-writes 10` t?i `japanese_ai_db`. Snapshot tr??c/sau l?y b?ng phi?n psql read-only, x?c nh?n `current_database()` v? `transaction_read_only=on`.

- Sense IDs 1001?1010, thu?c Vocabulary IDs 576?580: 10/10 sense l?u th?nh c?ng, 28 gloss ti?ng Vi?t, 10 audit; 0 skip, Gemini calls=0 trong apply.
- ?? r? b?o c?o v? ch?nh ngh?a `or so` t?i sense 1004 th?nh `x?p x?`, th?m ngh?a kh?ng gian `??n ??` cho sense 1005 tr??c khi apply. B?o c?o Gemini g?c ???c gi? nguy?n.
- ??i chi?u sau l?u: senses v? m?i gloss ngo?i ti?ng Vi?t gi? nguy?n; b?n d?ch ??ng b?o c?o; audit `Completed / NotReviewed / PendingReview`, AttemptCount=1.
- Ki?m tra HTTP qua proxy web `http://localhost:5173/api/vocabularies/{id}`: c? 5 Vocabulary IDs 576?580 ??u tr? ?? nh?m ngh?a ti?ng Vi?t ?? l?u.
- Write switch ch? ???c b?t trong ti?n tr?nh apply v? g? t?i `finally`. Kh?ng autoapprove, kh?ng migration, kh?ng commit Git. Ch?a ch?y to?n b? Vocabulary.
- Snapshot: `vocabulary-pilot-main-before.json`, `vocabulary-pilot-main-after.json` (ch? ch?a d? li?u pilot, kh?ng ch?a th?ng tin k?t n?i).

M? `/dictionary/577` ?? xem ???? v?i 3 ngh?a ?? c? b?n d?ch; F5 n?u ?ang gi? cache c?. C?c link kh?c: `/dictionary/576`, `/dictionary/578`, `/dictionary/579`, `/dictionary/580`.

## Unicode repair - 2026-11-27

The manual PowerShell-to-Python edit of the pilot report replaced Vietnamese diacritics with question marks in senses 1004 and 1005. Repaired exactly 6 Vietnamese gloss rows and 2 audit TranslationJson payloads in one guarded transaction. Audit status, timestamps and all other fields were preserved. Read-only DB verification and API checks through localhost:5173 passed for all 10 pilot senses. Corrected report uses ASCII JSON Unicode escapes; original report and DB before/after snapshots are preserved. Added rejection for replacement characters, repeated question marks and question marks inside words. All 16 VocabularyTranslationTests passed. No bulk translation was started.

## Bulk runner prepared - 2026-11-27

Read-only preflight: 253988 total senses, 253978 missing Vietnamese, 10 already translated. Prepared tools/run-vocabulary-bulk.py with 50-sense reports, bounded per-batch applies, exclusive runner lock, persistent cursor, two scan passes maximum, logs/status and STOP-file handling between batches. Existing worker tests: 225 passed, 6 skipped (PostgreSQL env absent in this run; earlier Vocabulary integration tests passed separately). Runner syntax compiled successfully, but background launch was rejected by automatic approval review because the production mutation across approximately 253978 senses is too broad. No bulk process was started, no new bulk translations were requested and no bulk database writes occurred. Do not treat this prepared runner as an approved or running job; obtain explicit scoped authorization/review before launch.

## Fixed run of 100 senses - 2026-11-27

User explicitly authorized a maximum of 100 sense attempts, split into five batches of 20. tools/run-vocabulary-100.py is a separate fixed-scope runner; it does not invoke the unrestricted bulk runner. Automatic review accepted this smaller scoped run. State and reports: context/vocabulary-run-100. Total attempt budget is reserved before each translation batch; each report and apply is bounded to 20 rows. After batch 5 it stops and will not start a new run if invoked again. Existing Vietnamese and source-changed senses are skipped by the saver; no autoapproval. A STOP file in the run folder stops between batches. If translation is interrupted, runner fails closed instead of retransmitting automatically; an interrupted apply may be retried safely. No migration or Git commit.

Monitor from CMD:

```cmd
powershell -NoProfile -Command "Get-Content -LiteralPath 'E:\PROJECTS\JapaneseAI\context\vocabulary-run-100\worker.log' -Tail 20 -Wait"
```

### Fixed 100-sense run result

Completed all 5 batches of 20: 100 senses across 67 vocabulary entries, 258 Vietnamese glosses, 100 audits, 0 translation failures and 0 saver skips. Sense IDs 1-101 excluding punctuation-only sense 10; previous pilot senses 1001-1010 were untouched. Runner exited successfully at its fixed total cap; no background bulk runner remains active. Verified all 100 saved senses against report JSON in a PostgreSQL read-only session, including audit payloads and Completed/NotReviewed/PendingReview statuses, AttemptCount=1, and no question-mark/replacement-character corruption. API checks via the web proxy passed for Vocabulary IDs 20,32,44,54,70 (one representative per batch). Verification artifact: context/vocabulary-run-100/verification.json. Log: context/vocabulary-run-100/worker.log. Double-click tools/watch-vocabulary-100.cmd to view log. These are generated translations with unreviewed audit status; data validation and persistence checks do not certify semantic translation quality.

### Fixed run 02 result - 2026-11-27

User requested continuation; ran one more fixed 100-sense job as 5 batches of 20, not 10000. Added optional validated run-id to preserve earlier logs and a shared lock to prevent concurrent fixed runners. Run 02 completed: senses 102-201, 100 senses across 66 vocabulary entries, 229 Vietnamese glosses, 100 audits; 0 errors/skips. All 100 report rows matched PostgreSQL via a read-only session, Unicode checks passed and audit statuses remained Completed/NotReviewed/PendingReview. API checks passed for IDs 85,96,110,123,136 (one representative per batch). Runner exited at cap. Cumulative confirmed new senses: initial pilot 10 + run 01 100 + run 02 100 = 210. Monitor script: tools/watch-vocabulary-100-02.cmd. Reports/log/status/verification: context/vocabulary-run-100-02. No unrestricted bulk runner was launched.

## Authorized bounded run of 10000 senses - 2026-11-27

After the user agreed to a larger bounded run, automatic approval review accepted launching tools/run-vocabulary-10000.py: hard maximum 10000 sense attempts and writes, 200 batches of 50, one scan, missing-only, no autoapproval. This approval differs from the earlier rejected unrestricted 253978-sense run. The unrestricted runner remains unused.

The bounded job is RUNNING in the background. First batch saved 50 senses (202-251), 103 Vietnamese glosses and 50 audits; all checked through a read-only PostgreSQL session against report JSON, audit statuses and Unicode checks. It paused at a batch boundary to set Console.OutputEncoding explicitly to UTF8 for background workers, then resumed the same checkpoint at batch 2, preserving its 10000-attempt budget. Reports/DB data were Unicode-correct throughout; only initial console headwords needed display repair. Original console log retained as worker-before-utf8.log. Build output used by this runner: context/vocabulary-worker-utf8/JapaneseAI.TranslationWorker.dll. Build succeeded with the existing CS8602 warning in KanjiHumanReviewAuditValidator.cs.

State/log/reports: context/vocabulary-run-10000. Monitor: tools/watch-vocabulary-10000.cmd (reads log with Encoding UTF8). Current verified process at handoff: Python PID 30108, running batch 2; this is a snapshot, not a permanent PID guarantee. No completion claim for the remaining run. Free-key quota can slow/fail requests; request retries are bounded. If a batch yields no successful translations, the runner stops rather than starting more batches. A STOP file in the run folder requests stop after the current batch; Ctrl+C in the monitor only closes the monitor. Interrupted translation fails closed on restart; do not reset counters or create a new budget to bypass the agreed limit. A completed job will not start a new run if invoked again.

CMD monitor:
```cmd
E:\PROJECTS\JapaneseAI\tools\watch-vocabulary-10000.cmd
```

CMD request stop between batches:
```cmd
type nul > E:\PROJECTS\JapaneseAI\context\vocabulary-run-10000\STOP
```

## Multi-sense Gemini requests - 2026-11-28

This section supersedes earlier per-sense HTTP behavior. VocabularyTranslationCommand now defaults to --request-size 10 (allowed 1..20). VocabularyGeminiBatchTranslator sends independent sources in one request with a results array keyed by senseId. Input groups are split around 24 KB serialized source data (an individually oversized source remains a singleton). Valid results are mapped back to the original DB source by ID, not output order. Unknown, duplicate or malformed IDs reject that response; valid IDs in a structurally valid response are retained, while only missing/invalid items are retried in smaller groups, finally individually. Maximum three protocol rounds. Transport retries retain GeminiRetryHelper behavior; exhausted HTTP failures do not trigger additional split retries. Cancellation propagates. Reports and audit payload schema remain unchanged; legacy reports are still readable and the saver retains source freshness, existing-Vietnamese and transaction guards.

Tests: 240 passed, 7 integration tests skipped in this run (no opt-in DB test configuration). New tests cover ten senses in one request, out-of-order mapping, partial responses, bad content, duplicate/unknown/wrong-type IDs, truncation, bounded retries, HTTP error preservation, cancellation and input packing. No migration or autoapproval.

The existing 10000-sense job stopped cleanly after batch 35 (1750 saved, 1750 reserved). Backup checkpoint: context/vocabulary-run-10000/before-request-batching.json. It resumed the same job at batch 36 with requestSize=10 and the same cumulative attempt/write caps. Runner now uses context/vocabulary-worker-batched/JapaneseAI.TranslationWorker.dll. Logs and watch-vocabulary-10000.cmd are unchanged. No reset, extra scan or new 10000 budget was created.

Observed translation timings: old batch 35 = 50 requests, 130.93 seconds; new batch 36 = 5 requests, 19.40 seconds; batch 37 = 5 requests, 18.04 seconds. These are sample timings, not a completion-time guarantee or quota guarantee. First new batch verified read-only: 50 senses, 130 Vietnamese glosses, 50 matching audits and no Unicode corruption; artifact batch-36-verification.json. At handoff check: running, 1950 saved in the job, 0 errors, batch 40 translating; counts will advance. Current runner PID snapshot 16844. The job remains background work, not completed. User monitoring and STOP-file controls are unchanged.

## Request size 20 - 2026-11-28

User requested 20 senses per Gemini request. The active 10000-sense job paused after batch104 (5200 saved and reserved), checkpoint preserved in before-request-size-20.json, then resumed batch105 with --request-size20 (passed as two CLI arguments). Runner now accepts --request-size1..20 and defaults to20; standalone worker CLI still defaults to10 unless explicitly configured. Save batches remain50, cumulative caps remain10000, cursor/budget were not reset. First request20 batch105 sent20+20+10 sources in3 requests, saved50 senses and passed read-only comparison of glosses/audits/Unicode. Verification: batch-105-verification.json. All11 Gemini batch tests passed, including10- and20-item single-request mapping and retry tests. Same watch-vocabulary-10000.cmd; job remains running, not complete.

## Full remaining database, 35 per request - 2026-11-28

User explicitly requested all remaining Vocabulary senses after confirming the 10000-sense job finished, at 35 senses/request. Verified old job Completed with 10000 saved and zero errors; independently checked all 10000 IDs still have Vietnamese glosses and Completed audits and are disjoint from the new manifest. Automatic approval review accepted launching the entire new frozen scope, not a sequence of hidden capped approvals. Old unrestricted rejected runner is not used.

Read-only inventory: 253988 total senses, 243778 lacking Vietnamese, 243774 eligible source-backed senses. Four missing entries have no suitable letter-bearing English source and are excluded by the existing translation policy. Frozen plan: context/vocabulary-full-35/plan.json, SHA256 3bd8ab495a5eff7d881091cefbf135e077e3b198fe8e95f9eac0f63edb206577. Exact manifest IDs define the whole job; new rows/source additions are not silently added.

New runner tools/run-vocabulary-full-35.py uses requestSize35 and saveBatch70 (usually two HTTP requests per save batch), with 3483 finite batches, including a shorter final batch. The CLI --sense-ids restricts each child to the explicit batch IDs; reports are rejected for duplicate or out-of-manifest IDs before any apply. Request size and translator maximum are now35; standalone CLI default35. Input payload packing and bounded per-ID retries remain in effect. Binary snapshot: context/vocabulary-worker-full35/JapaneseAI.TranslationWorker.dll.

Each batch persists report JSONL, applies using existing fresh-source/nonoverwrite/transaction safeguards, verifies presence using read-only SQL and saves a receipt. Only the apply child gets the write environment switch. Shared runner lock prevents concurrent Vocabulary jobs. Checkpoint reserves distinct IDs once, so an interrupted translation can resume the same report without creating a new scope/budget. Partial apply can resume idempotently. If a batch fails entirely, status becomes StoppedOnErrors; it will not keep consuming quota across the rest of the DB. Missing results/source changes are recorded in unresolved.jsonl; final status is CompletedWithUnresolved if any remain. No automatic second scan or autoapproval, no migration or Git commit.

Validation: 250 C# tests passed, 7 DB integration tests skipped in this test invocation; 3 Python runner tests passed. First live batch verified: 70 senses, 108 Vietnamese glosses, 70 matching audits; source hashes and meanings matched reports and no Unicode loss. Artifact: context/vocabulary-full-35/first-batch-verification.json. At last status check, 420 new senses had been committed/verified, zero unresolved, job RUNNING (PID snapshot30604); this is not a completion claim.

Monitor from CMD:
```cmd
E:\PROJECTS\JapaneseAI\tools\watch-vocabulary-full-35.cmd
```

Request a stop between batches:
```cmd
type nul > E:\PROJECTS\JapaneseAI\context\vocabulary-full-35\STOP
```

Ctrl+C in the monitor closes only the monitor. Job state/log/report/receipt paths are under context/vocabulary-full-35. This full run was separately approved; do not confuse its status with the completed vocabulary-run-10000 job. The plan and checkpoint must not be reset to obtain another full scope.

## Key rotation and resume - 2026-11-28

User updated the GEMINI_API_KEY User environment variable and requested continuation. Loaded the replacement key into the launcher environment without printing/storing it; original agent process environment was stale. Full job had stopped on errors with 46585 present senses, 35 unresolved and batch667 reserved but not processed. Under the existing runner lock, recovered exactly the 35 previously unresolved IDs from processed batch666, applied them through the existing saver and reconciled its receipt/unresolved counters; frozen plan, reservedDistinctSenses and nextBatch were preserved. Original checkpoint and receipt/unresolved backups are retained under before-key-refresh-20261128.json and key-refresh-recovery. No credentials are in these files.

Resumed the same full job with the new key, 35/request and70/save batch. Batch667 subsequently saved70 successfully; read-only verification matched all105 recovery/resumed senses and audit source hashes, with Completed/NotReviewed/PendingReview statuses. Artifact: key-refresh-recovery/verification.json. At status check:46690 present,0 unresolved, batch668 translating; runner PID snapshot31880. This is running progress, not whole-job completion. Watch/STOP paths and original243774-sense scope are unchanged.

### Subsequent key rotation - 2026-11-28

User updated the User-level GEMINI_API_KEY again and requested continuation. Full job was StoppedOnErrors at nextBatch895 (human batch896), reserved62720, processed62650, present62648, unresolved2. Confirmed no active Vocabulary worker; loaded the replacement key without printing or storing it. Recovered source IDs64908 and68809 from batches782 and838, verified matching glosses/audits read-only, and reconciled their receipts and counters. Before-state and recovery records have unique timestamped paths (key-refresh-recovery-20261128T045004Z). Counters are now62650 present, zero unresolved; reserved62720 and nextBatch895 preserved. Launched same manifest/job from batch896 with35/request,70/save, unchanged scope243774. Runner PID snapshot31356; current job is background work, not complete. Credential value never written to logs or docs; watcher path unchanged.

## Reusable key-refresh/resume command - 2026-11-28

Installed tools/resume-vocabulary-full-35.cmd and .py. The Python launcher reads GEMINI_API_KEY directly from HKCU\Environment on each invocation, so a stale terminal environment is not reused and no credential is printed or stored. It checks the shared runner lock, frozen manifest hash and existing child process, repairs only already-processed unresolved IDs, reconciles receipts/checkpoint counters canonically (safe across partial recovery), clears a requested STOP and launches the same full job in a hidden background process. Repeated invocation while running returns without starting a duplicate; completed snapshots do not create new scope. The CMD wrapper preserves nonzero Python exit codes.

User requested another key refresh. Before resume:75950 present,210 unresolved, processed76160, reserved76230, nextBatch1088. Gemini intermittently returned503; bounded retries recovered105, then a second invocation resumed the remaining105 without losing counts or repeating completed recovery. Model-list authentication probe returned HTTP200 (key valid); no key value was exposed. All210 recovery meanings and audit source hashes/statuses matched DB via read-only verification. Recovery artifacts: key-resume-20261128T060330150847Z and key-resume-20261128T060819789470Z. Four launcher unit tests passed; isolated CMD exit-code regression passed; live duplicate-launch check passed. Worker then progressed to76300 present,0 unresolved, same243774-sense manifest; PID snapshot12212. Job remains background work, not complete.

After changing Windows User GEMINI_API_KEY, run in CMD:
```cmd
E:\PROJECTS\JapaneseAI\tools\resume-vocabulary-full-35.cmd
```

Monitor separately:
```cmd
E:\PROJECTS\JapaneseAI\tools\watch-vocabulary-full-35.cmd
```

The resume command is intended for a paused/stopped job; if a worker is still active it will not replace it or create a duplicate. Persistent503 is a service failure, not proof of an invalid key. Failed attempts preserve progress; rerun the same resume command when the issue is resolved.

## Key refresh and request size50 - 2026-11-28

User requested a fresh key and50 senses/request. Local source/runner already contained50 configuration; preserved it, verified the CLI/translator limit50 and rebuilt context/vocabulary-worker-full50. Snapshot/resume runner still use original filenames ending full-35 for compatibility, but current request size is50; save batch70 and frozen manifest243774 unchanged. Added/confirmed50-input single-request mapping test (removed a duplicate InlineData);13 Gemini batch tests passed.

Recovered35 unresolved senses from batch1290 with the new User key, then resumed. First background startup hit a transient PermissionError during checkpoint writes; its translation-only child completed a70-row report without committing it. Added bounded Windows sharing-violation retries and process-specific temp filenames for atomic JSON writes in both runner and resume utility. Two dedicated regression tests passed, including preserving the prior checkpoint after persistent failure. Relaunched same job, reused batch1291 report with no Gemini retransmission and saved70; new batch1292 sent50+20 and saved70. Read-only verification matched all140 gloss groups and audit source hashes/statuses. Artifact request50-verification.json. Current worker PID snapshot32216, background RUNNING with50/request; no claim of whole-job completion. Progress and approved scope were not reset, no credentials logged. Existing resume/watch CMD paths remain valid and now run50/request.
