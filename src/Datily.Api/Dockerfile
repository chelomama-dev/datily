# Multi-stage Dockerfile optimized for Azure Container Apps (Consumption Plan, scale-to-zero)
# Build from repository root: docker build -f src/Datily.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /repo

COPY Directory.Build.props Datily.slnx ./
COPY src/Datily.Domain/Datily.Domain.csproj src/Datily.Domain/
COPY src/Datily.Application/Datily.Application.csproj src/Datily.Application/
COPY src/Datily.Infrastructure/Datily.Infrastructure.csproj src/Datily.Infrastructure/
COPY src/Datily.Api/Datily.Api.csproj src/Datily.Api/
RUN dotnet restore src/Datily.Api/Datily.Api.csproj

COPY src/ src/
RUN dotnet publish src/Datily.Api/Datily.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_EnableDiagnostics=0
EXPOSE 8080

COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "Datily.Api.dll"]
