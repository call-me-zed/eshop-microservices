# Running the services with Docker Compose

All compose files live in `src/`. Run every command below from that folder:

```bash
cd src
```

`docker compose` automatically merges `docker-compose.yml` with `docker-compose.override.yml`, so no `-f` flags are needed.

## Services

| Service       | Image / build                                  | Container  | Host port → container port          |
|---------------|------------------------------------------------|------------|--------------------------------------|
| `catalogdb`   | `postgres:17`                                  | catalogdb  | `5432 → 5432`                        |
| `basketdb`    | `postgres:17`                                  | basketdb   | `5433 → 5432`                        |
| `catalog.api` | `Services/Catalog/Catalog.API/Dockerfile`      | (generated)| `6000 → 8080` (HTTP), `6060 → 8081` (HTTPS) |

Both databases use `postgres` / `postgres` as user / password. Database names: `catalogdb` and `BasketDb`.

> Basket.API has no Dockerfile or compose entry yet. Only its database (`basketdb`) runs in Docker; run the API itself with `dotnet run` (see below).

## Prerequisites

`catalog.api` mounts the ASP.NET dev certificate from `~/.aspnet/https`, and it expects the password `devcertpass`. Create the certificate once:

```bash
dotnet dev-certs https -ep ~/.aspnet/https/aspnetapp.pfx -p devcertpass
dotnet dev-certs https --trust
```

## Start everything

```bash
# Build images and start all containers in the background
docker compose up -d --build

# Start without rebuilding (after the first build)
docker compose up -d
```

## Start individual services

```bash
# Only the databases (useful when running the APIs from your IDE / dotnet run)
docker compose up -d catalogdb basketdb

# Catalog API + its database (depends_on starts catalogdb automatically)
docker compose up -d --build catalog.api

# Only the basket database
docker compose up -d basketdb
```

## Rebuild after code changes

```bash
docker compose build catalog.api
docker compose up -d catalog.api

# Or in one step, ignoring the build cache
docker compose build --no-cache catalog.api && docker compose up -d catalog.api
```

## Inspect

```bash
docker compose ps                      # container status
docker compose logs -f catalog.api     # follow API logs
docker compose logs -f catalogdb       # follow DB logs
docker compose config                  # print the merged configuration
```

Quick checks once the containers are up:

```bash
curl http://localhost:6000/health
curl http://localhost:6000/products
```

## Connect to the databases

```bash
docker exec -it catalogdb psql -U postgres -d catalogdb
docker exec -it basketdb  psql -U postgres -d BasketDb
```

From the host (e.g. pgAdmin, DBeaver): `localhost:5432` for catalog, `localhost:5433` for basket.

## Stop and clean up

```bash
docker compose stop          # stop containers, keep them
docker compose down          # stop and remove containers + network
docker compose down -v       # also delete volumes (postgres_catalog, postgres_basket) – wipes all data
```

After `down -v`, Catalog re-seeds its sample products on the next start (Development environment only).

## Running the APIs locally instead of in Docker

Start only the databases, then run the APIs with the .NET CLI. The `appsettings.Development.json` connection strings already point at `localhost:5432` / `localhost:5433`.

```bash
docker compose up -d catalogdb basketdb

dotnet run --project Services/Catalog/Catalog.API   # http://localhost:5000
dotnet run --project Services/Basket/Basket.API     # http://localhost:5001
```
