using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Flora.Core.Data.Configurations;

/// <summary>
/// Букеты: тип хранится строками «ready»/«custom», у готового есть
/// цена, у сборки может не быть. Упаковка — необязательная ссылка.
/// </summary>
public sealed class BouquetConfiguration : IEntityTypeConfiguration<Bouquet>
{
    public void Configure(EntityTypeBuilder<Bouquet> builder)
    {
        builder.ToTable("bouquets", t =>
        {
            t.HasCheckConstraint("ck_bouquets_kind", "kind IN ('ready', 'custom')");
            t.HasCheckConstraint(
                "ck_bouquets_price_nonnegative",
                "price_kopecks IS NULL OR price_kopecks >= 0");
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("id");
        builder.Property(b => b.Name).HasColumnName("name").IsRequired();
        builder.Property(b => b.Kind)
            .HasColumnName("kind")
            .HasConversion(
                kind => kind == BouquetKind.Ready ? "ready" : "custom",
                value => value == "ready" ? BouquetKind.Ready : BouquetKind.Custom)
            .IsRequired();
        builder.Property(b => b.PackagingId).HasColumnName("packaging_id");
        builder.Property(b => b.PriceKopecks).HasColumnName("price_kopecks");
        builder.Property(b => b.Note).HasColumnName("note");

        builder.HasOne(b => b.Packaging)
            .WithMany()
            .HasForeignKey(b => b.PackagingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.Kind).HasDatabaseName("ix_bouquets_kind");
    }
}

/// <summary>Состав букета: строки «цветок — количество».</summary>
public sealed class BouquetItemConfiguration : IEntityTypeConfiguration<BouquetItem>
{
    public void Configure(EntityTypeBuilder<BouquetItem> builder)
    {
        builder.ToTable("bouquet_items", t =>
            t.HasCheckConstraint("ck_bouquet_items_quantity_positive", "quantity > 0"));
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("id");
        builder.Property(i => i.BouquetId).HasColumnName("bouquet_id").IsRequired();
        builder.Property(i => i.FlowerId).HasColumnName("flower_id").IsRequired();
        builder.Property(i => i.Quantity).HasColumnName("quantity").IsRequired();

        // Состав принадлежит букету: удаление букета удаляет строки.
        builder.HasOne(i => i.Bouquet)
            .WithMany(b => b.Items)
            .HasForeignKey(i => i.BouquetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Flower)
            .WithMany()
            .HasForeignKey(i => i.FlowerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Заказы: клиент, букет, срок готовности, статус и доставка.
/// Статус хранится строками: «new», «in_progress», «ready»,
/// «delivered», «cancelled».
/// </summary>
public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", t =>
        {
            t.HasCheckConstraint(
                "ck_orders_status",
                "status IN ('new', 'in_progress', 'ready', 'delivered', 'cancelled')");
            t.HasCheckConstraint(
                "ck_orders_delivery_cost_nonnegative", "delivery_cost_kopecks >= 0");
            t.HasCheckConstraint(
                "ck_orders_total_nonnegative", "total_kopecks >= 0");
        });
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id");
        builder.Property(o => o.ClientId).HasColumnName("client_id").IsRequired();
        builder.Property(o => o.BouquetId).HasColumnName("bouquet_id").IsRequired();
        builder.Property(o => o.CreatedOn).HasColumnName("created_on").IsRequired();
        builder.Property(o => o.ReadyOn).HasColumnName("ready_on").IsRequired();
        builder.Property(o => o.Status)
            .HasColumnName("status")
            .HasConversion(
                status => ToDbString(status),
                value => FromDbString(value))
            .IsRequired();
        builder.Property(o => o.DeliveryNeeded).HasColumnName("delivery_needed").IsRequired();
        builder.Property(o => o.Address).HasColumnName("address");
        builder.Property(o => o.DeliveryDate).HasColumnName("delivery_date");
        builder.Property(o => o.DeliveryCostKopecks)
            .HasColumnName("delivery_cost_kopecks").IsRequired();
        builder.Property(o => o.TotalKopecks)
            .HasColumnName("total_kopecks").IsRequired().HasDefaultValue(0L);
        builder.Property(o => o.Note).HasColumnName("note");

        builder.HasOne(o => o.Client)
            .WithMany()
            .HasForeignKey(o => o.ClientId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.Bouquet)
            .WithMany()
            .HasForeignKey(o => o.BouquetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => o.Status).HasDatabaseName("ix_orders_status");
    }

    private static string ToDbString(OrderStatus status) => status switch
    {
        OrderStatus.New => "new",
        OrderStatus.InProgress => "in_progress",
        OrderStatus.Ready => "ready",
        OrderStatus.Delivered => "delivered",
        OrderStatus.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Неизвестный статус заказа."),
    };

    private static OrderStatus FromDbString(string value) => value switch
    {
        "new" => OrderStatus.New,
        "in_progress" => OrderStatus.InProgress,
        "ready" => OrderStatus.Ready,
        "delivered" => OrderStatus.Delivered,
        "cancelled" => OrderStatus.Cancelled,
        _ => throw new InvalidOperationException($"Неизвестный статус заказа в базе: {value}."),
    };
}

/// <summary>Настройки: ключ — значение.</summary>
public sealed class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.ToTable("settings");
        builder.HasKey(s => s.Key);
        builder.Property(s => s.Key).HasColumnName("key").IsRequired();
        builder.Property(s => s.Value).HasColumnName("value").IsRequired();
    }
}
