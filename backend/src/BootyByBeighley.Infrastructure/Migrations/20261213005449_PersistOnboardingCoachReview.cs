using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootyByBeighley.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PersistOnboardingCoachReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MatchingRules_Priority",
                table: "MatchingRules");

            migrationBuilder.Sql(
                """
                WITH ranked_active_rules AS (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "Priority"
                               ORDER BY "CreatedAt", "Id") AS row_number
                    FROM "MatchingRules"
                    WHERE "IsActive" = TRUE
                )
                UPDATE "MatchingRules" AS rule
                SET "IsActive" = FALSE,
                    "UpdatedAt" = NOW()
                FROM ranked_active_rules AS ranked
                WHERE ranked."Id" = rule."Id"
                  AND ranked.row_number > 1;
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmissionId",
                table: "QuestionnaireResponses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OnboardingSubmissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnswersJson = table.Column<string>(type: "jsonb", nullable: false),
                    SelectedTrainingDaysJson = table.Column<string>(type: "jsonb", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    MatchedRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    MatchedPlanId = table.Column<Guid>(type: "uuid", nullable: true),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceEnrollmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewedByCoachId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OnboardingSubmissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingSubmissions_MatchingRules_MatchedRuleId",
                        column: x => x.MatchedRuleId,
                        principalTable: "MatchingRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OnboardingSubmissions_PlanEnrollments_EnrollmentId",
                        column: x => x.EnrollmentId,
                        principalTable: "PlanEnrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OnboardingSubmissions_PlanEnrollments_SourceEnrollmentId",
                        column: x => x.SourceEnrollmentId,
                        principalTable: "PlanEnrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OnboardingSubmissions_Users_ReviewedByCoachId",
                        column: x => x.ReviewedByCoachId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OnboardingSubmissions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OnboardingSubmissions_WorkoutPlans_MatchedPlanId",
                        column: x => x.MatchedPlanId,
                        principalTable: "WorkoutPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionnaireResponses_SubmissionId_QuestionnaireId",
                table: "QuestionnaireResponses",
                columns: new[] { "SubmissionId", "QuestionnaireId" },
                unique: true,
                filter: "\"SubmissionId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MatchingRules_Priority",
                table: "MatchingRules",
                column: "Priority",
                unique: true,
                filter: "\"IsActive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_EnrollmentId",
                table: "OnboardingSubmissions",
                column: "EnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_MatchedPlanId",
                table: "OnboardingSubmissions",
                column: "MatchedPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_MatchedRuleId",
                table: "OnboardingSubmissions",
                column: "MatchedRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_ReviewedByCoachId",
                table: "OnboardingSubmissions",
                column: "ReviewedByCoachId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_SourceEnrollmentId",
                table: "OnboardingSubmissions",
                column: "SourceEnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_Status",
                table: "OnboardingSubmissions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_UserId_OperationId",
                table: "OnboardingSubmissions",
                columns: new[] { "UserId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingSubmissions_UserId_SubmittedAt",
                table: "OnboardingSubmissions",
                columns: new[] { "UserId", "SubmittedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_QuestionnaireResponses_OnboardingSubmissions_SubmissionId",
                table: "QuestionnaireResponses",
                column: "SubmissionId",
                principalTable: "OnboardingSubmissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuestionnaireResponses_OnboardingSubmissions_SubmissionId",
                table: "QuestionnaireResponses");

            migrationBuilder.DropTable(
                name: "OnboardingSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_QuestionnaireResponses_SubmissionId_QuestionnaireId",
                table: "QuestionnaireResponses");

            migrationBuilder.DropIndex(
                name: "IX_MatchingRules_Priority",
                table: "MatchingRules");

            migrationBuilder.DropColumn(
                name: "SubmissionId",
                table: "QuestionnaireResponses");

            migrationBuilder.CreateIndex(
                name: "IX_MatchingRules_Priority",
                table: "MatchingRules",
                column: "Priority");
        }
    }
}
