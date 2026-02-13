using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ECommerce.Order.Infrastructure.Data;

public class OutboxStore : IOutboxStore
{
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;

    public OutboxStore(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<IReadOnlyList<OutboxMessage>> ClaimBatchAsync(int limit, string instanceId, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        var conn = context.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var lockedUntil = DateTime.UtcNow.Add(LockDuration);
            // FOR UPDATE SKIP LOCKED: Başka instance kilitli satırları atlar
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction.GetDbTransaction();
            cmd.CommandText = """
                UPDATE "OutboxMessages" m
                SET "LockedUntil" = @lockedUntil, "LockedBy" = @lockedBy
                FROM (
                    SELECT "Id" FROM "OutboxMessages"
                    WHERE "ProcessedAt" IS NULL
                      AND ("LockedUntil" IS NULL OR "LockedUntil" < NOW())
                    ORDER BY "CreatedAt"
                    LIMIT @limit
                    FOR UPDATE SKIP LOCKED
                ) sel
                WHERE m."Id" = sel."Id"
                RETURNING m."Id", m."EventType", m."Payload", m."CreatedAt", m."ProcessedAt", m."LockedUntil", m."LockedBy"
                """;
            cmd.Parameters.Add(new NpgsqlParameter("lockedUntil", lockedUntil));
            cmd.Parameters.Add(new NpgsqlParameter("lockedBy", instanceId ?? ""));
            cmd.Parameters.Add(new NpgsqlParameter("limit", limit));

            var result = new List<OutboxMessage>();
            await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    result.Add(new OutboxMessage
                    {
                        Id = reader.GetGuid(0),
                        EventType = reader.GetString(1),
                        Payload = reader.GetString(2),
                        CreatedAt = reader.GetDateTime(3),
                        ProcessedAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                        LockedUntil = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                        LockedBy = reader.IsDBNull(6) ? null : reader.GetString(6)
                    });
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        var msg = await context.OutboxMessages.FindAsync([id], cancellationToken);
        if (msg != null)
        {
            msg.ProcessedAt = DateTime.UtcNow;
            msg.LockedUntil = null;
            msg.LockedBy = null;
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
