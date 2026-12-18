using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Flora.Core.Data.Configurations;

/// <summary>
/// Ручные списания с партий: количество, причина, дата.
/// Строки списаний принадлежат партии (каскад при её удалении).
/// </summary>
public sealed class BatchWriteOffConfiguration : IEntityTypeConfiguration<BatchWriteOff>
{
    public void Configure(EntityTypeBuilder<BatchWriteOff> builder)
    {
        builder.ToTable("batch_write_offs", t =>
            t.HasCheckConstraint("ck_batch_write_offs_quantity_positive", "quantity > 0"));
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).HasColumnName("id");
        builder.Property(w => w.BatchId).HasColumnName("batch_id").IsRequired();
        builder.Property(w => w.Quantity).HasColumnName("quantity").IsRequired();
        builder.Property(w => w.Reason).HasColumnName("reason").IsRequired();
        builder.Property(w => w.Date).HasColumnName("date").IsRequired();
        builder.HasOne(w => w.Batch)
            .WithMany()
            .HasForeignKey(w => w.BatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
