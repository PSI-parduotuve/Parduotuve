using EShop.Api.Data;
using EShop.Api.DTO.Trades;
using EShop.Api.DTOs.Chat;
using EShop.Api.Enum;
using EShop.Api.Hubs;
using EShop.Api.Models;
using EShop.Api.Models.Chat;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EShop.Api.Services;

public sealed class TradeService : ITradeService
{
    private readonly AppDbContext _context;
    private readonly IHubContext<ChatHub> _hubContext;

    public TradeService(AppDbContext context, IHubContext<ChatHub> hubContext)
    {
        _context = context;
        _hubContext = hubContext;
    }

    public async Task<TradeOfferResponse> ProposeAsync(
        string proposerId,
        CreateTradeOfferRequest request)
    {
        var requestedItem = await _context.Items
            .FirstOrDefaultAsync(i => i.Id == request.RequestedItemId)
            ?? throw new KeyNotFoundException("Norimas daiktas nerastas.");

        var offeredItem = await _context.Items
            .FirstOrDefaultAsync(i => i.Id == request.OfferedItemId)
            ?? throw new KeyNotFoundException("Siūlomas daiktas nerastas.");

        if (offeredItem.OwnerId != proposerId)
            throw new UnauthorizedAccessException("Galite siūlyti tik savo daiktus.");

        if (string.IsNullOrWhiteSpace(requestedItem.OwnerId))
            throw new InvalidOperationException("Daiktas neturi savininko.");

        if (requestedItem.OwnerId == proposerId)
            throw new ArgumentException("Negalite siūlyti mainų pats sau.");

        if (await IsItemLockedAsync(requestedItem.Id) || await IsItemLockedAsync(offeredItem.Id))
            throw new InvalidOperationException("Vienas iš daiktų jau yra rezervuotas arba išsiųstas.");

        Conversation? conversation = null;

        if (request.ConversationId.HasValue)
        {
            conversation = await _context.Conversations.FirstOrDefaultAsync(c =>
                c.Id == request.ConversationId.Value &&
                ((c.User1Id == proposerId && c.User2Id == requestedItem.OwnerId) ||
                 (c.User1Id == requestedItem.OwnerId && c.User2Id == proposerId)));
        }

        conversation ??= await _context.Conversations
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync(c =>
                (c.User1Id == proposerId && c.User2Id == requestedItem.OwnerId) ||
                (c.User1Id == requestedItem.OwnerId && c.User2Id == proposerId));

        if (conversation is null)
        {
            conversation = new Conversation
            {
                User1Id = proposerId,
                User2Id = requestedItem.OwnerId,
                ItemId = requestedItem.Id
            };
            _context.Conversations.Add(conversation);
            await _context.SaveChangesAsync();
        }
        else
        {
            conversation.User1DeletedAt = null;
            conversation.User2DeletedAt = null;
        }

        var previousPendingInChat = await _context.TradeOffers
            .Where(t => t.ConversationId == conversation.Id && t.Status == TradeOfferStatus.Pending)
            .ToListAsync();

        foreach (var prev in previousPendingInChat)
        {
            if (prev.OfferedItemId == offeredItem.Id && prev.RequestedItemId == requestedItem.Id)
                throw new InvalidOperationException("Toks mainų pasiūlymas jau laukia patvirtinimo.");

            prev.Status = TradeOfferStatus.Rejected;
            prev.RespondedAt = DateTime.UtcNow;
        }

        var offer = new TradeOffer
        {
            ConversationId = conversation.Id,
            ProposerId = proposerId,
            ReceiverId = requestedItem.OwnerId,
            OfferedItemId = offeredItem.Id,
            RequestedItemId = requestedItem.Id,
            Status = TradeOfferStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.TradeOffers.Add(offer);

        var notePart = string.IsNullOrWhiteSpace(request.Note)
            ? string.Empty
            : $"\nŽinutė: {request.Note.Trim()}";

        var prefix = previousPendingInChat.Count > 0
            ? "Pateiktas naujas mainų pasiūlymas (kontrapasiūlymas)"
            : "Pateiktas mainų pasiūlymas";

        var message = new Message
        {
            ConversationId = conversation.Id,
            SenderId = proposerId,
            Text = $"{prefix}: siūlau „{offeredItem.Name}“ už „{requestedItem.Name}“.{notePart}",
            SentAt = DateTime.UtcNow
        };

        _context.Messages.Add(message);
        await _context.SaveChangesAsync();

        await BroadcastMessageAsync(conversation.Id, message);

        return MapToResponse(offer, offeredItem.Name, requestedItem.Name);
    }

    public async Task<List<TradeOfferResponse>> GetByConversationAsync(
        int conversationId,
        string currentUserId)
    {
        var isParticipant = await _context.Conversations.AnyAsync(c =>
            c.Id == conversationId &&
            (c.User1Id == currentUserId || c.User2Id == currentUserId));

        if (!isParticipant)
            throw new UnauthorizedAccessException("Neturite prieigos prie šio pokalbio.");

        var offers = await _context.TradeOffers
            .Where(t => t.ConversationId == conversationId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        var itemIds = offers
            .SelectMany(o => new[] { o.OfferedItemId, o.RequestedItemId })
            .Distinct()
            .ToList();

        var itemNames = await _context.Items
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Name);

        return offers
            .Select(o => MapToResponse(
                o,
                itemNames.GetValueOrDefault(o.OfferedItemId),
                itemNames.GetValueOrDefault(o.RequestedItemId)))
            .ToList();
    }

    public async Task<TradeOfferResponse> AcceptAsync(int tradeOfferId, string currentUserId)
    {
        var offer = await _context.TradeOffers
            .FirstOrDefaultAsync(t => t.Id == tradeOfferId)
            ?? throw new KeyNotFoundException("Mainų pasiūlymas nerastas.");

        if (offer.ReceiverId != currentUserId)
            throw new UnauthorizedAccessException("Mainų pasiūlymą gali priimti tik gavėjas.");

        if (offer.Status != TradeOfferStatus.Pending)
            throw new InvalidOperationException("Šis pasiūlymas jau nebegalioja.");

        if (await IsItemLockedAsync(offer.OfferedItemId) || await IsItemLockedAsync(offer.RequestedItemId))
            throw new InvalidOperationException("Vienas iš daiktų jau užrakintas kituose mainuose.");

        offer.Status = TradeOfferStatus.Accepted;
        offer.RespondedAt = DateTime.UtcNow;

        var competingOffers = await _context.TradeOffers
            .Where(t =>
                t.Id != offer.Id &&
                t.Status == TradeOfferStatus.Pending &&
                (t.OfferedItemId == offer.OfferedItemId ||
                 t.RequestedItemId == offer.OfferedItemId ||
                 t.OfferedItemId == offer.RequestedItemId ||
                 t.RequestedItemId == offer.RequestedItemId))
            .ToListAsync();

        foreach (var competing in competingOffers)
        {
            competing.Status = TradeOfferStatus.Rejected;
            competing.RespondedAt = DateTime.UtcNow;
        }

        var message = new Message
        {
            ConversationId = offer.ConversationId,
            SenderId = currentUserId,
            Text = "Gerai, keičiamės! Mainų pasiūlymas PRIIMTAS — abu daiktai rezervuoti, dabar sukuriame siuntas.",
            SentAt = DateTime.UtcNow
        };

        _context.Messages.Add(message);
        await _context.SaveChangesAsync();

        await BroadcastMessageAsync(offer.ConversationId, message);

        var offeredName = await GetItemNameAsync(offer.OfferedItemId);
        var requestedName = await GetItemNameAsync(offer.RequestedItemId);

        return MapToResponse(offer, offeredName, requestedName);
    }

    public async Task<TradeOfferResponse> RejectAsync(int tradeOfferId, string currentUserId)
    {
        var offer = await _context.TradeOffers
            .FirstOrDefaultAsync(t => t.Id == tradeOfferId)
            ?? throw new KeyNotFoundException("Mainų pasiūlymas nerastas.");

        if (offer.ReceiverId != currentUserId)
            throw new UnauthorizedAccessException("Pasiūlymą gali atmesti tik gavėjas.");

        if (offer.Status != TradeOfferStatus.Pending)
            throw new InvalidOperationException("Atmesti galima tik laukiantį pasiūlymą.");

        offer.Status = TradeOfferStatus.Rejected;
        offer.RespondedAt = DateTime.UtcNow;

        var message = new Message
        {
            ConversationId = offer.ConversationId,
            SenderId = currentUserId,
            Text = "Šis mainų pasiūlymas atmestas (galite pasiūlyti kitą daiktą mainams).",
            SentAt = DateTime.UtcNow
        };

        _context.Messages.Add(message);
        await _context.SaveChangesAsync();
        await BroadcastMessageAsync(offer.ConversationId, message);

        return MapToResponse(
            offer,
            await GetItemNameAsync(offer.OfferedItemId),
            await GetItemNameAsync(offer.RequestedItemId));
    }

    public async Task<TradeOfferResponse> CancelAsync(int tradeOfferId, string currentUserId)
    {
        var offer = await _context.TradeOffers
            .FirstOrDefaultAsync(t => t.Id == tradeOfferId)
            ?? throw new KeyNotFoundException("Mainų pasiūlymas nerastas.");

        if (offer.ProposerId != currentUserId && offer.ReceiverId != currentUserId)
            throw new UnauthorizedAccessException("Neturite teisės atšaukti šių mainų.");

        if (offer.Status is TradeOfferStatus.Completed or TradeOfferStatus.Cancelled or TradeOfferStatus.Rejected)
            throw new InvalidOperationException("Šių mainų atšaukti nebegalima.");

        var linkedShipments = await _context.Shipments
            .Where(s => s.TradeOfferId == offer.Id && s.Status != ShipmentStatus.Cancelled)
            .ToListAsync();

        if (linkedShipments.Any(s => s.Status != ShipmentStatus.Created))
            throw new InvalidOperationException(
                "Negalima atšaukti mainų, nes bent vienas daiktas jau yra išsiųstas.");

        foreach (var shipment in linkedShipments)
        {
            shipment.Status = ShipmentStatus.Cancelled;
        }

        offer.Status = TradeOfferStatus.Cancelled;
        offer.RespondedAt = DateTime.UtcNow;

        var message = new Message
        {
            ConversationId = offer.ConversationId,
            SenderId = currentUserId,
            Text = "Mainai atšaukti — abu daiktai vėl grąžinti į katalogą.",
            SentAt = DateTime.UtcNow
        };

        _context.Messages.Add(message);
        await _context.SaveChangesAsync();
        await BroadcastMessageAsync(offer.ConversationId, message);

        return MapToResponse(
            offer,
            await GetItemNameAsync(offer.OfferedItemId),
            await GetItemNameAsync(offer.RequestedItemId));
    }

    private async Task<bool> IsItemLockedAsync(int itemId)
    {
        var inActiveTrade = await _context.TradeOffers.AnyAsync(t =>
            (t.Status == TradeOfferStatus.Accepted || t.Status == TradeOfferStatus.Completed) &&
            (t.OfferedItemId == itemId || t.RequestedItemId == itemId));

        if (inActiveTrade)
            return true;

        return await _context.Shipments.AnyAsync(s =>
            s.ItemId == itemId && s.Status != ShipmentStatus.Cancelled);
    }

    private Task<string?> GetItemNameAsync(int itemId) =>
        _context.Items
            .Where(i => i.Id == itemId)
            .Select(i => i.Name)
            .FirstOrDefaultAsync();

    private Task BroadcastMessageAsync(int conversationId, Message message)
    {
        var dto = new MessageDto
        {
            Id = message.Id,
            ConversationId = message.ConversationId,
            SenderId = message.SenderId,
            Text = message.Text,
            SentAt = message.SentAt,
            IsMine = false
        };

        return _hubContext.Clients
            .Group($"conversation_{conversationId}")
            .SendAsync("ReceiveMessage", dto);
    }

    private static TradeOfferResponse MapToResponse(
        TradeOffer o,
        string? offeredName,
        string? requestedName) =>
        new(
            o.Id,
            o.ConversationId,
            o.ProposerId,
            o.ReceiverId,
            o.OfferedItemId,
            offeredName,
            o.RequestedItemId,
            requestedName,
            o.Status,
            o.CreatedAt,
            o.RespondedAt);
}
