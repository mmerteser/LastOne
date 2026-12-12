using LastOne.Application.Contracts;
using LastOne.Application.Ports;
using LastOne.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LastOne.Infrastructure.Persistence;

/// <summary>
/// Merkez's database for the real pipeline (SQLite or PostgreSQL). One commit is one transaction:
/// <list type="bullet">
/// <item>the stock row is written with <c>UPDATE ... WHERE version = @loaded</c>; no row touched means someone
/// else wrote first (optimistic concurrency);</item>
/// <item>outbox rows are inserted next to it, so the events exist exactly when the change does;</item>
/// <item>the inbox row's primary key turns a second copy of a message into a unique violation.</item>
/// </list>
/// </summary>
public sealed class EfMerkezStore(IDbContextFactory<MerkezDbContext> contexts, TimeProvider time, string sku)
    : IMerkezStore, IOutboxStore
{
    public async ValueTask<bool> WasProcessedAsync(Guid messageId, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        return await db.Inbox.AnyAsync(i => i.MessageId == messageId, cancellationToken);
    }

    public async ValueTask<StockItem> LoadStockAsync(CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var row = await db.Stock.AsNoTracking().SingleAsync(s => s.Sku == sku, cancellationToken);
        return StockItem.Rehydrate(row.Sku, row.OnHand, row.Reserved, row.Version);
    }

    public async ValueTask CommitAsync(IntakeCommit commit, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var stock = commit.Stock;
        if (stock.HasChanges)
        {
            var updated = await db.Stock
                .Where(s => s.Sku == stock.Sku && s.Version == stock.OriginalVersion)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(s => s.OnHand, stock.OnHand)
                        .SetProperty(s => s.Reserved, stock.Reserved)
                        .SetProperty(s => s.Version, stock.Version),
                    cancellationToken);
            if (updated == 0)
            {
                throw new ConcurrencyConflictException(stock.OriginalVersion);
            }
        }

        var now = time.GetUtcNow();
        db.Outbox.AddRange(commit.OutboxEvents.Select(e => new OutboxRow
        {
            EventId = e.EventId,
            Kind = e.Kind.ToString(),
            Payload = EventJson.Serialize(e),
            CreatedAt = now,
        }));
        if (commit.InboxMessageId is { } messageId)
        {
            db.Inbox.Add(new InboxRow { MessageId = messageId, ProcessedAt = now });
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (commit.InboxMessageId is { } id && IsUniqueViolation(ex))
        {
            throw new DuplicateMessageException(id);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async ValueTask<IReadOnlyList<OutboxEntry>> GetPendingAsync(int maxCount, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var rows = await db.Outbox.AsNoTracking()
            .Where(o => o.PublishedAt == null)
            .OrderBy(o => o.Id)
            .Take(maxCount)
            .ToListAsync(cancellationToken);
        return rows.Select(r => new OutboxEntry(r.Id, EventJson.Deserialize(r.Payload))).ToList();
    }

    public async ValueTask MarkPublishedAsync(long entryId, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var now = time.GetUtcNow();
        await db.Outbox.Where(o => o.Id == entryId)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.PublishedAt, now), cancellationToken);
    }

    /// <summary>Empties the tables and puts <paramref name="onHand"/> units on the shelf.</summary>
    public async Task ResetAsync(int onHand, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        await db.Inbox.ExecuteDeleteAsync(cancellationToken);
        await db.Outbox.ExecuteDeleteAsync(cancellationToken);
        await db.Stock.ExecuteDeleteAsync(cancellationToken);
        db.Stock.Add(new StockRow { Sku = sku, OnHand = onHand });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(int OnHand, int Reserved, int Version, int PendingOutbox, int Inbox)> SnapshotAsync(
        CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var row = await db.Stock.AsNoTracking().SingleAsync(s => s.Sku == sku, cancellationToken);
        var pending = await db.Outbox.CountAsync(o => o.PublishedAt == null, cancellationToken);
        var inbox = await db.Inbox.CountAsync(cancellationToken);
        return (row.OnHand, row.Reserved, row.Version, pending, inbox);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) => ex.InnerException switch
    {
        PostgresException pg => pg.SqlState == PostgresErrorCodes.UniqueViolation,
        SqliteException sqlite => sqlite.SqliteErrorCode == 19, // SQLITE_CONSTRAINT
        _ => false,
    };
}
