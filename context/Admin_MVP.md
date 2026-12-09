# Admin MVP

UX (ui-ux-pro-max first → design-taste-frontend): dedicated simple admin shell, Overview / Users / Kanji review / AI & Usage, account and exit-to-learning in footer. Use existing tokens, ActionButton, FilterSelect and focus-trapped modal. User table is paginated/searchable, cards on mobile. Distinguish empty, loading and error states. AI page is an explicitly disconnected UI preview, no fake token figures or model writes. No palette/font replacement.

Backend follows Controller → Service → Repository/Identity; one JapaneseAIDbContext. Bootstrap configuration creates Admin once; no password overwrite, no promotion of a colliding normal user. IsDisabled is independent of temporary Identity lockout and password resets. Admin writes preserve CSRF, per-owner review write restrictions remain unchanged.


## Configuration and first login

Edit `JapaneseAI.Api/appsettings.json` locally (ignored by Git). The section is already present, disabled and without credentials:

```json
"AdminBootstrap": {
  "Enabled": true,
  "Email": "YOUR_ADMIN_EMAIL",
  "DisplayName": "Administrator",
  "Password": "YOUR_STRONG_PASSWORD"
}
```

Use a valid email and an Identity-compatible password: at least 8 characters without character-composition requirements, no more than 128 characters. Restart/rebuild the backend after editing. Bootstrap runs only on normal API startup (not importer CLI), after schema setup; it never runs migrations. On success, sign in through the existing Login page; the Admin role takes you to `/admin`. Set Enabled=false afterwards if desired; the DB account remains. The configured password is only for initial creation. To change an existing password, use the ordinary password-reset flow. Changing appsettings will not replace it.

An existing Admin email is preserved; an existing normal-user email is rejected without promotion. Choose a different email if there is a collision. Invalid enabled config fails startup with a configuration message, never the password value. Role/account creation is one DB transaction with a PostgreSQL advisory lock for concurrent starts; failure rolls back partial provisioning.

## API and account behavior

- GET `/api/admin/overview`: totalUsers, disabledUsers, confirmedUsers, admins.
- GET `/api/admin/users?q=&disabled=&page=1&pageSize=20`: items,total,page,pageSize; max page size 50, query max 100 characters. disabled is optional true/false.
- GET `/api/admin/users/{id}`: email, displayName, roles, email confirmation, admin suspension, creation and temporary lockout dates, concurrency version. No hashes, reset tokens or security stamps are returned.
- PATCH `/api/admin/users/{id}` with `{displayName,version}`: display name trimmed, 1–80 characters.
- PUT `/api/admin/users/{id}/status` with `{isDisabled,version}`: rejects self/Admin targets; changes security stamp so existing sessions are invalid on their next request. No role assignment or deletion endpoints exist.
- GET requires Admin; mutations require Admin and existing CSRF token. Returns 400 invalid input/protected target, 404 missing account, 409 stale version. The UI keeps errors visible and offers refresh.
- IsDisabled is separate from Identity LockoutEnd. Password reset may clear temporary bad-password lockout but never the administrative suspension.

The AI page keeps provider/model preview input and usage period/model filters local. Apply is disabled, token cards show Not collected, and the history table is empty with an explanation. No AI requests are made and no keys/config are fetched.

## Rollout and verification

- Test migration applied first; backend integration tests provision only isolated test users and clean them up.
- Main/test backed up before main migration to `data/database-backups/20261209T102520Z/` (main 82,714,486 bytes, test 13,287,230 bytes). Main/test verified against 40 mapped tables; no existing accounts disabled or promoted.
- API/front-end builds pass. 380 backend tests pass including create-once bootstrap, password preservation, collision rejection, invalid config, Admin authorization, CSRF, stale edit rejection, disabling active sessions, reset-password suspension preservation and re-enabling sign-in.
- Frontend regression tests cover user details/edit/confirmation, AI preview making no writes, default Admin redirect and normal-user guards. Browser audit covered Admin overview/users/AI/Kanji, empty/error states at 1440/390px; no horizontal overflow or runtime exceptions reported. Existing Kanji write restrictions remain intact.
- Browser fixtures contain sample user counts only in the read-only local audit server, never in live API responses. Artifacts under `.taste-skill/application-review/` are ignored.
- No worker, paid AI call, commit or push. Bootstrap remains disabled in real appsettings until the owner supplies credentials.

## Manual test

1. Fill the local AdminBootstrap section, restart BE, sign in with that email/password. You should reach /admin.
2. Search/filter users, inspect a record, edit its display name; verify a second tab with a stale version receives a reload prompt.
3. Sign in as an ordinary user in another browser/profile, disable it as Admin, then request a protected page: the session should lose access. Re-enable and sign in again.
4. Verify self/Admin disable controls are unavailable, regular users cannot open admin APIs, and Kanji review is still local/test-limited.
5. Visit AI & Usage: all usage values must say Not collected, Apply stays disabled, typing preview/filter fields must not make model/config writes.

Final verification: 380 backend tests and 151 frontend tests passed. Tokens unchanged; Admin code is lazy-loaded separately from the learning pages.
