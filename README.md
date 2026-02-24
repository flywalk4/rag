# RAG Bot Constructor

Платформа для создания и управления RAG-ботами (Retrieval-Augmented Generation) без написания кода. Провайдер загружает документы, настраивает бота через веб-интерфейс — клиенты получают чат-бота, который отвечает на вопросы на основе загруженных материалов.

---

## Стек технологий

| Компонент | Технология |
|---|---|
| Backend API | .NET 8 Minimal API + Entity Framework Core |
| Frontend | Flask 3 + Flask-SocketIO (Python) |
| База данных | PostgreSQL 16 + pgvector |
| LLM / Embeddings | Ollama (локально) |
| Контейнеризация | Docker Compose |

---

## Архитектура

```
┌─────────────────┐        ┌──────────────────────┐
│   Flask (5000)  │──HTTP──▶  .NET API (5001/8080) │
│  Admin UI       │        │  RAG Pipeline         │
│  Chat UI        │        │  EF Core + pgvector   │
└────────┬────────┘        └──────────┬────────────┘
         │ WebSocket                  │ HTTP
         │ (SocketIO)                 ▼
         │                  ┌──────────────────┐
         │                  │  Ollama (11434)  │
         │                  │  nomic-embed-text│
         │                  │  llama3.2        │
         │                  └──────────────────┘
         │                           │
         │                  ┌──────────────────┐
         └──────────────────│  PostgreSQL (5432)│
                            │  + pgvector       │
                            └──────────────────┘
```

**Поток данных:**
1. Провайдер загружает документы → .NET разбивает на чанки → Ollama строит эмбеддинги → сохраняются в pgvector
2. Клиент задаёт вопрос → Flask передаёт в .NET → эмбеддинг запроса → поиск похожих чанков → формируется промпт → Ollama генерирует ответ → ответ возвращается через WebSocket

---

## Функционал

### Для провайдера (Admin UI)

- **Создание ботов** — задать название, системный промпт, выбрать модели из доступных в Ollama
- **Настройка параметров** — размер чанка (128–2048), количество retrieved-документов TopK (1–20)
- **Загрузка документов** — загрузка `.txt` и `.md` файлов с автоматической индексацией
- **Управление документами** — просмотр и удаление загруженных файлов (вместе с эмбеддингами)
- **Редактирование конфигурации** — изменение любых параметров бота в любой момент

### Для клиента (Chat UI)

- **Реальный чат** — WebSocket-соединение через SocketIO, ответы без перезагрузки страницы
- **История сессии** — `clientId` сохраняется в `sessionStorage`, история переписки хранится в БД
- **Индикатор обработки** — анимация «Thinking…» пока идёт запрос к LLM

### Backend API (.NET)

| Метод | Endpoint | Описание | Авторизация |
|---|---|---|---|
| `POST` | `/api/bots` | Создать бота | Admin key |
| `GET` | `/api/bots` | Список всех ботов | Admin key |
| `GET` | `/api/bots/{id}` | Получить конфиг бота | Bot key |
| `PUT` | `/api/bots/{id}` | Обновить конфиг | Bot key |
| `DELETE` | `/api/bots/{id}` | Удалить бота | Bot key |
| `POST` | `/api/bots/{id}/documents` | Загрузить и индексировать файл | Bot key |
| `GET` | `/api/bots/{id}/documents` | Список документов | Bot key |
| `DELETE` | `/api/bots/{id}/documents/{docId}` | Удалить документ | Bot key |
| `POST` | `/api/bots/{id}/chat` | RAG-запрос | Без авторизации |
| `GET` | `/api/models` | Список моделей Ollama | Без авторизации |

Swagger UI доступен по адресу `http://localhost:5001/swagger` (в режиме Development).

---

