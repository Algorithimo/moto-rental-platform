using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>A rental that breaks a rule cannot be built, whatever code asks for it (#164).</summary>
public class RentalCreationTests
{
    private const string CategoryRefusal = "Driver cannot rent. Only drivers with CNH type A or AB are allowed";
    private static readonly DateTime CreatedOn = new(2026, 3, 1);

    private static Rental Rent(Driver driver, Motorcycle motorcycle) => Rental.Create(driver, motorcycle, RentalPlan.Days7, CreatedOn);

    private static void AssertRefused(string code, string message, Func<Rental> rent)
    {
        var refusal = Assert.Throws<BusinessRuleException>(rent);
        Assert.Equal(code, refusal.Code);
        Assert.Equal(message, refusal.Message);
    }

    [Theory]
    [InlineData(CNHType.A)]
    [InlineData(CNHType.AB)]
    public void A_driver_with_category_A_or_AB_rents_a_free_motorcycle(CNHType category)
    {
        var driver = Renting.Driver(category);
        var motorcycle = Renting.Motorcycle();

        var rental = Rent(driver, motorcycle);

        Assert.Equal(driver.Id, rental.DriverId);
        Assert.Equal(motorcycle.Id, rental.MotorcycleId);
        Assert.Same(motorcycle, rental.Motorcycle);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Same(rental, Assert.Single(driver.Rentals));
        Assert.Same(rental, Assert.Single(motorcycle.Rentals));
        Assert.False(motorcycle.IsAvailable());
    }

    [Fact]
    public void A_rental_cannot_be_built_for_a_driver_of_category_B()
    {
        var driver = Renting.Driver(CNHType.B);
        var motorcycle = Renting.Motorcycle();

        AssertRefused("DRIVER_CANNOT_RENT", CategoryRefusal, () => Rent(driver, motorcycle));

        Assert.Empty(driver.Rentals);
        Assert.True(motorcycle.IsAvailable());
    }

    [Fact]
    public void A_driver_with_an_active_rental_cannot_have_another_until_the_return()
    {
        var driver = Renting.Driver();
        var first = Rent(driver, Renting.Motorcycle());

        AssertRefused("DRIVER_HAS_ACTIVE_RENTAL", "Driver already has an active rental", () => Rent(driver, Renting.Motorcycle()));

        first.ProcessReturn(CreatedOn.AddDays(8), today: CreatedOn.AddDays(8));
        Assert.Equal(RentalStatus.Active, Rent(driver, Renting.Motorcycle()).Status);
    }

    [Fact]
    public void A_rented_motorcycle_cannot_be_rented_until_the_return()
    {
        var motorcycle = Renting.Motorcycle();
        var first = Rent(Renting.Driver(), motorcycle);

        AssertRefused("MOTORCYCLE_UNAVAILABLE", "Motorcycle is not available", () => Rent(Renting.Driver(), motorcycle));

        first.ProcessReturn(CreatedOn.AddDays(8), today: CreatedOn.AddDays(8));
        Assert.Equal(RentalStatus.Active, Rent(Renting.Driver(), motorcycle).Status);
    }

    [Fact]
    public void A_driver_with_no_photo_cannot_rent_until_it_is_sent()
    {
        var driver = Renting.Driver(withPhoto: false);
        var motorcycle = Renting.Motorcycle();

        AssertRefused("DRIVER_HAS_NO_PHOTO", "The photo of your driving licence was not received. Send it before renting", () => Rent(driver, motorcycle));

        Assert.Empty(driver.Rentals);
        Assert.True(motorcycle.IsAvailable());

        driver.UpdateCNHImage("cnh/photo.png");
        Assert.Equal(RentalStatus.Active, Rent(driver, motorcycle).Status);
    }

    [Fact]
    public void The_category_is_told_before_the_photo()
    {
        var driver = Renting.Driver(CNHType.B, withPhoto: false);

        AssertRefused("DRIVER_CANNOT_RENT", CategoryRefusal, () => Rent(driver, Renting.Motorcycle()));
    }

    [Fact]
    public void With_several_rules_broken_the_refusal_is_about_the_driver()
    {
        var motorcycle = Renting.Motorcycle();
        Rent(Renting.Driver(), motorcycle);

        AssertRefused("DRIVER_CANNOT_RENT", CategoryRefusal, () => Rent(Renting.Driver(CNHType.B), motorcycle));
        AssertRefused("DRIVER_HAS_NO_PHOTO", "The photo of your driving licence was not received. Send it before renting",
            () => Rent(Renting.Driver(withPhoto: false), motorcycle));
    }

    [Fact]
    public void A_rental_has_no_public_constructor()
    {
        Assert.Empty(typeof(Rental).GetConstructors());
    }
}
