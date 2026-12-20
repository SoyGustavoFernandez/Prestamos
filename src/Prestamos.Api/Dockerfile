# Contexto de construcción: raíz del repositorio.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json nuget.config Directory.Build.props Directory.Packages.props ./
COPY src/Prestamos.Domain/Prestamos.Domain.csproj src/Prestamos.Domain/
COPY src/Prestamos.Application/Prestamos.Application.csproj src/Prestamos.Application/
COPY src/Prestamos.Infrastructure/Prestamos.Infrastructure.csproj src/Prestamos.Infrastructure/
COPY src/Prestamos.Api/Prestamos.Api.csproj src/Prestamos.Api/
# En la imagen se acepta cualquier parche del SDK 10.
RUN sed -i 's/latestPatch/latestFeature/; s/10\.0\.303/10.0.100/' global.json \
    && dotnet restore src/Prestamos.Api/Prestamos.Api.csproj
COPY src/ src/
RUN dotnet publish src/Prestamos.Api/Prestamos.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/logs && chown $APP_UID /app/logs
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Prestamos.Api.dll"]
