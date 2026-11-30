# Landing Page Service — .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY LandingPageService.slnx ./
COPY LandingPageService.Domain/LandingPageService.Domain.csproj LandingPageService.Domain/
COPY LandingPageService.Application/LandingPageService.Application.csproj LandingPageService.Application/
COPY LandingPageService.Infrastructure/LandingPageService.Infrastructure.csproj LandingPageService.Infrastructure/
COPY LandingPageService.API/LandingPageService.API.csproj LandingPageService.API/

RUN dotnet restore LandingPageService.API/LandingPageService.API.csproj

COPY . .
RUN dotnet publish LandingPageService.API/LandingPageService.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:5294
EXPOSE 5294

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:5294/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "LandingPageService.API.dll"]
