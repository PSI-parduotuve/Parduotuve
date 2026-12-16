export type ItemCategory =
    | "Clothing"
    | "Electronics"
    | "Furniture"
    | "Transport"
    | "Footwear"
    | "Instrument";

export interface ItemFilterState {
    searchQuery: string;
    selectedCondition: string;
    selectedCategory: ItemCategory | "";
    manufacturer: string;
    model: string;
    color: string;
    material: string;
    dimensions: string;
    instrumentType: string;
    size: string;
    shoeSize: string;
    year: string;
}

export interface ItemDto {
    id: number;
    name: string;
    condition: number | string;
    description?: string | null;
    ownerId?: string;

    itemType?: ItemCategory;

    size?: number | null;
    color?: string | null;
    manufacturer?: string | null;

    model?: string | null;

    material?: string | null;
    dimensions?: string | null;

    year?: number | null;

    shoeSize?: number | null;

    instrumentType?: string | null;
}

export interface Conversation {
    id: number;
    user1Id: string;
    user2Id: string;
    itemId: number;
    itemName?: string | null;
    lastMessageText?: string | null;
    lastMessageAt?: string | null;
    lastMessageSenderId?: string | null;
    hasUnread?: boolean;
}

export interface ChatMessage {
    id: number;
    conversationId: number;
    senderId: string;
    text: string;
    sentAt: string;
    isMine?: boolean;
}

export type DeliveryMethod = "ParcelLocker" | "Courier" | "PostOffice";

export type ShipmentStatus = "Created" | "Shipped" | "Arrived" | "Delivered" | "Cancelled";

export interface ShipmentResponse {
    id: number;
    itemId: number;
    itemName: string | null;
    senderId: string;
    receiverId: string;
    method: DeliveryMethod;
    recipientName: string;
    phoneNumber: string;
    destination: string;
    trackingCode: string | null;
    status: ShipmentStatus;
    createdAt: string;
    shippedAt: string | null;
    deliveredAt: string | null;
}

export interface CreateShipmentRequest {
    itemId: number;
    receiverId?: string;
    receiverEmail?: string;
    method: DeliveryMethod;
    recipientName: string;
    phoneNumber: string;
    destination: string;
    tradeOfferId?: number;
}

export type TradeOfferStatus = "Pending" | "Accepted" | "Rejected" | "Cancelled" | "Completed";

export interface TradeOfferResponse {
    id: number;
    conversationId: number;
    proposerId: string;
    receiverId: string;
    offeredItemId: number;
    offeredItemName: string | null;
    requestedItemId: number;
    requestedItemName: string | null;
    status: TradeOfferStatus;
    createdAt: string;
    respondedAt: string | null;
}

export interface CreateTradeOfferRequest {
    requestedItemId: number;
    offeredItemId: number;
    note?: string;
    conversationId?: number;
}
