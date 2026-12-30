using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Infrastructure.Data.Configurations
{
    public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
    {
        public void Configure(EntityTypeBuilder<Payment> builder)
        {
            builder.ToTable("Payments");

            builder.HasKey(p => p.Id);

            builder.Property(p => p.Id)
                .ValueGeneratedNever();

            builder.Property(p => p.Status)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20);

            builder.Property(p => p.LastError)
                .HasMaxLength(Payment.MaxErrorLength);

            // WithMany although it is one for each rental: the unique index below says so, and
            // docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs reads only this form
            builder.HasOne<Rental>()
                .WithMany()
                .HasForeignKey(p => p.RentalId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(p => p.RentalId)
                .IsUnique()
                .HasDatabaseName(UniqueViolations.PaymentPerRental);

            // The worker asks for the ones that are due; the refused ones stay out of the index
            builder.HasIndex(p => p.NextAttemptAt)
                .HasFilter("\"Status\" = 'Waiting'")
                .HasDatabaseName("IX_Payments_NextAttemptAt");
        }
    }
}
