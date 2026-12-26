# SupportPilot AI

An AI-assisted customer support platform built with ASP.NET Core. The backend-first MVP combines ticket management, event-driven communication, real-time updates, and retrieval-augmented generation (RAG).

**Status:** Planning — implementation in progress. Angular is planned after the backend and AI MVP.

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
    AI --> PG[(PostgreSQL + pgvector)]
    AI --> LLM[LLM / Embedding provider]
    AI --> Support
```

## Planned stack

| Area | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core Web API, EF Core |
| Data | SQL Server, PostgreSQL with pgvector |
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
3. Store chunks, embeddings, and source metadata in pgvector.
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

## Five-day roadmap

- [ ] Day 1 — Ticket API, EF Core, SQL Server and API checks
- [ ] Day 2 — Kafka events and SignalR updates
- [ ] Day 3 — Document ingestion, embeddings and RAG
- [ ] Day 4 — AI assistant with read-only tools
- [ ] Day 5 — Docker Compose, tests and documentation
- [ ] Later — Angular dashboard, ticket workspace and AI chat

## Local development

Setup and run instructions will be added as the services are implemented. The planned local environment uses Docker Compose and an LLM/embedding provider. Keep provider credentials in local environment variables and out of version control.

## Demo scenario

Create a refund ticket, observe its event and live update, then ask the assistant to summarize the ticket and retrieve the relevant refund policy with a source reference.

## Scope

The first release prioritizes a working end-to-end flow. PDF ingestion, MCP, Kubernetes, and a separate notification service are deferred.
