# Production deployment

Frontend: https://ohlajapa.vercel.app (Vercel Git integration). Backend: ohlajapa-api-prod in ohlajapa-env-standard, East Asia. Keep the old Express app until the replacement deployment is verified.

The backend workflow runs on main pushes and manual dispatch from main. GitHub environment production supplies AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID, AZURE_RESOURCE_GROUP=rg-japaneseai-prod, AZURE_CONTAINER_APP=ohlajapa-api-prod, AZURE_ACR_NAME and AZURE_ACR_LOGIN_SERVER. OIDC identity needs deployment rights and permission to read the app database secret; the current resource-group Contributor assignment includes that permission.

Flow: backend unit tests, image build, Azure login, read-only migration gate, image push, image-only deployment, exact new revision readiness, CSRF endpoint check. Production deploys are serialized. Existing mounts, secrets, runtime variables and the disabled Dokkai worker are preserved. No production migrations run automatically.

The image supports `dotnet JapaneseAI.Api.dll --check-migrations`. This command exits before administrator bootstrap and hosted workers. Exit 0 means no pending migrations or unrecorded model changes; 1 means migration/model work is required; 2 means the check failed. Database errors are redacted. For a pending migration, back up production, review/apply it manually, and rerun the workflow. Never modify migration history just to unblock deployment.

The workflow reads postgres-connection from Azure into process memory, masks it before running the container and passes it by environment-variable name. Do not enable shell tracing, print connection values, or upload environment files. No database secret belongs in VITE_* settings.

The frontend currently deploys independently through Vercel Git integration; this workflow does not enforce backend-before-frontend deployment ordering. A unified pipeline requires Vercel deployment credentials and disabling duplicate automatic production deployments first.

Auth__FrontendUrl must be https://ohlajapa.vercel.app. Email requires production SMTP configuration. AI generation stays unavailable while DokkaiWorker__Enabled=false; enable only after provider and compute-budget configuration. The deployment checks do not prove email delivery or live AI output. CI failures after a deploy require inspecting the new revision; no automatic database rollback is performed.

## Verification — 2026-12-25

454 backend tests passed, including isolated PostgreSQL fixtures. Workflow YAML and all eight shell scripts parsed successfully. Read-only migration checks against the test database returned 0 for up-to-date history and 1 with history hidden by a separate search path; an unreachable database returned 2 without connection details. Docker image built; its migration command also returned the expected redacted exit 2 against a deliberately unreachable endpoint. Gitleaks found no secrets in the pending changes. The updated workflow has not yet been run on GitHub or deployed to production.
