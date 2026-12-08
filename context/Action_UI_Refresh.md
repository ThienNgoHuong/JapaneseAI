# Action UI refresh

UX decision (ui-ux-pro-max → design-taste-frontend): playful Japanese stationery/sticker accents with the existing paper/ink/seal/sage tokens. Add semantic outline icons to actions throughout the app, retaining labels and accessible names. Do not decorate quiz answers, script tiles, level filters or every navigation list item. Keep existing icons where present. Shared ActionButton/ActionLink use native button/Router Link semantics, preserve props/handlers/form type and expose loading/disabled states. No runtime label inference or DOM mutation to add icons.

Writing UI: compact mode group, framed square board with a brush cursor (32px SVG, hotspot at the bristle tip, pointer fallback). Do not move an overlay with the pointer or change geometry. Completed/preview states use a neutral cursor. Group model/undo/restart tools, distinguish completed vs saved vs save error. Keep all errors and retry with the same operation ID. Use a sticker check badge, collapse the long grading explanation into a small disclosure. No palette/font changes, no schema changes.


## Applied

- Shared ActionIcon / ActionButton / ActionLink in frontend components, 135 automatically reviewed action call sites plus WritingSummary navigation actions. Icons are chosen explicitly in source, never by runtime label matching. Existing icon-only actions, navigation tiles, JLPT selectors, quiz answer choices and kana tiles were preserved.
- Both button and link wrappers forward native props, refs, event handlers, labels and form behavior. Pending disables the button and exposes aria-busy. SVG is aria-hidden/focusable=false. Existing native submit behavior remains; specify type="button" for non-submit actions in forms.
- Writing tools and completion/error/retry panels are styled consistently; a small 筆 sticker and check seal add stationery character. Long grading information is behind an accessible disclosure. Input geometry, scoring and retry operation IDs were unchanged.
- Local brush asset `japaneseai-web/public/cursors/writing-brush.svg`, 32px, tip hotspot (2,30). Active board uses the brush with pointer fallback; completed/preview board uses default cursor. There is no moving DOM cursor overlay.
- Tokens SHA256 remains F297577A19E1964B1072BFD791BD5DD2FA05CFD21A45E41999C8436C8DC5F022. No palette/font changes, new packages, API/schema changes or database writes.

## Verification

- Frontend build passes; 145 tests pass, including native submit, loading lock, link semantics, drawing cancellation, save retry and existing feature tests.
- Headless browser: 36 English desktop/mobile screens across the main app and Auth/Admin groups, plus Vietnamese mobile reviews; no document overflow, broken images or runtime exceptions reported. Modal focus/Escape, dropdown language, lookup and flashcard flip checks pass.
- Drawing UI verified at 1440/390px with actual 日 KanjiVG geometry and mocked error/saved/pending save responses. Brush CSS/hotspot checked before drawing, default cursor after completion. Successful completion and reverse-stroke rejection retained. Screenshots under ignored .taste-skill/application-review/.
- The UI fixture server mocks writing POST responses only for explicit qaWriting=saved/pending test pages; it never connects to a database. Default mutating requests return 405.
- Real saving failure from the user's screenshot could not be reproduced because nothing was listening on localhost port 7161 when inspected. Saving failures remain visible; no backend guard or response was suppressed. Start the rebuilt backend to test real persistence.
