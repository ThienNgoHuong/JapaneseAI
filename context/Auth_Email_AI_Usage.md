# Auth email, Dokkai length and AI usage — 2026-12-25

## Shipped behavior

- The email landing page automatically POSTs the existing CSRF-protected confirmation API. No editable email or manual confirmation button. `/email-confirmed` is a static success screen with a sign-in link; no automatic sign-in. A browser GET never directly confirms an account.
- Identity tokens remain bound to the account. Valid replays and concurrent confirmations succeed; tampered/expired links fail. The confirmation operation deliberately does not use RequestAborted: once accepted it may finish after the browser leaves. If no request reached the server, reopening the original email link is required. This is not a background mail/job queue.
- `Auth:ConfirmationLifetimeHours` defaults to 24, supported range 1–168. Password reset stays 1 hour. Shared Data Protection keys must remain mounted across revisions. `Auth:FrontendUrl` must point to the public frontend.
- Register/resend/forgot requests accept optional `language: vi|en` (default vi). Email templates include an inline CID PNG exported from the existing study-neko.svg, HTML and plain-text alternatives, action CTA, expiry, fallback link and safety copy. Asset is published under `Auth/Assets`. No external image fetch or tracking pixel. Previewing in Chrome does not replace checking actual Gmail/Outlook rendering. No real SMTP email was sent by automated verification.

## Dokkai policy v3

Passage-only Unicode scalar count excludes whitespace. Acceptance is round-away-from-zero 90%–120% of the target. Evidence uses the same whitespace normalization. Existing article JSON is not rewritten on read.

| Level | Short | Medium | Long | Thematic | Integrated total A+B |
|---|---:|---:|---:|---:|---:|
| N5 | 80 | 250 | — | — | — |
| N4 | 150 | 450 | — | — | — |
| N3 | 180 | 350 | 550 | — | — |
| N2 | 200 | 500 | — | 900 | 600 |
| N1 | 200 | 500 | 1000 | 1000 | 600 |

Prompt aims near the target rather than the lower bound. Paragraph/evidence/question rules, temperature .4, STOP requirement, 12000-token cap, max one retry and successful-generation quotas are unchanged. A length rejection supplies a safe retry hint. Admin job failures include actual/bounded lengths; article inspection retains the original JSON for older articles.

## Usage architecture and API

`AdminAiUsageController → IAiUsageService/AiUsageService → IAiUsageRepository/AiUsageRepository`, one JapaneseAIDbContext. The recorder uses a separate instance of that same context type so it cannot commit the caller's tracked dictionary/jobs. No extra DbContext type.

`GET /api/admin/ai-usage` is Admin-only, no-store. Query: inclusive local dates `from`, `to`; exact provider/model/feature/status; page>=1, pageSize 1–100; groupBy day/month. Default current month through today. Maximum range 1095 days. Response includes applied range, timezone Asia/Ho_Chi_Minh, summary, series, paged items and filter facets. SQL aggregates all matching rows. Chart bucketing uses parameterized PostgreSQL date_trunc with explicit timezone.

`public."AiUsageEntries"`: unique (RequestId,Attempt), indexes (CreatedAt,Id) and (Feature,CreatedAt); optional JobId/OwnerId, provider/model/provider response ID, typed status/error code, HTTP status, nullable input/output/thinking/cached tokens, duration and nullable decimal USD/source. No prompt, passage, response body, email, key or token fields. Admin DTO omits OwnerId.

Migration `20261225000909_AiUsageLedger` is additive. It copies available DokkaiUsage metadata once, preserves original IDs and nullable token counts, categorizes failures without copying raw diagnostic strings and leaves costs unknown. It does not infer older translation-worker tokens. The old usage endpoint/table remain for compatibility; `/admin/ai` uses the new full-range endpoint.

Dokkai records each service attempt, including parse/finish/content failures and cancellation, retaining provider metadata before content validation. Succeeded means the response passed content validation; it is not an assertion that the subsequent article transaction committed. Translation/quality/JLPT worker HTTP retries also record individual attempts with a shared logical request ID. `ResponseReceived` means transport completed with STOP; it does not mean dictionary content passed quality review or was saved. Worker business retry/write rules remain unchanged, and no worker was started for this change. Metadata writes are separate from dictionary-write counters; preview worker commands can therefore write usage while leaving dictionary data untouched.

