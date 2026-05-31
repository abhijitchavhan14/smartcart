# 🛒 SmartCart — E-Commerce Microservices Platform

![.NET](https://img.shields.io/badge/.NET_Core-8.0-512BD4?style=for-the-badge&logo=dotnet)
![React](https://img.shields.io/badge/React-18-61DAFB?style=for-the-badge&logo=react)
![Redis](https://img.shields.io/badge/Redis-7-DC382D?style=for-the-badge&logo=redis)
![SQL Server](https://img.shields.io/badge/SQL_Server-2022-CC2927?style=for-the-badge&logo=microsoftsqlserver)
![Docker](https://img.shields.io/badge/Docker-27-2496ED?style=for-the-badge&logo=docker)
![RabbitMQ](https://img.shields.io/badge/RabbitMQ-3-FF6600?style=for-the-badge&logo=rabbitmq)

A **production-grade e-commerce backend** built with .NET Core 8 microservices architecture, event-driven design, and clean code principles. Designed to demonstrate enterprise-level backend engineering patterns used in high-throughput financial and product systems.

---

## 📐 Architecture

```
┌─────────────────────────────────────────────────────────┐
│               React + Tailwind (Port 3000)              │
└─────────────────────────┬───────────────────────────────┘
                          │
┌─────────────────────────▼───────────────────────────────┐
│           API Gateway — Ocelot (Port 5000)              │
│     JWT Validation · Rate Limiting · Load Balancing     │
└──┬──────────┬──────────┬──────────┬────────────┬────────┘
   │          │          │          │            │
┌──▼──┐  ┌───▼───┐  ┌───▼───┐  ┌──▼──────┐ ┌──▼──────────┐
│User │  │Product│  │ Order │  │Payment  │ │Notification │
│5001 │  │ 5002  │  │ 5003  │  │  5004   │ │    5005     │
└──┬──┘  └───┬───┘  └───┬───┘  └──┬──────┘ └──┬──────────┘
   │         │          │          │            │
┌──▼─────────▼──┐  ┌────▼──────────▼────────────▼──────────┐
│  SQL Server   │  │           RabbitMQ Events              │
│  (per service)│  │  OrderPlaced · PaymentSucceeded · etc  │
└───────────────┘  └────────────────────────────────────────┘
         │
┌────────▼────────┐
│  Redis Cache    │
│  (Product data) │
└─────────────────┘
```

---

## 🚀 Tech Stack

| Layer | Technology |
|---|---|
| **Backend** | C#, .NET Core 8, ASP.NET Core Web API |
| **Frontend** | React 18, Tailwind CSS, Vite |
| **Database** | SQL Server 2022, Entity Framework Core 8 |
| **Cache** | Redis 7 (Cache-Aside Pattern) |
| **Messaging** | RabbitMQ (Event-Driven Architecture) |
| **API Gateway** | Ocelot — Routing, JWT Validation, Rate Limiting |
| **Auth** | JWT Bearer Tokens, RBAC (Customer/Seller/Admin) |
| **Resilience** | Polly — Retry, Circuit Breaker, Bulkhead |
| **Observability** | Serilog, OpenTelemetry, Distributed Tracing |
| **DevOps** | Docker, Docker Compose |
| **Testing** | TDD, MSTest, Moq |

---

## 🏗️ Microservices

| Service | Port | Responsibility |
|---|---|---|
| **API Gateway** | 5000 | Ocelot routing, JWT validation, rate limiting |
| **User Service** | 5001 | Register, login, JWT generation, RBAC |
| **Product Service** | 5002 | Products, categories, Redis caching |
| **Order Service** | 5003 | Order placement, Idempotency, Outbox Pattern |
| **Payment Service** | 5004 | Payment processing, Saga Pattern, Polly resilience |
| **Notification Service** | 5005 | Email notifications via RabbitMQ events |
| **Frontend** | 3000 | React + Tailwind UI |

---

## ⚙️ Key Design Patterns

### 🔁 Outbox Pattern
Ensures zero message loss — order saved to DB and event published atomically in the same transaction. If the service crashes after DB write but before publish, the Outbox Processor picks it up on restart.

### 🔑 Idempotency Keys
Every order API accepts an `Idempotency-Key` header. Duplicate requests return the same result without creating duplicate orders — critical for banking-grade reliability.

### 📦 Saga Pattern
Handles distributed payment rollback across services:
```
Payment Success → Update Order → Deduct Stock
Payment Failure → Cancel Order → Release Reserved Stock
```

### 🗃️ Cache-Aside (Redis)
```
Request → Check Redis → HIT → Return immediately
                      → MISS → Query SQL → Store in Redis → Return
```

### 🔌 Circuit Breaker (Polly)
Prevents cascading failures — if Payment Service is down, circuit opens after 5 failures and stops hammering the service for 30 seconds.

---

## 🗄️ Database Design

```sql
Users        (UserId, Email, PasswordHash, Role, IsActive)
Products     (ProductId, Name, Price, Stock, CategoryId, SKU)
Categories   (CategoryId, Name, Description)
Orders       (OrderId, UserId, Status, IdempotencyKey, CreatedAt)
OrderItems   (OrderItemId, OrderId, ProductId, Quantity, Price)
Payments     (PaymentId, OrderId, Status, Amount, CreatedAt)
OutboxEvents (EventId, EventType, Payload, ProcessedAt)
```

**Key Indexes:**
```sql
IX_Users_Email                          -- Unique, fast login lookup
IX_Products_CategoryId_IsActive         -- Product listing filter
IX_Products_Listing_Covering            -- Covering index, no table lookup
IX_Orders_UserId                        -- Order history per user
IX_OutboxEvents_ProcessedAt             -- Outbox processor polling
```

---

## 🔒 Security

- **JWT Authentication** — stateless tokens with UserId, Email, Role claims
- **RBAC** — Customer, Seller, Admin roles enforced at endpoint level
- **Rate Limiting** — 100 requests/min per IP via Ocelot
- **OWASP Top 10** — input validation, secure headers, no sensitive data in logs
- **BCrypt** — password hashing with work factor 12
- **Timing Attack Prevention** — BCrypt.Verify runs even for non-existent emails

---

## 🛠️ Local Setup

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- [SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) or Docker SQL Server

### 1. Clone the repo
```bash
git clone https://github.com/abhijitchavhan14/SmartCart.git
cd SmartCart
```

### 2. Start infrastructure
```bash
# Redis
docker run -d -p 6379:6379 --name redis redis:7-alpine

# RabbitMQ
docker run -d -p 5672:5672 -p 15672:15672 --name rabbitmq rabbitmq:3-management
```

### 3. Run migrations
```bash
cd src/Services/UserService    && dotnet ef database update
cd src/Services/ProductService && dotnet ef database update
cd src/Services/OrderService   && dotnet ef database update
cd src/Services/PaymentService && dotnet ef database update
```

### 4. Start all services
```bash
# Terminal 1 — User Service
cd src/Services/UserService && dotnet run --urls=http://localhost:5001

# Terminal 2 — Product Service
cd src/Services/ProductService && dotnet run --urls=http://localhost:5002

# Terminal 3 — Order Service
cd src/Services/OrderService && dotnet run --urls=http://localhost:5003

# Terminal 4 — Payment Service
cd src/Services/PaymentService && dotnet run --urls=http://localhost:5004

# Terminal 5 — Notification Service
cd src/Services/NotificationService && dotnet run --urls=http://localhost:5005

# Terminal 6 — API Gateway
cd src/ApiGateway && dotnet run --urls=https://localhost:5000

# Terminal 7 — Frontend
cd smartcart-frontend && npm install && npm run dev
```

### 5. Open browser
```
http://localhost:3000        → Frontend
https://localhost:5000       → API Gateway
http://localhost:5001        → User Service Swagger
http://localhost:5002        → Product Service Swagger
http://localhost:15672       → RabbitMQ Dashboard (guest/guest)
```

---

## 📋 API Endpoints

### User Service
| Method | Endpoint | Auth | Description |
|---|---|---|---|
| POST | `/api/v1/auth/register` | Public | Register new account |
| POST | `/api/v1/auth/login` | Public | Login, get JWT token |
| GET | `/api/v1/auth/profile` | Any role | Get current user |
| GET | `/api/v1/auth/admin-only` | Admin | Admin test endpoint |

### Product Service
| Method | Endpoint | Auth | Description |
|---|---|---|---|
| GET | `/api/v1/products` | Public | Get all products (paginated) |
| GET | `/api/v1/products/{id}` | Public | Get product by ID |
| POST | `/api/v1/products` | Admin/Seller | Create product |
| PUT | `/api/v1/products/{id}` | Admin/Seller | Update product |
| DELETE | `/api/v1/products/{id}` | Admin | Soft delete product |
| GET | `/api/v1/products/categories` | Public | Get all categories |
| GET | `/api/v1/products/low-stock` | Admin | Low stock alert |

### Order Service *(Week 3)*
| Method | Endpoint | Auth | Description |
|---|---|---|---|
| POST | `/api/v1/orders` | Customer | Place order (idempotent) |
| GET | `/api/v1/orders` | Customer | My order history |
| GET | `/api/v1/orders/{id}` | Customer | Order details |
| PUT | `/api/v1/orders/{id}/cancel` | Customer | Cancel order |

---

## 🧪 Testing

```bash
# Run all tests
dotnet test

# Run with coverage
dotnet test --collect:"XPlat Code Coverage"
```

**Test coverage includes:**
- Auth service — register, login, duplicate email, invalid role
- Product service — create, get, duplicate SKU, invalid category
- Order service — idempotency, duplicate key prevention
- Payment service — saga rollback on failure

---

## 📁 Project Structure

```
SmartCart/
├── src/
│   ├── ApiGateway/
│   │   ├── Program.cs
│   │   └── ocelot.json
│   └── Services/
│       ├── UserService/
│       │   ├── Controllers/
│       │   ├── Services/
│       │   ├── Repositories/
│       │   ├── Models/
│       │   ├── Helpers/
│       │   ├── Middleware/
│       │   └── Data/
│       ├── ProductService/
│       │   ├── Controllers/
│       │   ├── Services/       ← Redis cache-aside
│       │   ├── Repositories/
│       │   ├── Models/
│       │   └── Data/           ← 5 SQL indexes
│       ├── OrderService/       ← Outbox + Idempotency (Week 3)
│       ├── PaymentService/     ← Saga + Polly (Week 4)
│       └── NotificationService/← RabbitMQ consumer (Week 5)
├── smartcart-frontend/
│   └── src/
│       ├── pages/
│       ├── components/
│       ├── context/
│       └── services/
├── docker-compose.yml
└── README.md
```

---

## 🏆 Awards & Motivation

This project is inspired by real production work at **HDFC Bank** where similar patterns — event-driven architecture, idempotency keys, microservices migration, and SQL performance tuning — were applied to systems processing **1M+ financial transactions per day**.

---

## 👨‍💻 Author

**Abhijit Chavhan**
- 💼 [LinkedIn](https://linkedin.com/in/abhijit-chavhan-b648731a1)
- 🐙 [GitHub](https://github.com/abhijitchavhan14)
- 📧 abhichavhan2000@gmail.com
- 🏛️ NIT Karnataka, 2023
