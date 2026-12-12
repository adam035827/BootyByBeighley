using BootyByBeighley.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootyByBeighley.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261212120000_AddWorkoutScheduledOccurrence")]
    public partial class AddWorkoutScheduledOccurrence : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ScheduledDate",
                table: "WorkoutLogEntries",
                type: "date",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutLogEntries_UserId_PlanEnrollmentId_ScheduledDate",
                table: "WorkoutLogEntries",
                columns: new[] { "UserId", "PlanEnrollmentId", "ScheduledDate" },
                unique: true,
                filter: "\"ScheduledDate\" IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutLogEntries_UserId_PlanEnrollmentId_ScheduledDate",
                table: "WorkoutLogEntries");

            migrationBuilder.DropColumn(
                name: "ScheduledDate",
                table: "WorkoutLogEntries");
        }
    }
}
