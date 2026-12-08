# Personal learning — implementation and test guide

Implemented 2026-12-08 in `E:\PROJECTS\JapaneseAI`.

## Pages

| Page | Use |
|---|---|
| `/dashboard` | Default signed-in home. Overview, recent history and learning settings; due/new counts, distinct cards reviewed today, goal, streak, 30-day activity and continue reading. |
| `/flashcards` | Existing deck CRUD plus SRS entry point. |
| `/flashcards/review` | Review due cards across decks, then new cards within the shared allowance. |
| `/flashcards/:id/review` | Review one deck. |
| `/flashcards/:id` | Existing card CRUD; manage schedule to pause/resume/reset individual cards. Reset asks for confirmation and retains history. |
| `/flashcards/:id/study` | Existing free flip mode. Does not update SRS. |
| `/quiz` | MCQ setup: vocabulary meanings/readings or Kanji meanings, JLPT N5–N1, dictionary or Learning notebook sources, 5/10/20 questions. Resume or explicitly replace an active session. |
| `/quiz/:id` | Resumable questions, locked answers, immediate feedback and results with dictionary links/save-to-notebook. |
| `/notebook` | Private Vocabulary/Kanji/custom entries; search, type/status filters, 20 per page, CRUD modals, add to existing Flashcard composer. |
| `/readings/mine` | In progress, completed and bookmarked readings. |
| `/readings/:id` | Bookmark, manual completion/restart, saved position and explicit resume. `?resume=1` resumes an unfinished article automatically. |

Dictionary details have Save to notebook below the word identity. Reading selection offers Search, Flashcard and Notebook. Unknown selected words open an editable custom entry with context. Known dictionary entries keep a snapshot; saving the same source again returns the existing entry and preserves its notes/status.

## Scheduling and progress

- New/Learning/Relearning: Again 1 minute; Hard 10 minutes; Good 1 day; Easy 4 days.
- Review: Again → Relearning in 10 minutes (reset day interval to 1); Hard → ceil(interval × 1.2); Good × 2; Easy × 3; day intervals clamp 1–365.
- Queue: due Learning/Relearning, due Review, then New. Pages contain up to 20 cards; submission fetches the next current queue without a batch confirmation step.
- Defaults: goal 20 distinct reviewed cards/day; 20 new cards/day across all decks; due reviews uncapped. New-card setting accepts 0–100. First Dashboard visit initializes untouched settings using the browser timezone (fallback Asia/Ho_Chi_Minh).
- Each grade saves immediately using server UTC, operation UUID, card version and SRS-state version. Retry reuses the operation ID. Old retries remain valid even after the recent-history window or source-card deletion.
- Quiz never changes SRS or automatically marks a notebook entry Known. Custom entries are not quiz questions in v1. Four distinct answers exclude accepted aliases; fallback-language distractors come from the same effective language. An insufficient pool reports a count without creating a short/incomplete session.
- Reading position saves every 10 seconds after interaction, plus best-effort when hidden/leaving. Reload/resume is explicit on a normal open; simply opening a page does not overwrite its old position. The server validates article/section/block/revision; changed revisions fall back to percentage for resume.
- Bookmark and reading status are independent. Scrolling never completes an article. Restart resets current/max position and starts a new cycle, retaining history.
- Streak counts valid SRS grades, completed quizzes and explicitly completed reading cycles. Opening, bookmarking and saving words do not count. Recorded local dates remain unchanged if the timezone changes. No invented study-time metric.

## Architecture and storage

