# Blog Service — .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY BlogService.slnx ./
COPY BlogService.Domain/BlogService.Domain.csproj BlogService.Domain/
COPY BlogService.Application/BlogService.Application.csproj BlogService.Application/
COPY BlogService.Infrastructure/BlogService.Infrastructure.csproj BlogService.Infrastructure/
COPY BlogService.API/BlogService.API.csproj BlogService.API/

RUN dotnet restore BlogService.API/BlogService.API.csproj

COPY . .
RUN dotnet publish BlogService.API/BlogService.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:5293
EXPOSE 5293

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:5293/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "BlogService.API.dll"]
