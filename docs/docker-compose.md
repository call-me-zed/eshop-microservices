# Running the services with Docker Compose

All compose files live in `src/`. Run every command below from that folder:

```bash
cd src
```

`docker compose` automatically merges `docker-compose.yml` with `docker-compose.override.yml`, so no `-f` flags are needed.

## Services

| Service            | Image / build                                   | Container        | Host port → container port |
|--------------------|-------------------------------------------------|------------------|----------------------------|
| `catalogdb`        | `postgres:17`                                   | catalogdb        | `5432 → 5432` |
| `basketdb`         | `postgres:17`                                   | basketdb         | `5433 → 5432` |
| `distributedcache` | `redis:8.10`                                    | distributedcache | `6379 → 6379` |
| `seq`              | `datalust/seq:2025.2`                           | seq              | `5341 → 80` (UI and log ingestion) |
| `catalog.api`      | `Services/Catalog/Catalog.API/Dockerfile`       | (generated)      | `6000 → 8080` (HTTP), `6060 → 8081` (HTTPS) |
| `basket.api`       | `Services/Basket/Basket.API/Dockerfile`         | (generated)      | `6001 → 8080` (HTTP), `6061 → 8081` (HTTPS) |
| `discount.grpc`    | `Services/Discount/Discount.Grpc/Dockerfile`    | (generated)      | `6002 → 8080` (gRPC h2c), `6062 → 8081` (gRPC TLS) |
| `yarpapigateway`   | `ApiGateways/YarpApiGateway/Dockerfile`         | (generated)      | `6004 → 8080` (HTTP), `6064 → 8081` (HTTPS) |

Both databases use `postgres` / `postgres` as user / password. Database names: `catalogdb` and `BasketDb`.

Discount keeps its SQLite file in the `discount_data` volume (`/home/app/data/discountdb.sqlite`). Seq runs without authentication (`SEQ_FIRSTRUN_NOAUTHENTICATION=true`), which is only suitable for local development; its data lives in the `seq_data` volume.

### How the containers talk to each other

| From → to | Address (compose network) | Setting |
|-----------|---------------------------|---------|
| gateway → Catalog | `http://catalog.api:8080` | `ReverseProxy__Clusters__catalog-cluster__Destinations__destination1__Address` |
| gateway → Basket  | `http://basket.api:8080`  | `ReverseProxy__Clusters__basket-cluster__Destinations__destination1__Address` |
| Basket → Discount (gRPC) | `http://discount.grpc:8080` (plaintext HTTP/2) | `GrpcSettings__DiscountUrl` |
| every service → Seq | `http://seq:5341` | `Seq__ServerUrl` |

## Prerequisites

The API containers mount the ASP.NET dev certificate from `~/.aspnet/https`, and it expects the password `devcertpass`. Create the certificate once:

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
# Only the infrastructure (useful when running the APIs from your IDE / dotnet run)
docker compose up -d catalogdb basketdb distributedcache seq

# Catalog API + its database (depends_on starts catalogdb automatically)
docker compose up -d --build catalog.api

# Gateway (starts Catalog, Basket, Discount and their dependencies too)
docker compose up -d --build yarpapigateway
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
open http://localhost:5341             # all services' logs in Seq
docker compose config                  # print the merged configuration
```

Quick checks once the containers are up:

```bash
curl http://localhost:6004/health                     # gateway
curl http://localhost:6004/catalog-service/products   # Catalog through the gateway
curl http://localhost:6004/basket-service/health      # Basket through the gateway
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
docker compose down -v       # also delete volumes (postgres_catalog, postgres_basket, discount_data, seq_data) – wipes all data
```

After `down -v`, Catalog re-seeds its sample products on the next start (Development environment only), and Discount recreates its seed coupons.

## Running the APIs locally instead of in Docker

Start only the infrastructure, then run the services with the .NET CLI. The `appsettings*.json` files already point at the local ports.

```bash
docker compose up -d catalogdb basketdb distributedcache seq

dotnet run --project Services/Catalog/Catalog.API      # http://localhost:5000
dotnet run --project Services/Basket/Basket.API        # http://localhost:5001
dotnet run --project Services/Discount/Discount.Grpc   # localhost:5002 (gRPC)
dotnet run --project ApiGateways/YarpApiGateway        # http://localhost:5004
```
