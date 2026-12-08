# Tatoeba English examples

UX decision (Pro Max → Taste): preserve Japanese/furigana/highlight as the primary line and show exactly one nonempty translation under it, in the header language, with the other language as fallback. Reuse current tokens/layout and source link; switching language needs no fetch. Shared ExampleSentences covers Vocabulary and Kanji details.

Storage: ExampleTranslations.Text plus Language (`vie` / `eng`). Migration renames the old VietnameseText column and labels existing rows `vie`; no example/index/furigana deletion. Unique (ExampleSentenceId,TatoebaId) remains unchanged.

Importer: API CLI `--import-tatoeba-english <directory>` reads official `eng_sentences.tsv` and `eng-jpn_links.tsv` (English ID then Japanese ID). Only existing Japanese sentences are enriched, in batches of 500. Existing English text is updated, duplicates skipped; other languages stay unchanged. Interrupted imports can be rerun. No AI.

Sources: https://tatoeba.org/en/downloads and https://downloads.tatoeba.org/exports/per_language/eng/. Tatoeba text is CC BY 2.0 FR unless separately specified; keep source links/attribution and obey the source license when redistributing. Downloaded files, manifests, logs and backups live under ignored data/.


## Applied and verified

- Main/test migrated. Backup before main migration: `data/database-backups/20261208T191520Z/` (main 76,394,028 bytes; test 13,285,887 bytes).
- Main unchanged: 6,115 Japanese sentences, 6,115 furigana records, 20,761 indices, 8,477 Vietnamese translations.
- Added 8,052 English translations for 5,846 existing Japanese sentences; 269 sentences without English retain Vietnamese fallback. Reimport verified 0 added/updated, no duplicates.
- Dataset/manifest: `data/tatoeba/english-20261209/`; rerun log there is ignored. Files downloaded from official exports dated 2026-12-05.
- 368 backend tests and 132 frontend tests passed; API/frontend builds passed. Both detail routes reviewed in English/Vietnamese at 1440/390px, with one displayed translation, no overflow or browser runtime errors. Shared source links retain Tatoeba attribution and CC BY 2.0 FR notice.
- Restart/rebuild any previously running backend after schema change (old binary references VietnameseText), then refresh frontend. Do not restart the user's API automatically.

## Future updates

From repository root, `python tools/download-tatoeba-english.py` downloads both official files into ignored `data/tatoeba/english-YYYYMMDD/`, with source/checksum manifest. Back up the main database before applying a new export. Build an isolated API with `dotnet build JapaneseAI.Api -c Release -o context/tatoeba-importer`, then run:

```powershell
dotnet context/tatoeba-importer/JapaneseAI.Api.dll --import-tatoeba-english data/tatoeba/english-YYYYMMDD --contentRoot JapaneseAI.Api --Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command Warning
dotnet context/database-setup/JapaneseAI.DatabaseSetup.dll --repo . --tatoeba-status
```

The import command must be its first argument. Runtime configuration comes from the API appsettings; the target name is printed and limited to the named main/test databases. It does not launch a web server or AI worker. Build the DatabaseSetup project first if its status binary is absent.

Example read-only SQL:

```sql
SELECT s."TatoebaId", s."JapaneseText",
 (SELECT t."Text" FROM public."ExampleTranslations" t
  WHERE t."ExampleSentenceId" = s."Id" AND t."Language" = 'vie'
  ORDER BY t."TatoebaId" LIMIT 1) AS "Vietnamese",
 (SELECT t."Text" FROM public."ExampleTranslations" t
  WHERE t."ExampleSentenceId" = s."Id" AND t."Language" = 'eng'
  ORDER BY t."TatoebaId" LIMIT 1) AS "English"
FROM public."ExampleSentences" s
ORDER BY s."TatoebaId" LIMIT 100;
```
