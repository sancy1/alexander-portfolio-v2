# Project Service — .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ProjectService.slnx ./
COPY ProjectService.Domain/ProjectService.Domain.csproj ProjectService.Domain/
COPY ProjectService.Application/ProjectService.Application.csproj ProjectService.Application/
COPY ProjectService.Infrastructure/ProjectService.Infrastructure.csproj ProjectService.Infrastructure/
COPY ProjectService.API/ProjectService.API.csproj ProjectService.API/

RUN dotnet restore ProjectService.API/ProjectService.API.csproj

COPY . .
RUN dotnet publish ProjectService.API/ProjectService.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:5296
EXPOSE 5296

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget --no-verbose --tries=1 --spider http://localhost:5296/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "ProjectService.API.dll"]
