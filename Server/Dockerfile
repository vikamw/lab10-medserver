FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Shared/Shared.csproj Shared/
COPY Server/Server.csproj Server/

RUN dotnet restore Server/Server.csproj

COPY Shared/ Shared/
COPY Server/ Server/

WORKDIR /src/Server
RUN dotnet publish Server.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 8888

ENTRYPOINT ["dotnet", "Server.dll"]