# ECommerce - Mimari Diyagram

## Sistem Mimarisi (Yüksek Seviye)

```mermaid
flowchart TB
    subgraph Client["🧑‍💻 Client"]
        Browser[Web / API Client]
    end

    subgraph Docker["🐳 Docker Network (ecommerce-network)"]
        subgraph APIs["Microservices"]
            OrderAPI[Order API<br/>:5001]
            StockAPI[Stock API<br/>:5003]
            NotifAPI[Notification API<br/>:5002]
        end

        subgraph Infrastructure["Altyapı"]
            PostgreSQL[(PostgreSQL<br/>:5432)]
            RabbitMQ[RabbitMQ<br/>:5672 / :15672]
        end

        subgraph Databases["Veritabanları"]
            DB_Order[(ecommerce_order)]
            DB_Stock[(ecommerce_stock)]
            DB_Notif[(ecommerce_notification)]
        end
    end

    Browser --> OrderAPI
    Browser --> StockAPI
    Browser --> NotifAPI

    OrderAPI -->|ProductId doğrulama| StockAPI
    OrderAPI --> PostgreSQL
    OrderAPI --> RabbitMQ
    StockAPI --> PostgreSQL
    StockAPI --> RabbitMQ
    NotifAPI --> PostgreSQL
    NotifAPI --> RabbitMQ

    PostgreSQL --> DB_Order
    PostgreSQL --> DB_Stock
    PostgreSQL --> DB_Notif

    OrderAPI -.->|order.created| RabbitMQ
    RabbitMQ -.->|ecommerce.topic Topic Exchange| StockAPI
    StockAPI -.->|order.stock.*| RabbitMQ
    RabbitMQ -.->|Subscribe| NotifAPI
```

## Order Service - Clean Architecture Katmanları

```mermaid
flowchart TB
    subgraph API["Order.API"]
        Controllers[Controllers]
        Program[Program.cs]
    end

    subgraph Application["Order.Application"]
        Commands[Commands]
        Handlers[Handlers]
        Validators[Validators]
        Interfaces[IOrderRepository, IProductService]
    end

    subgraph Domain["Order.Domain"]
        Entities[Order, OrderItem Entities]
    end

    subgraph Infrastructure["Order.Infrastructure (Class Library)"]
        OrderRepository[OrderRepository]
        OrderDbContext[OrderDbContext]
        StockProductService[StockProductService]
    end

    subgraph Shared["Shared"]
        Contracts[Contracts - Events, OrderItemDto]
        Messaging[Messaging - IMessageBus, RabbitMqMessageBus]
    end

    Controllers --> Commands
    Controllers --> Handlers
    Handlers --> Entities
    Handlers --> Interfaces
    Handlers --> Messaging
    Validators --> Interfaces
    OrderRepository --> OrderDbContext
    OrderRepository --> Interfaces
    StockProductService --> Interfaces
```

## Stock Service - Clean Architecture Katmanları

```mermaid
flowchart TB
    subgraph API["Stock.API"]
        Program[Program.cs]
        ProductsEndpoint["GET/POST /api/products"]
    end

    subgraph Application["Stock.Application"]
        OrderStockProcessorInterface[IOrderStockProcessor]
        Interfaces[IStockRepository]
    end

    subgraph Domain["Stock.Domain"]
        StockItem[StockItem Entity]
    end

    subgraph Infrastructure["Stock.Infrastructure (Class Library)"]
        StockRepository[StockRepository]
        StockDbContext[StockDbContext]
        OrderCreatedConsumer[OrderCreatedConsumer]
        OrderStockProcessor
    end

    subgraph Shared["Shared"]
        Contracts[Contracts - Events]
        Messaging[Messaging - IMessageBus]
    end

    OrderCreatedConsumer --> Messaging
    OrderCreatedConsumer --> OrderStockProcessorInterface
    OrderStockProcessor -.->|implements| OrderStockProcessorInterface
    OrderStockProcessor --> StockItem
    OrderStockProcessor --> Interfaces
    StockRepository --> StockDbContext
    StockRepository --> Interfaces
    ProductsEndpoint --> Interfaces
```

## Notification Service - Clean Architecture Katmanları

