# Build from the repository root: docker build -t newspace-api .
# The API is separate; Angular is built by docs/frontend.Dockerfile.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/ ./backend/
COPY content/ ./content/
COPY database/ ./database/
RUN dotnet restore backend/NewSpace.Api.csproj --locked-mode
RUN dotnet publish backend/NewSpace.Api.csproj -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /out/ ./
USER $APP_UID
EXPOSE 8080
# No curl/wget healthcheck: the runtime image does not guarantee either tool.
# Probe the API externally; PostgreSQL readiness is checked in Compose.
# Uploaded media is persisted in PostgreSQL, not this container's filesystem.
ENTRYPOINT ["dotnet", "NewSpace.Api.dll"]
