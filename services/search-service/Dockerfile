FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 5298
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["SearchService.API/SearchService.API.csproj", "SearchService.API/"]
COPY ["SearchService.Application/SearchService.Application.csproj", "SearchService.Application/"]
COPY ["SearchService.Domain/SearchService.Domain.csproj", "SearchService.Domain/"]
COPY ["SearchService.Infrastructure/SearchService.Infrastructure.csproj", "SearchService.Infrastructure/"]
RUN dotnet restore "SearchService.API/SearchService.API.csproj"
COPY . .
WORKDIR "/src/SearchService.API"
RUN dotnet build "SearchService.API.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "SearchService.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SearchService.API.dll"]
