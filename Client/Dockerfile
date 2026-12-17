FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Shared/Shared.csproj Shared/
COPY Client/Client.csproj Client/
RUN dotnet restore Client/Client.csproj

COPY Shared/ Shared/
COPY Client/ Client/

WORKDIR /src/Client
RUN dotnet publish Client.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Client.dll"] 