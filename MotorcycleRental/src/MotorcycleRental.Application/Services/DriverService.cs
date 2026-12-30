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
        private const string AlreadyRegistered = "You are already registered as a driver";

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

        public async Task<ApiResponse<DriverResponse>> CreateAsync(CreateDriverRequest request, Caller caller)
        {
            var response = await ExpectedRefusal.HandledAsync(_logger,
            [
                ExpectedRefusal.Rule<BusinessRuleException>(),
            ], async () =>
            {
                // Validar request
                var validationResult = await _createValidator.ValidateAsync(request);
                if (!validationResult.IsValid)
                {
                    return ApiResponse<DriverResponse>.ValidationFailure(
                        validationResult.FieldErrors()
                    );
                }

                // Before the documents: who is a driver does not learn whose numbers exist
                if (await _unitOfWork.Drivers.ExistsBySubjectAsync(caller.Subject))
                {
                    return ApiResponse<DriverResponse>.Refusal(AlreadyRegistered);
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
                    caller.Subject,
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
            });

            // Two sign-ups of one person together break several indexes, and the database names one of them. Nothing may be
            // saved after this: the refused driver is still in the context
            return response.Kind == ErrorKind.Refusal && await _unitOfWork.Drivers.ExistsBySubjectAsync(caller.Subject)
                ? ApiResponse<DriverResponse>.Refusal(AlreadyRegistered)
                : response;
        }

        /// <summary>The registration of who asks.</summary>
        public async Task<ApiResponse<DriverResponse>> GetOwnAsync(Caller caller)
        {
            var driver = await _unitOfWork.Drivers.GetBySubjectAsync(caller.Subject);

            if (driver == null)
            {
                return ApiResponse<DriverResponse>.NotFound("Driver not found");
            }

            return ApiResponse<DriverResponse>.SuccessResponse(driver.ToResponse());
        }

        public async Task<ApiResponse<DriverResponse>> GetByIdAsync(Guid id, Caller caller)
        {
            var driver = await _unitOfWork.Drivers.GetByIdAsync(id);

            if (driver == null || !caller.MayRead(driver))
            {
                return ApiResponse<DriverResponse>.NotFound("Driver not found");
            }

            return ApiResponse<DriverResponse>.SuccessResponse(driver.ToResponse());
        }

        public async Task<ApiResponse<DriverResponse>> GetByIdentifierAsync(string identifier, Caller caller)
        {
            var driver = await _unitOfWork.Drivers.GetByIdentifierAsync(identifier);

            if (driver == null || !caller.MayRead(driver))
            {
                return ApiResponse<DriverResponse>.NotFound("Driver not found");
            }

            return ApiResponse<DriverResponse>.SuccessResponse(driver.ToResponse());
        }

        /// <summary>Stores the photo of the licence, which takes the place of every other one of the driver.</summary>
        public async Task<ApiResponse<DriverResponse>> UpdateCNHImageAsync(Guid id, UpdateDriverCNHImageRequest request, Caller caller)
        {
            IReadOnlyList<string> previous = [];
            string? uploaded = null;

            var response = await ExpectedRefusal.HandledAsync(_logger,
            [
                ExpectedRefusal.Rule<BusinessRuleException>(),
                // The driver is no longer the row that was read. Its rentals are not written here, so theirs do not conflict.
                ExpectedRefusal.Conflict("The driver was changed or deleted by another request. Read it again and repeat the operation"),
            ], async () =>
            {
                var driver = await _unitOfWork.Drivers.GetByIdAsync(id);

                if (driver == null || !driver.BelongsTo(caller.Subject))
                {
                    return ApiResponse<DriverResponse>.NotFound("Driver not found");
                }

                // Validar formato do arquivo
                var start = new byte[LicencePhotoFormats.SignatureBytes];
                var read = await request.ImageStream.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false);
                request.ImageStream.Position = 0;

                if (!LicencePhotoFormats.Accept(request.FileName, start.AsSpan(0, read)))
                {
                    return ApiResponse<DriverResponse>.ValidationFailure(new FieldError("file", LicencePhotoFormats.Refusal));
                }

                // Listed after the driver was read and before the upload: a photo that another request saves after this one is
                // not in the list, and the version of the driver refuses the save of one that is
                var folder = $"cnh/{driver.Id}";
                previous = await _storageService.ListAsync(folder);

                // The server makes the name; the name sent is read only for its extension, already validated (#158)
                var extension = Path.GetExtension(request.FileName).ToLowerInvariant();
                uploaded = await _storageService.UploadFileAsync(
                    request.ImageStream,
                    $"{folder}/{Guid.NewGuid():N}{extension}",
                    LicencePhotoFormats.MediaTypeOf(request.FileName)
                );

                // Atualizar driver
                driver.UpdateCNHImage(uploaded);

                // Not tried again: after a lost answer a second save would meet the version of the first and be refused, and
                // the photo that the driver has would be removed below
                await _unitOfWork.Drivers.UpdateAsync(driver);
                await _unitOfWork.CommitAsync();

                _logger.LogInformation("Driver CNH image updated: {DriverId}", id);

                return ApiResponse<DriverResponse>.SuccessResponse(
                    driver.ToResponse(),
                    "CNH image updated successfully"
                );
            });

            // An exception does not come here: the save may have been done, so nothing is removed and the next photo cleans
            if (response.Success)
            {
                await _storageService.TryRemoveAsync(previous);
            }
            else if (uploaded is not null)
            {
                await _storageService.TryRemoveAsync([uploaded]);
            }

            return response;
        }

        public async Task<ApiResponse<DriverCNHImage>> GetCNHImageAsync(Guid id, Caller caller)
        {
            for (var reading = 1; reading <= 2; reading++)
            {
                var driver = await _unitOfWork.Drivers.GetByIdAsync(id);

                if (driver == null || !caller.MayRead(driver))
                {
                    return ApiResponse<DriverCNHImage>.NotFound("Driver not found");
                }

                if (driver.CNHImageUrl is not { } name) break;

                if (await _storageService.ReadAsync(name) is { } content)
                {
                    return ApiResponse<DriverCNHImage>.SuccessResponse(new DriverCNHImage(content, LicencePhotoFormats.MediaTypeOf(name)));
                }

                // Another photo may have taken its place since the driver was read: the second reading asks the database again
                _unitOfWork.DiscardChanges();
            }

            return ApiResponse<DriverCNHImage>.NotFound("No photo of this driver is stored");
        }
    }
}
