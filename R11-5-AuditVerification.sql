BEGIN TRANSACTION READ ONLY;

SELECT
    "Id",
    "EntityId",
    "EntityType",
    "TargetLanguage",
    "Status",
    "ReviewStatus",
    "AIQualityStatus",
    "AIReviewJson" IS NOT NULL AS "HasAIReviewJson",
    "AIReviewedAt" IS NOT NULL AS "HasAIReviewedAt",
    "AIReviewSourceHash" IS NOT NULL AS "HasAIReviewSourceHash"
FROM "AITranslationRecords"
WHERE "EntityType" = 'Kanji'
  AND "TargetLanguage" = 'vie'
  AND "EntityId" IN (1, 6)
ORDER BY "EntityId", "Id";

SELECT
    "EntityId",
    COUNT(*) AS "AuditCount"
FROM "AITranslationRecords"
WHERE "EntityType" = 'Kanji'
  AND "TargetLanguage" = 'vie'
  AND "EntityId" IN (1, 6)
GROUP BY "EntityId"
ORDER BY "EntityId";

ROLLBACK;
