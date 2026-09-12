using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Research.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class R3PivotReplayIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_pivot_events_RunId_BasePivotId",
                schema: "research",
                table: "pivot_events",
                columns: new[] { "RunId", "BasePivotId" });

            migrationBuilder.CreateIndex(
                name: "IX_pivot_events_RunId_PreviousOppositePivotId",
                schema: "research",
                table: "pivot_events",
                columns: new[] { "RunId", "PreviousOppositePivotId" });

            // The legacy-safe R1 migration already created these named self-referencing
            // constraints as NOT VALID. This migration aligns the EF model and adds the
            // supporting indexes without replacing or validating legacy evidence.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION research.enforce_r3_pivot_graph()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                DECLARE
                    base_pivot research.pivot_events%ROWTYPE;
                    previous_pivot research.pivot_events%ROWTYPE;
                BEGIN
                    IF TG_OP = 'UPDATE' AND EXISTS (
                        SELECT 1
                        FROM research.pivot_events AS dependent
                        WHERE dependent."RunId" = OLD."RunId"
                          AND (dependent."BasePivotId" = OLD."PivotId"
                               OR dependent."PreviousOppositePivotId" = OLD."PivotId")
                    ) THEN
                        RAISE EXCEPTION 'Referenced pivot evidence cannot be updated.'
                            USING ERRCODE = '23514';
                    END IF;

                    IF NEW."PreviousOppositePivotId" IS NOT NULL THEN
                        SELECT * INTO previous_pivot
                        FROM research.pivot_events
                        WHERE "RunId" = NEW."RunId"
                          AND "PivotId" = NEW."PreviousOppositePivotId";

                        IF NOT FOUND THEN
                            RETURN NEW;
                        END IF;

                        IF previous_pivot."Level" <> 'Minor'
                           OR previous_pivot."Kind" = NEW."Kind"
                           OR previous_pivot."OccurrenceIndex" >= NEW."OccurrenceIndex" THEN
                            RAISE EXCEPTION 'Invalid previous opposite pivot graph metadata.'
                                USING ERRCODE = '23514';
                        END IF;
                    END IF;

                    IF NEW."Level" = 'Minor' THEN
                        IF NEW."BasePivotId" IS NOT NULL
                           OR NEW."RetracementConfirmationTimeUtc" IS NOT NULL
                           OR NEW."MacdSignChangeTimeUtc" IS NOT NULL THEN
                            RAISE EXCEPTION 'Invalid minor pivot graph metadata.'
                                USING ERRCODE = '23514';
                        END IF;

                        RETURN NEW;
                    END IF;

                    SELECT * INTO base_pivot
                    FROM research.pivot_events
                    WHERE "RunId" = NEW."RunId"
                      AND "PivotId" = NEW."BasePivotId";

                    IF NOT FOUND THEN
                        RETURN NEW;
                    END IF;

                    IF base_pivot."Level" <> 'Minor'
                       OR base_pivot."Kind" <> NEW."Kind"
                       OR base_pivot."OccurrenceIndex" <> NEW."OccurrenceIndex"
                       OR base_pivot."OccurrenceTimeUtc" <> NEW."OccurrenceTimeUtc"
                       OR base_pivot."Price" <> NEW."Price"
                       OR base_pivot."PreviousOppositePivotId" IS DISTINCT FROM NEW."PreviousOppositePivotId"
                       OR NEW."RetracementConfirmationTimeUtc" IS NULL
                       OR NEW."MacdSignChangeTimeUtc" IS NULL
                       OR NEW."RetracementConfirmationTimeUtc" <= NEW."OccurrenceTimeUtc"
                       OR NEW."MacdSignChangeTimeUtc" <= NEW."OccurrenceTimeUtc"
                       OR NEW."ConfirmationTimeUtc" <> GREATEST(
                            base_pivot."ConfirmationTimeUtc",
                            NEW."RetracementConfirmationTimeUtc",
                            NEW."MacdSignChangeTimeUtc") THEN
                        RAISE EXCEPTION 'Invalid major pivot graph metadata.'
                            USING ERRCODE = '23514';
                    END IF;

                    RETURN NEW;
                END;
                $function$;

                CREATE TRIGGER "TR_pivot_events_r3_graph"
                BEFORE INSERT OR UPDATE ON research.pivot_events
                FOR EACH ROW EXECUTE FUNCTION research.enforce_r3_pivot_graph();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_pivot_events_r3_graph" ON research.pivot_events;
                DROP FUNCTION IF EXISTS research.enforce_r3_pivot_graph();
                """);

            migrationBuilder.DropIndex(
                name: "IX_pivot_events_RunId_BasePivotId",
                schema: "research",
                table: "pivot_events");

            migrationBuilder.DropIndex(
                name: "IX_pivot_events_RunId_PreviousOppositePivotId",
                schema: "research",
                table: "pivot_events");
        }
    }
}
