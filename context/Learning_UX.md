# Personal learning — UX decisions

2026-12-08. Pro Max advisory → Taste implementation; AGENTS.md and DESIGN.md prevail.

- Dashboard is the signed-in home. Lead with due reviews and a single Review action, then today's goal, real activity, and continue reading. Tabs separate history/settings from overview.
- Free flashcard study remains distinct from scheduled review. Reveal the answer before rating; label each rating with its next interval. Save each rating immediately. Never advance on failed save. Explain empty queues and daily new-card allowance.
- Quiz setup precedes a focused question screen. Four keyboard-accessible buttons, one locked answer, immediate feedback, explicit next question, recoverable active session. Show insufficient-pool counts before starting.
- Notebook entries use existing accessible modal infrastructure. Database saves deduplicate; unknown selections open an editable manual entry. Notes and Learning/Known remain user-controlled. Deletion requires confirmation and does not delete cards.
- My reading has independent bookmark and status filters. Article tools show bookmark, explicit completion/restart, saved position, and save/error status. Resume is an explicit action; normal opens do not jump.
- Use existing warm paper/ink/seal-red/sage tokens and typefaces. No marketing hero or scroll animations. Mobile stacks columns and wraps selection tools. Controls at least 44px; visible labels, focus, live status, retry, empty/loading states and reduced-motion support.
- All UI copy uses the existing VI/EN catalog. Dictionary/user content stays intact. No artificial time metrics or inferred mastery.


## Visual review — 2026-12-08, after main rollout

Pro Max findings: identical plain blocks weaken hierarchy; Notebook empty state provides no direct action; pagination appears with zero entries; filters are misaligned; Status is missing from the EN catalog. The existing palette/fonts remain authoritative.

Decisions for Taste implementation: use small Japanese seal/book motifs in compact page headings, the existing study-neko illustration for friendly empty states and a Quiz companion panel. Keep anime influence in supporting illustration rather than learning text. Dashboard streak becomes a flame badge (muted at zero), real count and readable label. Give other statistics contextual icons. Align Notebook filters in a labelled responsive toolbar; distinguish first entry from no filter matches, provide relevant actions, hide unnecessary pagination. Quiz setup uses form + companion columns and collapses on mobile. Use existing paper/accent/sage tokens, 44px targets and visible focus; avoid looping animation, palette replacement or marketing hero. Verify VI/EN, populated/empty states, modal flows and responsive routes in the browser.


Verification after this visual pass: 126 frontend tests pass (including first-entry vs filtered-empty, EN Status label, hidden empty pagination and accessible flame/count); production build and targeted ESLint pass. Read-only browser fixture review covered Dashboard, Notebook, My readings, SRS and Quiz at desktop/mobile plus English Notebook empty state at 320/1440px. No horizontal overflow, broken image or runtime exception observed. Notebook modal focus/fit/Escape, existing lookup and flip interactions passed. Existing token file hash unchanged. No backend or database changes in this visual pass.


Notebook/Quiz follow-up: Notebook editor now exposes one Meaning field, selected with the existing preferred-language/fallback rule when the modal opens. Changing UI language preserves the current draft; editing a legacy entry preserves its alternate stored meaning. No schema migration or dictionary overwrite is required. Vocabulary Quiz defaults to no JLPT filter (level=0) with explicit N5–N1 options retained; Kanji defaults to N5. The UI explains that unclassified vocabulary is excluded by an explicit level filter.

Reading controls review: separate status/percentage above a native labelled progress element, then wrap bookmark/complete/resume actions with 12px gaps. Keep completion manual. Use existing sage/paper tokens and a quiet saved-status row; do not let adjacent buttons join.
