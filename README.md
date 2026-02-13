# ECommerce Microservices

Event-driven e-ticaret mikroservis mimarisi. Order, Stock ve Notification servisleri RabbitMQ ile asenkron haberleşir.

## 🏗️ Mimari

- **Microservices** – Order, Stock, Notification servisleri
- **Event-Driven** – RabbitMQ Topic Exchange (ecommerce.topic) ile mesajlaşma
- **Clean Architecture** – API, Application, Domain, Infrastructure katmanları (Infrastructure = Class Library)
- **CQRS** – MediatR ile komut/handler pattern
- **PostgreSQL** – Her servis kendi veritabanına sahip

## 📁 Proje Yapısı

```
ECommerce/
├── Services/
│   ├── OrderService/          # Sipariş yönetimi
│   │   ├── Order.API
│   │   ├── Order.Application  (Commands, Handlers, Validators)
│   │   ├── Order.Domain       (Order, OrderItem entities)
│   │   └── Order.Infrastructure (Class Library)
│   ├── StockService/          # Stok yönetimi
│   │   ├── Stock.API          (GET/POST /api/products)
│   │   ├── Stock.Application  (IOrderStockProcessor)
│   │   ├── Stock.Domain       (StockItem entity)
│   │   └── Stock.Infrastructure (Class Library)
│   └── NotificationService/   # Bildirim servisi (Email + SMS)
│       ├── Notification.API
│       ├── Notification.Application
│       ├── Notification.Domain
│       └── Notification.Infrastructure
├── Shared/
│   ├── Contracts/             # OrderCreatedEvent, OrderStockReservedEvent, OrderStockNotFoundEvent, OrderItemDto
│   └── Messaging/             # IMessageBus, RabbitMqMessageBus
├── docker-compose.yml
└── docker/
    └── init-db.sql            # PostgreSQL veritabanı oluşturma
```

## 🚀 Hızlı Başlangıç

### Gereksinimler

- Docker Desktop
- .NET 10 SDK (yerel geliştirme için)

### Docker ile Çalıştırma

```powershell
docker-compose up -d --build
```

### Servis Adresleri

| Servis | URL | Açıklama |
|--------|-----|----------|
| Order API | http://localhost:5001 | Sipariş oluşturma |
| Order Swagger | http://localhost:5001/swagger | API dokümantasyonu |
| Stock API | http://localhost:5003 | Stok yönetimi, ürün listesi |
| Stock Swagger | http://localhost:5003/swagger | API dokümantasyonu |
| Notification API | http://localhost:5002 | Bildirim servisi |
| Notification Swagger | http://localhost:5002/swagger | API dokümantasyonu |
| RabbitMQ Management | http://localhost:15672 | guest/guest |
| PostgreSQL | localhost:5432 | postgres/postgres |

### Test Siparişi Oluşturma

Önce Stock API'den geçerli ProductId'leri alın:

```bash
GET http://localhost:5003/api/products
```

Stock API başlangıçta 2 ürün seed eder (SKU-001, SKU-002). Dönen `productId` değerlerini kullanın.

```bash
POST http://localhost:5001/api/v1/orders
Content-Type: application/json

{
  "items": [
    { "productId": "<productId-1>", "quantity": 2 },
    { "productId": "<productId-2>", "quantity": 1 }
  ],
  "email": "test@example.com",
  "phoneNumber": "+905551234567"
}
```

- `items`: Birden fazla ürün eklenebilir
- `phoneNumber`: Opsiyonel; SMS bildirimi için gerekli
- `Idempotency-Key` (header, opsiyonel): Tekrarlayan isteklerde duplicate sipariş önlenir; aynı key ile yapılan retry'da ilk siparişin Id'si döner. Aynı key ile eşzamanlı çakışma durumunda `409 Conflict` döner
- **Yanıt**: `201 Created`, `Location: /api/v1/orders/{orderId}`, body: `{ "orderId": "..." }`

### Durdurma

```powershell
docker-compose down

# Veritabanı dahil tam temizlik
docker-compose down -v
```

## 📊 Akış Özeti

1. **Order API** – Sipariş oluşturulur; ProductId'ler Stock API ile doğrulanır
2. **OrderCreatedEvent** – RabbitMQ'ya yayınlanır
3. **Stock API** – Event'i dinler, stok kontrolü yapar:
   - Tüm ürünler yeterli → **OrderStockReservedEvent** yayınlar
   - Yetersiz stok varsa → **OrderStockNotFoundEvent** yayınlar
4. **Notification API** – Her iki event'i dinler; Email ve (varsa) SMS gönderir

**Transactional Outbox**: Order ve event aynı transaction'da kaydedilir; `OutboxPublisherHostedService` arka planda RabbitMQ'ya yayınlar.

Detaylı akış: [docs/flow-diagram.md](docs/flow-diagram.md)

## 🏛️ Mimari Diyagram

Detaylı mimari diyagram: [docs/architecture-diagram.md](docs/architecture-diagram.md)

## 🔧 Teknolojiler

- **.NET 10**
- **PostgreSQL 15**
- **RabbitMQ 3**
- **MediatR** – CQRS
- **FluentValidation** – Komut doğrulama
- **Entity Framework Core** – ORM
- **Swashbuckle** – Swagger/OpenAPI
- **Polly** – Retry politikaları

### Retry ve Circuit Breaker (Polly)

| Katman | Retry | Circuit Breaker | Backoff |
|--------|-------|-----------------|---------|
| RabbitMQ bağlantısı | 10 deneme | - | 2s, 4s, 6s... |
| Stock API (HTTP) | 3 deneme | 5 hata / 30s açık | Exponential + Jitter |
| RabbitMQ Publish | 3 deneme | 5 hata / 30s açık | 1s, 2s, 4s |
| RabbitMQ Consumer | 3 deneme | - | 1s, 2s, 4s |
| OrderStockProcessor (Stok) | Atomik UPDATE | - | - |

### Structured Logging (Serilog)

- **Order.API**, **Stock.API**, **Notification.API**: Serilog ile yapılandırılmış loglama
- Console çıktısı: `[HH:mm:ss LVL] SourceContext Message`
- `Enrich.FromLogContext`, `Application` property

## 📝 Geliştirme

### Yerel Derleme

```powershell
dotnet build ECommerce.slnx
```

### Veritabanı Bağlantıları

| Servis | Veritabanı |
|--------|------------|
| Order | ecommerce_order |
| Stock | ecommerce_stock |
| Notification | ecommerce_notification |

### RabbitMQ Bağlantısı

- **Host:** localhost (yerel) / rabbitmq (Docker)
- **Port:** 5672 (AMQP)
- **Management UI:** http://localhost:15672 (guest/guest)
- **Exchange:** ecommerce.topic (type: topic)
- **Routing Keys:** order.created, order.stock.reserved, order.stock.notfound
