# Images of the platform. Build from this folder.
#   The API (the last stage, so it is the default):   docker build -t motorcycle-rental-api .
#   The worker that reads the events:                 docker build --target worker -t motorcycle-rental-worker .
# The SDK compiles and publishes both; each final image has only its runtime and its published files.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# The project files first, so the restored packages stay cached while only the code changes.
COPY src/MotorcycleRental.Domain/MotorcycleRental.Domain.csproj src/MotorcycleRental.Domain/
COPY src/MotorcycleRental.Application/MotorcycleRental.Application.csproj src/MotorcycleRental.Application/
COPY src/MotorcycleRental.Infrastructure/MotorcycleRental.Infrastructure.csproj src/MotorcycleRental.Infrastructure/
COPY src/MotorcycleRental.Api/MotorcycleRental.Api.csproj src/MotorcycleRental.Api/
COPY src/MotorcycleRental.Worker/MotorcycleRental.Worker.csproj src/MotorcycleRental.Worker/
RUN dotnet restore src/MotorcycleRental.Api/MotorcycleRental.Api.csproj \
    && dotnet restore src/MotorcycleRental.Worker/MotorcycleRental.Worker.csproj

COPY src/ src/
RUN dotnet publish src/MotorcycleRental.Api/MotorcycleRental.Api.csproj \
    --configuration Release --no-restore --output /app/api /p:UseAppHost=false \
    && dotnet publish src/MotorcycleRental.Worker/MotorcycleRental.Worker.csproj \
    --configuration Release --no-restore --output /app/worker /p:UseAppHost=false

# The worker has no HTTP endpoint, so the plain runtime is enough. It writes its log to the console only.
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS worker
WORKDIR /app
COPY --from=build /app/worker .
USER $APP_UID
ENTRYPOINT ["dotnet", "MotorcycleRental.Worker.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/api .

# The API writes its log files and, until #24, the licence photos under the folder it runs from.
# Only these two folders belong to the user of the application; the binaries stay read-only for it.
RUN mkdir logs temp-storage && chown "$APP_UID" logs temp-storage

# The user without privileges that the base image defines.
USER $APP_UID

# The port the base image listens on (ASPNETCORE_HTTP_PORTS).
EXPOSE 8080
ENTRYPOINT ["dotnet", "MotorcycleRental.Api.dll"]
