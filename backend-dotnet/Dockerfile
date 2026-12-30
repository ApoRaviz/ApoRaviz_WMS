FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props NuGet.Config ./
COPY src/Wms.Api/Wms.Api.csproj src/Wms.Api/packages.lock.json ./src/Wms.Api/
RUN dotnet restore src/Wms.Api --locked-mode --configfile NuGet.Config
COPY src/Wms.Api/ ./src/Wms.Api/
RUN dotnet publish src/Wms.Api -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/ ./
ENV URLS=http://0.0.0.0:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Wms.Api.dll"]
