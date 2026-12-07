FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY StudentFeeLedger.Api/StudentFeeLedger.Api.csproj StudentFeeLedger.Api/
RUN dotnet restore StudentFeeLedger.Api/StudentFeeLedger.Api.csproj
COPY . .
WORKDIR /src/StudentFeeLedger.Api
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "StudentFeeLedger.Api.dll"]
