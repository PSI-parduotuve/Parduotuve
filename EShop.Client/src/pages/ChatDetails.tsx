import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import type {
    ChatMessage,
    ShipmentResponse,
    TradeOfferResponse,
} from "../types";
import * as signalR from "@microsoft/signalr";
import { useAuth } from "../AuthContextValue";
import { getConversations } from "../services/chatService";
import {
    acceptTradeOffer,
    cancelTradeOffer,
    getTradeOffersByConversation,
    rejectTradeOffer,
} from "../services/tradeService";
import { getMyShipments } from "../services/shipmentService";
import CreateShipmentModal from "../components/CreateShipmentModal";

const API = "http://localhost:5145/api/Chat";

export default function ChatDetails() {
    const { conversationId } = useParams<{ conversationId: string }>();
    const { user } = useAuth();
    const currentUserId = user?.id;

    const [messages, setMessages] = useState<ChatMessage[]>([]);
    const [text, setText] = useState("");
    const [loading, setLoading] = useState(true);
    const [sending, setSending] = useState(false);
    const [error, setError] = useState<string | null>(null);

    const [chatInfo, setChatInfo] = useState<{
        itemId: number;
        itemName: string | null;
        receiverId: string;
    } | null>(null);

    const [offers, setOffers] = useState<TradeOfferResponse[]>([]);
    const [shipments, setShipments] = useState<ShipmentResponse[]>([]);
    const [busyOfferId, setBusyOfferId] = useState<number | null>(null);

    const [shipmentModalData, setShipmentModalData] = useState<{
        itemId: number;
        itemName: string | null;
        tradeOfferId: number;
    } | null>(null);

    const refreshTradeState = useCallback(async () => {
        if (!conversationId) return;
        try {
            const [loadedOffers, loadedShipments] = await Promise.all([
                getTradeOffersByConversation(Number(conversationId)),
                getMyShipments(),
            ]);
            setOffers(loadedOffers);
            setShipments(loadedShipments);
        } catch (err) {
            console.error("Klaida atnaujinant mainų būseną:", err);
        }
    }, [conversationId]);

    useEffect(() => {
        if (!conversationId || !currentUserId) return;

        let active = true;
        const convIdNum = Number(conversationId);

        Promise.all([
            getConversations(),
            getTradeOffersByConversation(convIdNum),
            getMyShipments(),
        ])
            .then(([list, loadedOffers, loadedShipments]) => {
                if (!active) return;

                const conv = list.find((c) => c.id === convIdNum);
                if (conv) {
                    const otherUserId =
                        conv.user1Id === currentUserId ? conv.user2Id : conv.user1Id;

                    setChatInfo({
                        itemId: conv.itemId,
                        itemName: conv.itemName ?? null,
                        receiverId: otherUserId,
                    });
                }

                setOffers(loadedOffers);
                setShipments(loadedShipments);
            })
            .catch(() => { });

        return () => {
            active = false;
        };
    }, [conversationId, currentUserId]);

    useEffect(() => {
        if (!conversationId) return;

        const connection = new signalR.HubConnectionBuilder()
            .withUrl("http://localhost:5145/hubs/chat", {
                withCredentials: true,
            })
            .withAutomaticReconnect()
            .build();

        const handleReceiveMessage = (message: ChatMessage) => {
            setMessages((currentMessages) => {
                if (currentMessages.some((m) => m.id === message.id)) {
                    return currentMessages;
                }
                return [...currentMessages, message];
            });
            void refreshTradeState();
        };

        connection.on("ReceiveMessage", handleReceiveMessage);

        async function startConnection() {
            try {
                await connection.start();
                await connection.invoke("JoinConversation", Number(conversationId));
            } catch (error) {
                console.error("SignalR prisijungimo klaida:", error);
            }
        }

        connection.onreconnected(async () => {
            try {
                await connection.invoke("JoinConversation", Number(conversationId));
            } catch (error) {
                console.error("Nepavyko vėl prisijungti prie pokalbio:", error);
            }
        });

        startConnection();

        return () => {
            connection.off("ReceiveMessage", handleReceiveMessage);
            connection.stop();
        };
    }, [conversationId, refreshTradeState]);

    useEffect(() => {
        async function loadMessages() {
            try {
                const res = await fetch(
                    `${API}/conversations/${conversationId}/messages`,
                    { credentials: "include" }
                );

                if (!res.ok) {
                    throw new Error("Nepavyko gauti žinučių.");
                }

                const data: ChatMessage[] = await res.json();

                setMessages((currentMessages) => {
                    const messagesMap = new Map(
                        currentMessages.map((message) => [message.id, message])
                    );

                    for (const message of data) {
                        messagesMap.set(message.id, message);
                    }

                    return Array.from(messagesMap.values()).sort(
                        (a, b) =>
                            new Date(a.sentAt).getTime() -
                            new Date(b.sentAt).getTime()
                    );
                });
            } catch (error) {
                console.error("Klaida gaunant žinutes:", error);
                setError("Nepavyko gauti žinučių.");
            } finally {
                setLoading(false);
            }
        }

        loadMessages();
    }, [conversationId]);

    async function handleSendMessage(event: React.FormEvent) {
        event.preventDefault();
        if (!text.trim()) return;

        setSending(true);
        try {
            const res = await fetch(
                `${API}/conversations/${conversationId}/messages`,
                {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    credentials: "include",
                    body: JSON.stringify({ text: text.trim() }),
                }
            );

            if (!res.ok) {
                throw new Error("Nepavyko išsiųsti žinutės.");
            }

            setText("");
        } catch (error) {
            console.error("Klaida siunčiant žinutę:", error);
            setError("Nepavyko išsiųsti žinutės.");
        } finally {
            setSending(false);
        }
    }

    async function handleAccept(offerId: number) {
        setBusyOfferId(offerId);
        setError(null);
        try {
            await acceptTradeOffer(offerId);
            await refreshTradeState();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko priimti mainų.");
        } finally {
            setBusyOfferId(null);
        }
    }

    async function handleReject(offerId: number) {
        setBusyOfferId(offerId);
        setError(null);
        try {
            await rejectTradeOffer(offerId);
            await refreshTradeState();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko atmesti mainų.");
        } finally {
            setBusyOfferId(null);
        }
    }

    async function handleCancel(offerId: number) {
        if (
            !window.confirm(
                "Ar tikrai norite atšaukti šiuos mainus? Abu daiktai bus atrakinti."
            )
        ) {
            return;
        }
        setBusyOfferId(offerId);
        setError(null);
        try {
            await cancelTradeOffer(offerId);
            await refreshTradeState();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko atšaukti mainų.");
        } finally {
            setBusyOfferId(null);
        }
    }

    if (loading) {
        return (
            <div className="container mt-4">
                <div className="alert alert-info">Kraunamos žinutės...</div>
            </div>
        );
    }

    const activeOffer = offers.find(
        (o) =>
            o.status === "Pending" ||
            o.status === "Accepted" ||
            o.status === "Completed"
    );

    const myItemInOffer = activeOffer
        ? activeOffer.proposerId === currentUserId
            ? { id: activeOffer.offeredItemId, name: activeOffer.offeredItemName }
            : { id: activeOffer.requestedItemId, name: activeOffer.requestedItemName }
        : null;

    const theirItemInOffer = activeOffer
        ? activeOffer.proposerId === currentUserId
            ? { id: activeOffer.requestedItemId, name: activeOffer.requestedItemName }
            : { id: activeOffer.offeredItemId, name: activeOffer.offeredItemName }
        : null;

    const myShipment = myItemInOffer
        ? shipments.find(
            (s) => s.itemId === myItemInOffer.id && s.status !== "Cancelled"
        )
        : undefined;

    const theirShipment = theirItemInOffer
        ? shipments.find(
            (s) => s.itemId === theirItemInOffer.id && s.status !== "Cancelled"
        )
        : undefined;

    return (
        <div className="container mt-4">
            <div className="d-flex justify-content-between align-items-center flex-wrap gap-2 mb-3">
                <Link to="/chats" className="btn btn-secondary btn-sm">
                    ← Atgal į pokalbius
                </Link>
            </div>

            <h2 className="mb-3">
                Pokalbis {chatInfo?.itemName ? `dėl: ${chatInfo.itemName}` : ""}
            </h2>

            {error && <div className="alert alert-danger">{error}</div>}

            {activeOffer && (
                <div className="card border-success mb-3 shadow-sm">
                    <div className="card-header bg-success text-white d-flex justify-content-between align-items-center">
                        <strong>Mainų susitarimas #{activeOffer.id}</strong>
                        <span className="badge bg-light text-dark">
                            {activeOffer.status === "Pending" &&
                                "Laukiama patvirtinimo"}
                            {activeOffer.status === "Accepted" &&
                                "Patvirtinta — vykdomas siuntimas"}
                            {activeOffer.status === "Completed" &&
                                "Mainai sėkmingai įvykdyti"}
                        </span>
                    </div>
                    <div className="card-body">
                        <p className="mb-2">
                            <strong>Jūs atiduodate:</strong>{" "}
                            {myItemInOffer?.name ?? `#${myItemInOffer?.id}`}{" | "}
                            <strong>Jūs gaunate:</strong>{" "}
                            {theirItemInOffer?.name ?? `#${theirItemInOffer?.id}`}
                        </p>

                        {activeOffer.status === "Pending" && (
                            <div className="d-flex flex-wrap gap-2 align-items-center">
                                {activeOffer.receiverId === currentUserId ? (
                                    <>
                                        <button
                                            type="button"
                                            className="btn btn-success btn-sm"
                                            disabled={busyOfferId === activeOffer.id}
                                            onClick={() =>
                                                void handleAccept(activeOffer.id)
                                            }
                                        >
                                            Priimti mainus
                                        </button>
                                        <button
                                            type="button"
                                            className="btn btn-outline-danger btn-sm"
                                            disabled={busyOfferId === activeOffer.id}
                                            onClick={() =>
                                                void handleReject(activeOffer.id)
                                            }
                                        >
                                            Atmesti
                                        </button>
                                    </>
                                ) : (
                                    <>
                                        <span className="text-muted small">
                                            Laukiama, kol pašnekovas patvirtins mainus (siuntimas bus atrakintas po patvirtinimo).
                                        </span>
                                        <button
                                            type="button"
                                            className="btn btn-outline-secondary btn-sm"
                                            disabled={busyOfferId === activeOffer.id}
                                            onClick={() =>
                                                void handleCancel(activeOffer.id)
                                            }
                                        >
                                            Atšaukti pasiūlymą
                                        </button>
                                    </>
                                )}
                            </div>
                        )}

                        {activeOffer.status === "Accepted" && myItemInOffer && (
                            <div className="border-top pt-2 mt-2 d-flex flex-column gap-2">
                                <div className="d-flex justify-content-between align-items-center flex-wrap gap-2">
                                    <div>
                                        <strong>
                                            Jūsų siunta ({myItemInOffer.name}):
                                        </strong>{" "}
                                        {myShipment ? (
                                            <span className="badge bg-primary">
                                                Sukurta ({myShipment.status})
                                            </span>
                                        ) : (
                                            <span className="badge bg-warning text-dark">
                                                Dar nesukurta
                                            </span>
                                        )}
                                    </div>
                                    {!myShipment && (
                                        <button
                                            type="button"
                                            className="btn btn-success btn-sm"
                                            onClick={() =>
                                                setShipmentModalData({
                                                    itemId: myItemInOffer.id,
                                                    itemName: myItemInOffer.name,
                                                    tradeOfferId: activeOffer.id,
                                                })
                                            }
                                        >
                                            Sukurti siuntą: {myItemInOffer.name}
                                        </button>
                                    )}
                                </div>

                                <div className="d-flex justify-content-between align-items-center flex-wrap gap-2">
                                    <div>
                                        <strong>
                                            Pašnekovo siunta ({theirItemInOffer?.name}):
                                        </strong>{" "}
                                        {theirShipment ? (
                                            <span className="badge bg-info text-dark">
                                                {theirShipment.status}
                                            </span>
                                        ) : (
                                            <span className="text-muted small">
                                                Pašnekovas dar neužpildė siuntos duomenų
                                            </span>
                                        )}
                                    </div>

                                    {(!myShipment || myShipment.status === "Created") &&
                                        (!theirShipment ||
                                            theirShipment.status === "Created") && (
                                            <button
                                                type="button"
                                                className="btn btn-outline-danger btn-sm"
                                                disabled={busyOfferId === activeOffer.id}
                                                onClick={() =>
                                                    void handleCancel(activeOffer.id)
                                                }
                                            >
                                                Atšaukti mainus
                                            </button>
                                        )}
                                </div>

                                <div className="small">
                                    Siuntų išsiuntimą ir gavimo patvirtinimą valdykite skiltyje{" "}
                                    <Link to="/shipments">Siuntos</Link>.
                                </div>
                            </div>
                        )}
                    </div>
                </div>
            )}

            <div
                className="card p-3 mb-3"
                style={{
                    minHeight: "320px",
                    maxHeight: "480px",
                    overflowY: "auto",
                }}
            >
                {messages.length === 0 ? (
                    <p className="text-muted text-center">
                        Pokalbyje dar nėra žinučių.
                    </p>
                ) : (
                    messages.map((message) => {
                        const isMine = message.senderId === currentUserId;

                        return (
                            <div
                                key={message.id}
                                className={`d-flex mb-3 ${isMine
                                        ? "justify-content-end"
                                        : "justify-content-start"
                                    }`}
                            >
                                <div
                                    className={`p-3 rounded ${isMine
                                            ? "bg-primary text-white"
                                            : "bg-light"
                                        }`}
                                    style={{ maxWidth: "70%" }}
                                >
                                    <div style={{ whiteSpace: "pre-line" }}>
                                        {message.text}
                                    </div>

                                    <small
                                        className={
                                            isMine
                                                ? "text-white-50"
                                                : "text-muted"
                                        }
                                    >
                                        {new Date(message.sentAt).toLocaleString()}
                                    </small>
                                </div>
                            </div>
                        );
                    })
                )}
            </div>

            <form onSubmit={handleSendMessage} className="d-flex gap-2">
                <input
                    type="text"
                    className="form-control"
                    placeholder="Rašykite žinutę..."
                    value={text}
                    onChange={(event) => setText(event.target.value)}
                    disabled={sending}
                />

                <button
                    type="submit"
                    className="btn btn-primary"
                    disabled={sending || !text.trim()}
                >
                    {sending ? "Siunčiama..." : "Siųsti"}
                </button>
            </form>

            {shipmentModalData && chatInfo && (
                <CreateShipmentModal
                    itemId={shipmentModalData.itemId}
                    itemName={shipmentModalData.itemName}
                    defaultReceiverId={chatInfo.receiverId}
                    tradeOfferId={shipmentModalData.tradeOfferId}
                    onClose={() => setShipmentModalData(null)}
                    onCreated={() => {
                        void refreshTradeState();
                        alert(
                            "Siunta sukurta! Dabar pažymėkite ją kaip išsiųstą skiltyje „Siuntos“."
                        );
                    }}
                />
            )}
        </div>
    );
}
