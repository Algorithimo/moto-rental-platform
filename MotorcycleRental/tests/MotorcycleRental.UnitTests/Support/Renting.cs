using MotorcycleRental.Application.Common;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.UnitTests.Support;

/// <summary>A driver and a motorcycle that can take part in a rental, for tests about something else.</summary>
internal static class Renting
{
    private static readonly DateTime Today = new(2026, 3, 1);

    /// <summary>The person of the driver, with the role of a driver alone.</summary>
    public static readonly Caller Person = new("ana", IsAdministrator: false);

    public static Driver Driver(CNHType category = CNHType.A) =>
        new(Person.Subject, "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", category, Today);

    public static Motorcycle Motorcycle() => new("MOTO-001", 2024, "Model A", "ABC1D23", Today);

    public static Rental Rental(RentalPlan plan, DateTime createdOn) =>
        MotorcycleRental.Domain.Entities.Rental.Create(Driver(), Motorcycle(), plan, createdOn);
}
