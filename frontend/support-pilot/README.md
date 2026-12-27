# SupportPilot Angular workspace

The Angular client provides a dashboard, ticket management, AI chat and knowledge document ingestion.

## Run locally

Start the Support API on port 5080 and the AI service on port 5081. Both services need SQL Server 2025. Kafka is used by the backend for event processing.

```powershell
npm ci
npm start
```

Open http://127.0.0.1:4200. The development proxy in `proxy.conf.mjs` forwards Support API and SignalR requests through `/support` and AI requests through `/ai-service`.

Configure the model provider in the AI service to use chat and document ingestion. Chat messages are held in memory until the page is reloaded.

## Checks

```powershell
npm run build
npm test -- --watch=false
```

Production hosting must route the same API prefixes to the corresponding services, including WebSocket upgrades for SignalR.
