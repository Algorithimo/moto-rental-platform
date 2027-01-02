using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Mappings;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Domain.Pricing;
using MotorcycleRental.Domain.ValueObjects;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Application.Services
{
    public class RentalService : IRentalService
    {
        private static readonly FieldError TooFarInTheFuture =
            new(nameof(SimulateReturnRequest.ReturnDate), "Return date is too far in the future");

        private readonly IUnitOfWork _unitOfWork;
        private readonly IValidator<CreateRentalRequest> _createValidator;
        private readonly IValidator<SimulateReturnRequest> _simulateReturnValidator;
        private readonly IValidator<ProcessReturnRequest> _returnValidator;
        private readonly IValidator<PageRequest> _listValidator;
        private readonly ILogger<RentalService> _logger;
        private readonly TimeProvider _clock;

        public RentalService(
            IUnitOfWork unitOfWork,
            IValidator<CreateRentalRequest> createValidator,
            IValidator<SimulateReturnRequest> simulateReturnValidator,
            IValidator<ProcessReturnRequest> returnValidator,
            IValidator<PageRequest> listValidator,
            ILogger<RentalService> logger,
            TimeProvider clock)
        {
            _clock = clock;
            _unitOfWork = unitOfWork;
            _createValidator = createValidator;
            _simulateReturnValidator = simulateReturnValidator;
            _returnValidator = returnValidator;
            _listValidator = listValidator;
            _logger = logger;
        }

        public Task<ApiResponse<RentalResponse>> CreateAsync(CreateRentalRequest request, Caller caller)
        {
            return ExpectedRefusal.HandledAsync(_logger,
            [
                // Another request deleted the motorcycle or the driver between our read and our save.
                ExpectedRefusal.DeletedMeanwhile("Rental of a record deleted at the same moment"),
                // Another request kept the motorcycle or the driver for longer than the limit of the wait.
                ExpectedRefusal.Conflict("The motorcycle was changed or deleted by another request. Read it again and repeat the operation"),
                ExpectedRefusal.Rule<BusinessRuleException>(),
            ], async () =>
            {
                // Validar request
                var validationResult = await _createValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<RentalResponse>.ValidationFailure(
                        validationResult.FieldErrors()
                    );
                }

                // Buscar entregador e moto. Not locked: a change of the plate of the motorcycle or its removal meets the
                // foreign key of the rental (ADR 0011)
                var response = await _unitOfWork.Rentals.WithPartiesAsync(caller.Subject, request.MotorcycleId!.Value, async (driver, motorcycle) =>
                {
                    if (driver == null)
                    {
                        return ApiResponse<RentalResponse>.Refusal("Register as a driver before renting");
                    }

                    // Asked again by the factory of the rental; here so that what is wrong with the driver is told
                    // before what is wrong with the motorcycle
                    driver.EnsureCanRent();

                    if (motorcycle == null)
                    {
                        return ApiResponse<RentalResponse>.NotFound("Motorcycle not found");
                    }

                    // Criar locação. A trigger of the database stores with it what the open screens are told (D304)
                    var rental = Rental.Create(
                        driver,
                        motorcycle,
                        request.Plan!.Value,
                        createdOn: _clock.Today()
                    );

                    await _unitOfWork.Rentals.AddAsync(rental);
                    await _unitOfWork.CommitAsync();

                    return ApiResponse<RentalResponse>.SuccessResponse(
                        rental.ToResponse(),
                        "Rental created successfully"
                    );
                });

                if (response.Success)
                {
                    _logger.LogInformation("Rental created: {RentalId}", response.Data!.Id);
                }

                return response;
            });
        }

        public async Task<ApiResponse<RentalResponse>> GetByIdAsync(Guid id, Caller caller)
        {
            var rental = await _unitOfWork.Rentals.GetByIdAsync(id);

            if (rental == null || !caller.MayRead(rental.Driver))
            {
                return ApiResponse<RentalResponse>.NotFound("Rental not found");
            }

            return ApiResponse<RentalResponse>.SuccessResponse(rental.ToResponse());
        }

        public Task<ApiResponse<RentalReturnSimulationResponse>> SimulateReturnAsync(
            Guid id,
            SimulateReturnRequest request,
            Caller caller)
        {
            return ExpectedRefusal.HandledAsync(_logger,
            [
                ExpectedRefusal.Rule<InvalidDomainOperationException>("Cannot simulate return: {Reason}"),
            ], async () =>
            {
                var validationResult = await _simulateReturnValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<RentalReturnSimulationResponse>.ValidationFailure(
                        validationResult.FieldErrors()
                    );
                }

                var rental = await _unitOfWork.Rentals.GetByIdAsync(id);

                if (rental == null || !rental.Driver.BelongsTo(caller.Subject))
                {
                    return ApiResponse<RentalReturnSimulationResponse>.NotFound("Rental not found");
                }

                if (rental.Status != RentalStatus.Active)
                {
                    return ApiResponse<RentalReturnSimulationResponse>.Refusal("Rental is not active");
                }

                // Simular devolução
                var result = rental.SimulateReturn(request.ReturnDate!.Value);
                if (result.FinalAmount > Rental.LargestAmount)
                {
                    return ApiResponse<RentalReturnSimulationResponse>.ValidationFailure(TooFarInTheFuture);
                }

                // Criar mensagem explicativa
                string message;
                if (result.PenaltyAmount > 0)
                {
                    message = $"Early return detected. A penalty of {InReais(result.PenaltyAmount)} will be applied.";
                }
                else if (result.AdditionalAmount > 0)
                {
                    message = $"Late return detected. An additional fee of {InReais(result.AdditionalAmount)} will be applied.";
                }
                else if (result.ActualDays < (int)rental.Plan)
                {
                    message = "Early return detected. No penalty will be applied; the days used are charged.";
                }
                else
                {
                    message = "Return on expected date. No additional charges.";
                }

                var response = result.ToSimulationResponse(rental.DailyRate, message);

                return ApiResponse<RentalReturnSimulationResponse>.SuccessResponse(response);
            });
        }

        // The currency is the one of the business, not the one of the machine
        private static string InReais(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"R$ {amount:F2}");

        public Task<ApiResponse<RentalResponse>> ProcessReturnAsync(
            Guid id,
            ProcessReturnRequest request,
            Caller caller)
        {
            return ExpectedRefusal.HandledAsync(_logger,
            [
                ExpectedRefusal.Rule<InvalidDomainOperationException>("Cannot process return: {Reason}"),
                // Another request returned this rental between our read and our save.
                // The database finds it in the payment, of which a rental has one, or in the version of the rental.
                ExpectedRefusal.LastGuard("Rental returned by another request at the same moment"),
                ExpectedRefusal.Conflict("Rental is not active", "Rental returned by another request at the same moment"),
            ], async () =>
            {
                var validationResult = await _returnValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<RentalResponse>.ValidationFailure(
                        validationResult.FieldErrors()
                    );
                }

                var rental = await _unitOfWork.Rentals.GetByIdAsync(id);

                if (rental == null || !rental.Driver.BelongsTo(caller.Subject))
                {
                    return ApiResponse<RentalResponse>.NotFound("Rental not found");
                }

                // Processar devolução. A trigger tells the open screens, as in the creation (D304)
                rental.ProcessReturn(request.ReturnDate!.Value, _clock.Today());

                await _unitOfWork.Rentals.UpdateAsync(rental);
                // Only stored here, in the commit of the return: the worker asks the provider for it (ADR 0012)
                await _unitOfWork.Payments.AddAsync(Payment.For(rental));
                await _unitOfWork.CommitAsync();

                _logger.LogInformation("Rental returned: {RentalId}", rental.Id);

                return ApiResponse<RentalResponse>.SuccessResponse(
                    rental.ToResponse(),
                    "Rental returned successfully"
                );
            });
        }

        public Task<ApiResponse<IEnumerable<RentalPlanResponse>>> GetPlansAsync()
        {
            var today = _clock.Today();
            var plans = RentalPlanCatalog.All.Select(t =>
            {
                var period = RentalPeriod.Of(t.Plan, today);
                return new RentalPlanResponse(
                    t.Plan,
                    t.Days,
                    t.DailyRate,
                    t.TotalAmount,
                    t.EarlyReturnPenaltyRate * 100,
                    t.ExtraDayCharge,
                    period.StartDate,
                    period.ExpectedEndDate);
            }).ToList();

            return Task.FromResult(ApiResponse<IEnumerable<RentalPlanResponse>>.SuccessResponse(plans));
        }

        public async Task<ApiResponse<PagedResult<RentalResponse>>> GetByDriverIdAsync(Guid driverId, PageRequest request, Caller caller)
        {
            var validationResult = await _listValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return ApiResponse<PagedResult<RentalResponse>>.ValidationFailure(validationResult.FieldErrors());
            }

            // An empty list would tell apart an id that nobody has from one that belongs to somebody else
            var driver = await _unitOfWork.Drivers.GetByIdAsync(driverId);
            if (driver == null || !caller.MayRead(driver))
            {
                return ApiResponse<PagedResult<RentalResponse>>.NotFound("Driver not found");
            }

            var (rentals, total) = await _unitOfWork.Rentals.GetPageByDriverAsync(driverId, request.Page, request.PageSize);

            var response = new PagedResult<RentalResponse>(
                rentals.Select(r => r.ToResponse()).ToList(),
                request.Page,
                request.PageSize,
                total
            );

            return ApiResponse<PagedResult<RentalResponse>>.SuccessResponse(response);
        }
    }
}
