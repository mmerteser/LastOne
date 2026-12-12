using Microsoft.EntityFrameworkCore;

namespace LastOne.Infrastructure.Persistence;

public sealed class MerkezDbContext(DbContextOptions<MerkezDbContext> options) : DbContext(options)
{
    public DbSet<StockRow> Stock => Set<StockRow>();

    public DbSet<OutboxRow> Outbox => Set<OutboxRow>();

    public DbSet<InboxRow> Inbox => Set<InboxRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockRow>(e =>
        {
            e.ToTable("stock_items");
            e.HasKey(s => s.Sku);
            e.Property(s => s.Sku).HasColumnName("sku").HasMaxLength(64);
            e.Property(s => s.OnHand).HasColumnName("on_hand");
            e.Property(s => s.Reserved).HasColumnName("reserved");
            e.Property(s => s.Version).HasColumnName("version").IsConcurrencyToken();
        });
        modelBuilder.Entity<OutboxRow>(e =>
        {
            e.ToTable("outbox_messages");
            e.HasKey(o => o.Id);
            e.Property(o => o.Id).HasColumnName("id").ValueGeneratedOnAdd();
            e.Property(o => o.EventId).HasColumnName("event_id");
            e.Property(o => o.Kind).HasColumnName("kind").HasMaxLength(32);
            e.Property(o => o.Payload).HasColumnName("payload");
            e.Property(o => o.CreatedAt).HasColumnName("created_at");
            e.Property(o => o.PublishedAt).HasColumnName("published_at");
            e.HasIndex(o => o.PublishedAt);
        });
        modelBuilder.Entity<InboxRow>(e =>
        {
            e.ToTable("inbox_messages");
            e.HasKey(i => i.MessageId);
            e.Property(i => i.MessageId).HasColumnName("message_id").ValueGeneratedNever();
            e.Property(i => i.ProcessedAt).HasColumnName("processed_at");
        });
    }
}
