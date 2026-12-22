namespace MotorcycleRental.Application.Notifications
{
    /// <summary>Which motorcycles produce a notification. The year comes from the setting "Notifications:CutoffYear".</summary>
    public sealed record MotorcycleNotificationSettings(int CutoffYear)
    {
        public const string CutoffYearKey = "Notifications:CutoffYear";
        public const int DefaultCutoffYear = 2024;
    }
}
