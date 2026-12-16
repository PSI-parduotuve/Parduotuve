import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import type {
    ChatMessage,
    ItemDto,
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
    proposeTrade,
    rejectTradeOffer,
} from "../services/tradeService";
import { getMyShipments } from "../services/shipmentService";
import CreateShipmentModal from "../components/CreateShipmentModal";

const API = "http://localhost:5145/api/Chat";

function markConversationAsRead(userId: string | undefined, conversationId: number) {
    if (!userId) return;
    try {
        const key = `chat_last_read_${userId}`;
        const raw = localStorage.getItem(key);
        const map = raw ? (JSON.parse(raw) as Record<number, number>) : {};
        map[conversationId] = Date.now() + 2000;
        localStorage.setItem(key, JSON.stringify(map));
    } catch (err) {
        console.error(err);
    }
}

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

    const [myAvailableItems, setMyAvailableItems] = useState<ItemDto[]>([]);
    const [theirAvailableItems, setTheirAvailableItems] = useState<ItemDto[]>([]);
    const [selectedMyItemId, setSelectedMyItemId] = useState<number | "">("");
    const [selectedTheirItemId, setSelectedTheirItemId] = useState<number | "">("");
    const [offerNote, setOfferNote] = useState("");
    const [showTradeModal, setShowTradeModal] = useState(false);
    const [submittingOffer, setSubmittingOffer] = useState(false);

    const [offers, setOffers] = useState<TradeOfferResponse[]>([]);
    const [shipments, setShipments] = useState<ShipmentResponse[]>([]);
    const [busyOfferId, setBusyOfferId] = useState<number | null>(null);

    const [shipmentModalData, setShipmentModalData] = useState<{
        itemId: number;
        itemName: string | null;
        tradeOfferId: number;
    } | null>(null);

    const reloadMessages = useCallback(async () => {
        if (!conversationId) return;
        try {
            const res = await fetch(
                `${API}/conversations/${conversationId}/messages`,
                { credentials: "include" }
            );
            if (!res.ok) return;
            const data: ChatMessage[] = await res.json();
            markConversationAsRead(currentUserId, Number(conversationId));

            setMessages((currentMessages) => {
                const messagesMap = new Map(
                    currentMessages.map((message) => [message.id, message])
                );
                for (const message of data) {
                    messagesMap.set(message.id, message);
                }
                return Array.from(messagesMap.values()).sort(
                    (a, b) =>
                        new Date(a.sentAt).getTime() - new Date(b.sentAt).getTime()
                );
            });
        } catch (err) {
            console.error(err);
        }
    }, [conversationId, currentUserId]);

    const loadCatalogItemsForUsers = useCallback(
        async (otherUserId: string, preferredTheirItemId?: number) => {
            try {
                const [mineRes, allRes] = await Promise.all([
                    fetch("http://localhost:5145/api/items/mine", {
                        credentials: "include",
                    }),
                    fetch("http://localhost:5145/api/items", {
                        credentials: "include",
                    }),
                ]);

                if (mineRes.ok) {
                    const mine: ItemDto[] = await mineRes.json();
                    setMyAvailableItems(mine);
                    if (mine.length > 0) {
                        setSelectedMyItemId(mine[0].id);
                    }
                }

                if (allRes.ok) {
                    const all: ItemDto[] = await allRes.json();
                    const partnerItems = all.filter((i) => i.ownerId === otherUserId);
                    setTheirAvailableItems(partnerItems);
                    if (partnerItems.length > 0) {
                        const preferred = partnerItems.find(
                            (p) => p.id === preferredTheirItemId
                        );
                        setSelectedTheirItemId(
                            preferred ? preferred.id : partnerItems[0].id
                        );
                    }
                }
            } catch (err) {
                console.error(err);
            }
        },
        []
    );

    const refreshTradeState = useCallback(async () => {
        if (!conversationId) return;
        try {
            const [loadedOffers, loadedShipments] = await Promise.all([
                getTradeOffersByConversation(Number(conversationId)),
                getMyShipments(),
            ]);
            setOffers(loadedOffers);
            setShipments(loadedShipments);
            await reloadMessages();
        } catch (err) {
            console.error("Klaida atnaujinant mainų būseną:", err);
        }
    }, [conversationId, reloadMessages]);

    useEffect(() => {
        if (!conversationId || !currentUserId) return;

        let active = true;
        const convIdNum = Number(conversationId);
        markConversationAsRead(currentUserId, convIdNum);

        Promise.all([
            getConversations(),
            getTradeOffersByConversation(convIdNum),
            getMyShipments(),
        ])
            .then(async ([list, loadedOffers, loadedShipments]) => {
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

                    await loadCatalogItemsForUsers(otherUserId, conv.itemId);
                }

                if (active) {
                    setOffers(loadedOffers);
                    setShipments(loadedShipments);
                }
            })
            .catch((err) => {
                console.error("Klaida kraunant pokalbio informaciją:", err);
            });

        return () => {
            active = false;
        };
    }, [conversationId, currentUserId, loadCatalogItemsForUsers]);

    useEffect(() => {
        if (!conversationId) return;
        const convIdNum = Number(conversationId);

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
            markConversationAsRead(currentUserId, convIdNum);
            void refreshTradeState();
        };

        connection.on("ReceiveMessage", handleReceiveMessage);

        async function startConnection() {
            try {
                await connection.start();
                await connection.invoke("JoinConversation", convIdNum);
            } catch (error) {
                console.error("SignalR prisijungimo klaida:", error);
            }
        }

        connection.onreconnected(async () => {
            try {
                await connection.invoke("JoinConversation", convIdNum);
            } catch (error) {
                console.error("Nepavyko vėl prisijungti prie pokalbio:", error);
            }
        });

        startConnection();

        return () => {
            connection.off("ReceiveMessage", handleReceiveMessage);
            connection.stop();
        };
    }, [conversationId, currentUserId, refreshTradeState]);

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
                markConversationAsRead(currentUserId, Number(conversationId));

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
    }, [conversationId, currentUserId]);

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
            await reloadMessages();
        } catch (error) {
            console.error("Klaida siunčiant žinutę:", error);
            setError("Nepavyko išsiųsti žinutės.");
        } finally {
            setSending(false);
        }
    }

    async function handleOpenTradeDialog(preferredTheirItemId?: number) {
        if (chatInfo) {
            await loadCatalogItemsForUsers(
                chatInfo.receiverId,
                preferredTheirItemId ?? chatInfo.itemId
            );
        }
        setShowTradeModal(true);
    }

    async function handleSubmitTradeInChat() {
        if (!conversationId || !selectedMyItemId || !selectedTheirItemId) return;
        setSubmittingOffer(true);
        setError(null);
        try {
            await proposeTrade({
                requestedItemId: Number(selectedTheirItemId),
                offeredItemId: Number(selectedMyItemId),
                note: offerNote.trim() || undefined,
                conversationId: Number(conversationId),
            });
            setShowTradeModal(false);
            setOfferNote("");
            await refreshTradeState();
        } catch (err) {
            setError(
                err instanceof Error
                    ? err.message
                    : "Nepavyko išsiųsti mainų pasiūlymo."
            );
        } finally {
            setSubmittingOffer(false);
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

                {(!activeOffer || activeOffer.status === "Pending") && chatInfo && (
                    <button
                        type="button"
                        className="btn btn-success btn-sm"
                        onClick={() =>
                            void handleOpenTradeDialog(theirItemInOffer?.id)
                        }
                        disabled={
                            myAvailableItems.length === 0 ||
                            theirAvailableItems.length === 0
                        }
                    >
                        {activeOffer?.status === "Pending"
                            ? "Siūlyti kitus mainus (Kontrapasiūlymas)"
                            : "Pasiūlyti mainus šiame pokalbyje"}
                    </button>
                )}
            </div>

            <h2 className="mb-3">
                {chatInfo?.itemName
                    ? `Pokalbis apie: ${chatInfo.itemName}`
                    : "Pokalbis"}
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
                                            Gerai, keičiamės (Priimti)
                                        </button>
                                        <button
                                            type="button"
                                            className="btn btn-outline-primary btn-sm"
                                            disabled={busyOfferId === activeOffer.id}
                                            onClick={() =>
                                                void handleOpenTradeDialog(
                                                    theirItemInOffer?.id
                                                )
                                            }
                                        >
                                            Siūlyti kitą daiktą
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

            {showTradeModal && (
                <div
                    className="modal d-block"
                    style={{ backgroundColor: "rgba(0,0,0,0.5)" }}
                    tabIndex={-1}
                >
                    <div className="modal-dialog modal-dialog-centered">
                        <div className="modal-content">
                            <div className="modal-header">
                                <h5 className="modal-title">
                                    Pasiūlyti mainus šiame pokalbyje
                                </h5>
                                <button
                                    type="button"
                                    className="btn-close"
                                    onClick={() => setShowTradeModal(false)}
                                />
                            </div>
                            <div className="modal-body">
                                <div className="mb-3">
                                    <label className="form-label fw-semibold">
                                        Kurį savo daiktą siūlote atiduoti:
                                    </label>
                                    <select
                                        className="form-select"
                                        value={selectedMyItemId}
                                        onChange={(e) =>
                                            setSelectedMyItemId(Number(e.target.value))
                                        }
                                    >
                                        {myAvailableItems.map((myItem) => (
                                            <option key={myItem.id} value={myItem.id}>
                                                {myItem.name}
                                            </option>
                                        ))}
                                    </select>
                                </div>

                                <div className="mb-3">
                                    <label className="form-label fw-semibold">
                                        Kurio pašnekovo daikto norite mainais:
                                    </label>
                                    <select
                                        className="form-select"
                                        value={selectedTheirItemId}
                                        onChange={(e) =>
                                            setSelectedTheirItemId(Number(e.target.value))
                                        }
                                    >
                                        {theirAvailableItems.map((partnerItem) => (
                                            <option
                                                key={partnerItem.id}
                                                value={partnerItem.id}
                                            >
                                                {partnerItem.name}
                                            </option>
                                        ))}
                                    </select>
                                </div>

                                <div className="mb-2">
                                    <label className="form-label">
                                        Papildoma žinutė (nebūtina):
                                    </label>
                                    <textarea
                                        className="form-control"
                                        rows={2}
                                        value={offerNote}
                                        onChange={(e) => setOfferNote(e.target.value)}
                                        placeholder="Pvz., Striukės nebeturiu, bet galiu mainyti į šią kėdę!"
                                    />
                                </div>
                            </div>
                            <div className="modal-footer">
                                <button
                                    type="button"
                                    className="btn btn-secondary"
                                    onClick={() => setShowTradeModal(false)}
                                    disabled={submittingOffer}
                                >
                                    Atšaukti
                                </button>
                                <button
                                    type="button"
                                    className="btn btn-success"
                                    onClick={() => void handleSubmitTradeInChat()}
                                    disabled={
                                        submittingOffer ||
                                        !selectedMyItemId ||
                                        !selectedTheirItemId
                                    }
                                >
                                    {submittingOffer
                                        ? "Siunčiama..."
                                        : "Siūlyti mainus"}
                                </button>
                            </div>
                        </div>
                    </div>
                </div>
            )}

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
