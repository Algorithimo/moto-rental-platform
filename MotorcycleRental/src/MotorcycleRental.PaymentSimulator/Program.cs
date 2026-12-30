namespace MotorcycleRental.PaymentSimulator
{
    // Inside the namespace, and not top-level statements: a second "Program" with no namespace would be ambiguous
    // for the tests that start the API.
    public static class Program
    {
        public static Task Main(string[] args) =>
            Simulator.RunAsync(new ConfigurationBuilder().AddEnvironmentVariables().AddCommandLine(args).Build());
    }
}
