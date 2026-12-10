FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY InventoryReservation.Web/InventoryReservation.Web.csproj InventoryReservation.Web/
RUN dotnet restore InventoryReservation.Web/InventoryReservation.Web.csproj
COPY InventoryReservation.Web/ InventoryReservation.Web/
RUN dotnet publish InventoryReservation.Web/InventoryReservation.Web.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/ .
USER $APP_UID
ENTRYPOINT ["dotnet", "InventoryReservation.Web.dll"]
