# Backend layer refactor — completed

The Web API now uses feature controller -> BLL service interface/implementation -> DAL repository interface/implementation, with explicit constructors and readonly dependency fields. All six personal-learning modules have independent repositories: Dashboard, LearningSettings, Notebook, PersonalReading, Srs and Quiz. Program.cs registers all scoped pairs and the shared transaction/activity/dictionary dependencies.

Removed production LearningController, LearningService, LearningServiceBase, LearningRepository, ILearningRepository and LearningData. No marker-interface repository wrappers or generic data callbacks remain. Shared StudyService only provides business validation, clock, settings and activity coordination. DAL StudyUnitOfWork owns transaction lifecycle, per-owner advisory lock, SaveChanges and rollback; SrsRepository locks the card row before validating versions. Service callbacks only describe a transaction operation, never a DAL aggregate/query.

Request/response types are in BLL/DTOs/Learning. Services return typed DTOs, including explicit Quiz session/unavailable/insufficient variants and missing Reading state. Serialization tests protect their original JSON shape without adding discriminators. DTO mappings preserve existing properties and nullable values; current frontend routes and request bodies do not change.

DAL repositories perform owner filtering, Notebook search/pagination, Reading filters, Quiz lookups and Dashboard counts/history queries. SRS queue ordering and schedules, Quiz generation/scoring, statuses and timezone/streak rules remain in BLL. Shared dictionary queries are in IStudyDictionaryRepository; immutable audit/history snapshots and retry IDs are preserved.

Auth/Account remains IAccountService -> IAccountRepository/Identity. HTTP cookies, claims, CSRF, physical media responses and other framework adapters remain in API. Review list now has a concrete page DTO. Other functional web controllers/services/repositories use conventional readonly fields and constructors. WeatherForecast remains the unrelated template endpoint.

Existing behavior scenarios now compose real feature services through a test-only LearningTestClient under JapaneseAI.Tests/Support; there is no compatibility facade in application DI. Added architecture, typed-result serialization and Program DI tests. PostgreSQL tests exercise concurrent saves, ownership, retry and Quiz persistence. Model snapshot remains unchanged; no migration or main-DB write was required.

Worker AI/importer entry points were outside scope. No worker/API process was stopped or restarted, no AI calls were made, and no commit/push was performed. Restart/rebuild the API in Visual Studio when ready to use the new assembly.

Final verification: 366 backend tests passed with test-database persistence enabled, 0 failures/skips; 129 frontend tests and production frontend build passed. Program DI resolution, typed JSON variants, unchanged migration snapshot, concurrent persistence/retries and rollback after an already-saved change were verified. Static scan found no LearningData, ILearningRepository, legacy repository wrappers or Task<object> in production API/BLL/DAL. git diff --check passed.
