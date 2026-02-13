using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ECommerce.Order.Application.Exceptions;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;
using Npgsql;
using OrderEntity = ECommerce.Order.Domain.Entities.Order;

namespace ECommerce.Order.Infrastructure.Data;

public class OrderRepository : IOrderRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly OrderDbContext _context;

    public OrderRepository(OrderDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(OrderEntity order, CancellationToken cancellationToken = default)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
        await _context.OrderItems.AddRangeAsync(order.Items, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task AddWithIdempotencyAsync(OrderEntity order, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
        await _context.OrderItems.AddRangeAsync(order.Items, cancellationToken);
        await _context.IdempotencyRecords.AddAsync(new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = idempotencyKey.Trim(),
            OrderId = order.Id,
            CreatedAt = DateTime.UtcNow
        }, cancellationToken);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
        {
            throw new IdempotencyConflictException(idempotencyKey.Trim());
        }
    }

    public async Task AddWithSagaAsync(OrderEntity order, string sagaStep, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
        await _context.OrderItems.AddRangeAsync(order.Items, cancellationToken);

        var now = DateTime.UtcNow;
        await _context.OrderSagaStates.AddAsync(new OrderSagaState
        {
            OrderId = order.Id,
            Step = sagaStep,
            CreatedAt = now,
            UpdatedAt = now
        }, cancellationToken);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            await _context.IdempotencyRecords.AddAsync(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = idempotencyKey.Trim(),
                OrderId = order.Id,
                CreatedAt = now
            }, cancellationToken);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
        {
            throw new IdempotencyConflictException(idempotencyKey!.Trim());
        }
    }

    public async Task AddWithOutboxAsync(OrderEntity order, OrderCreatedEvent evt, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
        await _context.OrderItems.AddRangeAsync(order.Items, cancellationToken);

        var outbox = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = nameof(OrderCreatedEvent),
            Payload = JsonSerializer.Serialize(evt, JsonOptions),
            CreatedAt = DateTime.UtcNow
        };
        await _context.OutboxMessages.AddAsync(outbox, cancellationToken);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            await _context.IdempotencyRecords.AddAsync(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = idempotencyKey.Trim(),
                OrderId = order.Id,
                CreatedAt = DateTime.UtcNow
            }, cancellationToken);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
        {
            throw new IdempotencyConflictException(idempotencyKey!.Trim());
        }
    }

    public async Task<OrderEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Orders.FindAsync([id], cancellationToken);
    }

    public async Task UpdateAsync(OrderEntity order, CancellationToken cancellationToken = default)
    {
        _context.Orders.Update(order);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task AddWithSagaAndOutboxAsync(OrderEntity order, string sagaStep, object outboxEvent, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
        await _context.OrderItems.AddRangeAsync(order.Items, cancellationToken);

        var now = DateTime.UtcNow;
        await _context.OrderSagaStates.AddAsync(new OrderSagaState
        {
            OrderId = order.Id,
            Step = sagaStep,
            CreatedAt = now,
            UpdatedAt = now
        }, cancellationToken);

        var outbox = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = outboxEvent.GetType().Name,
            Payload = JsonSerializer.Serialize(outboxEvent, JsonOptions),
            CreatedAt = now
        };
        await _context.OutboxMessages.AddAsync(outbox, cancellationToken);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            await _context.IdempotencyRecords.AddAsync(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = idempotencyKey.Trim(),
                OrderId = order.Id,
                CreatedAt = now
            }, cancellationToken);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
        {
            throw new IdempotencyConflictException(idempotencyKey!.Trim());
        }
    }

    public async Task UpdateWithOutboxAsync(OrderEntity order, object evt, CancellationToken cancellationToken = default)
    {
        _context.Orders.Update(order);
        var outbox = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = evt.GetType().Name,
            Payload = JsonSerializer.Serialize(evt, JsonOptions),
            CreatedAt = DateTime.UtcNow
        };
        await _context.OutboxMessages.AddAsync(outbox, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateWithOutboxAndSagaCompleteAsync(OrderEntity order, object evt, Guid orderId, CancellationToken cancellationToken = default)
    {
        _context.Orders.Update(order);

        var saga = await _context.OrderSagaStates.FindAsync([orderId], cancellationToken);
        if (saga != null)
        {
            saga.Step = Order.Domain.Enums.OrderSagaStep.Completed;
            saga.UpdatedAt = DateTime.UtcNow;
        }

        var outbox = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = evt.GetType().Name,
            Payload = JsonSerializer.Serialize(evt, JsonOptions),
            CreatedAt = DateTime.UtcNow
        };
        await _context.OutboxMessages.AddAsync(outbox, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<OrderSagaStateDto?> GetSagaStateByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var saga = await _context.OrderSagaStates.FindAsync([orderId], cancellationToken);
        return saga == null ? null : new OrderSagaStateDto(saga.OrderId, saga.Step, saga.CreatedAt, saga.UpdatedAt, saga.RetryCount);
    }

    public async Task<IReadOnlyList<OrderSagaStateDto>> GetStuckSagaStatesAsync(string step, TimeSpan olderThan, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - olderThan;
        return await _context.OrderSagaStates
            .AsNoTracking()
            .Where(s => s.Step == step && s.UpdatedAt < cutoff)
            .Select(s => new OrderSagaStateDto(s.OrderId, s.Step, s.CreatedAt, s.UpdatedAt, s.RetryCount))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OrderItemDto>> GetOrderItemDtosAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        return await _context.OrderItems
            .AsNoTracking()
            .Where(i => i.OrderId == orderId)
            .Select(i => new OrderItemDto(i.ProductId, i.Quantity))
            .ToListAsync(cancellationToken);
    }
}
