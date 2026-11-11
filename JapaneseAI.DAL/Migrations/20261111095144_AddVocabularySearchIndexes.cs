using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddVocabularySearchIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        CREATE EXTENSION IF NOT EXISTS pg_trgm;

        CREATE INDEX IF NOT EXISTS "IX_Vocabularies_Word_Trgm"
        ON "Vocabularies"
        USING GIN ("Word" gin_trgm_ops);

        CREATE INDEX IF NOT EXISTS "IX_Vocabularies_Reading_Trgm"
        ON "Vocabularies"
        USING GIN ("Reading" gin_trgm_ops);

        CREATE INDEX IF NOT EXISTS "IX_Vocabularies_Meaning_Trgm"
        ON "Vocabularies"
        USING GIN ("Meaning" gin_trgm_ops);

        CREATE INDEX IF NOT EXISTS "IX_VocabularyKanjiForms_Text_Trgm"
        ON "VocabularyKanjiForms"
        USING GIN ("Text" gin_trgm_ops);

        CREATE INDEX IF NOT EXISTS "IX_VocabularyReadings_Reading_Trgm"
        ON "VocabularyReadings"
        USING GIN ("Reading" gin_trgm_ops);

        CREATE INDEX IF NOT EXISTS "IX_VocabularyGlosses_Meaning_Trgm"
        ON "VocabularyGlosses"
        USING GIN ("Meaning" gin_trgm_ops);
        """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        DROP INDEX IF EXISTS "IX_VocabularyGlosses_Meaning_Trgm";
        DROP INDEX IF EXISTS "IX_VocabularyReadings_Reading_Trgm";
        DROP INDEX IF EXISTS "IX_VocabularyKanjiForms_Text_Trgm";
        DROP INDEX IF EXISTS "IX_Vocabularies_Meaning_Trgm";
        DROP INDEX IF EXISTS "IX_Vocabularies_Reading_Trgm";
        DROP INDEX IF EXISTS "IX_Vocabularies_Word_Trgm";
        """);
        }
    }
}
