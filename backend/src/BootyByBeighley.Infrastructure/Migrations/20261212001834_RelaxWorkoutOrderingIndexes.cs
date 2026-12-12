using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootyByBeighley.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RelaxWorkoutOrderingIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Workouts_WorkoutPlanId_Order",
                table: "Workouts");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutMovements_WorkoutId_Order",
                table: "WorkoutMovements");

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_WorkoutPlanId_Order",
                table: "Workouts",
                columns: new[] { "WorkoutPlanId", "Order" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutMovements_WorkoutId_Order",
                table: "WorkoutMovements",
                columns: new[] { "WorkoutId", "Order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Workouts_WorkoutPlanId_Order",
                table: "Workouts");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutMovements_WorkoutId_Order",
                table: "WorkoutMovements");

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_WorkoutPlanId_Order",
                table: "Workouts",
                columns: new[] { "WorkoutPlanId", "Order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutMovements_WorkoutId_Order",
                table: "WorkoutMovements",
                columns: new[] { "WorkoutId", "Order" },
                unique: true);
        }
    }
}
