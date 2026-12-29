using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MotorcycleRental.Infrastructure.Data.Configurations
{
    public class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
    {
        public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
        {
            builder.ToTable("IdempotencyKeys");

            builder.HasKey(r => r.Id);

            builder.Property(r => r.Id)
                .ValueGeneratedNever();

            // A SHA-256 in hexadecimal
            builder.Property(r => r.Scope)
                .HasMaxLength(64);

            builder.Property(r => r.Key)
                .HasMaxLength(255);

            builder.Property(r => r.RequestHash)
                .HasMaxLength(64);

            // The guard of the claim: of requests that arrive together, one inserts the row
            builder.HasIndex(r => new { r.Scope, r.Key })
                .IsUnique()
                .HasDatabaseName("UX_IdempotencyKeys_Scope_Key");

            // The removal of the expired keys runs at each request that takes a key
            builder.HasIndex(r => r.ExpiresAt)
                .HasDatabaseName("IX_IdempotencyKeys_ExpiresAt");
        }
    }
}