```mermaid
flowchart TB
    subgraph API["Notification.API"]
        Program[Program.cs]
    end

    subgraph Application["Notification.Application"]
        SendOrderHandler[SendOrderNotificationHandler]
        SendStockNotFoundHandler[SendStockNotFoundNotificationHandler]
        Interfaces[INotificationRepository]
    end

    subgraph Domain["Notification.Domain"]
        Notification[Notification Entity]
    end

    subgraph Infrastructure["Notification.Infrastructure (Class Library)"]
        NotificationRepository[NotificationRepository]
        OrderStockReservedConsumer[OrderStockReservedConsumer]
        OrderStockNotFoundConsumer[OrderStockNotFoundConsumer]
    end

    subgraph Shared["Shared"]
        Contracts[Contracts - Events]
        Messaging[Messaging - IMessageBus]
    end

    OrderStockReservedConsumer --> Messaging
    OrderStockReservedConsumer --> SendOrderHandler
    OrderStockNotFoundConsumer --> Messaging
    OrderStockNotFoundConsumer --> SendStockNotFoundHandler
    SendOrderHandler --> Interfaces
    SendStockNotFoundHandler --> Interfaces
```

## Veri Akışı - Domain Modelleri

```mermaid
erDiagram
    Order ||--o{ OrderItem : "contains"

    Order {
        Guid Id PK
        string Email
        string PhoneNumber
        DateTime CreatedAt
    }

    OrderItem {
        Guid Id PK
        Guid OrderId FK
        Guid ProductId
        int Quantity
    }

    OrderCreatedEvent {
        Guid OrderId
        string Email
        string PhoneNumber
        OrderItemDto Items
    }

    OrderItemDto {
        Guid ProductId
        int Quantity
    }

    StockItem {
        Guid Id PK
        Guid ProductId
        string Sku
        int Quantity
    }

    OrderCreatedEvent }o--o{ OrderItemDto : "items"
```

## Bağımlılık Grafiği

```mermaid
flowchart LR
    subgraph Shared
        Contracts[Contracts]
        Messaging[Messaging]
    end

    subgraph Order
        O_API[Order.API]
        O_App[Order.Application]
        O_Domain[Order.Domain]
        O_Infra[Order.Infrastructure]
    end

    subgraph Stock
        S_API[Stock.API]
        S_App[Stock.Application]
        S_Domain[Stock.Domain]
        S_Infra[Stock.Infrastructure]
    end

    subgraph Notification
        N_API[Notification.API]
        N_App[Notification.Application]
        N_Domain[Notification.Domain]
        N_Infra[Notification.Infrastructure]
    end

    O_API --> O_App
    O_API --> O_Infra
    O_API --> Messaging
    O_App --> O_Domain
    O_App --> Contracts
    O_Infra --> O_App

    S_API --> S_App
    S_API --> S_Infra
    S_App --> S_Domain
    S_App --> Contracts
    S_Infra --> S_App
    S_Infra --> Messaging

    N_API --> N_App
    N_API --> N_Infra
    N_App --> N_Domain
    N_App --> Contracts
    N_Infra --> N_App
    N_Infra --> Messaging
```

## Port Özeti

| Servis | Port | Protokol |
|--------|------|----------|
| Order API | 5001 | HTTP |
| Notification API | 5002 | HTTP |
| Stock API | 5003 | HTTP |
| PostgreSQL | 5432 | TCP |
| RabbitMQ AMQP | 5672 | TCP |
| RabbitMQ Management | 15672 | HTTP |

## Katman Tipleri

| Katman | Proje Tipi | Açıklama |
|--------|------------|----------|
| API | Web Application | Giriş noktası, controllers/endpoints |
| Application | Class Library | Use case'ler, handlers, validators |
| Domain | Class Library | Entity'ler, iş kuralları |
| Infrastructure | Class Library | Veritabanı, mesajlaşma, dış servisler |

## Retry Mekanizmaları

| Katman | Konum | Retry | Backoff |
|--------|-------|-------|---------|
| RabbitMQ bağlantısı | Order/Stock/Notification DI | 10 | 2s, 4s, 6s... |
| Stock API HTTP | StockProductService | 3 | 1s, 2s, 4s |
| RabbitMQ Publish | RabbitMqMessageBus | 3 | 1s, 2s, 4s |
| RabbitMQ Consumer | RabbitMqMessageBus Subscribe | 3 | 1s, 2s, 4s |
| Stok düşürme | OrderStockProcessor (atomik UPDATE) | - | - |
