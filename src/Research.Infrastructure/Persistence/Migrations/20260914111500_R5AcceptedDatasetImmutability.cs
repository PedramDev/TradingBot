using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Research.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class R5AcceptedDatasetImmutability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_candles_DatasetVersion_Symbol_Timeframe_OpenTimeUtc",
                schema: "research",
                table: "candles",
                columns: new[] { "DatasetVersion", "Symbol", "Timeframe", "OpenTimeUtc" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION research.reject_accepted_dataset_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                BEGIN
                    IF TG_TABLE_NAME = 'candles' THEN
                        IF TG_OP = 'INSERT' AND EXISTS (
                            SELECT 1
                            FROM research.dataset_definitions
                            WHERE "Version" = NEW."DatasetVersion"
                              AND "Symbol" = NEW."Symbol"
                              AND "Timeframe" = NEW."Timeframe") THEN
                            RAISE EXCEPTION 'accepted Research dataset rows are immutable'
                                USING ERRCODE = '55000';
                        ELSIF TG_OP = 'UPDATE' AND (
                            EXISTS (
                                SELECT 1
                                FROM research.dataset_definitions
                                WHERE "Version" = OLD."DatasetVersion"
                                  AND "Symbol" = OLD."Symbol"
                                  AND "Timeframe" = OLD."Timeframe") OR
                            EXISTS (
                                SELECT 1
                                FROM research.dataset_definitions
                                WHERE "Version" = NEW."DatasetVersion"
                                  AND "Symbol" = NEW."Symbol"
                                  AND "Timeframe" = NEW."Timeframe")) THEN
                            RAISE EXCEPTION 'accepted Research dataset rows are immutable'
                                USING ERRCODE = '55000';
                        ELSIF TG_OP = 'DELETE' AND EXISTS (
                            SELECT 1
                            FROM research.dataset_definitions
                            WHERE "Version" = OLD."DatasetVersion"
                              AND "Symbol" = OLD."Symbol"
                              AND "Timeframe" = OLD."Timeframe") THEN
                            RAISE EXCEPTION 'accepted Research dataset rows are immutable'
                                USING ERRCODE = '55000';
                        END IF;

                        IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                        RETURN NEW;
                    END IF;

                    RAISE EXCEPTION 'accepted Research dataset rows are immutable'
                        USING ERRCODE = '55000';
                END;
                $function$;

                CREATE TRIGGER trg_candles_immutable
                BEFORE INSERT OR UPDATE OR DELETE ON research.candles
                FOR EACH ROW EXECUTE FUNCTION research.reject_accepted_dataset_mutation();

                CREATE TRIGGER trg_dataset_definitions_immutable
                BEFORE UPDATE OR DELETE ON research.dataset_definitions
                FOR EACH ROW EXECUTE FUNCTION research.reject_accepted_dataset_mutation();

                CREATE OR REPLACE FUNCTION research.reject_accepted_source_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM research.dataset_definitions
                        WHERE "SourceId" = OLD."SourceId") THEN
                        RAISE EXCEPTION 'accepted Research dataset source provenance is immutable'
                            USING ERRCODE = '55000';
                    END IF;

                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END;
                $function$;

                CREATE TRIGGER trg_research_sources_accepted_dataset_immutable
                BEFORE UPDATE OR DELETE ON research.research_sources
                FOR EACH ROW EXECUTE FUNCTION research.reject_accepted_source_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_research_sources_accepted_dataset_immutable ON research.research_sources;
                DROP TRIGGER IF EXISTS trg_dataset_definitions_immutable ON research.dataset_definitions;
                DROP TRIGGER IF EXISTS trg_candles_immutable ON research.candles;
                DROP FUNCTION IF EXISTS research.reject_accepted_source_mutation();
                DROP FUNCTION IF EXISTS research.reject_accepted_dataset_mutation();
                """);

            migrationBuilder.DropIndex(
                name: "IX_candles_DatasetVersion_Symbol_Timeframe_OpenTimeUtc",
                schema: "research",
                table: "candles");
        }
    }
}
