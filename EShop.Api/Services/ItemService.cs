using EShop.Api.Data;
using EShop.Api.Enum;
using EShop.Api.Models;
using EShop.Api.Generics;
using EShop.Api.Models.Items;
using EShop.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using EShop.Api.DTO;
using EShop.Api.Factories;

namespace EShop.Api.Services;

public class ItemService : IItemService
{
    private readonly AppDbContext _context;
    private readonly ItemFilterRegistry<Item> _filterRegistry;

    public ItemService(
        AppDbContext context,
        ItemFilterRegistry<Item> filterRegistry)
    {
        _context = context;
        _filterRegistry = filterRegistry;

        _filterRegistry.Register<Clothing>("clothing", ApplyClothingFilters);
        _filterRegistry.Register<Electronics>("electronics", ApplyElectronicsFilters);
        _filterRegistry.Register<Furniture>("furniture", ApplyFurnitureFilters);
        _filterRegistry.Register<Transport>("transport", ApplyTransportFilters);
        _filterRegistry.Register<Footwear>("footwear", ApplyFootwearFilters);
        _filterRegistry.Register<Instrument>("instrument", ApplyInstrumentFilters);
    }

    private IQueryable<Item> QueryAvailableItems()
    {
        return _context.Items
            .Where(item =>
                !_context.Shipments.Any(s =>
                    s.ItemId == item.Id &&
                    s.Status != ShipmentStatus.Cancelled) &&
                !_context.TradeOffers.Any(t =>
                    (t.Status == TradeOfferStatus.Accepted ||
                     t.Status == TradeOfferStatus.Completed) &&
                    (t.OfferedItemId == item.Id || t.RequestedItemId == item.Id)));
    }

    private async Task<bool> IsItemLockedAsync(int itemId)
    {
        var hasActiveShipment = await _context.Shipments
            .AnyAsync(s => s.ItemId == itemId && s.Status != ShipmentStatus.Cancelled);

        if (hasActiveShipment)
            return true;

        return await _context.TradeOffers.AnyAsync(t =>
            (t.Status == TradeOfferStatus.Accepted ||
             t.Status == TradeOfferStatus.Completed) &&
            (t.OfferedItemId == itemId || t.RequestedItemId == itemId));
    }

    public async Task<List<Item>> GetAllAsync()
    {
        return await QueryAvailableItems().ToListAsync();
    }

    public async Task<List<Item>> GetFilteredAsync(ItemFilter filter)
    {
        var query = QueryAvailableItems();

        if (!string.IsNullOrWhiteSpace(filter.Name))
        {
            var name = filter.Name.Trim();
            query = query.Where(item => EF.Functions.ILike(item.Name, $"%{name}%"));
        }

        if (filter.Condition.HasValue)
        {
            query = query.Where(item => item.Condition == filter.Condition.Value);
        }

        var itemType = filter.ItemType?.Trim().ToLowerInvariant();
        query = _filterRegistry.Apply(query, itemType, filter);

        return await query.ToListAsync();
    }

    public async Task<Item?> GetByIdAsync(int id)
    {
        return await _context.Items.FirstOrDefaultAsync(item => item.Id == id);
    }

    public async Task<List<Item>> GetByOwnerAsync(string ownerId)
    {
        return await QueryAvailableItems()
            .Where(item => item.OwnerId == ownerId)
            .ToListAsync();
    }

    public async Task<Item> AddAsync(Item item)
    {
        _context.Items.Add(item);
        await _context.SaveChangesAsync();
        return item;
    }

    public async Task<List<Item>> AddRangeAsync(List<Item> items)
    {
        _context.Items.AddRange(items);
        await _context.SaveChangesAsync();
        return items;
    }

    public async Task<bool> DeleteAsync(int id, string ownerId)
    {
        var item = await _context.Items
            .FirstOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId);

        if (item == null)
            return false;

        if (await IsItemLockedAsync(id))
            throw new InvalidOperationException(
                "Negalima ištrinti daikto, kuris dalyvauja patvirtintuose mainuose arba siuntoje.");

        var pendingOffers = await _context.TradeOffers
            .Where(t => t.Status == TradeOfferStatus.Pending &&
                        (t.OfferedItemId == id || t.RequestedItemId == id))
            .ToListAsync();

        foreach (var offer in pendingOffers)
        {
            offer.Status = TradeOfferStatus.Cancelled;
            offer.RespondedAt = DateTime.UtcNow;
        }

