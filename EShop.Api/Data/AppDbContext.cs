using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using EShop.Api.Models;
using EShop.Api.Models.Items;
using EShop.Api.Models.Chat;

namespace EShop.Api.Data;

public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();
    public DbSet<ItemComment> ItemComments => Set<ItemComment>();
    public DbSet<ItemLike> ItemLikes => Set<ItemLike>();
    public DbSet<ItemSaved> ItemSaved => Set<ItemSaved>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<ItemReport> ItemReports => Set<ItemReport>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<TradeOffer> TradeOffers => Set<TradeOffer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Item>().UseTpcMappingStrategy();
        modelBuilder.Entity<Clothing>().ToTable("ClothingItems");
        modelBuilder.Entity<Electronics>().ToTable("ElectronicsItems");
        modelBuilder.Entity<Furniture>().ToTable("FurnitureItems");
        modelBuilder.Entity<Transport>().ToTable("TransportItems");
        modelBuilder.Entity<Footwear>().ToTable("FootwearItems");
        modelBuilder.Entity<Instrument>().ToTable("InstrumentItems");

        modelBuilder.Entity<ItemReport>()
            .HasIndex(report => new { report.ItemId, report.ReporterId, report.Status })
            .IsUnique()
            .HasFilter("\"ItemId\" IS NOT NULL AND \"Status\" = 'Active'");

        modelBuilder.Entity<ItemReport>()
            .HasIndex(report => new { report.CommentId, report.ReporterId, report.Status })
            .IsUnique()
            .HasFilter("\"CommentId\" IS NOT NULL AND \"Status\" = 'Active'");

        modelBuilder.Entity<ItemReport>()
            .Property(report => report.Status)
            .HasConversion<string>();

        modelBuilder.Entity<Shipment>()
            .Property(s => s.Method)
            .HasConversion<string>();

        modelBuilder.Entity<Shipment>()
            .Property(s => s.Status)
            .HasConversion<string>();

        modelBuilder.Entity<Shipment>()
            .HasIndex(s => s.SenderId);

        modelBuilder.Entity<Shipment>()
            .HasIndex(s => s.ReceiverId);

        modelBuilder.Entity<Shipment>()
            .HasIndex(s => s.TradeOfferId);

        modelBuilder.Entity<Shipment>()
            .HasIndex(s => s.ItemId)
            .IsUnique()
            .HasFilter("\"Status\" <> 'Cancelled'");

        modelBuilder.Entity<TradeOffer>()
            .Property(t => t.Status)
            .HasConversion<string>();

        modelBuilder.Entity<TradeOffer>()
            .HasIndex(t => t.ConversationId);
    }
}
