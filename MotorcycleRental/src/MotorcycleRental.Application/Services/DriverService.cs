using FluentValidation;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Mappings;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Domain.ValueObjects;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Application.Common;

namespace MotorcycleRental.Application.Services
{
    public class DriverService : IDriverService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IStorageService _storageService;
        private readonly IValidator<CreateDriverRequest> _createValidator;
        private readonly ILogger<DriverService> _logger;
        private readonly TimeProvider _clock;

        public DriverService(
            IUnitOfWork unitOfWork,
            IStorageService storageService,
            IValidator<CreateDriverRequest> createValidator,
            ILogger<DriverService> logger,
            TimeProvider clock)
        {
            _clock = clock;
            _unitOfWork = unitOfWork;
            _storageService = storageService;
            _createValidator = createValidator;
            _logger = logger;
        }

        public async Task<ApiResponse<DriverResponse>> CreateAsync(CreateDriverRequest request)
        {
            try
            {
                // Validar request
                var validationResult = await _createValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<DriverResponse>.ValidationFailure(
                        validationResult.FieldErrors()
                    );
                }

                // Verificar se CNPJ já existe
                if (await _unitOfWork.Drivers.ExistsByCNPJAsync(request.CNPJ))
                {
                    return ApiResponse<DriverResponse>.Refusal("CNPJ already exists");
                }

                // Verificar se CNH já existe
                if (await _unitOfWork.Drivers.ExistsByCNHAsync(request.CNHNumber))
                {
                    return ApiResponse<DriverResponse>.Refusal("CNH already exists");
                }

                // Criar entregador
                var driver = new Driver(
                    request.Identifier,
                    request.Name,
                    request.CNPJ,
                    request.BirthDate!.Value,
                    request.CNHNumber,
                    request.CNHType!.Value,
                    today: _clock.Today()
                );

                await _unitOfWork.Drivers.AddAsync(driver);
                await _unitOfWork.CommitAsync();

                _logger.LogInformation("Driver created: {DriverId}", driver.Id);

                return ApiResponse<DriverResponse>.SuccessResponse(
                    driver.ToResponse(),
                    "Driver created successfully"
                );
            }
            catch (BusinessRuleException ex)
            {
                _logger.LogWarning("Business rule violation: {Reason}", ex.Message);
                return ApiResponse<DriverResponse>.Refusal(ex.Message);
            }
        }

        public async Task<ApiResponse<DriverResponse>> GetByIdAsync(Guid id)
        {
            var driver = await _unitOfWork.Drivers.GetByIdAsync(id);

            if (driver == null)
            {
                return ApiResponse<DriverResponse>.NotFound("Driver not found");
            }

            return ApiResponse<DriverResponse>.SuccessResponse(driver.ToResponse());
        }

        public async Task<ApiResponse<DriverResponse>> GetByIdentifierAsync(string identifier)
        {
            var driver = await _unitOfWork.Drivers.GetByIdentifierAsync(identifier);

            if (driver == null)
            {
                return ApiResponse<DriverResponse>.NotFound("Driver not found");
            }

            return ApiResponse<DriverResponse>.SuccessResponse(driver.ToResponse());
        }

        public async Task<ApiResponse<DriverResponse>> UpdateCNHImageAsync(Guid id, UpdateDriverCNHImageRequest request)
        {
            try
            {
                var driver = await _unitOfWork.Drivers.GetByIdAsync(id);

                if (driver == null)
                {
                    return ApiResponse<DriverResponse>.NotFound("Driver not found");
                }

                // Validar formato do arquivo
                if (!LicencePhotoFormats.Accept(request.FileName))
                {
                    return ApiResponse<DriverResponse>.ValidationFailure(new FieldError("file", LicencePhotoFormats.Refusal));
                }

                // The server makes the name; the name sent is read only for its extension, already validated (#158)
                var extension = Path.GetExtension(request.FileName).ToLowerInvariant();
                var imageUrl = await _storageService.UploadFileAsync(
                    request.ImageStream,
                    $"cnh/{driver.Id}/{Guid.NewGuid():N}{extension}",
                    request.ContentType
                );

                // Atualizar driver
                driver.UpdateCNHImage(imageUrl);

                await _unitOfWork.Drivers.UpdateAsync(driver);
                await _unitOfWork.CommitAsync();

                _logger.LogInformation("Driver CNH image updated: {DriverId}", id);

                return ApiResponse<DriverResponse>.SuccessResponse(
                    driver.ToResponse(),
                    "CNH image updated successfully"
                );
            }
            catch (BusinessRuleException ex)
            {
                _logger.LogWarning("Business rule violation: {Reason}", ex.Message);
                return ApiResponse<DriverResponse>.Refusal(ex.Message);
            }
            catch (ConcurrencyConflictException ex)
            {
                // The driver is no longer the row that was read. Its rentals are not written here, so theirs do not conflict.
                _logger.LogWarning(ex, "Conflict with another request");
                return ApiResponse<DriverResponse>.Refusal("The driver was changed or deleted by another request. Read it again and repeat the operation");
            }
        }
    }
}