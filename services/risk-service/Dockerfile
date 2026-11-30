# Risk Service — .NET 10 (S03 skeleton)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY RiskService.slnx ./
COPY RiskService.Domain/RiskService.Domain.csproj RiskService.Domain/
COPY RiskService.Application/RiskService.Application.csproj RiskService.Application/
COPY RiskService.Infrastructure/RiskService.Infrastructure.csproj RiskService.Infrastructure/
COPY RiskService.API/RiskService.API.csproj RiskService.API/

RUN dotnet restore RiskService.API/RiskService.API.csproj

COPY . .
RUN dotnet publish RiskService.API/RiskService.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:5292
EXPOSE 5292

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:5292/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "RiskService.API.dll"]
