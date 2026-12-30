# V6: the order of the calls against the code

Read by who wrote the page, at commit `0dfed68`. The review reads it again. Paths are under `MotorcycleRental/src/` unless said.

| Collaboration | Files opened | Differences from the list of the plan, followed as the code has it |
|---|---|---|
| COL-01 | `Api/Security/TokenAuthentication.cs`, `Policies.cs`, `AuthenticationSettings.cs`; `MotorcycleRental/get-token.sh`; the drawing of ADR 0003 | none |
| COL-02 | `MotorcycleService.cs`, `RetryService.cs`, `OutboxDispatcher.cs`, `OutboxDispatcherService.cs`, `OutboxRepository.cs`, `RabbitMQPublisher.cs`, `ConfirmedPublication.cs`, `MotorcycleEventConsumer.cs`, `EventFailure.cs`, `MotorcycleCreatedHandler.cs` | The year is checked before the id of the event is looked for: for another year the worker reads nothing |
| COL-03 | `DriversController.cs`, `DriverService.cs`, `TempStorageService.cs`, `DriverConfiguration.cs` | The controller checks the file and its size before the driver is read |
| COL-04 | `IdempotencyMiddleware.cs`, `RentalService.cs`, `RentalRepository.cs`, `LockWait.cs`, `UnitOfWork.cs` | none; the row of step 5 is planned, ADR 0012 |
| COL-05 | `IdempotencyMiddleware.cs`, `RentalService.cs`, `RentalRepository.cs`, `RentalConfiguration.cs`, `PaymentSimulator/Simulator.cs`, `Charges.cs`; ADR 0012 for steps 5, 6 and 9 to 12 | none |
| COL-06 | `PaymentSimulator/EventDelivery.cs`; ADR 0012 for steps 2 to 5 | none |
| COL-07 | nothing of it is built: ADR 0012 and its change of 2026-12-30 | none |
