using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Pricing;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.Domain.Entities
{
    public class Rental : BaseEntity
    {
        /// <summary>The largest amount a rental can hold: ten digits, two of them cents.</summary>
        public const decimal LargestAmount = 99_999_999.99m;

        public Guid MotorcycleId { get; private set; }
        public Guid DriverId { get; private set; }
        public RentalPlan Plan { get; private set; }
        public RentalPeriod Period { get; private set; } = null!;
        public decimal DailyRate { get; private set; }
        public decimal TotalAmount { get; private set; }
        public RentalStatus Status { get; private set; }

        // Valores de devolução
        public DateTime? ReturnDate { get; private set; }
        public decimal? PenaltyAmount { get; private set; }
        public decimal? AdditionalAmount { get; private set; }
        public decimal? FinalAmount { get; private set; }

        // Navigation
        public virtual Motorcycle Motorcycle { get; private set; } = null!;
        public virtual Driver Driver { get; private set; } = null!;

        /// <summary>None while the rental is active, and none when it was returned before the platform charged (#320).</summary>
        public virtual Payment? Payment { get; private set; }

        private Rental() { } // EF Core

        private Rental(
            Guid motorcycleId,
            Guid driverId,
            RentalPlan plan,
            DateTime createdOn)
        {
            MotorcycleId = motorcycleId;
            DriverId = driverId;
            Plan = plan;
            DailyRate = RentalPlanCatalog.For(plan).DailyRate;

            // The rental starts on the first day after the day it is created
            var startDate = createdOn.Date.AddDays(1);
            var days = (int)plan;
            var expectedEndDate = startDate.AddDays(days);
            Period = new RentalPeriod(startDate, expectedEndDate);

            TotalAmount = DailyRate * days;
            Status = RentalStatus.Active;
        }

        /// <summary>
        /// The only way to build a rental: refused when the driver cannot rent or the motorcycle is not available.
        /// Both must have been read with their active rentals. Two requests at the same moment are the database's to refuse
        /// (ADR 0006).
        /// </summary>
        public static Rental Create(Driver driver, Motorcycle motorcycle, RentalPlan plan, DateTime createdOn)
        {
            driver.EnsureCanRent();
            motorcycle.EnsureAvailable();

            var rental = new Rental(motorcycle.Id, driver.Id, plan, createdOn) { Driver = driver };
            driver.AddRental(rental);
            motorcycle.AddRental(rental);
            return rental;
        }

        public RentalReturnResult SimulateReturn(DateTime returnDate)
        {
            if (Status != RentalStatus.Active)
                throw new InvalidDomainOperationException("Rental is not active");

            var result = CalculateReturnValues(returnDate);
            return result;
        }

        public void ProcessReturn(DateTime returnDate, DateTime today)
        {
            if (Status != RentalStatus.Active)
                throw new InvalidDomainOperationException("Rental is not active");

            var result = CalculateReturnValues(returnDate);

            // An earlier day would charge less than the days the motorcycle was out. Asked after the start date, so a
            // date before both is told about the start
            if (returnDate.Date < today.Date)
                throw new InvalidDomainOperationException("Return date cannot be before today. Send today's date");

            // The last day accepted is the expected end or, once it has passed, today
            var lastDay = today.Date > Period.ExpectedEndDate ? today.Date : Period.ExpectedEndDate;
            if (returnDate.Date > lastDay)
                throw new InvalidDomainOperationException("Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed");

            ReturnDate = result.ReturnDate;
            Period = Period.WithReturnDate(returnDate);
            PenaltyAmount = result.PenaltyAmount;
            AdditionalAmount = result.AdditionalAmount;
            FinalAmount = result.FinalAmount;
            Status = RentalStatus.Completed;

            UpdateTimestamp();
        }

        private RentalReturnResult CalculateReturnValues(DateTime returnDate)
        {
            if (returnDate.Date < Period.StartDate)
                throw new InvalidDomainOperationException("Return date cannot be before the rental start date");

            var expectedDays = (int)Plan;
            var actualDays = Math.Max(1, (returnDate.Date - Period.StartDate).Days); // the start date counts as one day used

            decimal penalty = 0;
            decimal additional = 0;
            // What is charged at the daily rate: the days of the plan, or only the days used on an early return
            decimal baseAmount = TotalAmount;
            decimal final = TotalAmount;

            if (actualDays < expectedDays)
            {
                // Devolução antecipada - calcular multa
                var unusedDays = expectedDays - actualDays;
                var unusedAmount = unusedDays * DailyRate;
                var penaltyRate = RentalPlanCatalog.For(Plan).EarlyReturnPenaltyRate;

                penalty = unusedAmount * penaltyRate;
                baseAmount = actualDays * DailyRate;
                final = baseAmount + penalty;
            }
            else if (actualDays > expectedDays)
            {
                // Devolução atrasada - calcular adicional
                var extraDays = actualDays - expectedDays;
                additional = extraDays * RentalPlanCatalog.For(Plan).ExtraDayCharge;
                final = baseAmount + additional;
            }

            return new RentalReturnResult(
                Period.WithReturnDate(returnDate).EndDate,
                actualDays,
                baseAmount,
                penalty,
                additional,
                final
            );
        }
    }

    public record RentalReturnResult(
        DateTime ReturnDate,
        int ActualDays,
        decimal BaseAmount,
        decimal PenaltyAmount,
        decimal AdditionalAmount,
        decimal FinalAmount
    );
}
