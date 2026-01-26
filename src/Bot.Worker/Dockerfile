FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./global.json
COPY Chat.sln ./Chat.sln
COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/Shared.Contracts.csproj
COPY src/Bot.Worker/Bot.Worker.csproj src/Bot.Worker/Bot.Worker.csproj

RUN dotnet restore src/Bot.Worker/Bot.Worker.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Bot.Worker/ src/Bot.Worker/

RUN dotnet publish src/Bot.Worker/Bot.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Bot.Worker.dll"]


