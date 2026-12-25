# Production deployment

Frontend: https://ohlajapa.vercel.app (Vercel Git integration). Backend: ohlajapa-api-prod in ohlajapa-env-kr, Korea Central. Keep the old Express app until the replacement deployment is verified.

The backend workflow runs on main pushes and manual dispatch from main. GitHub environment production supplies AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID, AZURE_RESOURCE_GROUP=rg-japaneseai-prod, AZURE_CONTAINER_APP=ohlajapa-api-prod, AZURE_ACR_NAME and AZURE_ACR_LOGIN_SERVER. OIDC identity needs deployment rights and permission to read the app database secret; the current resource-group Contributor assignment includes that permission.

Flow: backend unit tests, image build, Azure login, read-only migration gate, image push, image-only deployment, exact new revision readiness, CSRF endpoint check. Production deploys are serialized. Existing mounts, secrets, runtime variables and the disabled Dokkai worker are preserved. No production migrations run automatically.

The image supports `dotnet JapaneseAI.Api.dll --check-migrations`. This command exits before administrator bootstrap and hosted workers. Exit 0 means no pending migrations or unrecorded model changes; 1 means migration/model work is required; 2 means the check failed. Database errors are redacted. For a pending migration, back up production, review/apply it manually, and rerun the workflow. Never modify migration history just to unblock deployment.

The workflow reads postgres-connection from Azure into process memory, masks it before running the container and passes it by environment-variable name. Do not enable shell tracing, print connection values, or upload environment files. No database secret belongs in VITE_* settings.

The frontend currently deploys independently through Vercel Git integration; this workflow does not enforce backend-before-frontend deployment ordering. A unified pipeline requires Vercel deployment credentials and disabling duplicate automatic production deployments first.

Auth__FrontendUrl must be https://ohlajapa.vercel.app. Email requires production SMTP configuration. AI generation stays unavailable while DokkaiWorker__Enabled=false; enable only after provider and compute-budget configuration. The deployment checks do not prove email delivery or live AI output. CI failures after a deploy require inspecting the new revision; no automatic database rollback is performed.

## Verification — 2026-12-25

454 backend tests passed, including isolated PostgreSQL fixtures. Workflow YAML and all eight shell scripts parsed successfully. Read-only migration checks against the test database returned 0 for up-to-date history and 1 with history hidden by a separate search path; an unreachable database returned 2 without connection details. Docker image built; its migration command also returned the expected redacted exit 2 against a deliberately unreachable endpoint. Gitleaks found no secrets in the pending changes. The updated workflow has not yet been run on GitHub or deployed to production.


## Dokkai production activation

Store the Gemini key as the Azure Container App secret dokkai-gemini-key; bind DokkaiAi__ApiKey to that secret. Set DokkaiAi__AllowedModels__0=gemini-3.5-flash-lite only when available to the selected Google project. Admin settings must use the same model. Verify RPM, TPM and daily request limits in AI Studio; application quotas do not replace provider limits.

For initial use, set DokkaiWorker__Lanes=1 and DokkaiWorker__PollIntervalSeconds=5, with replica min 0/max 1. Code defaults remain 10 lanes/2 seconds for compatibility. Lane count is clamped to 1–10 and interval to 1–60 seconds. The global DB concurrency/RPM limits and lease/cancel checks are unchanged. Enable with DokkaiWorker__Enabled=true only after checking the restored queue and configuring Admin limits. Real provider calls consume tokens even when a result fails validation or a request is cancelled.

Scale-to-zero saves idle resources but does not guarantee processing while no replica is running. Durable pending jobs resume on a later wake-up, subject to their existing expiration and retry limits. Keep the generation page open for the first test. Always-on processing requires a running worker or a separate wake-up/job architecture and compute-budget planning. Neon compute is consumed whenever background DB polling is active.

Suggested initial Admin settings: daily successful generations 3 for ordinary users, concurrency 1, RPM 1 (subject to the actual Google quota), queue capacity 10, retries at most 1. Check/cancel stale restored jobs in Admin before enabling processing. Admin bypasses personal daily quota, not provider limits. Start with one N5 short passage and verify persistence, answers/history and AI usage. Automated tests never call Gemini.


## Korea Central cutover — 2026-12-25

The owner authorized downtime and deletion/recreation of the production Container App and standard environment. The old standard environment ohlajapa-env-standard was deleted; production now uses ohlajapa-env-kr in koreacentral. App name and resource group remain ohlajapa-api-prod / rg-japaneseai-prod, so GitHub target variables and the workflow target guards stay valid. Vercel /api routes to https://ohlajapa-api-prod.salmonmushroom-40f6c293.koreacentral.azurecontainerapps.io. Public frontend remains https://ohlajapa.vercel.app.

The Azure Students policy currently permits eastasia, indiasouthcentral, koreacentral, malaysiawest and uaenorth. This subscription has a separate GLOBAL cap of one standard Container Apps environment; a free per-region quota does not imply a second environment can be created. Check both before proposing a migration. East Asia outbound Gemini requests were explicitly rejected as unsupported location; a minimal request made INSIDE the new Korea container returned HTTP 200.

Neon, ACR, Storage Account, existing Data Protection keys, audio/images and both user-assigned identities are retained. Three encrypted application secrets were round-trip verified before deletion and restored without logging their values. The encrypted backup and migration tooling stay outside Git. Three file shares are reused across regions, with the previous UID/GID and access modes. Mount file reads and the CSRF endpoint were verified in Korea. Existing Express quickstart app/environment are separate and were not deleted in this cutover.

Cross-region ACR/Files usage can incur latency and transfer costs. Min replicas remains 0/max 1; Dokkai polling is 1 lane every 5 seconds. Do not put any secret into Vercel configuration or source files.


## Pending release: Auth email and AI Usage ledger

The working tree adds migration 20261225000909_AiUsageLedger (new AiUsageEntries table and metadata-only legacy backfill). It is applied to LOCAL main/test only, with backup; Neon production still requires manual application before CI can deploy. See Auth_Email_AI_Usage.md for the rollout sequence and usage gap if old workers run between migration and code cutover. No commit/push/deploy was performed for this change. Auth:ConfirmationLifetimeHours defaults to 24; deploy the Auth/Assets/study-neko.png CID resource and preserve Data Protection mounts. Frontend adds /email-confirmed and a real /admin/ai usage dashboard. No OpenRouter secret is needed yet.
