# Record Service — .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY RecordService.slnx ./
COPY RecordService.Domain/RecordService.Domain.csproj RecordService.Domain/
COPY RecordService.Application/RecordService.Application.csproj RecordService.Application/
COPY RecordService.Infrastructure/RecordService.Infrastructure.csproj RecordService.Infrastructure/
COPY RecordService.API/RecordService.API.csproj RecordService.API/

RUN dotnet restore RecordService.API/RecordService.API.csproj

COPY . .
RUN dotnet publish RecordService.API/RecordService.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:5295
EXPOSE 5295

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:5295/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "RecordService.API.dll"]
