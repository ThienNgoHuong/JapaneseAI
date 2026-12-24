# AI Dokkai

## Setup
Restart your API yourself after building; do not launch a second API on 7161.
Set `DokkaiAi:ApiKey` in ignored `JapaneseAI.Api/appsettings.json`. This is separate from worker `Gemini:ApiKey`.
`DokkaiAi:AllowedModels` is the server allow-list. It defaults to gemini-3.5-flash-lite; confirm availability for your project. Admin chooses the active model from this list. No live Gemini call is made by tests.

## Usage
- Learning: `/readings/jlpt`; choose level/type/topic then generate. Blank filters allow unrestricted random; random prioritizes unseen articles and explains when none remain.
- Jobs survive tab closure; quota is a server Vietnam day, 3 successful articles by default. Queued/running jobs reserve one daily slot. Only one active job per account.
- Attempts save selections automatically, support explicit save and full submission. Correct answers/explanations never appear in pre-submit DTOs. Resume/retry from history/library.
- Reports use the flag icon. Admin `/admin/ai` (alias `/admin/dokkai`) includes settings, queue, article inspection, reports and actual usage.
- Admin can hide articles, revise validated JSON into a NEW article (old attempts retain original content), cancel pending jobs, retry failed jobs. No main-DB translation approval guard is changed.

## Operations
Seven tables: DokkaiSettings, DokkaiJobs, DokkaiArticles, DokkaiAttempts, DokkaiReports, DokkaiUsage, DokkaiSettingAudits. Single JapaneseAIDbContext; unified migration Dokkai.
Global PostgreSQL advisory transaction lock protects queue admission, quota reservations, dispatch rate and job leases. HTTP calls happen outside transactions. Multiple scheduler lanes permit configured concurrency (1–10); all instances share DB claims. Expired leases allow recovery. Request timeout can cause repeated provider billing; one persisted article per job is enforced by lease-token validation.
No LLM jobs are generated automatically. Background processing only consumes explicitly submitted jobs. API startup does not migrate.
RAG uses SQL level-filtered dictionary references. Topic keyword matching is best-effort; unknown topics remain free text. No embeddings/vector DB. Target composition and generated level are approximate, not a JLPT guarantee.
References are sampled in small per-level sets. Default settings are conservative (2 requests/minute); provider quota is shared per Google project with other workers. No quota introspection is claimed.
Malformed results get at most one regeneration within the total call budget, not unbounded repair. Missing usage metadata remains null. Structural errors do not publish partial articles.

## Constraints
Admin inspection/revision is a simple JSON editor, not a rich question editor. List endpoints currently return bounded jobs/reports/usage and UI pages them at 25 rows; personal article/history endpoints are scoped to the current owner. At larger scale replace full job scans with aggregate SQL and cursor pagination.
The app cannot certify unique semantic correctness or exact JLPT difficulty without editorial review. Evaluate real samples before public release. Live Gemini generation and physical-device review are separate checks.

## Verification — 2026-12-09
Main and test migrated: 47 tables. Backup: data/database-backups/20261209T120742Z/. Backend 399 tests passed; frontend 158 passed with maxWorkers=2 (one dictionary test timed out under unrestricted parallel run, then passed focused and full limited run). Release API/frontend builds passed. Headless Chrome fixture checks at 1440px and 390px: library, attempt and Admin render without horizontal overflow; screenshots in ignored context/dokkai/. No live Gemini request performed. Configure DokkaiAi:ApiKey and restart API to use the feature.

Admin generation exemption update: Admin bypasses daily quota AND the per-account single-active-job restriction. Ordinary users keep both restrictions. Shared queue capacity, dispatch concurrency/RPM and provider quota still apply; do not disable these global safeguards.

Generation popup update: animated local SVG kitten; success stays until manually closed; user remaining quota/Admin infinity. Closing a loading popup explicitly cancels its job (including Running), releases app quota and invalidates the worker lease. The worker polls cancellation and aborts the provider request; provider tokens already spent cannot be refunded. Completion/cancel serialize under the DB lock: cancellation after a committed success shows success instead of claiming a refund. Closing the browser tab itself still follows the existing durable-job behavior.

Topics/paragraph update: explicit topic dropdown plus custom input; blank generation chooses a random server topic, blank random practice does not filter topic. Random unseen selection balances available topic groups before choosing an article (cannot invent missing topics in the pool). Gemini schema constrains document/question/option counts; paragraph breaks live inside each document string. Legacy non-integrated paragraph arrays normalize to one document. Diagnostics separate missing text/document count/actual character length; evidence/answer checks remain. Existing unbroken text receives display-only sentence grouping without DB rewrite.

Dokkai quality v2: new/revised articles require 75%–135% of target (AwayFromZero rounding), Unicode scalar counts after shared whitespace removal. Paragraphs: short 1–3, medium 1–5, long/thematic 3–7; integrated >=2 per document. Normalized evidence comparison preserves original evidence. Gemini uses systemInstruction with N5–N1 pedagogical rubric and purposeful distractors, temperature 0.4, unchanged 12000 output tokens and STOP requirement. Effective retry cap is 1 (including legacy settings=2 and lease recovery); settings UI permits 0–1. Existing article reads bypass new validation and never rewrite stored content. Blank-topic jobs already resolve and return a stable chosen topic; this behavior remains. No schema/main-data rewrite needed.

Quality v2 verification: 453 backend tests passed including persistence, 16 Dokkai frontend tests passed; API/frontend Release builds passed. Additional persisted Retries=2 regression verifies two total calls and preserved legacy article JSON. No real Gemini request, migration or main-DB content rewrite performed.


## Provider diagnostics — 2026-12-25

Failed Gemini HTTP calls now classify a bounded provider error body (up to 16 KiB) into fixed diagnostic text plus an allow-listed Google status. Admin jobs can distinguish unsupported request location, regional free-tier eligibility, invalid/expired API key, billing, structured-output schema, invalid arguments and permission/quota issues. Raw provider messages, details, keys and prompts are never persisted or returned. Unknown or malformed bodies fall back to the HTTP status. Existing learner redaction remains in place. HTTP 400 remains non-retryable; 429 and 5xx retain their previous retry policy. Existing failed jobs keep their old recorded error; retry once after deployment to record the new diagnostic. No provider call, region change, schema migration or production data update is part of this change.
