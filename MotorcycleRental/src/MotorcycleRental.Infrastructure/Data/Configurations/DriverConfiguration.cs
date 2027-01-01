using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Infrastructure.Data.Configurations
{
    public class DriverConfiguration : IEntityTypeConfiguration<Driver>
    {
        public void Configure(EntityTypeBuilder<Driver> builder)
        {
            builder.ToTable("Drivers");

            builder.HasKey(d => d.Id);

            builder.Property(d => d.Id)
                .ValueGeneratedNever();

            // empty in a driver stored before #29, who belongs to nobody
            builder.Property(d => d.Subject)
                .HasMaxLength(Driver.LongestSubject);

            builder.Property(d => d.Identifier)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(d => d.Name)
                .IsRequired()
                .HasMaxLength(200);

            // Configurar Value Object CNPJ
            builder.OwnsOne(d => d.CNPJ, cnpj =>
            {
                cnpj.Property(c => c.Value)
                    .HasColumnName("CNPJ")
                    .IsRequired()
                    .HasMaxLength(14);

                cnpj.HasIndex(c => c.Value)
                    .IsUnique()
                    .HasDatabaseName("IX_Drivers_CNPJ");
            });

            builder.Property(d => d.BirthDate)
                .IsRequired()
                .HasColumnType("date");

            // Configurar Value Object CNH
            builder.OwnsOne(d => d.CNH, cnh =>
            {
                cnh.Property(c => c.Number)
                    .HasColumnName("CNHNumber")
                    .IsRequired()
                    .HasMaxLength(11);

                cnh.HasIndex(c => c.Number)
                    .IsUnique()
                    .HasDatabaseName("IX_Drivers_CNH");
            });

            builder.Property(d => d.CNHType)
                .IsRequired()
                .HasConversion<string>() // Salva como string no banco
                .HasMaxLength(2);

            builder.Property(d => d.CNHImageUrl)
                .HasMaxLength(500);

            builder.Property(d => d.CreatedAt)
                .IsRequired();

            builder.Property(d => d.UpdatedAt)
                .IsRequired();

            // Relacionamento com Rentals
            builder.HasMany(d => d.Rentals)
                .WithOne(r => r.Driver)
                .HasForeignKey(r => r.DriverId)
                .OnDelete(DeleteBehavior.Restrict);

            // The version of the row, as in RentalConfiguration: of two photos of a driver saved together one is refused, and
            // the removal of the previous photos cannot take the one the driver has.
            builder.Property<uint>("Version")
                .IsRowVersion();

            // Índices
            builder.HasIndex(d => d.Identifier)
                .IsUnique()
                .HasDatabaseName("IX_Drivers_Identifier");

            builder.HasIndex(d => d.Subject)
                .IsUnique()
                .HasDatabaseName("IX_Drivers_Subject");
        }
    }
}
