# eShop Microservices

An e-commerce backend built as a set of small, independently deployable **.NET 8** microservices. Each service owns its own database, exposes a minimal HTTP API, and runs in Docker.

The project is a work in progress. Today it has three services, **Catalog**, **Basket** and **Discount** (gRPC), behind a **YARP API gateway**, plus a shared **BuildingBlocks** library. All services send their logs to **Seq**.

## Architecture

```
                                        ┌──────────────────────┐        ┌──────────────┐
                                  ┌───▶ │  Catalog.API  :6000  │ ─────▶ │  catalogdb   │  PostgreSQL (Marten)
                                  │     └──────────────────────┘        └──────────────┘
          ┌──────────────────┐    │
  HTTP ─▶ │  YarpApiGateway  │ ───┤     ┌──────────────────────┐        ┌──────────────┐
          │      :6004       │    └───▶ │  Basket.API   :6001  │ ─────▶ │  basketdb    │  PostgreSQL (Marten)
          └──────────────────┘          └──────────┬───────────┘        └──────────────┘
                                                   │ ──────────────────▶ distributedcache   Redis
                                                   │ gRPC
                                        ┌──────────▼───────────┐        ┌──────────────┐
                                        │ Discount.Grpc :6002  │ ─────▶ │  discountdb  │  SQLite (EF Core)
                                        └──────────────────────┘        └──────────────┘

  All services ──(Serilog)──▶ Seq :5341   (centralized logs, correlated by TraceId)
```

| Service       | Responsibility                                     | Storage                                   |
|---------------|----------------------------------------------------|-------------------------------------------|
| `Catalog.API` | Product catalog: create, list (paged), get, update, delete | PostgreSQL, used as a document DB via Marten |
| `Basket.API`  | Shopping cart per user: store, get, delete         | PostgreSQL via Marten, with Redis as a read-through cache |
| `Discount.Grpc` | Discount coupons per product name, served over gRPC (internal only) | SQLite via EF Core, created and seeded on startup |
| `YarpApiGateway` | Single entry point: routes `/catalog-service/**` and `/basket-service/**` to the APIs | — |
| `BuildingBlocks` | Shared library: CQRS interfaces, MediatR pipeline behaviors, exception types and handler, Serilog setup | — |

### Design patterns

- **Vertical slice architecture**: each feature lives in its own folder (for example `Products/CreateProduct/`) holding its endpoint, command or query, validator and handler.
- **CQRS with MediatR**: `ICommand` / `IQuery` and their handlers are defined in `BuildingBlocks/CQRS`.
- **Pipeline behaviors**: `LoggingBehaviors` logs every request and flags slow ones; `ValidationBehavior` runs FluentValidation validators before each command.
- **Minimal APIs with Carter**: each endpoint is an `ICarterModule`.
- **Decorator pattern** (Basket): `CachedBasketRepository` wraps `BasketRepository` through Scrutor's `Decorate`, adding Redis caching without changing the core repository.
- **Centralized error handling**: `CustomExceptionHandler` turns exceptions into RFC 7807 `ProblemDetails` responses.
- **Synchronous inter-service communication with gRPC**: when a cart is stored, Basket calls `Discount.Grpc` (`GetDiscount`) for each item and deducts the coupon. Both sides share one `discount.proto`; Basket links it as a client. If Discount is down, Basket stores the cart at full price and logs a warning.
- **API gateway**: `YarpApiGateway` uses YARP with routes defined in `appsettings.json`. It strips the service prefix (`/catalog-service/products` → `/products`).
- **Centralized logging**: `builder.AddCentralizedLogging()` from `BuildingBlocks/Logging` replaces the default providers with Serilog and writes to the console and to Seq. Every event carries an `Application` property, and the W3C trace context flows through YARP and gRPC calls, so one `TraceId` shows a request's path across gateway → Basket → Discount.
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
| gRPC          | Grpc.AspNetCore (server, client factory, reflection) |
| Discount DB   | SQLite via EF Core 8 |
| API gateway   | YARP (`Yarp.ReverseProxy`) |
| Logging       | Serilog, Seq |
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
    │   └── BuildingBlocks/     # Shared CQRS, behaviors, exceptions, logging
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
| `yarpapigateway`   | http://localhost:6004, https://localhost:6064 |
| `catalog.api`      | http://localhost:6000, https://localhost:6060 |
| `basket.api`       | http://localhost:6001, https://localhost:6061 |
| `discount.grpc`    | `localhost:6002` (gRPC, plaintext HTTP/2), `localhost:6062` (TLS) |
| `seq`              | http://localhost:5341 (log UI) |
| `catalogdb`        | `localhost:5432` (postgres / postgres) |
| `basketdb`         | `localhost:5433` (postgres / postgres) |
| `distributedcache` | `localhost:6379` |

### Option 2: run the APIs with `dotnet run`

Start only the infrastructure in Docker, then run the services from the CLI or your IDE. The `appsettings.Development.json` files already point at the local ports.

```bash
cd src
docker compose up -d catalogdb basketdb distributedcache seq

dotnet run --project Services/Catalog/Catalog.API      # http://localhost:5000
dotnet run --project Services/Basket/Basket.API        # http://localhost:5001
dotnet run --project Services/Discount/Discount.Grpc   # localhost:5002 (gRPC)
dotnet run --project ApiGateways/YarpApiGateway        # http://localhost:5004
```

In the Development environment, Catalog seeds sample products into an empty database on startup. Discount creates `discountdb.sqlite` with two coupons (`IPhone X` −150, `Samsung 10` −100) on first start.

### Quick check

```bash
curl http://localhost:6004/health                          # gateway
curl http://localhost:6004/catalog-service/products        # Catalog through the gateway
curl http://localhost:6004/basket-service/health           # Basket through the gateway
```

Store a basket and read it back: the prices come back with the discounts applied over gRPC.

```bash
curl -X POST http://localhost:6004/basket-service/basket -H "Content-Type: application/json" \
  -d '{"shoppingCart":{"username":"swn","items":[{"quantity":1,"productId":"5334c996-8457-4cf0-815c-ed2b77c4ff61","color":"Red","price":950,"productName":"IPhone X"}]}}'
curl http://localhost:6004/basket-service/basket/swn       # price: 800
```

### Viewing logs

Open http://localhost:5341. Useful filters:

- `Application = 'Basket.API'` shows one service.
- `@Level = 'Warning'` shows warnings and errors.
- Click a `TraceId` on any event and choose *Find* to see the whole request across the gateway, Basket and Discount.

Change log levels per service in its `appsettings*.json` under `Serilog:MinimumLevel`, and the Seq address under `Seq:ServerUrl`.

## API overview

The routes below are the services' own. Through the gateway, prefix Catalog routes with `/catalog-service` and Basket routes with `/basket-service`.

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
| `POST`   | `/basket` | Create or replace a user's shopping cart (discounts applied through gRPC) |
| `DELETE` | `/basket/{username}` | Delete a user's shopping cart |
| `GET`    | `/health` | Health check |

### Discount gRPC (internal)

`discount.DiscountProtoService`: `GetDiscount`, `CreateDiscount`, `UpdateDiscount`, `DeleteDiscount`. See [`discount.proto`](src/Services/Discount/Discount.Grpc/Protos/discount.proto).

Request and response bodies, validation rules, error formats and `grpcurl` examples are in [docs/api.md](docs/api.md).

## Further documentation

- [API reference](docs/api.md)
- [Docker Compose guide](docs/docker-compose.md)
