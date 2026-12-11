using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizly.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace Quizly.Api.Data.Configurations;

public class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.Property(q => q.Title).HasMaxLength(100);
        builder.Property(q => q.Description).HasMaxLength(500);

        builder.HasMany(q => q.Questions)
               .WithOne()
               .HasForeignKey(q => q.QuizId)
               .OnDelete(DeleteBehavior.Cascade);

        
        builder.HasOne<IdentityUser>()
               .WithMany()
               .HasForeignKey(q => q.OwnerId)
               .OnDelete(DeleteBehavior.Cascade);

        
        builder.HasIndex(q => q.IsPublic);
    }
}