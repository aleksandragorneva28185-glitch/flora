using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Flora.Core.Data.Configurations;

/// <summary>
/// Расход состава заказа по партиям: принадлежит заказу (удаляется
/// каскадом), партия с расходом не удаляется (RESTRICT).
/// </summary>
public sealed class OrderStockUseConfiguration : IEntityTypeConfiguration<OrderStockUse>
{
    public void Configure(EntityTypeBuilder<OrderStockUse> builder)
    {
        builder.ToTable("order_stock_uses", t =>
            t.HasCheckConstraint("ck_order_stock_uses_quantity_positive", "quantity > 0"));

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("id");
        builder.Property(u => u.OrderId).HasColumnName("order_id").IsRequired();
        builder.Property(u => u.BatchId).HasColumnName("batch_id").IsRequired();
        builder.Property(u => u.Quantity).HasColumnName("quantity").IsRequired();

        builder.HasOne(u => u.Order)
            .WithMany()
            .HasForeignKey(u => u.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(u => u.Batch)
            .WithMany()
            .HasForeignKey(u => u.BatchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
