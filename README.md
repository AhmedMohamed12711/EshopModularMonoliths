# EShop Modular Monolith

An e-commerce backend built with **.NET 8** using **Modular Monolithic Architecture**, **Domain-Driven Design (DDD)**, **Vertical Slice Architecture**, **CQRS**, and **Event-Driven Asynchronous Messaging**.

---

## Architecture Overview

Each business domain is encapsulated in its own isolated module with a dedicated PostgreSQL schema, while a single ASP.NET Core host (`Api`) composes and runs all modules together.

```mermaid
flowchart LR
    Client["Client / Postman"] --> Api["Bootstrapper: Api (Minimal API + Carter + Keycloak)"]
    Api --> Catalog["Catalog Module (schema: catalog)"]
    Api --> Basket["Basket Module (schema: basket)"]
    Api --> Ordering["Ordering Module (schema: ordering)"]

    Basket -- "Sync Query (MediatR + Catalog.Contarcts)" --> Catalog
    Basket <-- "Cache-Aside" --> Redis[("Redis Cache")]
    Catalog -- "ProductPriceChangedIntegrationEvent" --> RMQ["RabbitMQ (MassTransit)"]
    Basket -- "OutboxProcessor -> BasketCheckoutIntegrationEvent" --> RMQ
    RMQ --> Basket
    RMQ --> Ordering

    Catalog --> PG[("PostgreSQL 17")]
    Basket --> PG
    Ordering --> PG
    Api --> Seq["Seq (Serilog)"]
    Api --> KC["Keycloak (Identity)"]
```

### Key Architectural Patterns
- **Modular Monolith:** Strict module boundaries with separate `DbContext` instances and PostgreSQL schemas (`catalog`, `basket`, `ordering`).
- **Vertical Slice Architecture + CQRS:** Each feature is self-contained with its own Endpoint (Carter), Command/Query, Validator (FluentValidation), and Handler (MediatR).
- **Cross-Cutting Pipeline Behaviors:** Automatic request validation (`ValidationBehavior`), structured logging (`LoggingBehavior`), and centralized exception handling (`CustopmExceptionHandler`).
- **DDD & EF Core Interceptors:** Base `Entity<T>` and `Aggregate<T>` with automatic audit fields (`AuditableEntityInterceptor`) and domain event dispatching (`DispatchDomainEventsInterceptor`).
- **Cache-Aside with Decorator Pattern:** `CachedBasketRepository` decorates `BasketRepository` via Scrutor, backed by Redis (`IDistributedCache`).
- **Transactional Outbox Pattern:** `CheckoutBasket` persists `BasketCheckoutIntegrationEvent` as an `OutboxMessage` inside the same database transaction; `OutboxProcessor` (`BackgroundService`) reliably publishes pending messages to RabbitMQ.
- **Async Integration Events:** Powered by **MassTransit** and **RabbitMQ** for decoupled cross-module communication.

---

## Solution Structure

```text
src/
├── Bootstrapper/
│   └── Api/                        # Host application, DI composition, Keycloak auth, Serilog
├── Modules/
│   ├── Catalog/
│   │   ├── Catalog/                # Product aggregate, CRUD slices, seeding, domain events
│   │   └── Catalog.Contarcts/      # Public DTOs & MediatR contracts exposed to other modules
│   ├── Basket/
│   │   └── Basket/                 # ShoppingCart, Redis caching, Checkout + Outbox pattern
│   └── Ordering/
│       └── Ordering/               # Order aggregate, Value Objects, CRUD & event consumers
├── Shared/
│   ├── Shared/                     # DDD base types, EF interceptors, MediatR behaviors, pagination
│   ├── Shared.Contracts/           # CQRS abstractions (ICommand, IQuery, handlers)
│   └── Shared.Messaging/           # MassTransit extensions & IntegrationEvent contracts
├── docker-compose.yml
├── docker-compose.override.yml
└── EShopModules.postman_collection.json
```

---

## Tech Stack

| Category | Technology |
| :--- | :--- |
| **Framework** | .NET 8, ASP.NET Core Minimal APIs, Carter |
| **Database & ORM** | PostgreSQL 17, Entity Framework Core 8 (Npgsql) |
| **Caching** | Redis (`StackExchangeRedis`), Scrutor |
| **CQRS & Validation** | MediatR, FluentValidation, Mapster |
| **Messaging** | MassTransit, RabbitMQ |
| **Auth** | Keycloak 24 (`Keycloak.AuthServices.Authentication`) |
| **Logging** | Serilog, Seq |
| **Containers** | Docker, Docker Compose |

---

## Getting Started

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### 1. Start Infrastructure Services
From the repository root, start PostgreSQL, Redis, Seq, RabbitMQ, and Keycloak:

```bash
docker compose -f src/docker-compose.yml -f src/docker-compose.override.yml up -d eshopdb distributedcache seq messagebus identity
```

| Service | Port(s) | Description |
| :--- | :--- | :--- |
| **PostgreSQL (`eshopdb`)** | `5432` | Primary database (`EShopDb`) |
| **Redis (`distributedcache`)** | `6379` | Distributed basket cache |
| **RabbitMQ (`messagebus`)** | `5672`, `15672` | AMQP broker & Management UI (`guest` / `guest`) |
| **Keycloak (`identity`)** | `9090` | Identity & JWT provider (`admin` / `admin`) |
| **Seq (`seq`)** | `5341`, `9091` | Structured log viewer |

### 2. Run the API
EF Core migrations for all modules (`Catalog`, `Basket`, `Ordering`) and initial Catalog seed data are applied automatically on startup:

```bash
dotnet run --project src/Bootstrapper/Api/Api.csproj --launch-profile http
```

The API listens on `http://localhost:5000` (or `https://localhost:5050` with `--launch-profile https`).

### 3. Test with Postman
Import [EShopModules.postman_collection.json](src/EShopModules.postman_collection.json) into Postman.

---

## API Endpoints

### Catalog (`/products`)
| Method | Route | Description |
| :--- | :--- | :--- |
| `GET` | `/products?PageIndex=0&PageSize=10` | Get paginated products |
| `GET` | `/products/{id}` | Get product by ID |
| `GET` | `/products/category/{category}` | Get products by category |
| `POST` | `/products` | Create a new product |
| `PUT` | `/products` | Update a product (publishes `ProductPriceChangedIntegrationEvent`) |
| `DELETE` | `/products/{id}` | Delete a product |

### Basket (`/basket`) — *Requires Bearer Token*
| Method | Route | Description |
| :--- | :--- | :--- |
| `GET` | `/basket/{userName}` | Get user's shopping cart |
| `POST` | `/basket` | Create or replace shopping cart |
| `DELETE` | `/basket/{userName}` | Delete shopping cart |
| `POST` | `/basket/{userName}/items` | Add item to shopping cart |
| `DELETE` | `/basket/{userName}/items/{productId}` | Remove item from shopping cart |
| `POST` | `/basket/checkout` | Checkout basket (writes `OutboxMessage` & clears cart) |

### Ordering (`/orders`)
| Method | Route | Description |
| :--- | :--- | :--- |
| `GET` | `/orders?PageIndex=0&PageSize=10` | Get paginated orders |
| `GET` | `/orders/{id}` | Get order by ID |
| `POST` | `/orders` | Create a new order |
| `DELETE` | `/orders/{id}` | Delete an order |

---

## License

This project is licensed under the terms of the [LICENSE](LICENSE) file.