Feature controllers (HTTP/claims) → corresponding BLL I*Service/*Service (business rules and DTOs) → DAL I*Repository/*Repository and IStudyUnitOfWork → existing JapaneseAIDbContext. See Backend_Layer_Refactor.md; the old Learning aggregate/facade has been removed.

Seven additive tables configured in `JapaneseAI.DAL/Context/LearningModel.cs`: `LearningSettings`, `NotebookEntry`, `PersonalReading`, `SrsState`, `SrsReview`, `QuizSession`, `StudyActivity`.

Owner IDs come from authenticated claims. Cross-account lookups return 404. Existing cookie, CSRF and authorization infrastructure remains active. Per-owner PostgreSQL advisory transaction locks serialize first inserts and simultaneous requests; card row locks and version checks protect SRS submissions against card edits/deletes. Audit snapshots survive source deletion. Notebook deletion and Flashcard deletion are independent.

API groups: `/api/me/dashboard`, `/api/me/learning-settings`, `/api/me/notebook`, `/api/me/readings`, `/api/flashcards/reviews`, `/api/flashcards/review-states`, `/api/quiz/sessions`.

Feature repositories now query only their own required data: Notebook paging/filtering, Reading lists, Quiz sessions and Dashboard counts/history. Cross-feature settings/activity/dictionary operations have explicit interfaces. The original aggregate loading model has been removed.

## Database rollout

- Migration: `20261208144415_PersonalLearning`.
- **Test DB:** applied and schema verified, 39 mapped tables.
- **Main DB:** applied on 2026-12-08 with explicit user authorization; all 39 mapped tables verified. Pre-migration backup: `data/database-backups/20261208T151142Z/`. Running API process was not stopped/restarted; rebuild/restart it from Visual Studio to load the new endpoints.
- Reviewed additive SQL: `context/PersonalLearning.sql`. It checks the database name and expected previous migration, then uses the existing `__JapaneseAIMigrationsHistory`. It creates seven tables/indexes and does not rewrite dictionary, account, reading or existing card content.
- For future migrations: the user has granted ongoing main-DB write permission for assigned project work (recorded in AGENTS.md). Verify selected database/current history, create an ignored local `pg_dump` backup, review the migration and verify pending migrations/schema afterward. Do not replay the baseline or change the migration-history table. Do not apply the Down migration after users start saving data; that would delete their new learning records.
- Then restart the API from Visual Studio and refresh the frontend. Keep only one API on port 7161.

Test migration/recheck:

```powershell
powershell -ExecutionPolicy Bypass -File tools/database.ps1 -Action MigrateTest
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Category All -IncludePersistence -Configuration Release
cd japaneseai-web
npm test -- --maxWorkers=2
npm run build
```

Release tests avoid files held by the running Debug API. No translation workers, autoapprove, secrets, commits or pushes were changed.

## Manual acceptance after main migration

1. Sign in. Verify Dashboard is default; explicit dictionary return URLs still work. Set goal/new-card allowance/timezone; reload to verify persistence.
2. Create a deck and cards. Use free study and confirm no SRS count changes. Start scheduled review, reveal, grade, reload; verify due date/count. Pause/resume/reset a card and confirm old history remains.
3. Start a 5-question quiz. Reload midway, finish, inspect wrong answers and save a word. Verify an active quiz resumes; changing it requires explicitly replacing it. Try a sparse level/notebook pool and check the available-count message.
4. Save a dictionary word twice. Edit its note/status, save again from the dictionary and verify the original entry survives. Create a custom word absent from DB, add a flashcard, delete its notebook entry and verify the flashcard remains.
5. Open Reading, bookmark, scroll and wait 10 seconds. Reopen normally, choose Resume; also try My readings. Only clicking Mark as read should complete it. Restart and confirm prior activity history remains.
6. Repeat basic flows with another account and in two tabs. Verify private records are isolated and stale mutations offer reload rather than overwriting newer data.
7. Switch VI/EN, check meaning fallback, modal focus/Escape, mobile layout and keyboard access.

## Verification

Backend unit/real PostgreSQL persistence tests cover deterministic intervals, shared limits, owner isolation, duplicate/retry behavior, stale versions, simultaneous first inserts, immutable quiz answers, completion cycles, history dates and historical retries.

Frontend tests cover reveal-before-grade, retry operation IDs, unknown-word modal drafts, bilingual fallback, dashboard/settings separation, manual reading completion, preserving unopened saved positions and locked quiz feedback. Browser checks use read-only local fixtures, not the production API, at 320/390/768/1440px and VI/EN; modal focus/Escape, menu, card flip and Reading lookup remain functional. Browser fixture checks do not substitute for authenticated DB acceptance after main migration.

Existing `tokens.css` SHA256 is unchanged: `f297577a19e1964b1072bfd791bd5dd2fa05cfd21a45e41999c8436c8dc5f022`.


Final verification on 2026-12-08:

- Full backend suite with explicit test persistence: **345 passed, 0 failed, 0 skipped**.
- Full frontend suite: **123 passed across 20 files**.
- Production frontend build and backend Release build succeeded.
- Targeted ESLint for all new frontend feature files: clean.
- Browser VI/EN checks across 320/390/768/1440px: no overflow, broken images or runtime exceptions on the reviewed routes. Notebook modal focus/Escape/fit and 44px controls passed; Reading selection/search popup and card flip passed.
- CSS reference audit: no undefined tokens; tokens.css hash unchanged; git diff whitespace check clean.
- Before rollout, read-only inspection found exactly seven missing PersonalLearning tables in main. After explicit authorization, the migration was applied and both schemas verified with 39 mapped tables. API/Visual Studio sessions were left running.

Main rollout completed 2026-12-08: main backup 75,048,817 bytes; test backup 13,280,522 bytes, both custom-format archives. Migration added seven tables/indexes; it did not rewrite existing dictionary/account/card content. Ongoing main-write permission is recorded in AGENTS.md; destructive bulk operations, worker AI, autoapprove, Admin grants and commit/push remain separately controlled.


Quiz diagnosis/fix (2026-12-08): read-only main-DB inspection found 219,051 vocabulary entries with null JLPT and only 3 entries marked N5. An N5-only pool therefore cannot form a four-choice quiz. Vocabulary UI now defaults to "No JLPT filter" (API level=0); explicit N5–N1 filtering is unchanged, and no levels were guessed/written. A dry run through the real main dictionary DAL and BLL generated 10 vocabulary questions and 10 N5 Kanji questions, each with four distinct choices and hidden correct answers; private session writes were replaced with an in-memory repository in this diagnostic. Restart/rebuild the running API to load backend validation supporting level=0. Notebook save/edit uses a single Meaning input with existing stored-language fallback; alternate legacy meanings are preserved.


Gemini configuration preparation: direct TranslationWorker CLI now resolves shared `JapaneseAI.Api/appsettings.json`, reads `Gemini:ApiKey` and `Gemini:Model`, and falls back to legacy GEMINI_API_KEY/GEMINI_MODEL environment values when the shared fields are blank. The ignored runtime JSON has empty placeholders; never commit real keys. Old Python translation/resume wrappers still have legacy secrets/environment checks and are not the entry point for a future JLPT-only job. The existing vocabulary command translates meanings; a dedicated JLPT-only command is still required before estimating the missing levels. No AI calls or worker runs were started during this configuration change.
