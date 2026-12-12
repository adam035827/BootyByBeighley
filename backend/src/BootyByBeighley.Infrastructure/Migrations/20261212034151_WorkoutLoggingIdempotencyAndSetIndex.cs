using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootyByBeighley.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WorkoutLoggingIdempotencyAndSetIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutLogSetEntries_WorkoutLogEntryId_SetNumber",
                table: "WorkoutLogSetEntries");

            migrationBuilder.AddColumn<Guid>(
                name: "OperationId",
                table: "WorkoutLogEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                DELETE FROM "WorkoutLogSetEntries" AS duplicate
                USING (
                    SELECT "Id",
                           row_number() OVER (
                               PARTITION BY "WorkoutLogEntryId", "WorkoutMovementId", "SetNumber"
                               ORDER BY "Id"
                           ) AS duplicate_rank
                    FROM "WorkoutLogSetEntries"
                ) AS ranked
                WHERE duplicate."Id" = ranked."Id"
                  AND ranked.duplicate_rank > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutLogSetEntries_WorkoutLogEntryId_WorkoutMovementId_Se~",
                table: "WorkoutLogSetEntries",
                columns: new[] { "WorkoutLogEntryId", "WorkoutMovementId", "SetNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutLogEntries_UserId_OperationId",
                table: "WorkoutLogEntries",
                columns: new[] { "UserId", "OperationId" },
                unique: true,
                filter: "\"OperationId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutLogSetEntries_WorkoutLogEntryId_WorkoutMovementId_Se~",
                table: "WorkoutLogSetEntries");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutLogEntries_UserId_OperationId",
                table: "WorkoutLogEntries");

            migrationBuilder.DropColumn(
                name: "OperationId",
                table: "WorkoutLogEntries");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutLogSetEntries_WorkoutLogEntryId_SetNumber",
                table: "WorkoutLogSetEntries",
                columns: new[] { "WorkoutLogEntryId", "SetNumber" });
        }
    }
}
