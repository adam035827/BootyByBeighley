using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootyByBeighley.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ActivePlanEnrollmentUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanEnrollments_UserId_WorkoutPlanId",
                table: "PlanEnrollments");

            // Prefer an assignment that is currently effective over a future-starting row.
            // All remaining ties are resolved deterministically; historical rows are retained.
            migrationBuilder.Sql(
                """
                WITH ranked_active AS (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "UserId", "WorkoutPlanId"
                               ORDER BY
                                   CASE
                                       WHEN "StartDate" <= CURRENT_TIMESTAMP
                                            AND "PlannedEndDate" >= CURRENT_TIMESTAMP THEN 0
                                       WHEN "StartDate" > CURRENT_TIMESTAMP THEN 1
                                       ELSE 2
                                   END,
                                   "StartDate" DESC,
                                   "EnrolledAt" DESC,
                                   "Id") AS row_number
                    FROM "PlanEnrollments"
                    WHERE "Status" = 1
                )
                UPDATE "PlanEnrollments" AS enrollment
                SET "Status" = 3
                FROM ranked_active
                WHERE enrollment."Id" = ranked_active."Id"
                  AND ranked_active.row_number > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_PlanEnrollments_UserId_WorkoutPlanId",
                table: "PlanEnrollments",
                columns: new[] { "UserId", "WorkoutPlanId" },
                unique: true,
                filter: "\"Status\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanEnrollments_UserId_WorkoutPlanId",
                table: "PlanEnrollments");

            migrationBuilder.CreateIndex(
                name: "IX_PlanEnrollments_UserId_WorkoutPlanId",
                table: "PlanEnrollments",
                columns: new[] { "UserId", "WorkoutPlanId" });
        }
    }
}
