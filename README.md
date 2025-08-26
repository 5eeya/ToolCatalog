# BhaRagMcp (C#) — RAG + MCP for BHA Equipment XML

This project is a modular Retrieval-Augmented Generation (RAG) system with an MCP (Model Context Protocol) server. It parses BHA equipment XML files, vectorizes structured equipment text, stores embeddings in a vector database (Supabase Vector via PostgREST), and exposes an MCP tool `search_bha_equipment` for LLMs to query equipment properties.

## Modules
- `XmlParser`: Parse equipment XML and produce structured text.
- `EmbeddingService`: Pluggable embedding providers (OpenAI Embeddings by default).
- `VectorDbService`: Supabase Vector (PostgREST RPC) implementation for upsert and vector similarity search.
- `McpServer`: Hosts the MCP server and background indexer (file watcher).

## Requirements
- .NET 8 SDK (LTS)
- Supabase project with `pgvector`
- API key for embeddings (OpenAI or your local provider)

### Install .NET (macOS)
- Homebrew: `brew install --cask dotnet-sdk`
- Or official script: `curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 8.0`

Verify: `dotnet --info`

## Supabase Setup
1. Enable `pgvector` extension in your Postgres (Supabase usually has it enabled in newer projects).
2. Create the table and RPC function:

```sql
-- File: sql/supabase_vector.sql
create extension if not exists vector;

create table if not exists public.equipment_vectors (
  id text primary key,
  equipment_name text not null,
  content text not null,
  embedding vector(3072) not null,
  metadata jsonb,
  source_path text,
  created_at timestamptz default now(),
  updated_at timestamptz default now()
);

create index if not exists equipment_vectors_embedding_idx on public.equipment_vectors using ivfflat (embedding vector_cosine_ops) with (lists = 100);
create index if not exists equipment_vectors_name_idx on public.equipment_vectors (equipment_name);

-- Optional trigger to auto-update updated_at
create or replace function public.set_updated_at()
returns trigger as $$
begin
  new.updated_at = now();
  return new;
end;
$$ language plpgsql;

drop trigger if exists set_updated_at_trg on public.equipment_vectors;
create trigger set_updated_at_trg before update on public.equipment_vectors
for each row execute function public.set_updated_at();

-- RPC: top-k similarity using cosine distance
create or replace function public.match_equipment(
  query_embedding vector(3072),
  match_count int default 5,
  match_threshold float default 0.0
)
returns table (
  id text,
  equipment_name text,
  content text,
  metadata jsonb,
  source_path text,
  similarity float
) language sql stable as $$
  select ev.id,
         ev.equipment_name,
         ev.content,
         ev.metadata,
         ev.source_path,
         1 - (ev.embedding <=> query_embedding) as similarity
  from public.equipment_vectors ev
  where 1 - (ev.embedding <=> query_embedding) >= match_threshold
  order by ev.embedding <=> query_embedding
  limit match_count;
$$;
```

3. Grant PostgREST access to the table and RPC (RLS policies as desired). For server-side operations, prefer using a service role key.

## Configuration
All runtime settings live in `src/McpServer/appsettings.json` and can be overridden by environment variables.

Defaults are now set for DeepSeek embeddings. For DeepSeek, you need:
- `Embedding__Provider`: `deepseek`
- `Embedding__ApiKey`: your DeepSeek API key
- `Embedding__Endpoint`: `https://api.deepseek.com/v1/embeddings`
- `Embedding__Model`: `deepseek-embedding`

```json
{
  "DataDirectory": "data/xml-samples",
  "Embedding": {
    "Provider": "deepseek",
    "ApiKey": "${DEEPSEEK_API_KEY}",
    "Endpoint": "https://api.deepseek.com/v1/embeddings",
    "Model": "deepseek-embedding"
  },
  "Supabase": {
    "BaseUrl": "https://YOUR-PROJECT.supabase.co",
    "ApiKey": "${SUPABASE_SERVICE_ROLE_KEY}",
    "Table": "equipment_vectors",
    "RpcMatchName": "match_equipment",
    "EmbeddingDimensions": 3072,
    "Schema": "public"
  },
  "Indexing": {
    "Watch": true,
    "DebounceMs": 500
  }
}
```

Environment variable overrides (examples):
- `Embedding__Provider=deepseek`
- `Embedding__ApiKey=sk-deepseek...`
- `Embedding__Endpoint=https://api.deepseek.com/v1/embeddings`
- `Embedding__Model=deepseek-embedding`
- `Supabase__BaseUrl=https://YOUR-PROJECT.supabase.co`
- `Supabase__ApiKey=eyJ...`

## Build & Run
```bash
# one-off inline envs
Embedding__Provider=deepseek \
Embedding__ApiKey='sk-your_deepseek_key' \
Embedding__Endpoint='https://api.deepseek.com/v1/embeddings' \
Embedding__Model='deepseek-embedding' \
Supabase__BaseUrl='https://YOUR-PROJECT.supabase.co' \
Supabase__ApiKey='eyJ...' \
dotnet run --project src/McpServer
```

Or export once per shell:
```bash
export Embedding__Provider=deepseek
export Embedding__ApiKey='sk-your_deepseek_key'
export Embedding__Endpoint='https://api.deepseek.com/v1/embeddings'
export Embedding__Model='deepseek-embedding'
export Supabase__BaseUrl='https://YOUR-PROJECT.supabase.co'
export Supabase__ApiKey='eyJ...'

dotnet run --project src/McpServer
```

## Cursor MCP configuration
Add `.cursor/mcp.json`:

```json
{
  "mcpServers": {
    "bha-rag-mcp": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "${workspaceFolder}/src/McpServer/McpServer.csproj"
      ],
      "env": {
        "Embedding__ApiKey": "YOUR_OPENAI_KEY",
        "Supabase__BaseUrl": "https://YOUR-PROJECT.supabase.co",
        "Supabase__ApiKey": "YOUR_SUPABASE_SERVICE_ROLE_KEY"
      }
    }
  }
}
```

## XML Format
Each XML file contains one or more `<equipment>` nodes with a `name` attribute and one or more `<property>` children. Supported shapes:

```xml
<root>
  <equipment name="Rotary Steerable Tool">
    <property name="Max Torque">500 Nm</property>
    <property name="Diameter">8.5 inches</property>
    <property name="Max Temperature">150°C</property>
  </equipment>
</root>
```

The parser also tolerates: `<property><name>Max Torque</name><value>500 Nm</value></property>` and `<property key="Max Torque" unit="Nm">500</property>`.

## MCP Tool: search_bha_equipment
- Input: natural language query (e.g., "What is the Max Torque of Rotary Steerable Tool?") and `top_k` (optional)
- Behavior: embeds query, performs vector similarity search, returns the most relevant equipment snippets
- Output: concatenated structured equipment texts with source paths and similarity scores

### Test goals
- Build index from multiple XMLs under `data/xml-samples/`
- Query: "What is the Max Torque of Rotary Steerable Tool?" → Returns the correct properties
- Adding a new XML triggers re-index and subsequent queries reflect new data

## Swap Providers
- Embeddings: implement and register your own `IEmbeddingService`
- Vector DB: implement `IVectorDbService` for Pinecone, Qdrant, etc.
- Data formats: replace `XmlParser` with JSON/CSV parsers that return the same structured text

## Notes
- This repo currently uses `mcpdotnet` (NuGet) to implement an MCP server via stdio. You can later migrate to the official `ModelContextProtocol` C# SDK by changing attributes/tool registration; the surrounding services and module boundaries are unchanged.
- For Supabase, prefer a service-role key for server-side upsert/search. 