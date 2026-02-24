# CLAUDE.md — RAG Bot Constructor

This file provides context for AI assistants working in this repository.

---

## Project Overview

**RAG Bot Constructor** is a no-code platform for creating and managing Retrieval-Augmented Generation (RAG) chatbots. Providers upload text documents, configure bot parameters, and expose chat interfaces to clients.

**Stack:**

| Layer | Technology |
|---|---|
| Backend API | .NET 8, ASP.NET Core Minimal API |
| Frontend | Python 3.12, Flask 3, Flask-SocketIO |
| Database | PostgreSQL 16 + pgvector extension |
| LLM / Embeddings | Ollama (local, default models: `llama3.2`, `nomic-embed-text`) |
| Real-time chat | Socket.IO (eventlet backend) |
| UI | Bootstrap 5.3.3 |
| Containers | Docker Compose |

---

## Repository Structure

```
rag/
├── RagApi/                    # .NET 8 backend API
│   ├── Data/
│   │   └── AppDbContext.cs    # EF Core DbContext
│   ├── Endpoints/
│   │   ├── BotEndpoints.cs    # CRUD for bots
│   │   ├── ChatEndpoints.cs   # RAG query + model list
│   │   └── DocumentEndpoints.cs # Upload, list, delete docs
│   ├── Models/
│   │   ├── Bot.cs
│   │   ├── ChatSession.cs
│   │   ├── Document.cs
│   │   └── Embedding.cs
│   ├── Services/
│   │   ├── ChunkingService.cs # Text chunking logic
│   │   └── OllamaService.cs   # Ollama client wrapper
│   ├── Program.cs             # App startup, DI, middleware
│   ├── RagApi.csproj
│   └── Dockerfile
├── ragweb/                    # Flask frontend
│   ├── templates/
│   │   ├── base.html          # Bootstrap layout + navbar
│   │   ├── login.html
│   │   ├── admin_index.html   # Bot list
│   │   ├── admin_create.html  # Create bot form
│   │   ├── admin_bot.html     # Manage bot + documents
│   │   └── chat.html          # Client chat UI
│   ├── static/
│   │   └── chat.js            # Socket.IO chat logic
│   ├── app.py                 # Flask routes + SocketIO events
│   ├── requirements.txt
│   └── Dockerfile
├── docker-compose.yml
├── init.sql                   # DB schema (run once at startup)
├── .env.example               # Required env vars template
├── .gitignore
└── README.md                  # Project documentation (Russian)
```

---

## Development Setup

### Prerequisites

