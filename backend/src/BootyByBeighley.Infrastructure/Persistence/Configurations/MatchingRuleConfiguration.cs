using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BootyByBeighley.Domain.MatchingRules;

namespace BootyByBeighley.Infrastructure.Persistence.Configurations;

internal sealed class MatchingRuleConfiguration : IEntityTypeConfiguration<MatchingRule>
{
    public void Configure(EntityTypeBuilder<MatchingRule> builder)
    {
        builder.HasKey(mr => mr.Id);

        builder.Property(mr => mr.Priority)
            .IsRequired();

        builder.Property(mr => mr.RuleDefinition)
            .IsRequired()
            .HasColumnType("jsonb");

        builder.Property(mr => mr.TargetWorkoutPlanId)
            .IsRequired();

        builder.Property(mr => mr.IsActive)
            .HasDefaultValue(true);

        // Foreign key
        builder.HasOne<Domain.WorkoutPlans.WorkoutPlan>()
            .WithMany()
            .HasForeignKey(mr => mr.TargetWorkoutPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Active priorities define deterministic first-match ordering.
        builder.HasIndex(mr => mr.Priority)
            .IsUnique()
            .HasFilter("\"IsActive\" = TRUE");
        builder.HasIndex(mr => mr.IsActive);
    }
}
