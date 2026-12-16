import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import type { Conversation, ChatMessage } from "../types";
import { useAuth } from "../AuthContextValue";

const API = "http://localhost:5145/api/Chat";

interface EnrichedConversation extends Conversation {
    latestTimestamp: number;
    latestText: string | null;
    isUnread: boolean;
}

function getLastReadMap(userId?: string): Record<number, number> {
    if (!userId) return {};
    try {
        const raw = localStorage.getItem(`chat_last_read_${userId}`);
        return raw ? (JSON.parse(raw) as Record<number, number>) : {};
    } catch {
        return {};
    }
}

export default function Chats() {
    const { user } = useAuth();
    const [conversations, setConversations] = useState<EnrichedConversation[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [deletingId, setDeletingId] = useState<number | null>(null);

    useEffect(() => {
        let active = true;

        async function loadConversations() {
            try {
                const res = await fetch(`${API}/conversations`, {
                    credentials: "include",
                });

                if (res.status === 401) {
                    if (active) setError("Norėdami peržiūrėti pokalbius, prisijunkite.");
                    return;
                }

                if (!res.ok) {
                    throw new Error("Nepavyko gauti pokalbių.");
                }

                const data: Conversation[] = await res.json();
                const lastReadMap = getLastReadMap(user?.id);

                const enriched = await Promise.all(
                    data.map(async (conv): Promise<EnrichedConversation> => {
                        let latestMsg: ChatMessage | undefined;
                        try {
                            const msgRes = await fetch(
                                `${API}/conversations/${conv.id}/messages`,
                                { credentials: "include" }
                            );
                            if (msgRes.ok) {
                                const msgs: ChatMessage[] = await msgRes.json();
                                if (msgs.length > 0) {
                                    latestMsg = msgs.reduce((a, b) =>
                                        new Date(a.sentAt).getTime() > new Date(b.sentAt).getTime()
                                            ? a
                                            : b
                                    );
                                }
                            }
                        } catch (err) {
                            console.error(err);
                        }

                        const timestamp = latestMsg
                            ? new Date(latestMsg.sentAt).getTime()
                            : conv.lastMessageAt
                                ? new Date(conv.lastMessageAt).getTime()
                                : conv.id;

                        const lastReadAt = lastReadMap[conv.id] ?? 0;
                        const sentByOther =
                            latestMsg && user?.id
                                ? latestMsg.senderId !== user.id
                                : conv.lastMessageSenderId && user?.id
                                    ? conv.lastMessageSenderId !== user.id
                                    : false;

                        const isUnread =
                            typeof conv.hasUnread === "boolean"
                                ? conv.hasUnread
                                : Boolean(sentByOther && timestamp > lastReadAt);

                        return {
                            ...conv,
                            latestTimestamp: timestamp,
                            latestText: latestMsg?.text ?? conv.lastMessageText ?? null,
                            isUnread,
                        };
                    })
                );

                enriched.sort((a, b) => b.latestTimestamp - a.latestTimestamp);

                if (active) {
                    setConversations(enriched);
                }
            } catch (err) {
                console.error("Klaida gaunant pokalbius:", err);
                if (active) setError("Nepavyko gauti pokalbių.");
            } finally {
                if (active) setLoading(false);
            }
        }

        void loadConversations();

        return () => {
            active = false;
        };
    }, [user?.id]);

    async function handleDeleteConversation(conversationId: number) {
        const confirmed = window.confirm(
            "Ar tikrai norite ištrinti šį pokalbį? Jis bus pašalintas tik iš jūsų pokalbių sąrašo."
        );

        if (!confirmed) return;

        setDeletingId(conversationId);
        setError(null);

        try {
            const res = await fetch(`${API}/conversations/${conversationId}`, {
                method: "DELETE",
                credentials: "include",
            });

            if (!res.ok) {
                const message = await res.text();
                throw new Error(message || "Nepavyko ištrinti pokalbio.");
            }

            setConversations((current) =>
                current.filter((conversation) => conversation.id !== conversationId)
            );
        } catch (err) {
            console.error("Klaida trinant pokalbį:", err);
            setError(
                err instanceof Error ? err.message : "Nepavyko ištrinti pokalbio."
            );
        } finally {
            setDeletingId(null);
        }
    }

    if (loading) {
        return (
            <div className="container mt-4">
                <div className="alert alert-info">Kraunami pokalbiai...</div>
            </div>
        );
    }

    return (
        <div className="container mt-4">
            <h2 className="mb-4">Pokalbiai</h2>

            {error && <div className="alert alert-warning">{error}</div>}

            {!error && conversations.length === 0 && (
                <div className="alert alert-info">Dar neturite pokalbių.</div>
            )}

            <div className="list-group">
                {conversations.map((conversation) => {
                    const title = conversation.itemName
                        ? `Pokalbis apie: ${conversation.itemName}`
                        : `Pokalbis apie prekę #${conversation.itemId}`;

                    return (
                        <div
                            key={conversation.id}
                            className={`list-group-item d-flex justify-content-between align-items-center gap-3 ${conversation.isUnread ? "bg-light border-primary" : ""
                                }`}
                        >
                            <Link
                                to={`/chats/${conversation.id}`}
                                className="text-decoration-none text-dark flex-grow-1"
                            >
                                <div className="d-flex justify-content-between align-items-center gap-2">
                                    <span
                                        className={
                                            conversation.isUnread
                                                ? "fw-bold text-dark"
                                                : "fw-normal text-secondary"
                                        }
                                    >
                                        {conversation.isUnread && (
                                            <span className="badge bg-primary me-2">
                                                Nauja
                                            </span>
                                        )}
                                        {title}
                                    </span>

                                    {conversation.latestTimestamp > 100000 && (
                                        <small className="text-muted">
                                            {new Date(
                                                conversation.latestTimestamp
                                            ).toLocaleString()}
                                        </small>
                                    )}
                                </div>

                                {conversation.latestText && (
                                    <div
                                        className={`small mt-1 text-truncate ${conversation.isUnread
                                                ? "fw-bold text-dark"
                                                : "text-muted"
                                            }`}
                                        style={{ maxWidth: "650px" }}
                                    >
                                        {conversation.latestText}
                                    </div>
                                )}
                            </Link>

                            <button
                                type="button"
                                className="btn btn-outline-danger btn-sm"
                                onClick={() => handleDeleteConversation(conversation.id)}
                                disabled={deletingId !== null}
                            >
                                {deletingId === conversation.id ? "Trinama..." : "Ištrinti"}
                            </button>
                        </div>
                    );
                })}
            </div>
        </div>
    );
}
