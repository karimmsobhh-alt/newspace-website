FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/NewSpace.Api.csproj backend/packages.lock.json backend/
RUN dotnet restore backend/NewSpace.Api.csproj --locked-mode
COPY backend/ backend/
COPY content/ content/
COPY database/migrations/ database/migrations/
RUN dotnet publish backend/NewSpace.Api.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
ENTRYPOINT ["dotnet", "NewSpace.Api.dll"]
