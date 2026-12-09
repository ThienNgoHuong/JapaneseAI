-- PostgreSQL / JapaneseAI. READ ONLY. Run in japanese_ai_db or japanese_ai_test_db.
-- JLPT is stored as integer: 5=N5 (easiest), 1=N1 (hardest).
BEGIN TRANSACTION READ ONLY;

-- 1. Inventory by level, including levels with no rows.
WITH levels AS (SELECT generate_series(5,1,-1) AS level),
v AS (SELECT "JlptLevel" AS level,count(*) AS total FROM public."Vocabularies" GROUP BY 1),
k AS (SELECT "JlptLevel" AS level,count(*) AS total FROM public."Kanjis" GROUP BY 1)
SELECT 'N'||l.level AS "JLPT",coalesce(v.total,0) AS "VocabularyCount",coalesce(k.total,0) AS "KanjiCount"
FROM levels l LEFT JOIN v USING(level) LEFT JOIN k USING(level) ORDER BY l.level DESC;

-- 2. Unclassified / invalid levels.
SELECT 'Vocabulary' AS "Entity",count(*) FILTER (WHERE "JlptLevel" IS NULL) AS "NullLevel",
       count(*) FILTER (WHERE "JlptLevel" NOT BETWEEN 1 AND 5) AS "InvalidLevel"
FROM public."Vocabularies"
UNION ALL
SELECT 'Kanji',count(*) FILTER (WHERE "JlptLevel" IS NULL),
       count(*) FILTER (WHERE "JlptLevel" NOT BETWEEN 1 AND 5)
FROM public."Kanjis";

-- 3. Vocabulary details. EDIT THESE FOUR VALUES:
-- level: 1..5, or NULL for all levels; only_missing: true for null/invalid only.
-- page_size/page_offset: pagination, e.g. 100 / 0, then 100 / 100.
WITH params AS (SELECT 3::integer AS level,false AS only_missing,100 AS page_size,0 AS page_offset),
chosen AS (
 SELECT v.* FROM public."Vocabularies" v CROSS JOIN params p
 WHERE (p.only_missing AND (v."JlptLevel" IS NULL OR v."JlptLevel" NOT BETWEEN 1 AND 5))
    OR (NOT p.only_missing AND (p.level IS NULL OR v."JlptLevel"=p.level))
 ORDER BY v."Id" LIMIT (SELECT page_size FROM params) OFFSET (SELECT page_offset FROM params)
)
SELECT v."Id",v."Word",v."JlptLevel",
 (SELECT string_agg(DISTINCT f."Text",' / ') FROM public."VocabularyKanjiForms" f WHERE f."VocabularyId"=v."Id") AS "KanjiForms",
 (SELECT string_agg(DISTINCT r."Reading",' / ') FROM public."VocabularyReadings" r WHERE r."VocabularyId"=v."Id") AS "Readings",
 v."Reading" AS "LegacyReading",v."Meaning" AS "LegacyMeaning",
 (SELECT string_agg(DISTINCT m.meaning,'; ') FROM (
    SELECT g."Meaning" AS meaning,g."Language" AS lang FROM public."VocabularySenses" s
    JOIN public."VocabularyGlosses" g ON g."VocabularySenseId"=s."Id" WHERE s."VocabularyId"=v."Id"
    UNION ALL SELECT s."Meaning",s."Language" FROM public."VocabularySenses" s WHERE s."VocabularyId"=v."Id"
  ) m WHERE m.lang IN ('vie','vi') AND nullif(trim(m.meaning),'') IS NOT NULL) AS "VietnameseMeanings",
 (SELECT string_agg(DISTINCT m.meaning,'; ') FROM (
    SELECT g."Meaning" AS meaning,g."Language" AS lang FROM public."VocabularySenses" s
    JOIN public."VocabularyGlosses" g ON g."VocabularySenseId"=s."Id" WHERE s."VocabularyId"=v."Id"
    UNION ALL SELECT s."Meaning",s."Language" FROM public."VocabularySenses" s WHERE s."VocabularyId"=v."Id"
  ) m WHERE m.lang IN ('eng','en') AND nullif(trim(m.meaning),'') IS NOT NULL) AS "EnglishMeanings"
FROM chosen v ORDER BY v."Id";

-- 4. Kanji details. Change parameters independently of section 3.
WITH params AS (SELECT 3::integer AS level,false AS only_missing,100 AS page_size,0 AS page_offset),
chosen AS (
 SELECT k.* FROM public."Kanjis" k CROSS JOIN params p
 WHERE (p.only_missing AND (k."JlptLevel" IS NULL OR k."JlptLevel" NOT BETWEEN 1 AND 5))
    OR (NOT p.only_missing AND (p.level IS NULL OR k."JlptLevel"=p.level))
 ORDER BY k."Id" LIMIT (SELECT page_size FROM params) OFFSET (SELECT page_offset FROM params)
)
SELECT k."Id",k."Literal",k."JlptLevel",k."StrokeCount",
 (SELECT string_agg(DISTINCT r."Reading",' / ') FROM public."KanjiReadings" r WHERE r."KanjiId"=k."Id" AND r."Type"='On') AS "On",
 (SELECT string_agg(DISTINCT r."Reading",' / ') FROM public."KanjiReadings" r WHERE r."KanjiId"=k."Id" AND r."Type"='Kun') AS "Kun",
 (SELECT string_agg(DISTINCT r."Reading",' / ') FROM public."KanjiReadings" r WHERE r."KanjiId"=k."Id" AND r."Type"='Nanori') AS "Nanori",
 (SELECT string_agg(DISTINCT r."Reading",' / ') FROM public."KanjiReadings" r WHERE r."KanjiId"=k."Id" AND r."Type"='SinoVietnamese') AS "SinoVietnamese",
 (SELECT string_agg(DISTINCT m."Meaning",'; ') FROM public."KanjiMeanings" m WHERE m."KanjiId"=k."Id" AND m."Language" IN ('vie','vi')) AS "VietnameseMeanings",
 (SELECT string_agg(DISTINCT m."Meaning",'; ') FROM public."KanjiMeanings" m WHERE m."KanjiId"=k."Id" AND m."Language" IN ('eng','en')) AS "EnglishMeanings"
FROM chosen k ORDER BY k."Id";

COMMIT;
