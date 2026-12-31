# eShop Microservices

An e-commerce backend built as a set of small, independently deployable **.NET 8** microservices. Each service owns its own database, exposes a minimal HTTP API, and runs in Docker.

The project is a work in progress. Two services exist today, **Catalog** and **Basket**, plus a shared **BuildingBlocks** library.

## Architecture

```
                    ┌──────────────────────┐        ┌──────────────┐
  HTTP  ──────────▶ │  Catalog.API  :6000  │ ─────▶ │  catalogdb   │  PostgreSQL (Marten)
                    └──────────────────────┘        └──────────────┘

                    ┌──────────────────────┐        ┌──────────────┐
  HTTP  ──────────▶ │  Basket.API   :6001  │ ─────▶ │  basketdb    │  PostgreSQL (Marten)
                    └──────────┬───────────┘        └──────────────┘
                               │                    ┌──────────────────┐
                               └──────────────────▶ │ distributedcache │  Redis
                                                    └──────────────────┘
```

| Service       | Responsibility                                     | Storage                                   |
|---------------|----------------------------------------------------|-------------------------------------------|
| `Catalog.API` | Product catalog: create, list (paged), get, update, delete | PostgreSQL, used as a document DB via Marten |
| `Basket.API`  | Shopping cart per user: store, get, delete         | PostgreSQL via Marten, with Redis as a read-through cache |
| `BuildingBlocks` | Shared library: CQRS interfaces, MediatR pipeline behaviors, exception types and handler | — |

### Design patterns

- **Vertical slice architecture**: each feature lives in its own folder (for example `Products/CreateProduct/`) holding its endpoint, command or query, validator and handler.
- **CQRS with MediatR**: `ICommand` / `IQuery` and their handlers are defined in `BuildingBlocks/CQRS`.
- **Pipeline behaviors**: `LoggingBehaviors` logs every request and flags slow ones; `ValidationBehavior` runs FluentValidation validators before each command.
- **Minimal APIs with Carter**: each endpoint is an `ICarterModule`.
- **Decorator pattern** (Basket): `CachedBasketRepository` wraps `BasketRepository` through Scrutor's `Decorate`, adding Redis caching without changing the core repository.
- **Centralized error handling**: `CustomExceptionHandler` turns exceptions into RFC 7807 `ProblemDetails` responses.
- **Health checks**: every service exposes `GET /health` (PostgreSQL, plus Redis for Basket).

## Tech stack

| Area          | Technology |
|---------------|------------|
| Runtime       | .NET 8 / ASP.NET Core |
| HTTP          | Carter (minimal APIs) |
| Mediator      | MediatR 12 |
| Validation    | FluentValidation |
| Mapping       | Mapster |
| Persistence   | Marten on PostgreSQL 17 |
| Caching       | Redis (`Microsoft.Extensions.Caching.StackExchangeRedis`) |
| Health checks | AspNetCore.HealthChecks (NpgSql, Redis, UI client) |
| Containers    | Docker, Docker Compose |

## Repository layout

```
.
├── docs/
│   ├── api.md                  # Endpoint reference with curl examples
│   └── docker-compose.md       # Detailed Docker Compose guide
└── src/
    ├── BuildingBlocks/
    │   └── BuildingBlocks/     # Shared CQRS, behaviors, exceptions
    ├── Services/
    │   ├── Catalog/Catalog.API/
    │   └── Basket/Basket.API/
    ├── docker-compose.yml
    └── docker-compose.override.yml
```

## Getting started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker](https://www.docker.com/) with Docker Compose

The API containers serve HTTPS with the ASP.NET dev certificate mounted from `~/.aspnet/https`, protected by the password `devcertpass`. Create it once:

```bash
dotnet dev-certs https -ep ~/.aspnet/https/aspnetapp.pfx -p devcertpass
dotnet dev-certs https --trust
```

### Option 1: run everything in Docker

```bash
cd src
docker compose up -d --build
```

| Container          | URL / port |
|--------------------|------------|
| `catalog.api`      | http://localhost:6000, https://localhost:6060 |
| `basket.api`       | http://localhost:6001, https://localhost:6061 |
| `catalogdb`        | `localhost:5432` (postgres / postgres) |
| `basketdb`         | `localhost:5433` (postgres / postgres) |
| `distributedcache` | `localhost:6379` |

### Option 2: run the APIs with `dotnet run`

Start only the infrastructure in Docker, then run the services from the CLI or your IDE. The `appsettings.Development.json` files already point at the local ports.

```bash
cd src
docker compose up -d catalogdb basketdb distributedcache

dotnet run --project Services/Catalog/Catalog.API   # http://localhost:5000
dotnet run --project Services/Basket/Basket.API     # http://localhost:5001
```

In the Development environment, Catalog seeds sample products into an empty database on startup.

### Quick check

```bash
curl http://localhost:6000/health
curl http://localhost:6000/products
curl http://localhost:6001/health
```

## API overview

### Catalog API

| Method   | Route | Description |
|----------|-------|-------------|
| `GET`    | `/products?pageNumber=1&pageSize=10` | List products (paged) |
| `GET`    | `/products/{id}` | Get a product by id |
| `POST`   | `/products` | Create a product |
| `PUT`    | `/products/{id}` | Update a product |
| `DELETE` | `/products/{id}` | Delete a product |
| `GET`    | `/health` | Health check |

### Basket API

| Method   | Route | Description |
|----------|-------|-------------|
| `GET`    | `/basket/{username}` | Get a user's shopping cart |
| `POST`   | `/basket` | Create or replace a user's shopping cart |
| `DELETE` | `/basket/{username}` | Delete a user's shopping cart |
| `GET`    | `/health` | Health check |

Request and response bodies, validation rules and error formats are in [docs/api.md](docs/api.md).

## Further documentation

- [API reference](docs/api.md)
- [Docker Compose guide](docs/docker-compose.md)
