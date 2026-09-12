using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Research.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class R4DeterministicMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "Value",
                schema: "research",
                table: "metric_values",
                type: "numeric(28,12)",
                precision: 28,
                scale: 12,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(28,12)",
                oldPrecision: 28,
                oldScale: 12);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "UX_metric_values_r4_natural_identity"
                ON research.metric_values
                (
                    "RunId",
                    "MetricVersion",
                    "Name",
                    "Scope",
                    COALESCE("Symbol", ''),
                    COALESCE("Timeframe", ''),
                    COALESCE("Session", ''),
                    COALESCE("Regime", ''),
                    COALESCE("CalendarYear", -1)
                )
                WHERE "MetricVersion" = 'r4-v1';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS research."UX_metric_values_r4_natural_identity";

                DO $block$
                BEGIN
                    IF EXISTS (SELECT 1 FROM research.metric_values WHERE "Value" IS NULL) THEN
                        RAISE EXCEPTION 'Cannot downgrade while undefined metric values exist.';
                    END IF;
                END;
                $block$;
                """);

            migrationBuilder.AlterColumn<decimal>(
                name: "Value",
                schema: "research",
                table: "metric_values",
                type: "numeric(28,12)",
                precision: 28,
                scale: 12,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(28,12)",
                oldPrecision: 28,
                oldScale: 12,
                oldNullable: true);
        }
    }
}
