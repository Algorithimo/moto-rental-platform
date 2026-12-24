using FluentValidation;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Mappings;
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
        private readonly IMessagePublisher _messagePublisher;
        private readonly IRetryService _retryService;
        private readonly IValidator<CreateMotorcycleRequest> _createValidator;
        private readonly IValidator<UpdateMotorcyclePlateRequest> _plateValidator;
        private readonly ILogger<MotorcycleService> _logger;
        private readonly TimeProvider _clock;

        public MotorcycleService(
            IUnitOfWork unitOfWork,
            IMessagePublisher messagePublisher,
            IRetryService retryService,
            IValidator<CreateMotorcycleRequest> createValidator,
            IValidator<UpdateMotorcyclePlateRequest> plateValidator,
            ILogger<MotorcycleService> logger,
            TimeProvider clock)
        {
            _clock = clock;
            _unitOfWork = unitOfWork;
            _messagePublisher = messagePublisher;
            _retryService = retryService;
            _createValidator = createValidator;
            _plateValidator = plateValidator;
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

                    await _unitOfWork.Motorcycles.AddAsync(moto);
                    await _unitOfWork.CommitAsync();
                    return moto;
                });

                // One event for all the attempts to publish it, so the consumer recognises a repeated one by its id
                var motorcycleEvent = new MotorcycleCreatedEvent(
                    motorcycle.Id,
                    motorcycle.Identifier,
                    motorcycle.Year,
                    motorcycle.Model,
                    motorcycle.Plate.Value
                );

                await _retryService.ExecuteAsync(() => _messagePublisher.PublishAsync(motorcycleEvent));

                _logger.LogInformation("Motorcycle created: {MotorcycleId}", motorcycle.Id);

                return ApiResponse<MotorcycleResponse>.SuccessResponse(
                    motorcycle.ToResponse(),
                    "Motorcycle created successfully"
                );
            }
            catch (BusinessRuleException ex)
            {
                _logger.LogWarning(ex, "Business rule violation");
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

        public async Task<ApiResponse<MotorcycleListResponse>> GetAllAsync(string? plateFilter = null)
        {
            if (!StoredText.CanHold(plateFilter))
            {
                return ApiResponse<MotorcycleListResponse>.ValidationFailure(new FieldError("plate", StoredText.Refusal("Plate")));
            }

            var motorcycles = await _unitOfWork.Motorcycles.GetByPlateFilterAsync(plateFilter);
            var motorcyclesList = motorcycles.ToList();

            var response = new MotorcycleListResponse(
                motorcyclesList.ToResponse(),
                motorcyclesList.Count
            );

            return ApiResponse<MotorcycleListResponse>.SuccessResponse(response);
        }

        public async Task<ApiResponse<MotorcycleListResponse>> GetAvailableAsync()
        {
            var motorcycles = (await _unitOfWork.Motorcycles.GetAvailableMotorcyclesAsync()).ToList();

            var response = new MotorcycleListResponse(
                motorcycles.ToResponse(),
                motorcycles.Count
            );

            return ApiResponse<MotorcycleListResponse>.SuccessResponse(response);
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

                var motorcycle = await _unitOfWork.Motorcycles.GetByIdAsync(id);

                if (motorcycle == null)
                {
                    return ApiResponse<MotorcycleResponse>.NotFound("Motorcycle not found");
                }

                // Verificar se nova placa já existe
                if (await _unitOfWork.Motorcycles.ExistsByPlateAsync(request.Plate))
                {
                    return ApiResponse<MotorcycleResponse>.Refusal("Plate already exists");
                }

                // A change the domain refuses is answered at once, before anything is tried
                motorcycle.UpdatePlate(request.Plate);

                await _retryService.ExecuteAsync(async () =>
                {
                    await _unitOfWork.Motorcycles.UpdateAsync(motorcycle);
                    await _unitOfWork.CommitAsync();
                });

                _logger.LogInformation("Motorcycle plate updated: {MotorcycleId}", id);

                return ApiResponse<MotorcycleResponse>.SuccessResponse(
                    motorcycle.ToResponse(),
                    "Plate updated successfully"
                );
            }
            catch (Exception ex) when (ex is InvalidDomainOperationException or BusinessRuleException)
            {
                _logger.LogWarning(ex, "Cannot update motorcycle plate");
                return ApiResponse<MotorcycleResponse>.Refusal(ex.Message);
            }
            catch (ConcurrencyConflictException ex)
            {
                // Another request deleted the motorcycle or changed a rental of it between our read and our save.
                _logger.LogWarning(ex, "Conflict with another request");
                return ApiResponse<MotorcycleResponse>.Refusal("An error occurred while updating the plate");
            }
        }

        public async Task<ApiResponse<bool>> DeleteAsync(Guid id)
        {
            try
            {
                var motorcycle = await _unitOfWork.Motorcycles.GetByIdAsync(id);

                if (motorcycle == null)
                {
                    return ApiResponse<bool>.NotFound("Motorcycle not found");
                }

                // Verificar se pode deletar
                if (!motorcycle.CanBeDeleted())
                {
                    return ApiResponse<bool>.Refusal(
                        "Motorcycle cannot be deleted because it has rental records");
                }

                // USAR RETRY PARA EXCLUSÃO
                await _retryService.ExecuteAsync(async () =>
                {
                    _logger.LogInformation("🗑️ Tentando deletar moto...");

                    await _unitOfWork.Motorcycles.DeleteAsync(motorcycle);
                    await _unitOfWork.CommitAsync();

                    _logger.LogInformation("✅ Moto deletada com sucesso!");
                });

                _logger.LogInformation("Motorcycle deleted: {MotorcycleId}", id);

                return ApiResponse<bool>.SuccessResponse(true, "Motorcycle deleted successfully");
            }
            catch (BusinessRuleException ex)
            {
                // Another request rented the motorcycle between our read and our save.
                _logger.LogWarning(ex, "Cannot delete motorcycle");
                return ApiResponse<bool>.Refusal(ex.Message);
            }
            catch (ConcurrencyConflictException ex)
            {
                // Another request deleted the motorcycle between our read and our save.
                _logger.LogWarning(ex, "Conflict with another request");
                return ApiResponse<bool>.Refusal("An error occurred while deleting the motorcycle");
            }
        }
    }
}