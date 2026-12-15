FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY FiscaBT.sln ./
COPY src/FiscaBT.Api/FiscaBT.Api.csproj src/FiscaBT.Api/
RUN dotnet restore src/FiscaBT.Api/FiscaBT.Api.csproj
COPY src/FiscaBT.Api/ src/FiscaBT.Api/
RUN dotnet publish src/FiscaBT.Api/FiscaBT.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Staging
EXPOSE 8080
ENTRYPOINT ["dotnet", "FiscaBT.Api.dll"]
