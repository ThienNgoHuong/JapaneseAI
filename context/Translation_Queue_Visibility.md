# Translation queue visibility and script selection — 2026-12-09

Root cause: the original Kanji review queue required AIQualityStatus Approved/NeedsReview plus persisted AIReviewJson, reviewed-at and source hash. Translation workers do not produce that quality evidence. They write Completed / PendingReview / NotReviewed. Vocabulary translation audits use EntityType VocabularySense (sense ID, not vocabulary ID). The old queue was Kanji-only.

Read-only main DB inventory found 10,384 Kanji and 253,984 VocabularySense translation audits, all Completed/PendingReview/NotReviewed and without AIReviewJson. A main-DB service probe in a READ ONLY transaction confirmed both first pages (25 rows), next cursors and readable translation snapshots; zero tracked writes. No audit flags were changed and no worker was started, paused or stopped. VocabularyJlpt audits are excluded explicitly.

## New read-only admin view

- `/admin/kanji-reviews` now shows AdminTranslationReviewPage with Kanji/Vocabulary tabs and cursor paging. Sidebar label: AI translations. Vocabulary counts are senses, not unique words. Detail modal shows saved Vietnamese snapshot, current dictionary English and current Vietnamese. Missing/unreadable payload is reported, never fabricated.
- GET `/api/admin/translation-queue?type=Kanji|VocabularySense&after=0&limit=25` and GET `/api/admin/translation-queue/{auditId}` require Admin. Pending filter is Completed + PendingReview + TargetLanguage vie. NotReviewed is intentionally included; no quality success is inferred from completion.
- Controller → ITranslationQueueService → ITranslationQueueRepository; AsNoTracking projections, page size max 50. No schema migration, write endpoint or main-DB mutation.
- The legacy quality/human-review UI is at `/admin/kanji-quality-reviews`. Its existing `/api/admin/kanji-reviews` API and Development/loopback/test-write/hash/evidence guards remain unchanged. The new view does not grant main-DB approval or autoapprove missing evidence.

## Script selection

- Hiragana/Katakana start unselected, including after switching sound groups. An explicit resume `symbol` URL can select a character; plain entry does not. Kanji writing also starts with a choose-character prompt.
- Clicking a character selects it and cancels/clears the prior audio, without playback or audio spinner. A separate 44px speaker button plays audio; it keeps the speaker icon and aria-busy rather than replacing it with a loading UI. Native playback controls remain hidden.

## Verification

382 backend and 154 frontend tests passed; API/frontend builds passed. Coverage includes NotReviewed visibility, VocabularySense payloads, excluding VocabularyJlpt and unfinished audits, immutable review status, no quality approval, admin authorization, initial empty selection, explicit audio playback and no spinner on selecting a character. Browser reviews at 1440/390px covered both Kana pages, new queue and existing admin pages. Tests write isolated fixtures only; JLPT worker/code/config were not changed.

Restart/rebuild the backend and refresh frontend to load the new endpoint and route. This task does not migrate the database or require rerunning translation workers.
