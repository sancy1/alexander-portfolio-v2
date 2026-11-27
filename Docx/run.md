## AUTH SERVICE
---------------
C:\Users\HP\Desktop\alexander-portfolio-v2\services\auth-service>  
dotnet run --project AuthService.API/AuthService.API.csproj

cd services/auth-service/AuthService.API
dotnet run

## NOTIFICATION SERVICE
-----------------------
C:\Users\HP\Desktop\alexander-portfolio-v2\services\notification-service>
go run cmd/api/main.go

cd services/notification-service
go run cmd/api/main.go

## LANDING PAGE SERVICE
-----------------------
cd C:\Users\HP\Desktop\alexander-portfolio-v2\services\landing-page-service
dotnet run --project LandingPageService.API
http://localhost:5287/swagger/index.html
curl.exe -i http://localhost:5287/api/v1/health
curl.exe -i http://localhost:5287/swagger/index.html
curl.exe -i http://localhost:5287/openapi/v1.json

cd services/landing-page-service/LandingPageService.API
dotnet run