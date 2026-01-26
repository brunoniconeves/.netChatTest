## .NET Chat (SignalR + Identity + RabbitMQ bot)

A WhatsApp-like multi-room chat app built with **ASP.NET Core + SignalR + Identity** and a decoupled **RabbitMQ-based bot worker** for `/stock=...` commands.

- **Auth**: Cookie-based Identity (SPA uses `credentials: "include"`).
- **Realtime**: SignalR hub (`/hubs/chat`) for room join/leave, message broadcast, and system notices.
- **Persistence rules**:
  - **Persist only user messages**
  - **Never persist bot messages**
  - **Never persist stock command messages**
- **Resilience**: Stock commands are stored in an **Outbox** and published asynchronously to RabbitMQ (chat remains usable if RabbitMQ/bot is down).

### Screenshots

![Rooms list](docs/screenshots/rooms-list.png)

![Chat room](docs/screenshots/chat-room.png)

![Login](docs/screenshots/login.png)

![Register](docs/screenshots/register.png)

### Run with Docker (recommended)

Prereqs: Docker + Docker Compose.

From repo root:

```bash
docker compose up --build
```

Defaults (override via env vars used in `docker-compose.yml`):
- **SPA**: `http://localhost:3000`
- **API**: `http://localhost:8081`
- **Postgres**: `localhost:5433` (db/user/pass: `chat`/`chat`/`chat`)
- **RabbitMQ**: `localhost:5673` (management UI: `http://localhost:15673`, user/pass: `guest`/`guest`)

Stop:

```bash
docker compose down
```

Reset data (drops Postgres volume):

```bash
docker compose down -v
```

### Run on bare metal (no Docker)

Prereqs:
- .NET SDK **10.0.102** (see `global.json`)
- Node.js **22+**
- A running Postgres and RabbitMQ instance

#### 1) Start infrastructure

- **Postgres**: create DB `chat` and a user with permissions.
- **RabbitMQ**: ensure broker is reachable.

#### 2) Run the API

Set env vars (example):

```bash
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__Default="Host=localhost;Port=5432;Database=chat;Username=chat;Password=chat"
export RabbitMQ__Host="localhost"
export RabbitMQ__Username="guest"
export RabbitMQ__Password="guest"
```

Run:

```bash
dotnet run --project src/Chat.Api
```

Notes:
- In Development, the API auto-applies EF migrations + seeds baseline rooms.
- Health: `GET /health/live`

#### 3) Run the bot worker

```bash
export DOTNET_ENVIRONMENT=Development
export RabbitMQ__Host="localhost"
export RabbitMQ__Username="guest"
export RabbitMQ__Password="guest"

dotnet run --project src/Bot.Worker
```

#### 4) Run the SPA

The simplest dev setup is to run the SPA on `http://localhost:3000` and point it at the API:

```bash
cd src/Chat.Spa
npm ci

export NEXT_PUBLIC_API_BASE_URL="http://localhost:8081"
export NEXT_PUBLIC_HUB_URL="http://localhost:8081/hubs/chat"

npm run dev
```

### Run unit tests + coverage

Prereqs:
- .NET SDK **10.0.102** (see `global.json`)

#### Run unit tests

From repo root:

```bash
dotnet test -c Release
```

#### Generate coverage (Cobertura XML)

From repo root:

```bash
dotnet test tests/Chat.Tests/Chat.Tests.csproj -c Release \
  --settings tests/coverage.runsettings \
  --results-directory tests/Chat.Tests/TestResults/coverage \
  --collect:"XPlat Code Coverage"
```

The raw Cobertura report will be created under:
- `tests/Chat.Tests/TestResults/coverage/<guid>/coverage.cobertura.xml`

#### Generate HTML coverage report

We use a local .NET tool (`reportgenerator`) pinned in `dotnet-tools.json`.

1) Restore tools (one-time):

```bash
dotnet tool restore
```

2) Generate HTML:

```bash
dotnet tool run reportgenerator \
  -reports:"tests/Chat.Tests/TestResults/coverage/**/coverage.cobertura.xml" \
  -targetdir:"tests/Chat.Tests/TestResults/coverage-report" \
  -reporttypes:Html
```

3) Open:

- Linux: `xdg-open tests/Chat.Tests/TestResults/coverage-report/index.html`
- macOS: `open tests/Chat.Tests/TestResults/coverage-report/index.html`
- Windows (PowerShell): `start tests/Chat.Tests/TestResults/coverage-report/index.html`

### Project organization (architecture)

High-level components:
- `src/Chat.Api`: ASP.NET Core Web API + SignalR + Identity + EF Core (Postgres)
- `src/Bot.Worker`: Worker service that consumes RabbitMQ messages and calls Stooq
- `src/Shared.Contracts`: DTOs/event contracts shared between services (**MQ contracts live here**)
- `src/Chat.Spa`: Next.js + React + Tailwind UI
- `tests/*`: unit tests

For detailed flows and failure modes, see `docs/architecture.md`.

### Technical decisions

- **Decoupled bot integration**: SPA never calls the bot; the bot never touches the API DB. Communication is only via RabbitMQ messages in `Shared.Contracts`.
- **Outbox pattern**: `/stock=...` requests are saved to an Outbox table and published in the background with retries. If RabbitMQ is down, the command remains queued and chat stays usable.
- **Bot message deduplication**: the API deduplicates bot replies by `CorrelationId` with a bounded MemoryCache (TTL 10 minutes) before broadcasting.
- **Rate limiting (anti-flood)**: configuration-driven limits enforced server-side:
  - Chat: **5 messages / 10 seconds** per user per room
  - Stock: **2 commands / 60 seconds** per user + **15 seconds cooldown** per stock code
- **Cookie auth end-to-end**: SPA uses `credentials: "include"`; recommended deployment keeps API + hub same-origin (Nginx reverse proxy in `docker-compose.yml`).


