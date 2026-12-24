# Frontend environment and pre-demo checks

Use japaneseai-web/.env locally (ignored); commit .env.example only. Restart Vite after editing env; rebuild production assets after changing VITE_* values. CI can supply the same public variables at build time.

- VITE_API_BASE_URL defaults to /api. Includes the /api prefix; do not configure only an origin. Covers auth/CSRF, dictionary, learning, Admin requests, Reading images and Kana audio.
- DEV_API_PROXY_TARGET is the backend origin for Vite development only. Vite proxy does not exist in the production build.
- VITE_KANJIVG_BASE_URL controls the public SVG upstream.
- VITE_* values are public in the browser. Keep Gemini, database, SMTP and storage credentials in backend/cloud secrets.
- Current cookie/CSRF behavior assumes same origin. Merely setting an absolute API domain does not enable cross-site login: credential, CORS, cookie and CSRF policies require a separate reviewed change.

Long-term hosting: use a separate production database, not japanese_ai_test_db. A free plan can host a real small project; its storage/compute/egress quotas are operational limits, not a reason to treat it as disposable. Establish tested backups and a paid upgrade path; import learning datasets and deliberately selected user data only. Never reset a production database as a test fixture.

Before cloud use, still configure persistent Data Protection keys, object storage for media, SMTP delivery, HTTPS proxy headers and production routing. The current Vite config is not a production reverse proxy. Dokkai background jobs require an always-running process or explicit wake-up mechanism.

No deploy, cloud resources or CI/CD have been created by this change.

## Verification 2026-12-24
Release frontend build passed; 454 backend tests including isolated PostgreSQL fixtures and 175 frontend tests passed. Gitleaks scanned 41 commits and dist: no leaks found. Exact comparison against five backend secret values found no bundle matches. npm audit --omit=dev reports zero vulnerabilities. Existing Reading tests emit duplicate fixture-key warnings; all pass. These checks do not verify actual Azure routing, SMTP delivery, cloud storage, or live Gemini output.
