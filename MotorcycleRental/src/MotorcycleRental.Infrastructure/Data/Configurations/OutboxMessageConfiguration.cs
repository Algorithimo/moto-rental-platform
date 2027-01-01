using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Infrastructure.Data.Configurations
{
    public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
    {
        public void Configure(EntityTypeBuilder<OutboxMessage> builder)
        {
            builder.ToTable("OutboxMessages");

            // The id of the event: the same event cannot wait twice
            builder.HasKey(m => m.Id);

            builder.Property(m => m.Id)
                .ValueGeneratedNever();

            builder.Property(m => m.Position)
                .ValueGeneratedOnAdd();

            builder.Property(m => m.Type)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(m => m.Payload)
                .IsRequired()
                .HasColumnType("jsonb");

            builder.Property(m => m.TraceParent)
                .HasMaxLength(OutboxMessage.TraceParentLength);

            builder.Property(m => m.LastError)
                .HasMaxLength(OutboxMessage.MaxErrorLength);

            // The dispatcher asks for the oldest waiting events; the sent ones stay out of the index
            builder.HasIndex(m => m.Position)
                .HasFilter("\"SentAt\" IS NULL")
                .HasDatabaseName("IX_OutboxMessages_Pending");
        }
    }
}
