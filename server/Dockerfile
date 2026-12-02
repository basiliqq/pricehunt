# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore from the project files alone, so that this layer is reused until a dependency changes.
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/PriceHunt.Domain/PriceHunt.Domain.csproj src/PriceHunt.Domain/
COPY src/PriceHunt.Application/PriceHunt.Application.csproj src/PriceHunt.Application/
COPY src/PriceHunt.Infrastructure/PriceHunt.Infrastructure.csproj src/PriceHunt.Infrastructure/
COPY src/PriceHunt.Api/PriceHunt.Api.csproj src/PriceHunt.Api/
RUN dotnet restore src/PriceHunt.Api/PriceHunt.Api.csproj

COPY src/ src/
RUN dotnet publish src/PriceHunt.Api/PriceHunt.Api.csproj --configuration Release --output /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# The SQLite file lives on a volume, writable by the non-root user the image runs as.
RUN mkdir /data && chown "$APP_UID" /data
USER $APP_UID
VOLUME /data

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ConnectionStrings__PriceHunt="Data Source=/data/pricehunt.db"

EXPOSE 8080
ENTRYPOINT ["dotnet", "PriceHunt.Api.dll"]
