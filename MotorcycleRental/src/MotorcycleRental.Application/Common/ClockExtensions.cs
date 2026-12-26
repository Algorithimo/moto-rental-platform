namespace MotorcycleRental.Application.Common
{
    public static class ClockExtensions
    {
        /// <summary>
        /// The current day of the calendar in the time zone of the clock, with no time of day and no time zone. The host
        /// registers a <see cref="BusinessClock"/>, so it is the day of the business and not the one of the machine.
        /// The only place where the application asks what day it is.
        /// </summary>
        public static DateTime Today(this TimeProvider clock) => clock.GetLocalNow().Date;
    }
}
