using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizly.Api.Domain;

namespace Quizly.Api.Data.Configurations;

public class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.Property(q => q.Text).HasMaxLength(300);

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Questions_TimeLimitSeconds",
            "\"TimeLimitSeconds\" BETWEEN 5 AND 120"));

        builder.HasMany(q => q.Options)
               .WithOne()
               .HasForeignKey(o => o.QuestionId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}