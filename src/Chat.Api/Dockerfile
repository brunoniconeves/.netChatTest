FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution + project files first for restore layer caching
COPY global.json ./global.json
COPY Chat.sln ./Chat.sln
COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/Shared.Contracts.csproj
COPY src/Chat.Api/Chat.Api.csproj src/Chat.Api/Chat.Api.csproj

RUN dotnet restore src/Chat.Api/Chat.Api.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Chat.Api/ src/Chat.Api/

RUN dotnet publish src/Chat.Api/Chat.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Chat.Api.dll"]