        _context.Items.Remove(item);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsStaffAsync(int id)
    {
        var item = await _context.Items.FirstOrDefaultAsync(item => item.Id == id);
        if (item is null)
            return false;

        var reports = _context.ItemReports.Where(report => report.ItemId == id);
        var comments = _context.ItemComments.Where(comment => comment.ItemId == id);
        var likes = _context.ItemLikes.Where(like => like.ItemId == id);
        var savedItems = _context.ItemSaved.Where(saved => saved.ItemId == id);

        _context.ItemReports.RemoveRange(reports);
        _context.ItemComments.RemoveRange(comments);
        _context.ItemLikes.RemoveRange(likes);
        _context.ItemSaved.RemoveRange(savedItems);
        _context.Items.Remove(item);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateAsync(int id, UpdateItemRequest request, string ownerId)
    {
        var item = await _context.Items.FirstOrDefaultAsync(
            i => i.Id == id && i.OwnerId == ownerId);

        if (item is null)
            return false;

        if (await IsItemLockedAsync(id))
            throw new InvalidOperationException(
                "Negalima redaguoti daikto, kuris jau dalyvauja patvirtintuose mainuose.");

        ItemFactory.Update(item, request);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateAsStaffAsync(int id, UpdateItemRequest request)
    {
        var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == id);
        if (item is null)
            return false;

        ItemFactory.Update(item, request);
        await _context.SaveChangesAsync();
        return true;
    }

    private static IQueryable<Clothing> ApplyClothingFilters(IQueryable<Clothing> query, ItemFilter filter)
    {
        if (filter.Size.HasValue)
            query = query.Where(item => item.Size == filter.Size.Value);

        query = WhereContains(query, filter.Color, nameof(Clothing.Color));
        return WhereContains(query, filter.Manufacturer, nameof(Clothing.Manufacturer));
    }

    private static IQueryable<Electronics> ApplyElectronicsFilters(IQueryable<Electronics> query, ItemFilter filter)
    {
        query = WhereContains(query, filter.Manufacturer, nameof(Electronics.Manufacturer));
        query = WhereContains(query, filter.Model, nameof(Electronics.Model));
        return WhereContains(query, filter.Color, nameof(Electronics.Color));
    }

    private static IQueryable<Furniture> ApplyFurnitureFilters(IQueryable<Furniture> query, ItemFilter filter)
    {
        query = WhereContains(query, filter.Material, nameof(Furniture.Material));
        query = WhereContains(query, filter.Color, nameof(Furniture.Color));
        return WhereContains(query, filter.Dimensions, nameof(Furniture.Dimensions));
    }

    private static IQueryable<Transport> ApplyTransportFilters(IQueryable<Transport> query, ItemFilter filter)
    {
        query = WhereContains(query, filter.Manufacturer, nameof(Transport.Manufacturer));
        query = WhereContains(query, filter.Model, nameof(Transport.Model));

        if (filter.Year.HasValue)
            query = query.Where(item => item.Year == filter.Year.Value);

        return query;
    }

    private static IQueryable<Footwear> ApplyFootwearFilters(IQueryable<Footwear> query, ItemFilter filter)
    {
        if (filter.ShoeSize.HasValue)
            query = query.Where(item => item.ShoeSize == filter.ShoeSize.Value);

        query = WhereContains(query, filter.Color, nameof(Footwear.Color));
        return WhereContains(query, filter.Manufacturer, nameof(Footwear.Manufacturer));
    }

    private static IQueryable<Instrument> ApplyInstrumentFilters(IQueryable<Instrument> query, ItemFilter filter)
    {
        query = WhereContains(query, filter.InstrumentType, nameof(Instrument.InstrumentType));
        query = WhereContains(query, filter.Manufacturer, nameof(Instrument.Manufacturer));

        if (filter.Year.HasValue)
            query = query.Where(item => item.Year == filter.Year.Value);

        return query;
    }

    private static IQueryable<TItem> WhereContains<TItem>(
        IQueryable<TItem> query,
        string? value,
        string propertyName)
        where TItem : Item
    {
        if (string.IsNullOrWhiteSpace(value))
            return query;

        var searchValue = value.Trim();
        return query.Where(item =>
            EF.Functions.ILike(
                EF.Property<string>(item, propertyName),
                $"%{searchValue}%"));
    }
}