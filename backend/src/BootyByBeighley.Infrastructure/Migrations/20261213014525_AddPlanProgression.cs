using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootyByBeighley.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanProgression : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ProgressedFromEnrollmentId",
                table: "PlanEnrollments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProgressionChoice",
                table: "PlanEnrollments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProgressionOperationId",
                table: "PlanEnrollments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanEnrollments_ProgressedFromEnrollmentId",
                table: "PlanEnrollments",
                column: "ProgressedFromEnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanEnrollments_UserId_ProgressionOperationId",
                table: "PlanEnrollments",
                columns: new[] { "UserId", "ProgressionOperationId" },
                unique: true,
                filter: "\"ProgressionOperationId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanEnrollments_ProgressedFromEnrollmentId",
                table: "PlanEnrollments");

            migrationBuilder.DropIndex(
                name: "IX_PlanEnrollments_UserId_ProgressionOperationId",
                table: "PlanEnrollments");

            migrationBuilder.DropColumn(
                name: "ProgressedFromEnrollmentId",
                table: "PlanEnrollments");

            migrationBuilder.DropColumn(
                name: "ProgressionChoice",
                table: "PlanEnrollments");

            migrationBuilder.DropColumn(
                name: "ProgressionOperationId",
                table: "PlanEnrollments");
        }
    }
}
