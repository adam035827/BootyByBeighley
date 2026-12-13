using BootyByBeighley.Domain.Questionnaires;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BootyByBeighley.Infrastructure.Persistence.Configurations;

internal sealed class OnboardingSubmissionConfiguration : IEntityTypeConfiguration<OnboardingSubmission>
{
    public void Configure(EntityTypeBuilder<OnboardingSubmission> builder)
    {
        builder.HasKey(submission => submission.Id);

        builder.Property(submission => submission.AnswersJson)
            .IsRequired()
            .HasColumnType("jsonb");

        builder.Property(submission => submission.SelectedTrainingDaysJson)
            .IsRequired()
            .HasColumnType("jsonb");

        builder.Property(submission => submission.SubmittedAt)
            .IsRequired();

        builder.Property(submission => submission.Status)
            .IsRequired()
            .HasConversion<string>();

        builder.HasOne<Domain.Users.User>()
            .WithMany()
            .HasForeignKey(submission => submission.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Domain.WorkoutPlans.WorkoutPlan>()
            .WithMany()
            .HasForeignKey(submission => submission.MatchedPlanId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Domain.MatchingRules.MatchingRule>()
            .WithMany()
            .HasForeignKey(submission => submission.MatchedRuleId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Domain.PlanEnrollments.PlanEnrollment>()
            .WithMany()
            .HasForeignKey(submission => submission.EnrollmentId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Domain.PlanEnrollments.PlanEnrollment>()
            .WithMany()
            .HasForeignKey(submission => submission.SourceEnrollmentId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Domain.Users.User>()
            .WithMany()
            .HasForeignKey(submission => submission.ReviewedByCoachId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(submission => new { submission.UserId, submission.OperationId })
            .IsUnique();
        builder.HasIndex(submission => new { submission.UserId, submission.SubmittedAt });
        builder.HasIndex(submission => submission.Status);
    }
}
