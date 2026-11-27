using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options)
    {
    }

    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.ServiceName).IsRequired().HasMaxLength(200);
            entity.Property(p => p.Amount).HasPrecision(18, 2);
            entity.Property(p => p.Status).IsRequired().HasMaxLength(50);
        });

        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.HasKey(r => r.IdempotencyKey);
            entity.Property(r => r.IdempotencyKey).HasMaxLength(128);
            entity.Property(r => r.RequestPayloadHash).IsRequired().HasMaxLength(64);
            entity.Property(r => r.Status).IsRequired().HasMaxLength(50);
            entity.Property(r => r.ResponseBody).IsRequired();

            entity.HasOne(r => r.Payment)
                  .WithMany()
                  .HasForeignKey(r => r.PaymentId)
                  .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
