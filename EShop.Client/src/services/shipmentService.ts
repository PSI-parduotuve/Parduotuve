import type { CreateShipmentRequest, ShipmentResponse } from "../types";

const API = "http://localhost:5145/api/Shipments";

async function handleResponse<T>(response: Response): Promise<T> {
    if (!response.ok) {
        const error = await response.text();
        throw new Error(error || `HTTP klaida: ${response.status}`);
    }
    return response.json() as Promise<T>;
}

export async function createShipment(
    request: CreateShipmentRequest
): Promise<ShipmentResponse> {
    const response = await fetch(API, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "include",
        body: JSON.stringify(request),
    });
    return handleResponse<ShipmentResponse>(response);
}

export async function getMyShipments(): Promise<ShipmentResponse[]> {
    const response = await fetch(`${API}/mine`, {
        credentials: "include",
    });
    return handleResponse<ShipmentResponse[]>(response);
}

export async function markAsShipped(
    id: number,
    trackingCode?: string
): Promise<ShipmentResponse> {
    const response = await fetch(`${API}/${id}/ship`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "include",
        body: JSON.stringify({ trackingCode: trackingCode?.trim() || null }),
    });
    return handleResponse<ShipmentResponse>(response);
}

export async function simulateArrival(id: number): Promise<ShipmentResponse> {
    const response = await fetch(`${API}/${id}/simulate-arrival`, {
        method: "POST",
        credentials: "include",
    });
    return handleResponse<ShipmentResponse>(response);
}

export async function confirmReceived(id: number): Promise<ShipmentResponse> {
    const response = await fetch(`${API}/${id}/confirm-received`, {
        method: "POST",
        credentials: "include",
    });
    return handleResponse<ShipmentResponse>(response);
}

export async function cancelShipment(id: number): Promise<void> {
    const response = await fetch(`${API}/${id}/cancel`, {
        method: "POST",
        credentials: "include",
    });
    if (!response.ok) {
        const error = await response.text();
        throw new Error(error || `HTTP klaida: ${response.status}`);
    }
}