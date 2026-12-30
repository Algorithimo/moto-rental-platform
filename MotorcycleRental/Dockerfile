# Images of the platform. Build from this folder.
#   The API (the last stage, so it is the default):   docker build -t motorcycle-rental-api .
#   The worker that reads the events:                 docker build --target worker -t motorcycle-rental-worker .
#   What applies the migrations when published:      docker build --target migrator -t motorcycle-rental-migrator .
#   The payment simulator, no part of the platform:   docker build --target payment-simulator -t motorcycle-rental-payment-simulator .
# The SDK compiles and publishes them; each final image has only its runtime and its published files.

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

# The migrations as one SQL script that skips what a database already has. Only the migrator needs this
# stage, so a build of the API or of the worker does not run it. The version of the tool is the one of
# dotnet-tools.json, at the root of the repository, which the build of the image does not see.
FROM build AS migrations
RUN dotnet tool install dotnet-ef --version 10.0.16 --tool-path /tools \
    && ConnectionStrings__DefaultConnection="Host=unused" /tools/dotnet-ef migrations script --idempotent \
    --project src/MotorcycleRental.Infrastructure --startup-project src/MotorcycleRental.Api \
    --configuration Release --output /migrations/migrations.sql

# The migrator is what the migration job of the published environment runs (infra/migration-job.json):
# psql, the script above and migrator/run.sh. It has no .NET.
FROM alpine:3.25 AS migrator
RUN apk add --no-cache bash ca-certificates curl jq postgresql-client
WORKDIR /migrator
COPY --from=migrations /migrations/migrations.sql .
COPY migrator/ .
USER 65532:65532
ENTRYPOINT ["bash", "/migrator/run.sh"]

# The payment simulator (issue #67) in a stage of its own, so a build of the API or of the worker does not
# compile it. It has no package, so there is nothing to restore first.
FROM build AS payment-simulator-build
RUN dotnet publish src/MotorcycleRental.PaymentSimulator/MotorcycleRental.PaymentSimulator.csproj \
    --configuration Release --output /app/payment-simulator /p:UseAppHost=false

# Two ports: 8080 takes the charges and 8081 the controls of a test (SimulatorSettings.cs).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS payment-simulator
WORKDIR /app
COPY --from=payment-simulator-build /app/payment-simulator .
USER $APP_UID
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "MotorcycleRental.PaymentSimulator.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/api .

# The API writes its log files and, with the storage provider "Folder", the licence photos under the folder it runs from.
# Only these two folders belong to the user of the application; the binaries stay read-only for it.
RUN mkdir logs temp-storage && chown "$APP_UID" logs temp-storage

# The user without privileges that the base image defines.
USER $APP_UID

# The port the base image listens on (ASPNETCORE_HTTP_PORTS).
EXPOSE 8080
ENTRYPOINT ["dotnet", "MotorcycleRental.Api.dll"]
