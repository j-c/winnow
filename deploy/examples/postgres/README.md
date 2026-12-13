# Winnow on PostgreSQL (any node)

Use this variant when Winnow should be able to run on any Swarm node. The default
[`deploy/stack.yml`](../../stack.yml) keeps a SQLite file on a volume, which ties the
service to one node.

## What you provide

- A PostgreSQL server reachable from the Swarm, with an empty database and a user that can
  create tables in it. Winnow creates and updates its own tables at startup.
- A connection string, for example
  `Host=db.example.internal;Database=winnow;Username=winnow;Password=<password>`, stored as the
  `winnow_db_connection` secret. It is never put in the stack file or an environment variable.
- A session key, stored as the `winnow_session_key` secret. Without it each node would have its
  own key ring and a sign-in made on one node would be refused on another.

## Steps

```bash
docker run --rm ghcr.io/j-c/winnow generate-key | docker secret create winnow_session_key -
printf '%s' '<connection string>'    | docker secret create winnow_db_connection -
docker run --rm -it ghcr.io/j-c/winnow hash-password | docker secret create winnow_forms_password_hash -
printf '%s' '<provider api key>'     | docker secret create winnow_llm_main_key -
docker stack deploy -c deploy/examples/postgres/stack.yml winnow
```

`Database:Provider` is `postgres`; see [`docs/configuration.md`](../../../docs/configuration.md)
for every setting.

## Notes

- Back up the database with your usual PostgreSQL tooling. The schema is plain tables with
  `jsonb` columns, so it can be read by any tool.
- Switching an existing SQLite installation to PostgreSQL does not move data; start with an
  empty database.
