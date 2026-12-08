# Writing practice

UX decisions (ui-ux-pro-max before design-taste-frontend): existing Scripts tabs gain Learn / Writing modes; the existing character list remains the selector. Desktop puts a square writing board beside the selector; mobile stacks them. One primary next-character action after completion, secondary undo/reset/hint/model controls. Preserve tokens, audio and learn animations; no x/x stroke counter. Pointer canvas has a text label, feedback live region and focusable controls; drawing itself requires a pointer. Local geometric checking is practice feedback, not handwriting recognition or a competitive score.

Use 32 points resampled by arc length, mean error <= .08, start/end <= .15, coverage within .10 >= .8, length ratio .5–1.8. A touch shorter than .015 is ignored. Coordinates are normalized to the board; the SVG viewBox and complete ancestor transforms must be preserved. Hints do not count as independent mastery. No AI, no trace/image storage. Only completed authenticated attempts save; guests can practice without POST. Save retries reuse an operation UUID. Account-scoped history feeds dashboard and streak, never SRS review counts.


## Storage and HTTP contract

`public."WritingAttempt"`: Id, OwnerId, OperationId, Script, Symbol, Mode, DurationSeconds, StrokeAttempts, Hints, CompletedAt, LocalDate. Unique (OwnerId,OperationId); owner/script/completion index. Results contain one symbol that exists in the selected script in the dictionary. Bounds: duration 0–7200 seconds, attempts 1–10000, hints 0–10000. OperationId must be nonempty. Same ID and body returns the prior result, different body returns 409. Timestamps/timezone dates are server-owned; no client OwnerId accepted. Attempt plus activity save in one per-owner transaction.

- `POST /api/me/writing-practice/attempts` body: `{operationId,script,symbol,mode,durationSeconds,strokeAttempts,hints}`; mode trace/free, script hiragana/katakana/kanji. Returns `{id,script,symbol,mode,durationSeconds,strokeAttempts,hints,completedAt}`.
- `GET /api/me/writing-practice/progress[?script=kanji]` returns `{attempts,characters,today,latest}`. Latest is nullable. Queries only authenticated owner.
- Guests use public Scripts routes and read-only character/audio/list endpoints, but never submit attempts. Other application routes and private APIs retain auth guards. Expired sessions cannot write. CSRF stays enabled on writes.

## Geometry and dataset notes

The board samples SVG paths through browser geometry. Kanji path transforms compose ancestor-to-child; viewBox scales coordinates into a normalized square. AnimCJK's extra clip segments are alternate paths for the same physical stroke, so first median is the reference (preserve original dataset). Attribution remains AnimCJK/FM-SH LGPL 3.0+ and KanjiVG CC BY-SA 3.0; original source files/licenses are unchanged.

Before length comparison, Douglas–Peucker simplification at .01 board units removes pointer jitter. Backtracking exceeding .02 along the chord is preserved so scribbling back and forth cannot pass as one straight stroke. Long live traces are decimated above 2048 points. Shape evaluation then resamples to 32 points. Fixed thresholds are practice heuristics, not AI/OCR or calligraphy grading. Rare Kanji without KanjiVG paths show an unavailable/retry state and are not graded.

## Verification and rollout

- Migration applied to test, all tests run, main/test backups made, then main migrated. Both verified with 40 mapped tables. Backup directory `data/database-backups/20261208T201558Z/`: main 77,505,553 bytes, test 13,288,778 bytes.
- 377 backend tests pass: idempotence, conflicting retry, concurrent Postgres retries, owner filtering, input validation, activity creation, no SRS review increment, public reads and private-write guards.
- 142 frontend tests pass: geometric acceptance/rejection, reversed direction, wrong shape, jitter, short taps, cancellation, guest completion without POST, failed save retry retaining operation ID, language switching without clearing drawing, existing app regression tests.
- Browser verification in `context/writing-browser.json`: Hiragana あ, Katakana ア and actual KanjiVG 日, mouse at 1440px and touch emulation at 390px. All complete, reversed strokes rejected, no horizontal overflow. 419 repository Kana stroke jitter probes pass. This is simulated input, not physical touchscreen handwriting testing.
- `node tools/ui-review-server.mjs` then `node tools/writing-review-browser.mjs` from frontend root repeats the read-only browser audit. Fixtures never connect to the DB or accept writes. UI review crops under `.taste-skill/application-review/writing-*.png` are ignored artifacts.
- API isolated build `context/writing-api/`; no user API/worker stopped, no AI worker run, no commit or push. Restart/rebuild the running backend and refresh frontend to use the new endpoints.

## User test

1. Open Japanese Scripts → Hiragana, Katakana or Kanji → Writing practice.
2. Choose a character; Kanji supports the existing JLPT filters and search. Write the next expected stroke with a mouse, pen or touch.
3. Switch Trace the model / Write from memory, use Hint / Watch the model, Undo an accepted stroke, or Replay to restart.
4. Finish all strokes. Guests see a sign-in link; authenticated results save and show on Dashboard with Continue practice. If saving fails, retry before advancing; no need to redraw.
5. Resize the page, switch English/Vietnamese and try a reversed stroke. Drawing should remain stable and incorrect direction should be rejected.

Read-only SQL to inspect progress:

```sql
SELECT "Script", "Symbol", "Mode", "DurationSeconds", "StrokeAttempts", "Hints", "CompletedAt"
FROM public."WritingAttempt"
ORDER BY "CompletedAt" DESC LIMIT 50;
```
