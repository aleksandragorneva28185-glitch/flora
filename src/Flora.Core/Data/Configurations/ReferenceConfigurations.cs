using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Flora.Core.Data.Configurations;

/// <summary>Поставщики: имя уникально, удаление — только если не используется.</summary>
public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("suppliers");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.Name).HasColumnName("name").IsRequired();
        builder.Property(s => s.Phone).HasColumnName("phone");
        builder.Property(s => s.Note).HasColumnName("note");
        builder.HasIndex(s => s.Name).IsUnique().HasDatabaseName("ix_suppliers_name");
    }
}

/// <summary>Цветы: цена и срок хранения; имя уникально.</summary>
public sealed class FlowerConfiguration : IEntityTypeConfiguration<Flower>
{
    public void Configure(EntityTypeBuilder<Flower> builder)
    {
        builder.ToTable("flowers", t =>
        {
            t.HasCheckConstraint("ck_flowers_price_nonnegative", "price_kopecks >= 0");
            t.HasCheckConstraint("ck_flowers_shelf_life_positive", "shelf_life_days > 0");
        });
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasColumnName("id");
        builder.Property(f => f.Name).HasColumnName("name").IsRequired();
        builder.Property(f => f.PriceKopecks).HasColumnName("price_kopecks").IsRequired();
        builder.Property(f => f.ShelfLifeDays).HasColumnName("shelf_life_days").IsRequired();
        builder.Property(f => f.Note).HasColumnName("note");
        builder.HasIndex(f => f.Name).IsUnique().HasDatabaseName("ix_flowers_name");
    }
}

/// <summary>
/// Партии цветов: поступление, остаток, срок годности. Ссылки на цветок
/// и поставщика — Restrict: историю поступлений не осиротить.
/// </summary>
public sealed class FlowerBatchConfiguration : IEntityTypeConfiguration<FlowerBatch>
{
    public void Configure(EntityTypeBuilder<FlowerBatch> builder)
    {
        builder.ToTable("flower_batches", t =>
        {
            t.HasCheckConstraint("ck_flower_batches_quantity_positive", "quantity > 0");
            t.HasCheckConstraint("ck_flower_batches_remaining_nonnegative", "remaining >= 0");
            t.HasCheckConstraint(
                "ck_flower_batches_remaining_not_above_quantity", "remaining <= quantity");
            t.HasCheckConstraint(
                "ck_flower_batches_purchase_price_nonnegative", "purchase_price_kopecks >= 0");
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("id");
        builder.Property(b => b.FlowerId).HasColumnName("flower_id").IsRequired();
        builder.Property(b => b.SupplierId).HasColumnName("supplier_id").IsRequired();
        builder.Property(b => b.Quantity).HasColumnName("quantity").IsRequired();
        builder.Property(b => b.Remaining).HasColumnName("remaining").IsRequired();
        builder.Property(b => b.ArrivedOn).HasColumnName("arrived_on").IsRequired();
        builder.Property(b => b.ExpiresOn).HasColumnName("expires_on").IsRequired();
        builder.Property(b => b.PurchasePriceKopecks)
            .HasColumnName("purchase_price_kopecks").IsRequired();
        builder.Property(b => b.Note).HasColumnName("note");

        builder.HasOne(b => b.Flower)
            .WithMany()
            .HasForeignKey(b => b.FlowerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Supplier)
            .WithMany()
            .HasForeignKey(b => b.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.ExpiresOn).HasDatabaseName("ix_flower_batches_expires_on");
    }
}

/// <summary>Упаковка: имя уникально, поставщик необязателен.</summary>
public sealed class PackagingConfiguration : IEntityTypeConfiguration<Packaging>
{
    public void Configure(EntityTypeBuilder<Packaging> builder)
    {
        builder.ToTable("packaging", t => t.HasCheckConstraint(
            "ck_packaging_price_nonnegative", "price_kopecks >= 0"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.Name).HasColumnName("name").IsRequired();
        builder.Property(p => p.PriceKopecks).HasColumnName("price_kopecks").IsRequired();
        builder.Property(p => p.SupplierId).HasColumnName("supplier_id");
        builder.Property(p => p.Note).HasColumnName("note");
        builder.HasIndex(p => p.Name).IsUnique().HasDatabaseName("ix_packaging_name");
        builder.HasOne(p => p.Supplier)
            .WithMany()
            .HasForeignKey(p => p.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Клиенты: имя, телефон, примечание.</summary>
public sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable("clients");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");
        builder.Property(c => c.Name).HasColumnName("name").IsRequired();
        builder.Property(c => c.Phone).HasColumnName("phone");
        builder.Property(c => c.Note).HasColumnName("note");
    }
}
