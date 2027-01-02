using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Infrastructure.Data.Configurations
{
    /// <summary>The rows are written by the triggers of the migration LiveChanges, and by nothing else.</summary>
    public class LiveChangeConfiguration : IEntityTypeConfiguration<LiveChange>
    {
        public void Configure(EntityTypeBuilder<LiveChange> builder)
        {
            builder.ToTable("LiveChanges");

            builder.HasKey(c => c.Id);

            builder.Property(c => c.Id)
                .ValueGeneratedNever();

            builder.Property(c => c.Kind)
                .HasConversion<string>()
                .HasMaxLength(20);

            builder.Property(c => c.PaymentStatus)
                .HasConversion<string>()
                .HasMaxLength(20);

            builder.Property(c => c.Subject)
                .HasMaxLength(Driver.LongestSubject);

            // A row never changes
            builder.Ignore(c => c.UpdatedAt);

            // Each round reads the last minute, and the removal the ones before the last hour
            builder.HasIndex(c => c.CreatedAt)
                .HasDatabaseName("IX_LiveChanges_CreatedAt");
        }
    }
}
