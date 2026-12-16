import type { CreateTradeOfferRequest, TradeOfferResponse } from "../types";

const API = "http://localhost:5145/api/Trades";

async function handleResponse<T>(response: Response): Promise<T> {
    if (!response.ok) {
        const error = await response.text();
        throw new Error(error || `HTTP klaida: ${response.status}`);
    }
    return response.json() as Promise<T>;
}

export async function proposeTrade(
    request: CreateTradeOfferRequest
): Promise<TradeOfferResponse> {
    const response = await fetch(API, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "include",
        body: JSON.stringify(request),
    });
    return handleResponse<TradeOfferResponse>(response);
}

export async function getTradeOffersByConversation(
    conversationId: number
): Promise<TradeOfferResponse[]> {
    const response = await fetch(`${API}/conversation/${conversationId}`, {
        credentials: "include",
    });
    return handleResponse<TradeOfferResponse[]>(response);
}

export async function acceptTradeOffer(id: number): Promise<TradeOfferResponse> {
    const response = await fetch(`${API}/${id}/accept`, {
        method: "POST",
        credentials: "include",
    });
    return handleResponse<TradeOfferResponse>(response);
}

export async function rejectTradeOffer(id: number): Promise<TradeOfferResponse> {
    const response = await fetch(`${API}/${id}/reject`, {
        method: "POST",
        credentials: "include",
    });
    return handleResponse<TradeOfferResponse>(response);
}

export async function cancelTradeOffer(id: number): Promise<TradeOfferResponse> {
    const response = await fetch(`${API}/${id}/cancel`, {
        method: "POST",
        credentials: "include",
    });
    return handleResponse<TradeOfferResponse>(response);
}
