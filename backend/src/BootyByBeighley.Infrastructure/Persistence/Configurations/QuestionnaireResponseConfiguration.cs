using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BootyByBeighley.Domain.Questionnaires;

namespace BootyByBeighley.Infrastructure.Persistence.Configurations;

internal sealed class QuestionnaireResponseConfiguration : IEntityTypeConfiguration<QuestionnaireResponse>
{
    public void Configure(EntityTypeBuilder<QuestionnaireResponse> builder)
    {
        builder.HasKey(qr => qr.Id);

        builder.Property(qr => qr.UserId)
            .IsRequired();

        builder.Property(qr => qr.QuestionnaireId)
            .IsRequired();

        builder.Property(qr => qr.SelectedAnswer)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(qr => qr.AnsweredAt)
            .IsRequired();

        // Foreign keys
        builder.HasOne<Domain.Users.User>()
            .WithMany()
            .HasForeignKey(qr => qr.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Questionnaire>()
            .WithMany()
            .HasForeignKey(qr => qr.QuestionnaireId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(qr => qr.Submission)
            .WithMany()
            .HasForeignKey(qr => qr.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Legacy responses have no submission and are excluded from this constraint.
        builder.HasIndex(qr => new { qr.SubmissionId, qr.QuestionnaireId })
            .IsUnique()
            .HasFilter("\"SubmissionId\" IS NOT NULL");
        builder.HasIndex(qr => qr.UserId);
        builder.HasIndex(qr => qr.QuestionnaireId);
        builder.HasIndex(qr => qr.AnsweredAt);
    }
}