- Docker Desktop (or Docker + Compose plugin)
- [Ollama](https://ollama.com) installed and running locally
- Git

### First-Time Setup

```bash
# 1. Copy env template and configure secrets
cp .env.example .env
# Edit .env: set POSTGRES_PASSWORD, ADMIN_API_KEY, SECRET_KEY

# 2. Start Ollama and pull required models
ollama serve  # in a separate terminal if not running as a service
ollama pull nomic-embed-text
ollama pull llama3.2

# 3. Build and start all services
docker compose up --build
```

**Ports:**

| Service | Host Port | Notes |
|---|---|---|
| Flask (ragweb) | 5000 | Admin UI + chat |
| .NET API (ragapi) | 5001 | Swagger at `/swagger` |
| PostgreSQL | 5432 | internal container: `ragconstructor-postgres` |
| Ollama | 11434 | External, must be running on host |

### Running Without Docker (Development)

**Backend (.NET):**
```bash
cd RagApi
dotnet restore
dotnet run
# Listens on port 8080 by default; set ASPNETCORE_ENVIRONMENT=Development for Swagger
```

**Frontend (Flask):**
```bash
cd ragweb
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
RAG_API_URL=http://localhost:8080 ADMIN_API_KEY=changeme SECRET_KEY=dev python app.py
# Listens on port 5000
```

---

## Environment Variables

Defined in `.env` (copied from `.env.example`). Never commit `.env`.

| Variable | Used By | Description |
|---|---|---|
| `POSTGRES_PASSWORD` | docker-compose, RagApi | PostgreSQL password |
| `ADMIN_API_KEY` | RagApi, ragweb | Shared admin secret for creating bots |
| `SECRET_KEY` | ragweb | Flask session signing key |

---

## Architecture

```
Browser
  │
  ├── HTTP → Flask (5000)
  │           │  session-protected admin UI
  │           │  public chat page
  │           └── Socket.IO real-time messaging
  │
  └── Flask → HTTP → RagApi (8080)
                        │  REST endpoints
                        ├── PostgreSQL (pgvector)
                        └── Ollama (11434, host-accessible)
```

### RAG Pipeline (per chat message)

1. Flask emits Socket.IO `message` event with `{bot_id, message, client_id}`
2. Flask POSTs to `RagApi /api/bots/{id}/chat`
3. API embeds the query via Ollama (`EmbedAsync`)
4. API performs cosine-distance vector search against `Embeddings` table (pgvector)
5. Top-K chunks retrieved, combined into context
6. Prompt: `SystemPrompt + "\n\nContext:\n" + context + "\n\nQuestion: " + query`
7. LLM generates answer via Ollama (`GenerateAsync`, streaming then collected)
8. Session history appended to `ChatSessions.Messages` (JSONB)
9. Flask emits Socket.IO `response` event back to browser

---

## Database Schema

Managed by `init.sql` (executed once by postgres on first container start).

```sql
Bots          (Id, ProviderId, Name, LlmModel, EmbedModel, SystemPrompt,
               ChunkSize, TopK, BotApiKey, Branding[JSONB])

Documents     (Id, BotId→Bots, FileName, Content)

Embeddings    (Id, DocId→Documents, Content, EmbeddingVector[VECTOR(768)])
              INDEX: IVFFlat cosine, 100 lists

ChatSessions  (Id, BotId→Bots, ClientId, Messages[JSONB])
```

Cascade deletes: Bot→Documents→Embeddings, Bot→ChatSessions.

**EF Core migrations are NOT used.** Schema is static via `init.sql`. If you need a schema change, update both `init.sql` and the corresponding EF Core entity/`AppDbContext.cs`.

---

## API Reference

### Authentication

All requests to protected endpoints must include the header:
```
X-Api-Key: <key>
```

| Scope | Key | Used for |
|---|---|---|
| Admin | `ADMIN_API_KEY` | Creating bots, listing all bots |
| Bot | `Bot.BotApiKey` (per-bot UUID) | Managing a specific bot |
| Public | none | Chat endpoint, models list |

### Endpoints

| Method | Path | Auth | Description |
|---|---|---|---|
| POST | `/api/bots` | Admin | Create a new bot |
| GET | `/api/bots` | Admin | List all bots |
| GET | `/api/bots/{id}` | Bot | Get bot config |
| PUT | `/api/bots/{id}` | Bot | Update bot config |
| DELETE | `/api/bots/{id}` | Bot | Delete bot + all data |
| POST | `/api/bots/{id}/documents` | Bot | Upload + index document |
| GET | `/api/bots/{id}/documents` | Bot | List indexed documents |
| DELETE | `/api/bots/{id}/documents/{docId}` | Bot | Delete document |
| POST | `/api/bots/{id}/chat` | None | RAG query |
| GET | `/api/models` | None | List available Ollama models |

Swagger UI available at `http://localhost:5001/swagger` (Development mode only).

---

## Code Conventions

### .NET (Backend)

- **Minimal API style:** Routes are grouped by resource in `Endpoints/` files (no MVC controllers).
- **DTOs as records:** Immutable C# `record` types for request/response objects (e.g., `CreateBotRequest`).
- **Async methods** throughout; suffix all async methods with `Async`.
- **PascalCase** for classes, methods, properties; camelCase for parameters.
- **Nullable reference types** enabled (`<Nullable>enable</Nullable>`); use `null!` for EF navigation properties.
- **EF Core** for all data access; LINQ for queries. No raw SQL except in `init.sql`.
- **DI container** used for all services; register in `Program.cs`.
- **JSONB columns** stored as `string` in C# models (serialized/deserialized manually via `System.Text.Json`).

### Python / Flask (Frontend)

- **snake_case** for functions, variables, route names.
- **UPPERCASE** for module-level constants (env vars).
- **`@require_admin` decorator** gates all admin routes; public routes need no decorator.
- **Flash messages** (`flash(...)`) for all user-visible success/error feedback.
- **`requests` library** for all HTTP calls to RagApi; always set explicit timeouts (`timeout=10`, `timeout=120` for uploads).
- **Jinja2 template inheritance:** All templates extend `base.html` via `{% extends %}` / `{% block %}`.
- **SocketIO events:** Client → server: `message`. Server → client: `response`.

### JavaScript (chat.js)

- **camelCase** throughout.
- All state is in closure scope inside `initChat(botId)`.
- `clientId` persisted in `sessionStorage` (key: `rag_client_id`).
- Message display via `appendMsg(role, text)` — roles: `"user"`, `"bot"`, `"system"`.
- Never use `innerHTML` with untrusted content; use `textContent`.

### HTML Templates

- Bootstrap 5 utility classes; avoid custom CSS except in `chat.html`.
- Range sliders should display live value via adjacent `<span>` updated with `oninput`.

---

## Adding New Features — Common Patterns

### Add a new API endpoint

1. Create or open the relevant file in `RagApi/Endpoints/`.
2. Add the route inside the `MapGroup` call, following the existing pattern.
3. Define any new DTOs as `record` types at the bottom of the file.
4. If new DB columns are needed: update `init.sql`, the model in `Models/`, and `AppDbContext.cs`.
5. Expose the endpoint in `Program.cs` if a new endpoint file was created.

### Add a new admin UI page

1. Add a route in `ragweb/app.py` decorated with `@require_admin`.
2. Create a template in `ragweb/templates/` extending `base.html`.
3. Use `admin_headers()` or `bot_headers(key)` when calling RagApi.

### Change chunking or embedding behavior

- Chunking logic lives entirely in `RagApi/Services/ChunkingService.cs`.
- Embedding calls go through `RagApi/Services/OllamaService.cs`.
- The vector dimension (768) is hardcoded in `init.sql` and `AppDbContext.cs`; changing it requires dropping and recreating the `Embeddings` table.

---

## Testing

There are **no automated tests** in the current codebase (MVP). When adding tests:

- **Backend:** Use xUnit + `Microsoft.AspNetCore.Mvc.Testing` for integration tests. Place tests in `RagApi.Tests/`.
- **Frontend:** Use pytest + Flask test client. Place tests in `ragweb/tests/`.

---

## Deployment Notes

- The `.env` file is **git-ignored**. Never commit secrets.
- Ollama must run on the **host machine** (not in a container). The compose file uses `host.docker.internal` (Windows/Mac) and `host-gateway` (Linux) to reach it.
- `init.sql` runs only when the postgres **data volume is empty** (first start). To re-run schema changes on an existing volume, drop and recreate the volume: `docker compose down -v && docker compose up --build`.
- The .NET API runs with `ASPNETCORE_ENVIRONMENT=Development` in Docker Compose, which enables Swagger. Change to `Production` to disable it in deployed environments.
- Flask runs `debug=False` by default; set `app.run(debug=True)` only for local development outside Docker.

---

## Key Files Quick Reference

| File | Purpose |
|---|---|
| `RagApi/Program.cs` | App entry point, DI registration, middleware |
| `RagApi/Data/AppDbContext.cs` | EF Core context, table configs |
| `RagApi/Services/OllamaService.cs` | Embed + generate via Ollama |
| `RagApi/Services/ChunkingService.cs` | Text → chunks algorithm |
| `RagApi/Endpoints/ChatEndpoints.cs` | Core RAG pipeline |
| `ragweb/app.py` | All Flask routes + SocketIO events |
| `ragweb/static/chat.js` | Client-side Socket.IO + DOM logic |
| `init.sql` | Authoritative DB schema |
| `docker-compose.yml` | Service orchestration |
| `.env.example` | Env var template |
