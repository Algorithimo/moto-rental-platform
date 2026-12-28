using FluentValidation;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Mappings;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Application.Services
{
    public class MotorcycleService : IMotorcycleService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IRetryService _retryService;
        private readonly IValidator<CreateMotorcycleRequest> _createValidator;
        private readonly IValidator<UpdateMotorcyclePlateRequest> _plateValidator;
        private readonly IValidator<PageRequest> _listValidator;
        private readonly ILogger<MotorcycleService> _logger;
        private readonly TimeProvider _clock;

        public MotorcycleService(
            IUnitOfWork unitOfWork,
            IRetryService retryService,
            IValidator<CreateMotorcycleRequest> createValidator,
            IValidator<UpdateMotorcyclePlateRequest> plateValidator,
            IValidator<PageRequest> listValidator,
            ILogger<MotorcycleService> logger,
            TimeProvider clock)
        {
            _clock = clock;
            _unitOfWork = unitOfWork;
            _retryService = retryService;
            _createValidator = createValidator;
            _plateValidator = plateValidator;
            _listValidator = listValidator;
            _logger = logger;
        }

        public async Task<ApiResponse<MotorcycleResponse>> CreateAsync(CreateMotorcycleRequest request)
        {
            try
            {
                // Validar request
                var validationResult = await _createValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<MotorcycleResponse>.ValidationFailure(
                        validationResult.FieldErrors()
                    );
                }

                // A refusal is answered at once; the unique index stays the guard when two requests pass this check together
                if (await _unitOfWork.Motorcycles.ExistsByPlateAsync(request.Plate))
                {
                    throw new BusinessRuleException("PLATE_EXISTS", "Plate already exists");
                }

                // Only a failure that can pass is tried again, and each attempt starts without what the failed one tracked
                var motorcycle = await _retryService.ExecuteAsync(async () =>
                {
                    _unitOfWork.DiscardChanges();

                    var moto = new Motorcycle(
                        request.Identifier,
                        request.Year!.Value,
                        request.Model,
                        request.Plate,
                        today: _clock.Today()
                    );

                    var registered = new MotorcycleCreatedEvent(
                        moto.Id,
                        moto.Identifier,
                        moto.Year,
                        moto.Model,
                        moto.Plate.Value
                    );

                    // Stored together or not at all; the worker sends the event later (ADR 0008)
                    await _unitOfWork.Motorcycles.AddAsync(moto);
                    await _unitOfWork.Outbox.AddAsync(registered.ToOutboxMessage());
                    await _unitOfWork.CommitAsync();
                    return moto;
                });

                _logger.LogInformation("Motorcycle created: {MotorcycleId}", motorcycle.Id);

                return ApiResponse<MotorcycleResponse>.SuccessResponse(
                    motorcycle.ToResponse(),
                    "Motorcycle created successfully"
                );
            }
            catch (BusinessRuleException ex)
            {
                _logger.LogWarning("Business rule violation: {Reason}", ex.Message);
                return ApiResponse<MotorcycleResponse>.Refusal(ex.Message);
            }
        }

        public async Task<ApiResponse<MotorcycleResponse>> GetByIdAsync(Guid id)
        {
            var motorcycle = await _unitOfWork.Motorcycles.GetByIdAsync(id);

            if (motorcycle == null)
            {
                return ApiResponse<MotorcycleResponse>.NotFound("Motorcycle not found");
            }

            return ApiResponse<MotorcycleResponse>.SuccessResponse(motorcycle.ToResponse());
        }

        public async Task<ApiResponse<PagedResult<MotorcycleResponse>>> GetAllAsync(string? plateFilter, PageRequest request)
        {
            List<FieldError> mistakes = [.. (await _listValidator.ValidateAsync(request)).FieldErrors()];
            if (!StoredText.CanHold(plateFilter))
            {
                mistakes.Add(new FieldError("plate", StoredText.Refusal("Plate")));
            }

            if (mistakes.Count > 0)
            {
                return ApiResponse<PagedResult<MotorcycleResponse>>.ValidationFailure(mistakes);
            }

            var (motorcycles, total) = await _unitOfWork.Motorcycles.GetPageByPlateAsync(plateFilter, request.Page, request.PageSize);

            var response = new PagedResult<MotorcycleResponse>(
                motorcycles.ToResponse(),
                request.Page,
                request.PageSize,
                total
            );

            return ApiResponse<PagedResult<MotorcycleResponse>>.SuccessResponse(response);
        }

        public async Task<ApiResponse<PagedResult<MotorcycleResponse>>> GetAvailableAsync(PageRequest request)
        {
            var validationResult = await _listValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return ApiResponse<PagedResult<MotorcycleResponse>>.ValidationFailure(validationResult.FieldErrors());
            }

            var (motorcycles, total) = await _unitOfWork.Motorcycles.GetPageAvailableAsync(request.Page, request.PageSize);

            var response = new PagedResult<MotorcycleResponse>(
                motorcycles.ToResponse(),
                request.Page,
                request.PageSize,
                total
            );

            return ApiResponse<PagedResult<MotorcycleResponse>>.SuccessResponse(response);
        }

        public async Task<ApiResponse<MotorcycleResponse>> UpdatePlateAsync(Guid id, UpdateMotorcyclePlateRequest request)
        {
            try
            {
                var validationResult = await _plateValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<MotorcycleResponse>.ValidationFailure(validationResult.FieldErrors());
                }

                // Asked once: when the answer of a commit is lost, the plate a second attempt finds is the one stored here
                var plateIsFree = false;

                var response = await _retryService.ExecuteAsync(() =>
                {
                    _unitOfWork.DiscardChanges();

                    // A rental of this motorcycle waits for us, or we for it, so the check is of what is stored (ADR 0011)
                    return _unitOfWork.Motorcycles.WithLockedAsync(id, async motorcycle =>
                    {
                        if (motorcycle == null)
                        {
                            return ApiResponse<MotorcycleResponse>.NotFound("Motorcycle not found");
                        }

                        // Verificar se nova placa já existe
                        if (!plateIsFree && await _unitOfWork.Motorcycles.ExistsByPlateAsync(request.Plate))
                        {
                            return ApiResponse<MotorcycleResponse>.Refusal("Plate already exists");
                        }

                        plateIsFree = true;
                        motorcycle.UpdatePlate(request.Plate);

                        await _unitOfWork.Motorcycles.UpdateAsync(motorcycle);
                        await _unitOfWork.CommitAsync();

                        return ApiResponse<MotorcycleResponse>.SuccessResponse(
                            motorcycle.ToResponse(),
                            "Plate updated successfully"
                        );
                    });
                });

                if (response.Success)
                {
                    _logger.LogInformation("Motorcycle plate updated: {MotorcycleId}", id);
                }

                return response;
            }
            catch (Exception ex) when (ex is InvalidDomainOperationException or BusinessRuleException)
            {
                _logger.LogWarning("Cannot update motorcycle plate: {Reason}", ex.Message);
                return ApiResponse<MotorcycleResponse>.Refusal(ex.Message);
            }
            catch (ConcurrencyConflictException ex)
            {
                // Another request kept the motorcycle for longer than the limit of the wait.
                _logger.LogWarning(ex, "Conflict with another request");
                return ApiResponse<MotorcycleResponse>.Refusal("The motorcycle was changed or deleted by another request. Read it again and repeat the operation");
            }
        }

        public async Task<ApiResponse<bool>> DeleteAsync(Guid id)
        {
            try
            {
                // USAR RETRY PARA EXCLUSÃO
                var response = await _retryService.ExecuteAsync(() =>
                {
                    _unitOfWork.DiscardChanges();

                    // A rental of this motorcycle waits for us, or we for it (ADR 0011); the foreign key stays the guard
                    return _unitOfWork.Motorcycles.WithLockedForRemovalAsync(id, async (motorcycle, hasRentals) =>
                    {
                        if (motorcycle == null)
                        {
                            return ApiResponse<bool>.NotFound("Motorcycle not found");
                        }

                        // Verificar se pode deletar
                        if (hasRentals)
                        {
                            return ApiResponse<bool>.Refusal(
                                "Motorcycle cannot be deleted because it has rental records");
                        }

                        await _unitOfWork.Motorcycles.DeleteAsync(motorcycle);
                        await _unitOfWork.CommitAsync();

                        return ApiResponse<bool>.SuccessResponse(true, "Motorcycle deleted successfully");
                    });
                });

                if (response.Success)
                {
                    _logger.LogInformation("Motorcycle deleted: {MotorcycleId}", id);
                }

                return response;
            }
            catch (BusinessRuleException ex)
            {
                // Not expected under the lock: the foreign key, the last guard, found a rental.
                _logger.LogWarning(ex, "Cannot delete motorcycle");
                return ApiResponse<bool>.Refusal(ex.Message);
            }
            catch (ConcurrencyConflictException ex)
            {
                // Another request kept the motorcycle for longer than the limit of the wait.
                _logger.LogWarning(ex, "Conflict with another request");
                return ApiResponse<bool>.Refusal("The motorcycle was changed or deleted by another request. Read it again and repeat the operation");
            }
        }
    }
}