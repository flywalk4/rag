-- Enable pgvector extension
CREATE EXTENSION IF NOT EXISTS vector;

-- Bot configurations
CREATE TABLE IF NOT EXISTS "Bots" (
    "Id"           UUID PRIMARY KEY,
    "ProviderId"   UUID NOT NULL,
    "Name"         VARCHAR(255) NOT NULL,
    "LlmModel"     VARCHAR(100) NOT NULL DEFAULT 'llama3.2',
    "EmbedModel"   VARCHAR(100) NOT NULL DEFAULT 'nomic-embed-text',
    "SystemPrompt" TEXT NOT NULL DEFAULT 'You are a helpful assistant.',
    "ChunkSize"    INT NOT NULL DEFAULT 512,
    "TopK"         INT NOT NULL DEFAULT 5,
    "BotApiKey"    VARCHAR(100) NOT NULL,
    "Branding"     JSONB
);

-- Documents per bot
CREATE TABLE IF NOT EXISTS "Documents" (
    "Id"       UUID PRIMARY KEY,
    "BotId"    UUID NOT NULL REFERENCES "Bots"("Id") ON DELETE CASCADE,
    "FileName" VARCHAR(255) NOT NULL,
    "Content"  TEXT NOT NULL
);

-- Vector embeddings
-- nomic-embed-text produces 768-dimensional vectors
CREATE TABLE IF NOT EXISTS "Embeddings" (
    "Id"              UUID PRIMARY KEY,
    "DocId"           UUID NOT NULL REFERENCES "Documents"("Id") ON DELETE CASCADE,
    "Content"         TEXT NOT NULL,
    "EmbeddingVector" VECTOR(768)
);

-- Chat history
CREATE TABLE IF NOT EXISTS "ChatSessions" (
    "Id"       UUID PRIMARY KEY,
    "BotId"    UUID NOT NULL REFERENCES "Bots"("Id") ON DELETE CASCADE,
    "ClientId" UUID NOT NULL,
    "Messages" JSONB NOT NULL DEFAULT '[]'
);

-- IVFFlat index for fast cosine similarity search
-- (requires at least ~1000 rows to be effective; safe to create now)
CREATE INDEX IF NOT EXISTS idx_embeddings_vector
    ON "Embeddings" USING ivfflat ("EmbeddingVector" vector_cosine_ops)
    WITH (lists = 100);
