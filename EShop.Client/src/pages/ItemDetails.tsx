import { useEffect, useState } from "react";
import { useParams, Link, useNavigate } from "react-router-dom";
import type { ItemDto, ItemCategory } from "../types";
import { ItemInteractions } from "../components/ItemInteractions";
import { useAuth } from "../AuthContextValue";

const categoryNames: Record<ItemCategory, string> = {
    Clothing: "Drabužiai",
    Electronics: "Elektronika",
    Furniture: "Baldai",
    Transport: "Transportas",
    Footwear: "Avalynė",
    Instrument: "Muzikos instrumentai",
};

const conditionLabels: Record<string, string> = {
    "0": "Naujas",
    "1": "Labai geras",
    "2": "Geras",
    "3": "Patenkinamas",
    "4": "Naudotas",
    "5": "Labai naudotas",
    New: "Naujas",
    VeryGood: "Labai geras",
    Good: "Geras",
    Decent: "Patenkinamas",
    Used: "Naudotas",
    VeryUsed: "Labai naudotas",
};

function getConditionLabel(condition: string | number): string {
    return conditionLabels[String(condition)] ?? String(condition);
}

export default function ItemDetails() {
    const { id } = useParams<{ id: string }>();
    const navigate = useNavigate();
    const { user } = useAuth();

    const [item, setItem] = useState<ItemDto | null>(null);
    const [loadedItemId, setLoadedItemId] = useState<string | null>(null);
    const isLoading = loadedItemId !== (id ?? null);
    const [isSaved, setIsSaved] = useState(false);
    const [isSavingLoading, setIsSavingLoading] = useState(false);
    const [isStartingChat, setIsStartingChat] = useState(false);
    const [isProposingTrade, setIsProposingTrade] = useState(false);

    useEffect(() => {
        let active = true;

        fetch(`http://localhost:5145/api/items/${id}`)
            .then((res) => {
                if (!res.ok) {
                    throw new Error("Nepavyko gauti daikto informacijos");
                }

                return res.json();
            })
            .then((data: ItemDto) => {
                if (active) setItem(data);
            })
            .catch((error) => {
                console.error("Klaida gaunant daiktą:", error);
                if (active) setItem(null);
            })
            .finally(() => {
                if (active) setLoadedItemId(id ?? null);
            });

        fetch(`http://localhost:5145/api/items/${id}/saved`, {
            credentials: "include",
        })
            .then((res) => (res.ok ? res.json() : null))
            .then((data) => {
                if (active && data && typeof data.isSaved === "boolean") {
                    setIsSaved(data.isSaved);
                }
            })
            .catch((err) =>
                console.error("Klaida tikrinant įsiminimo būseną:", err)
            );

        return () => {
            active = false;
        };
    }, [id]);

    const handleToggleSave = async () => {
        setIsSavingLoading(true);

        try {
            const res = await fetch(
                `http://localhost:5145/api/items/${id}/saved/toggle`,
                {
                    method: "POST",
                    credentials: "include",
                }
            );

            if (res.status === 401) {
                alert("Norėdami įsiminti daiktą, pirmiausia prisijunkite!");
                return;
            }

            if (res.ok) {
                const data = await res.json();
                setIsSaved(data.isSaved);
            }
        } catch (error) {
            console.error("Klaida keičiant įsiminimo būseną:", error);
        } finally {
            setIsSavingLoading(false);
        }
    };

    const startConversationWithOptionalMessage = async (initialMessage?: string) => {
        if (!item) return;

        if (!user) {
            alert("Pirmiausia prisijunkite.");
            navigate("/login");
            return;
        }

        const res = await fetch(
            `http://localhost:5145/api/Chat/conversations?itemId=${item.id}`,
            {
                method: "POST",
                credentials: "include",
            }
        );

        if (res.status === 401) {
            alert("Pirmiausia prisijunkite.");
            navigate("/login");
            return;
        }

        if (!res.ok) {
            const errorMessage = await res.text();
            throw new Error(errorMessage || "Nepavyko pradėti pokalbio.");
        }

        const data: { id: number } = await res.json();

        if (initialMessage) {
            await fetch(
                `http://localhost:5145/api/Chat/conversations/${data.id}/messages`,
                {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    credentials: "include",
                    body: JSON.stringify({ text: initialMessage }),
                }
            );
        }

        navigate(`/chats/${data.id}`);
    };

    const handleStartChat = async () => {
        setIsStartingChat(true);
        try {
            await startConversationWithOptionalMessage();
        } catch (error) {
            alert(error instanceof Error ? error.message : "Nepavyko pradėti pokalbio.");
        } finally {
            setIsStartingChat(false);
        }
    };

    const handleProposeTrade = async () => {
        if (!item) return;
        setIsProposingTrade(true);
        try {
            await startConversationWithOptionalMessage(
                `Sveiki! Norėčiau pasiūlyti mainus dėl daikto „${item.name}“.`
            );
        } catch (error) {
            alert(error instanceof Error ? error.message : "Nepavyko išsiųsti mainų pasiūlymo.");
        } finally {
            setIsProposingTrade(false);
        }
    };

    const category = item?.itemType;
    const isOwner = Boolean(user && item?.ownerId && user.id === item.ownerId);

    function renderDetail(
        label: string,
        value: string | number | null | undefined
    ) {
        if (
            value === null ||
            value === undefined ||
            (typeof value === "string" &&
                (value.trim() === "" || value.trim().toLowerCase() === "string"))
        ) {
            return null;
        }

        return (
            <p key={label} className="mb-2">
                <strong>{label}: </strong>
                {value}
            </p>
        );
    }

    return (
        <div className="container mt-4">
            <Link to="/items" className="btn btn-secondary btn-sm mb-3">
                ← Atgal į daiktų sąrašą
            </Link>

            {isLoading && (
                <div className="alert alert-info">
                    Kraunama informacija apie daiktą...
                </div>
            )}

            {!isLoading && !item && (
                <div className="alert alert-warning">
                    Daiktas su ID: {id} nerastas arba nepavyko gauti jo informacijos.
                </div>
            )}

            {!isLoading && item && (
                <div className="card p-4 shadow-sm">
                    <div className="row">
                        <div
                            className="col-md-6 d-flex align-items-center justify-content-center bg-light mb-3 mb-md-0"
                            style={{
                                minHeight: "280px",
                                borderRadius: "8px",
                            }}
                        >
                            <span className="fs-4 text-muted">
                                Nuotraukos vieta
                            </span>
                        </div>

                        <div className="col-md-6">
                            <h2>{item.name}</h2>

                            {category && (
                                <p className="text-muted">
                                    <strong>Kategorija: </strong>
                                    {categoryNames[category as ItemCategory] ?? category}
                                </p>
                            )}

                            <hr />
                            <h5 className="mb-3">Pagrindinė informacija</h5>

                            {renderDetail("Daikto ID", item.id)}
                            {renderDetail("Būklė", getConditionLabel(item.condition))}
                            {renderDetail("Aprašymas", item.description)}

                            <hr />
                            <h5 className="mb-3">Daikto savybės</h5>

                            {category === "Clothing" && (
                                <>
                                    {renderDetail("Dydis", item.size)}
                                    {renderDetail("Spalva", item.color)}
                                    {renderDetail("Gamintojas", item.manufacturer)}
                                </>
                            )}

                            {category === "Electronics" && (
                                <>
                                    {renderDetail("Gamintojas", item.manufacturer)}
                                    {renderDetail("Modelis", item.model)}
                                    {renderDetail("Spalva", item.color)}
                                </>
                            )}

                            {category === "Furniture" && (
                                <>
                                    {renderDetail("Medžiaga", item.material)}
                                    {renderDetail("Matmenys", item.dimensions)}
                                    {renderDetail("Spalva", item.color)}
                                </>
                            )}

                            {category === "Transport" && (
                                <>
                                    {renderDetail("Gamintojas", item.manufacturer)}
                                    {renderDetail("Modelis", item.model)}
                                    {renderDetail("Pagaminimo metai", item.year)}
                                </>
                            )}

                            {category === "Footwear" && (
                                <>
                                    {renderDetail("Batų dydis", item.shoeSize)}
                                    {renderDetail("Spalva", item.color)}
                                    {renderDetail("Gamintojas", item.manufacturer)}
                                </>
                            )}

                            {category === "Instrument" && (
                                <>
                                    {renderDetail("Instrumento tipas", item.instrumentType)}
                                    {renderDetail("Gamintojas", item.manufacturer)}
                                    {renderDetail("Pagaminimo metai", item.year)}
                                </>
                            )}

                            {!category && (
                                <>
                                    {renderDetail("Dydis", item.size)}
                                    {renderDetail("Batų dydis", item.shoeSize)}
                                    {renderDetail("Spalva", item.color)}
                                    {renderDetail("Gamintojas", item.manufacturer)}
                                    {renderDetail("Modelis", item.model)}
                                    {renderDetail("Medžiaga", item.material)}
                                    {renderDetail("Matmenys", item.dimensions)}
                                    {renderDetail("Pagaminimo metai", item.year)}
                                    {renderDetail("Instrumento tipas", item.instrumentType)}
                                </>
                            )}

                            <hr />

                            {!isOwner && (
                                <div className="d-flex align-items-center flex-wrap gap-2">
                                    <button
                                        className="btn btn-success"
                                        onClick={handleProposeTrade}
                                        disabled={isProposingTrade}
                                    >
                                        {isProposingTrade ? "Siunčiama..." : " Siūlyti mainus"}
                                    </button>

                                    <button
                                        className={`btn ${isSaved ? "btn-danger" : "btn-outline-danger"
                                            }`}
                                        onClick={handleToggleSave}
                                        disabled={isSavingLoading}
                                    >
                                        {isSaved ? " Įsiminta" : "Įsiminti"}
                                    </button>

                                    <button
                                        className="btn btn-primary"
                                        onClick={handleStartChat}
                                        disabled={isStartingChat}
                                    >
                                        {" "}
                                        {isStartingChat
                                            ? "Atidaromas pokalbis..."
                                            : "Parašyti žinutę"}
                                    </button>
                                </div>
                            )}

                            <ItemInteractions itemId={item.id} />
                        </div>
                    </div>
                </div>
            )}
        </div>
    );
}