Missing tokens are not zero; sums include only known values and expose missing metadata counts. Cached tokens are a subset, not an extra total. Gemini costs remain unknown unless a provider supplies billing metadata; no price guesses or claim of zero/free cost. Future providers must normalize reasoning/output semantics before using the shared envelope.

Recording is best effort if its database write fails (bounded 10 seconds, safe warning with request ID). A process crash or unavailable database can still leave missing usage; this ledger is not a billing authority. Unknown-cost timeouts must not be treated as refunded spend by a future budget system. No automatic retention deletion is introduced.

## UX review

ui-ux-pro-max decisions: clear period/model/feature filters; distinguish successful generation allowance from paid requests; show unknown costs explicitly; chart values also available in an accessible table; request details on demand; empty/error/loading states and keyboard controls. design-taste-frontend implementation uses existing tokens, ActionButton, FilterSelect and OhlaNeko. No new palette/font/landing animations. Mobile tables scroll inside constrained grid cards.

Real-browser checks use fixture responses only: 1440/1024/390px, empty state, automatic confirmation and invalid link, keyboard focus, no broken images/viewport overflow, Vietnamese/English email previews. One confirmation POST per mount. PostgreSQL fixtures check >1000-row totals, inclusive local-day boundaries, daily/monthly aggregation, page disjointness and unknown costs. Auth HTTP fixtures cover replay, tampered/wrong-email links, concurrent confirmation, admin usage authorization and absence of owner/key fields.

## Deployment sequence

1. Back up the intended database and verify the restored schema/history. Review this migration; do not reset dictionary/auth data.
2. Use the generated local `context/Ai_Usage_Ledger.sql` in the Neon database Query Tool after taking a production backup and verifying current_database()/migration history. The script is idempotent and contains schema plus metadata-copy SQL, no connection secrets. Alternatively regenerate this one-migration idempotent script with dotnet ef from the previous migration. Manually apply the reviewed migration to Neon before releasing this backend; CI's existing migration gate will otherwise block deployment. Never enable automatic startup migrations.
3. Release backend and frontend together in that order. Old email links still work. Set ConfirmationLifetimeHours only if changing the default; publish the PNG asset and retain Data Protection mounts. No new API key is required.
4. Confirm one registration/resend/reset using an operator-owned test account, invalid/expired/replayed links, and an Admin usage query. Only a deliberate live Dokkai generation consumes AI tokens. Verify ordinary-user quota remains success-only.
5. If old backend revisions keep generating between migration and cutover, their legacy-only usage is not automatically imported after the migration. Plan a controlled cutover or reconcile that bounded gap; do not blindly rerun inserts after new ledger recording begins.

Local main/test migration applied after backup: `data/database-backups/20261225T002316Z/` (custom-format dumps, ignored). Production/Neon was not changed and no commit/push/deploy was performed by this task.

## OpenRouter follow-up

The shared AiProviderUsage and call-record envelope prepare the provider boundary. Gemini remains selected; there is no OpenRouter HTTP integration, key-manager UI or placeholder configuration write. Next phase: Key Vault references/managed identity, redacted key rotation, model capability allowlist and presets, routing/fallback policy, privacy constraints, versioned audit, and atomic spend reservations with settlement. Admin personal-quota exemption must never bypass financial limits.

## Final verification

- Full backend suite: 478 passed, 0 failed/skipped, including PostgreSQL fixtures and auth HTTP tests.
- Frontend suite: 179 passed across 31 files; production build passed. Targeted lint on changed/new auth/usage files passed. Repository-wide lint still reports existing issues in unrelated components; this change does not claim to clear that baseline.
- Browser fixture review: 1440/1024/390px, no viewport overflow or broken images, keyboard focus, automatic confirmation exactly one POST, success/error/empty screens, vi/en email previews. SMTP delivery and paid/live AI generations were not triggered.
- Both local databases verified at 48 mapped tables after migration. Main/test backup paths are listed above; secrets and dumps remain ignored. Production Neon is unchanged.

Read-only local main smoke: 26 legacy DokkaiUsage rows, 26 ledger Dokkai rows, 26 requests in the current-month dashboard, zero pending migrations. The generated production SQL is a local ignored deployment artifact, not a committed database dump.
