# Vocabulary JLPT-only worker

This command estimates missing vocabulary levels only. It does not translate meanings/readings or overwrite an existing JLPT level. Levels are AI estimates. No migration is needed; existing `Vocabularies.JlptLevel` and the existing AI audit table are used.

## Configure

Edit ignored `JapaneseAI.Api/appsettings.json`:

```json
"Gemini": {
  "ApiKey": "YOUR_KEY",
  "Model": "YOUR_MODEL_ID"
}
```

Use the model ID for your key. No key goes into `.cmd`, logs, checkpoint or Git. Direct worker reads these settings on each launch. Changing a key while the worker is running requires stopping with Ctrl+C and running the same script again. Existing legacy translation/resume scripts are not used for this job.

## Run and watch

From `E:\PROJECTS\JapaneseAI`, open a CMD terminal:

```cmd
tools\run-vocabulary-jlpt.cmd
```

This builds an isolated worker output, backs up the configured database, then runs APPLY continuously until all missing levels are processed. Default 200 words/request, 2-second delay between requests. There is no per-batch confirmation or overall 100-word cap. Input scope is rows where JLPT is null/0. Main/test database names are checked. Duplicate workers sharing the job folder are blocked by an exclusive file lock.

For larger requests:

```cmd
tools\run-vocabulary-jlpt.cmd -BatchSize 500
```

500 is the local maximum request size, not a claim about your provider's quota. Small ID+level output permits larger batches than full meaning translation. Invalid, incomplete or truncated results trigger at most three smaller retries; persistent failure stops. HTTP 429/5xx use the existing retry/backoff helper, then stop rather than endlessly spending quota. Throughput still depends on model/key limits; this is multiple batched requests, not one request containing 219k words.

In another CMD terminal:

```cmd
tools\watch-vocabulary-jlpt.cmd
```

Watch displays a progress bar, overall count, remaining missing rows, observed successful DB writes, skipped rows, request batches, current request size, PID/heartbeat age and last successful save. Worker emits a heartbeat every 15 seconds while waiting for Gemini. HTTP retries may make more provider calls than the logical batch-request counter.

## Stop/resume

Press Ctrl+C once. After quota exhaustion/key changes, rerun the exact same run command. The worker filters the database for remaining missing levels. A validated response is atomically saved to `pending.json` before DB writes and replayed on resume without another Gemini call. A committed batch fingerprint prevents double-counting if a crash occurs after checkpoint publication but before removal of pending.json. DB updates are conditional and transactional; existing levels always win, including changes made while Gemini was responding.

If a machine stops after DB commit but before checkpoint publication, the observed-write counter can be lower than total database progress. Remaining count/database values are authoritative. The local JSONL journal can contain repeated entries after such an interrupted save; database writes/audits remain idempotent.

## Read-only inventory / preview

```cmd
tools\run-vocabulary-jlpt.cmd -Inventory
```

Inventory counts missing rows only: no Gemini calls or database writes.

```cmd
tools\run-vocabulary-jlpt.cmd -Preview -Limit 200
tools\watch-vocabulary-jlpt.cmd -Preview
```

Preview calls Gemini and writes local receipts, but database connection is read-only. Preview/apply have separate job directories. To run a small applied sample, use `-Limit 200`; after inspection run the default command again to continue the whole DB.

## Files and data

- Build: `context/jlpt-worker/` (isolated from API/Visual Studio).
- Log: `data/vocabulary-jlpt/console-*.log`.
- Apply state: `data/vocabulary-jlpt/apply/progress.json`, `pending.json`, `estimates.jsonl`.
- Preview state: `data/vocabulary-jlpt/preview/`.
- Pre-run custom-format dump: job directory `before-jlpt-*.dump`. Backup failure stops before DB writes/AI calls. A fresh backup is made on each applied launch that has work remaining.
- These runtime paths are ignored by Git. Do not commit logs, backups, pending data or secrets.
- Audit: `AITranslationRecords`, `EntityType='VocabularyJlpt'`, `TargetLanguage='jlpt'`; JSON records estimated level/source hash, provider/model and completion time. Human/quality review statuses stay PendingReview/NotReviewed; no autoapprove switches are enabled.

## SQL checks

```sql
SELECT COUNT(*) AS total,
       COUNT(*) FILTER (WHERE "JlptLevel" IS NULL OR "JlptLevel" = 0) AS missing,
       COUNT(*) FILTER (WHERE "JlptLevel" BETWEEN 1 AND 5) AS classified
FROM public."Vocabularies";

SELECT "JlptLevel", COUNT(*)
FROM public."Vocabularies"
GROUP BY "JlptLevel" ORDER BY "JlptLevel" NULLS LAST;

SELECT v."Id", v."Word", v."Reading", v."JlptLevel", a."Model", a."TranslationJson", a."CompletedAt"
FROM public."AITranslationRecords" a
JOIN public."Vocabularies" v ON v."Id" = a."EntityId"
WHERE a."EntityType" = 'VocabularyJlpt' AND a."TargetLanguage" = 'jlpt'
ORDER BY a."CompletedAt" DESC LIMIT 50;
```

## Verification

Validated exact ID coverage, duplicate/unknown IDs, integer N1–N5 values and source fingerprints with unit tests. PostgreSQL fixtures verify only missing levels change, repeated writes are skipped, stale word/reading sources are rejected, meanings/readings are preserved and audits are recorded. Actual main-DB read probe returned 219,051 missing rows and 200 distinct candidate IDs. No real Gemini generation has been launched by the coding agent; validate model/key availability when running your first batch.


Final verification: 359 backend tests (including opt-in PostgreSQL fixtures) and 129 frontend tests passed. Production frontend and isolated worker builds passed. The actual run script's `-Inventory` mode successfully reported 219,051 missing rows on main with no Gemini calls/writes. PowerShell runner/watcher syntax passed. Reading progress bar reviewed at desktop/mobile in English: no overflow/runtime errors; completion still manual. Model/key availability and throughput are intentionally not claimed because no paid/live Gemini generation was started.
