using MotorcycleRental.Worker;

// The process that sends the events waiting in the outbox to the broker, and reads the events of the broker and
// hands them to the application. It has no HTTP endpoint and scales apart from the API.
var host = WorkerHost.CreateBuilder(args).Build();
host.Run();
