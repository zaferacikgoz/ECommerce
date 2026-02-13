# ECommerce - Akış Şeması

## Sipariş Oluşturma Akışı (Tam Akış)

```mermaid
sequenceDiagram
    participant Client
    participant OrderAPI
    participant StockAPI as Stock API (HTTP)
    participant MediatR
    participant CreateOrderHandler
    participant OrderRepository
    participant PostgreSQL_Order
    participant OutboxPublisher
    participant RabbitMQ
    participant StockConsumer as OrderCreatedConsumer
    participant DecreaseStockHandler
    participant StockRepository
    participant PostgreSQL_Stock
    participant NotifAPI as Notification API

    Client->>OrderAPI: POST /api/v1/orders {items, email, phoneNumber?}
    OrderAPI->>OrderAPI: CreateOrderCommandValidator (ProductId Stock API ile doğrulanır)
    OrderAPI->>StockAPI: GET /api/products (ProductId kontrolü)
    StockAPI-->>OrderAPI: Ürün listesi
    OrderAPI->>MediatR: Send(CreateOrderCommand)
    MediatR->>CreateOrderHandler: Handle(command)

    CreateOrderHandler->>CreateOrderHandler: Order + OrderCreatedEvent oluştur
    CreateOrderHandler->>OrderRepository: AddWithOutboxAsync(order, evt)
    OrderRepository->>PostgreSQL_Order: INSERT Order, OrderItems, OutboxMessages (tek transaction)

    CreateOrderHandler-->>MediatR: Order.Id
    MediatR-->>OrderAPI: Guid
    OrderAPI-->>Client: 200 OK {orderId}

    Note over RabbitMQ,NotifAPI: Asenkron İşlem (Event-Driven, Transactional Outbox)

    OutboxPublisher->>PostgreSQL_Order: SELECT OutboxMessages (ProcessedAt IS NULL)
    OutboxPublisher->>RabbitMQ: PublishAsync(OrderCreatedEvent)
    OutboxPublisher->>PostgreSQL_Order: UPDATE OutboxMessages SET ProcessedAt
    RabbitMQ->>StockConsumer: OrderCreatedEvent teslim et
    StockConsumer->>DecreaseStockHandler: HandleAsync(event)
    DecreaseStockHandler->>DecreaseStockHandler: Tüm ürünler için stok kontrolü

    alt Tüm ürünler yeterli stokta
        DecreaseStockHandler->>StockRepository: Decrease (her ürün)
        StockRepository->>PostgreSQL_Stock: UPDATE StockItem
        DecreaseStockHandler->>RabbitMQ: Publish(OrderStockReservedEvent)
        RabbitMQ->>NotifAPI: OrderStockReservedEvent
        NotifAPI->>NotifAPI: SendOrderNotificationHandler (Email + SMS)
    else Yetersiz stok
        DecreaseStockHandler->>RabbitMQ: Publish(OrderStockNotFoundEvent)
        RabbitMQ->>NotifAPI: OrderStockNotFoundEvent
        NotifAPI->>NotifAPI: SendStockNotFoundNotificationHandler (Email + SMS)
    end
```

## Event Akışı (Yüksek Seviye)

```mermaid
flowchart LR
    subgraph Order Service
        A[POST /api/v1/orders] --> B[ProductId Doğrula]
        B --> C[CreateOrderCommand]
        C --> D[Sipariş + Outbox Kaydet (tek transaction)]
        D --> E[OutboxPublisher → RabbitMQ]
    end

    subgraph RabbitMQ
        E --> F[OrderCreatedEvent]
    end

    subgraph Stock Service
        F --> G[OrderCreatedConsumer]
        G --> H{Stok Yeterli?}
        H -->|Evet| I[OrderStockReservedEvent]
        H -->|Hayır| J[OrderStockNotFoundEvent]
    end

    subgraph RabbitMQ2[RabbitMQ]
        I --> K[OrderStockReservedEvent]
        J --> L[OrderStockNotFoundEvent]
    end

    subgraph Notification Service
        K --> M[Email + SMS]
        L --> N[Email + SMS Uyarı]
    end

    style A fill:#e1f5fe
    style F fill:#fff3e0
    style M fill:#e8f5e9
    style N fill:#ffebee
```

## Mesaj Döngüsü

```mermaid
flowchart TD
    A[1. Sipariş Oluşturulur] --> B[2. ProductId Stock API ile doğrulanır]
    B --> C[3. Order + OrderItems DB'ye kaydedilir]
    C --> D[4. Outbox'a yazılır, OutboxPublisher RabbitMQ'ya gönderir]
    D --> E[5. Stock API mesajı alır]
    E --> F{6. Tüm ürünlerde stok var mı?}
    F -->|Evet| G[7. Stok düşürülür]
    G --> H[8. OrderStockReservedEvent yayınlanır]
    H --> I[9. Notification: Email + SMS]
    F -->|Hayır| J[7. OrderStockNotFoundEvent yayınlanır]
    J --> K[8. Notification: Stok uyarısı Email + SMS]
```

## Kuyruk Yapısı (Topic Exchange)

```mermaid
flowchart LR
    subgraph Order API
        P1[Publish order.created]
    end

    subgraph Stock API
        P2[Publish order.stock.reserved]
        P2b[Publish order.stock.notfound]
    end

    subgraph RabbitMQ["RabbitMQ Topic Exchange (ecommerce.topic)"]
        EX[Exchange]
        Q1[order.created]
        Q2[order.stock.reserved]
        Q3[order.stock.notfound]
    end

    subgraph Stock API Consumer
        C1[Subscribe order.created]
    end

    subgraph Notification API Consumers
        C2[Subscribe order.stock.reserved]
        C3[Subscribe order.stock.notfound]
    end

    P1 -->|routing key| EX
    C1 --> P2
    C1 --> P2b
    P2 -->|routing key| EX
    P2b -->|routing key| EX
    EX --> Q1
    EX --> Q2
    EX --> Q3
    Q1 --> C1
    Q2 --> C2
    Q3 --> C3
```

## Event ve Routing Key

| Event | Routing Key | Tetikleyen | İçerik |
|-------|-------------|------------|--------|
| OrderCreatedEvent | order.created | Order API | OrderId, Email, PhoneNumber?, Items |
| OrderStockReservedEvent | order.stock.reserved | Stock API | OrderId, Email, PhoneNumber?, Items |
| OrderStockNotFoundEvent | order.stock.notfound | Stock API | OrderId, Email, PhoneNumber?, FailedItems |

## Retry ve Circuit Breaker (Polly)

Tüm kritik noktalarda Polly ile retry uygulanır. Stock API (HTTP) ve RabbitMQ Publish'te ek olarak Circuit Breaker vardır (5 hata → 30s açık).

```mermaid
flowchart LR
    subgraph Retry["Retry + Circuit Breaker"]
        R1[RabbitMQ Connection 10x]
        R2[Stock API HTTP 3x + CB]
        R3[Publish 3x + CB]
        R4[Consumer 3x]
        R5[DecreaseStock 3x]
    end
```

| Katman | Dosya | Retry | Circuit Breaker | Hata Sonrası |
|--------|-------|-------|-----------------|---------------|
| RabbitMQ Connection | Order/Stock/Notification API | 10 | - | Exception |
| Stock API HTTP | AddStandardResilienceHandler | 3 | 5 hata / 30s | Exception |
| Event Publish | RabbitMqMessageBus | 3 | 5 hata / 30s | Exception |
| Event Consume | RabbitMqMessageBus | 3 | - | BasicNack (requeue: false) |
| Stok güncelleme | OrderStockProcessor | - | - | OrderStockNotFoundEvent |
