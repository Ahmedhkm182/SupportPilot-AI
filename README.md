# SupportPilot AI

An AI-assisted customer support platform built with ASP.NET Core. The backend-first MVP combines ticket management, event-driven communication, real-time updates, and retrieval-augmented generation (RAG).

**Status:** The Support API, SignalR hub, Kafka outbox publisher, AI service, and local Compose configuration are implemented. Angular is planned.

## Goals

- Create and manage support tickets and their messages.
- Publish ticket events through Apache Kafka.
- Deliver live ticket updates through SignalR.
- Answer questions using uploaded knowledge-base documents with source references.
- Let an AI assistant select read-only tools to retrieve ticket details and knowledge.

## Architecture

```mermaid
flowchart LR
    Client[API client / future Angular app] --> Support[Support API]
    Client --> AI[AI Service]
    Support --> SQL[(SQL Server)]
    Support --> Kafka[Kafka]
    Kafka --> AI
    Support --> Hub[SignalR Hub]
    Hub --> Client
    AI --> Knowledge[(SQL Server 2025 - Knowledge)]
    AI --> LLM[LLM / Embedding provider]
    AI --> Support
```

## Planned stack

| Area | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core Web API, EF Core |
| Data | SQL Server 2025 with native vector support |
| Messaging | Apache Kafka |
| Real-time | ASP.NET Core SignalR |
| AI | Embeddings, vector retrieval, LLM, tool calling |
| Infrastructure | Docker, Docker Compose |
| Frontend (later) | Angular, TypeScript |

## Services

### Support API
Owns tickets and messages, exposes REST endpoints, publishes ticket events, and broadcasts live updates through SignalR.

### AI Service
Ingests knowledge-base documents, creates embeddings, retrieves relevant passages, and generates answers with references. A Kafka consumer can react to ticket events to produce summaries. The assistant can read ticket details through the Support API.

## RAG workflow

1. Upload a text document.
2. Split the text into chunks and generate embeddings.
3. Store chunks, embeddings, and source metadata in SQL Server 2025.
4. Embed the question and retrieve relevant chunks.
5. Generate an answer grounded in the retrieved context and return sources.

## MVP endpoints

| Method | Route | Purpose |
| --- | --- | --- |
| POST | `/api/tickets` | Create a ticket |
| GET | `/api/tickets` | List tickets |
| GET | `/api/tickets/{id}` | Get ticket details |
| PATCH | `/api/tickets/{id}/status` | Change status |
| POST | `/api/tickets/{id}/messages` | Add a message |
| POST | `/api/knowledge/documents` | Upload a text document |
| POST | `/api/ai/ask` | Ask a RAG question |
| POST | `/api/ai/agent` | Run the read-only assistant |

## Local development

### Run both services in Visual Studio

Install the .NET 10 SDK, Visual Studio with .NET 10 support, and Docker Desktop with Compose. The AI service requires SQL Server 2025 (17.x) for native vectors and `VECTOR_DISTANCE`.

From the repository root in PowerShell, create `.env` from `.env.example` and set `SQL_PASSWORD` and `AI_API_KEY`. Then start the infrastructure

```powershell
Copy-Item .env.example .env
# Edit .env before starting.
docker compose up -d sql kafka
dotnet restore SupportPilot.sln --configfile NuGet.Config
```

For Visual Studio processes running on Windows, configure the connection strings for the published SQL port. Set `ConnectionStrings__Support` and `ConnectionStrings__Knowledge` in the respective debug environments, or create `appsettings.Development.json` in each project directory. Keep these local files excluded from Git and Docker builds. Use the SQL password from `.env` in place of `<SQL_PASSWORD>`.

`src/Support.Api/appsettings.Development.json`

```json
{
  "ConnectionStrings": {
    "Support": "Server=tcp:127.0.0.1,1433;Database=SupportPilot;User Id=sa;Password=<SQL_PASSWORD>;TrustServerCertificate=True"
  }
}
```

`src/AI.Service/appsettings.Development.json`

```json
{
  "ConnectionStrings": {
    "Knowledge": "Server=tcp:127.0.0.1,1433;Database=SupportPilotKnowledge;User Id=sa;Password=<SQL_PASSWORD>;TrustServerCertificate=True"
  }
}
```

Open `SupportPilot.sln`, select **Support + AI** as the startup profile, and press F5. If the profile is missing, configure both `Support.Api` and `AI.Service` as startup projects in the solution properties. Configure the AI provider as described below.

