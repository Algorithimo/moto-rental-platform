# Image of the API. Build from this folder: docker build -t motorcycle-rental-api .
# Two stages: the SDK compiles and publishes; the final image has only the ASP.NET runtime and the published files.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# The project files first, so the restored packages stay cached while only the code changes.
COPY src/MotorcycleRental.Domain/MotorcycleRental.Domain.csproj src/MotorcycleRental.Domain/
COPY src/MotorcycleRental.Application/MotorcycleRental.Application.csproj src/MotorcycleRental.Application/
COPY src/MotorcycleRental.Infrastructure/MotorcycleRental.Infrastructure.csproj src/MotorcycleRental.Infrastructure/
COPY src/MotorcycleRental.Api/MotorcycleRental.Api.csproj src/MotorcycleRental.Api/
RUN dotnet restore src/MotorcycleRental.Api/MotorcycleRental.Api.csproj

COPY src/ src/
RUN dotnet publish src/MotorcycleRental.Api/MotorcycleRental.Api.csproj \
    --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# The API writes its log files and, until #24, the licence photos under the folder it runs from.
# Only these two folders belong to the user of the application; the binaries stay read-only for it.
RUN mkdir logs temp-storage && chown "$APP_UID" logs temp-storage

# The user without privileges that the base image defines.
USER $APP_UID

# The port the base image listens on (ASPNETCORE_HTTP_PORTS).
EXPOSE 8080
ENTRYPOINT ["dotnet", "MotorcycleRental.Api.dll"]