## Требования

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Windows / Mac / Linux)
- [Ollama](https://ollama.com/) — установлен и запущен локально
- Git

> На Windows Ollama запускается как нативный процесс, Docker-контейнеры обращаются к нему через `host.docker.internal`.

---

## Запуск

### 1. Клонировать репозиторий

```bash
git clone https://github.com/flywalk4/rag.git
cd rag
```

### 2. Настроить переменные окружения

```bash
cp .env.example .env
```

Отредактировать `.env`:

```env
POSTGRES_PASSWORD=yourpassword     # пароль к PostgreSQL
ADMIN_API_KEY=your-secret-key      # ключ для создания ботов
SECRET_KEY=your-flask-secret       # секрет Flask-сессий
```

### 3. Убедиться, что Ollama запущен

```bash
ollama serve
```

На Windows Ollama должен слушать на всех интерфейсах:

```powershell
$env:OLLAMA_HOST = "0.0.0.0"
ollama serve
```

### 4. Скачать модели

```bash
ollama pull nomic-embed-text   # модель эмбеддингов (768-мерные векторы)
ollama pull llama3.2           # модель генерации
```

### 5. Запустить через Docker Compose

```bash
docker compose up --build
```

Первый запуск займёт несколько минут (сборка .NET и Python образов, инициализация БД).

### 6. Открыть в браузере

| Сервис | URL |
|---|---|
| Панель провайдера | http://localhost:5000 |
| Swagger API | http://localhost:5001/swagger |
| PostgreSQL | localhost:5432 |

---

## Использование

### Создать бота

1. Открыть http://localhost:5000
2. Войти с `ADMIN_API_KEY` из `.env`
3. Нажать **+ New Bot**, заполнить форму:
   - Название бота
   - Системный промпт (инструкция для LLM)
   - Модели (LLM и embed — из списка доступных в Ollama)
   - Размер чанка и TopK
4. После создания будет показан **Bot API Key** — сохранить его

### Загрузить документы

1. Перейти в управление ботом → **Upload Document**
2. Выбрать `.txt` или `.md` файл
3. После загрузки система автоматически:
   - Разбивает текст на чанки (по абзацам, затем по предложениям)
   - Строит эмбеддинг каждого чанка через Ollama
   - Сохраняет векторы в pgvector

### Запустить чат

Клиентская ссылка: `http://localhost:5000/chat/<bot_id>`

Bot ID отображается на странице управления ботом.

---

## Структура проекта

```
.
├── docker-compose.yml          # Оркестрация сервисов
├── init.sql                    # Схема БД + pgvector расширение
├── .env.example                # Пример переменных окружения
│
├── RagApi/                     # Backend (.NET 8)
│   ├── RagApi.csproj
│   ├── Program.cs              # DI-контейнер, middleware, роутинг
│   ├── Dockerfile
│   ├── Data/
│   │   └── AppDbContext.cs     # EF Core контекст + конфиг vector(768)
│   ├── Models/                 # Bot, Document, Embedding, ChatSession
│   ├── Services/
│   │   ├── OllamaService.cs    # Embed / Generate / ListModels
│   │   └── ChunkingService.cs  # Разбивка текста на чанки
│   └── Endpoints/
│       ├── BotEndpoints.cs     # CRUD ботов
│       ├── DocumentEndpoints.cs# Загрузка и индексация файлов
│       └── ChatEndpoints.cs    # RAG-запрос + /api/models
│
└── ragweb/                     # Frontend (Flask + SocketIO)
    ├── app.py                  # Маршруты + SocketIO обработчик
    ├── requirements.txt
    ├── Dockerfile
    ├── templates/
    │   ├── base.html           # Bootstrap 5 layout
    │   ├── login.html          # Авторизация провайдера
    │   ├── admin_index.html    # Список ботов
    │   ├── admin_create.html   # Создание бота
    │   ├── admin_bot.html      # Управление ботом и документами
    │   └── chat.html           # Клиентский чат
    └── static/
        └── chat.js             # SocketIO клиент, управление сессией
```

---

## База данных

| Таблица | Назначение |
|---|---|
| `Bots` | Конфигурации ботов, API-ключи |
| `Documents` | Загруженные файлы (полный текст) |
| `Embeddings` | Чанки + векторы `vector(768)` |
| `ChatSessions` | История переписки (JSONB) |

Индекс: `IVFFlat` на колонке `Embeddings.EmbeddingVector` с косинусной метрикой для быстрого ANN-поиска.

---

## Авторизация

| Действие | Ключ |
|---|---|
| Создать / просмотреть все боты | `ADMIN_API_KEY` (заголовок `X-Api-Key`) |
| Управлять конкретным ботом | `BotApiKey` (выдаётся при создании бота) |
| Клиентский чат | Без авторизации (только `bot_id`) |
