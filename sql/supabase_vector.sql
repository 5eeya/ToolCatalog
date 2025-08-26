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