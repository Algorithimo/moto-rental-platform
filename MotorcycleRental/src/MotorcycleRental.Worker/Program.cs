using MotorcycleRental.Worker;

// The process that reads the events of the platform from the broker and hands them to the application.
// It has no HTTP endpoint: it scales by the length of the queue, apart from the API.
var host = WorkerHost.CreateBuilder(args).Build();
host.Run();
