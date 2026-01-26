## Architecture

This repo is a multi-component chat system designed to keep boundaries clean and failure modes safe.

### Components

- **`Chat.Api`**
  - ASP.NET Core Web API for auth, room discovery, and message history
  - SignalR hub for realtime messaging (`/hubs/chat`)
  - EF Core + Postgres for persistence
  - Outbox dispatcher for reliable publishing to RabbitMQ
- **`Bot.Worker`**
  - MassTransit consumer of stock command requests
  - Uses `HttpClientFactory` (short timeout) to call Stooq and parse CSV
  - Publishes stock quote messages back to RabbitMQ
- **`Shared.Contracts`**
  - Versioned message contracts for RabbitMQ (additive changes only)
- **`Chat.Spa`**
  - Next.js + React + Tailwind UI
  - Cookie-based auth via same-origin or configured public base URLs

### Message flows

#### 1) User-to-user chat message

1. SPA sends `SendMessage(roomId, text)` over SignalR.
2. `Chat.Api` validates (non-empty, max 500) and applies **chat flood** limits.
3. `Chat.Api` persists a `ChatMessage` to Postgres (**only user messages are persisted**).
4. `Chat.Api` broadcasts the message to the room group via SignalR.

#### 2) Stock command (`/stock=...`)

1. SPA sends `SendMessage(roomId, "/stock=...")` over SignalR.
2. `Chat.Api` parses + validates the stock code and applies **stock rate limits**.
3. `Chat.Api` writes a `StockCommandRequestedV1` payload into the **Outbox** table (**the command is not persisted as a chat message**).
4. `OutboxDispatcherHostedService` publishes to RabbitMQ with retries and marks the outbox row as sent.
5. `Bot.Worker` consumes `StockCommandRequestedV1`, calls Stooq, parses the CSV, then publishes `StockQuoteMessageV1`.
6. `Chat.Api` consumes `StockQuoteMessageV1`, **deduplicates by `CorrelationId`**, then broadcasts a bot/system message to the room via SignalR (**bot messages are never persisted**).

### Failure modes (resilience)

- **RabbitMQ down**
  - User-to-user chat continues normally (persisted + broadcast).
  - Stock commands are stored in Outbox and will publish later once MQ is back.
- **Bot.Worker down**
  - Stock commands still queue (Outbox publishes succeed), but no quotes will be produced until the worker returns.
- **Duplicate deliveries**
  - Bot replies are deduped by `CorrelationId` in the API (bounded cache with TTL).

### Key boundaries (non-negotiable)

- SPA never calls the bot directly.
- Bot.Worker never reads Chat.Api’s database.
- Only RabbitMQ messages in `Shared.Contracts` can cross the boundary between API and Worker.


