# Activity Service — .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:8c6edfb26c85153f236d26efebd9ad349aec403583f343f201ee67838b23658d AS build
WORKDIR /src

COPY ActivityService.slnx ./
COPY ActivityService.Domain/ActivityService.Domain.csproj ActivityService.Domain/
COPY ActivityService.Application/ActivityService.Application.csproj ActivityService.Application/
COPY ActivityService.Infrastructure/ActivityService.Infrastructure.csproj ActivityService.Infrastructure/
COPY ActivityService.API/ActivityService.API.csproj ActivityService.API/

RUN dotnet restore ActivityService.API/ActivityService.API.csproj

COPY . .
RUN dotnet publish ActivityService.API/ActivityService.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:aac50ceef10391e78a899e3d2ccd00bbafa2dcb56ccf4586cbccf00edb84fc21 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:5293
EXPOSE 5293

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:5293/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "ActivityService.API.dll"]