| Service | Swagger | Health |
| --- | --- | --- |
| Support API | [localhost:5080/swagger](http://localhost:5080/swagger) | [localhost:5080/health](http://localhost:5080/health) |
| AI Service | [localhost:5081/swagger](http://localhost:5081/swagger) | [localhost:5081/health](http://localhost:5081/health) |

The AI Swagger page can open while `/health` returns 503. Check that the SQL container is running and the knowledge connection string points to `127.0.0.1,1433`. The AI service retries database initialization. Check the Visual Studio Output window for details.

Development startup creates the Support schema with EF Core `EnsureCreated` and initializes the AI tables. Run domain tests with `dotnet test SupportPilot.sln`.

### AI configuration

The AI service needs an LLM and embedding provider. For Visual Studio, set `AI__ApiKey` in the AI project's debug environment. Configure `AI__BaseUrl`, `AI__ChatModel`, and `AI__EmbeddingModel` if needed. The embedding model must produce 1536 dimensions. Keep provider credentials in local environment variables and out of version control. The Compose `.env` file is not automatically loaded by Visual Studio.

### Full local stack with Docker Compose

Install Docker with Compose and copy `.env.example` to `.env`. Set `SQL_PASSWORD` and an `AI_API_KEY` for the model provider. The default provider is OpenAI and the embedding model must produce 1536 dimensions. Model calls may incur provider charges.

```powershell
Copy-Item .env.example .env
# Edit .env before starting.
docker compose up --build
```

The Support API is available at `http://localhost:5080` and the AI service at `http://localhost:5081`. The development stack uses persistent volumes for SQL Server and Kafka. The services use separate SQL databases named `SupportPilot` and `SupportPilotKnowledge`.

### Existing data

The SQL Server 2025 container uses a new `sql2025-data` volume. Previous SQL Server and PostgreSQL volumes are left untouched. Existing PostgreSQL knowledge documents and summaries are not automatically imported. Re-ingest source documents into the new service if needed. Restore any existing SQL Server data from a backup into the new instance before using it.

### Try the AI workflow

Send a JSON request to `POST http://localhost:5081/api/knowledge/documents`

```json
{
  "title": "Refund policy",
  "text": "Unopened items can be returned within 14 days of delivery."
}
```

Then call `POST /api/ai/ask` on the AI service

```json
{ "question": "How long do I have to return an unopened item?" }
```

Use `POST /api/ai/agent` to ask about a ticket and the relevant policy. The agent can read tickets and search knowledge. Ticket changes also trigger summary generation when the model key and Kafka are configured. Read a summary with `GET /api/ai/summaries/{ticketId}`.

Sample requests are available in `src/AI.Service/AI.Service.http`.

### Integration smoke test

The test override runs a local mock model without provider calls. Use Node.js 22 or later to run the smoke test. It creates synthetic tickets and knowledge documents in the development databases.

```powershell
docker compose -p supportpilot-test --env-file .env.example -f compose.yaml -f compose.test.yaml up --build -d
node tests/integration/smoke.cjs
docker compose -p supportpilot-test --env-file .env.example -f compose.yaml -f compose.test.yaml stop
```

The test checks ticket writes, live SignalR delivery, vector retrieval, agent tool results and a Kafka-generated summary. The mock uses fixed embeddings and responses, so it does not evaluate model quality.

### Events and live updates

The Support API writes ticket events to an outbox in the same database transaction as the ticket change. When `Kafka__BootstrapServers` is set, a background publisher delivers pending events to `support.ticket-events`. Delivery may repeat after a restart. The AI consumer upserts summaries by ticket ID.

SignalR clients can connect to `/hubs/tickets` on the Support API and listen for `TicketUpdated`. Live updates are sent after the database commit. Clients can reload ticket details after reconnecting.

To run the APIs from the command line with infrastructure in Docker, set `ASPNETCORE_ENVIRONMENT=Development` and run each project in a separate terminal with `dotnet run --project src/Support.Api --no-launch-profile --urls http://localhost:5080` and `dotnet run --project src/AI.Service --no-launch-profile --urls http://localhost:5081`. Set `Support__BaseUrl`, `Kafka__BootstrapServers`, and `AI__ApiKey` in the process environment as needed. The default connection strings fall back to LocalDB, so configure the SQL Server 2025 connection as shown above for the AI service.

The current database initialization is intended for the development MVP. Compose and provider-backed workflows require an integration run on a machine with Docker and a configured model provider.

## Demo scenario

Create a refund ticket, observe its event and live update, then ask the assistant to summarize the ticket and retrieve the relevant refund policy with a source reference.

## Scope

The first release prioritizes a working end-to-end flow. PDF ingestion, MCP, Kubernetes, and a separate notification service are deferred.
