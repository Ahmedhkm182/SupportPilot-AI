using Microsoft.EntityFrameworkCore;
using Support.Api.Domain;

namespace Support.Api.Data;

public sealed class SupportDbContext(DbContextOptions<SupportDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
    public DbSet<TicketHistory> TicketHistory => Set<TicketHistory>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.Property(x => x.EventType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Payload).IsRequired();
            entity.HasIndex(x => x.PublishedAt);
        });
        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.CustomerReference).HasMaxLength(100);
            entity.Property(x => x.CustomerName).HasMaxLength(100);
            entity.Property(x => x.AssignedTo).HasMaxLength(100);
            entity.HasIndex(x => x.CustomerReference);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
            entity.HasMany(x => x.Messages).WithOne().HasForeignKey(x => x.TicketId);
            entity.HasMany(x => x.History).WithOne().HasForeignKey(x => x.TicketId);
        });
        modelBuilder.Entity<TicketHistory>(entity =>
        {
            entity.ToTable("TicketHistory");
            entity.Property(x => x.Type).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Detail).HasMaxLength(250).IsRequired();
        });
        modelBuilder.Entity<TicketMessage>(entity =>
        {
            entity.Property(x => x.Author).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.Sender).HasConversion<string>().HasMaxLength(16);
        });
    }
}
