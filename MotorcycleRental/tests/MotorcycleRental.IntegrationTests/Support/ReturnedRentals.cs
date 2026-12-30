using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Rentals to be returned, and charges to be asked for.</summary>
public static class ReturnedRentals
{
    /// <summary>A rental of 7 days, made through the API: from 11 to 18 June 2030, 210.00.</summary>
    public static async Task<Guid> RentForSevenDaysAsync(this ApiFixture api)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);
        rental.AssertCreated();
        return rental.Id;
    }

    /// <summary>Stored with no request of the API: rentals of 210.00 already returned, with their payments due at the instants given. Answers the rentals in that order.</summary>
    public static async Task<List<Guid>> StoreChargesAsync(this ApiFixture api, params DateTime[] dueAt)
    {
        var driver = new Driver(TestIssuer.Subject, "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, ApiFixture.Today);
        driver.UpdateCNHImage("cnh/photo.png");
        var motorcycle = new Motorcycle("MOTO-001", 2030, "Model A", "ABC1D23", ApiFixture.Today);
        var rentals = dueAt.Select(_ =>
        {
            var rental = Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today);
            rental.ProcessReturn(rental.Period.ExpectedEndDate, ApiFixture.Today);
            return rental;
        }).ToList();

        await api.OnDatabaseAsync(async db =>
        {
            db.AddRange(driver, motorcycle);
            foreach (var (rental, due) in rentals.Zip(dueAt))
            {
                db.Add(rental);
                db.Entry(db.Payments.Add(Payment.For(rental)).Entity).Property(p => p.NextAttemptAt).CurrentValue = due;
            }
            await db.SaveChangesAsync();
        });
        return [.. rentals.Select(r => r.Id)];
    }

    public static Task<Payment> PaymentOfAsync(this ApiFixture api, Guid rental) =>
        api.OnDatabaseAsync(db => db.Payments.AsNoTracking().SingleAsync(p => p.RentalId == rental));
}
