using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.Domain.ValueObjects
{
    public record RentalPeriod
    {
        public DateTime StartDate { get; }
        public DateTime EndDate { get; init; }
        public DateTime ExpectedEndDate { get; }

        public RentalPeriod(DateTime startDate, DateTime expectedEndDate)
        {
            if (startDate >= expectedEndDate)
                throw new BusinessRuleException("RENTAL_PERIOD_INVALID",
                    "Start date must be before expected end date");

            StartDate = DateOnly(startDate);
            ExpectedEndDate = DateOnly(expectedEndDate);
            EndDate = DateTime.MinValue; // Será definido na devolução
        }

        /// <summary>The rule of the two dates: a rental starts on the day after it is created and lasts the days of its plan.</summary>
        public static RentalPeriod Of(RentalPlan plan, DateTime createdOn)
        {
            var startDate = createdOn.Date.AddDays(1);
            return new RentalPeriod(startDate, startDate.AddDays((int)plan));
        }

        // A day of the calendar: no time of day and no time zone

        private static DateTime DateOnly(DateTime value) =>

            DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified);


        public int TotalDays => (ExpectedEndDate - StartDate).Days;

        public RentalPeriod WithReturnDate(DateTime returnDate)
        {
            return this with { EndDate = DateOnly(returnDate) };
        }
    }
}
