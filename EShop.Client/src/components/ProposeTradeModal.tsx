import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import type { ItemDto } from "../types";

interface Props {
    targetItem: ItemDto;
    onClose: () => void;
    onSubmitOffer: (offeredItem: ItemDto, customNote: string) => Promise<void>;
}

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

export default function ProposeTradeModal({
    targetItem,
    onClose,
    onSubmitOffer,
}: Props) {
    const [myItems, setMyItems] = useState<ItemDto[]>([]);
    const [selectedItemId, setSelectedItemId] = useState<number | "">("");
    const [customNote, setCustomNote] = useState("");
    const [loading, setLoading] = useState(true);
    const [submitting, setSubmitting] = useState(false);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        let active = true;

        fetch("http://localhost:5145/api/items/mine", {
            credentials: "include",
        })
            .then((res) => {
                if (!res.ok) {
                    throw new Error("Nepavyko užkrauti jūsų daiktų sąrašo.");
                }
                return res.json();
            })
            .then((data: ItemDto[]) => {
                if (!active) return;
                setMyItems(data);
                if (data.length > 0) {
                    setSelectedItemId(data[0].id);
                }
            })
            .catch((err: unknown) => {
                if (!active) return;
                setError(
                    err instanceof Error
                        ? err.message
                        : "Nepavyko gauti jūsų daiktų."
                );
            })
            .finally(() => {
                if (active) setLoading(false);
            });

        return () => {
            active = false;
        };
    }, []);

    async function handleConfirm() {
        const chosen = myItems.find((i) => i.id === Number(selectedItemId));
        if (!chosen) {
            setError("Pasirinkite daiktą iš savo sąrašo.");
            return;
        }

        setSubmitting(true);
        setError(null);
        try {
            await onSubmitOffer(chosen, customNote.trim());
            onClose();
        } catch (err) {
            setError(
                err instanceof Error
                    ? err.message
                    : "Nepavyko išsiųsti mainų pasiūlymo."
            );
        } finally {
            setSubmitting(false);
        }
    }

    return (
        <div
            className="modal d-block"
            style={{ backgroundColor: "rgba(0,0,0,0.5)" }}
            tabIndex={-1}
        >
            <div className="modal-dialog modal-dialog-centered">
                <div className="modal-content">
                    <div className="modal-header">
                        <h5 className="modal-title">
                            Siūlyti mainus dėl: {targetItem.name}
                        </h5>
                        <button
                            type="button"
                            className="btn-close"
                            onClick={onClose}
                            disabled={submitting}
                        />
                    </div>

                    <div className="modal-body">
                        {error && (
                            <div className="alert alert-danger py-2">{error}</div>
                        )}

                        {loading ? (
                            <p className="text-muted">Kraunami jūsų laisvi daiktai...</p>
                        ) : myItems.length === 0 ? (
                            <div className="alert alert-warning mb-0">
                                Šiuo metu neturite įkėlę nė vieno laisvo daikto mainams.{" "}
                                <Link to="/my-items" onClick={onClose}>
                                    Įkelkite daiktą čia
                                </Link>
                                , kad galėtumėte pasiūlyti mainus!
                            </div>
                        ) : (
                            <>
                                <div className="mb-3">
                                    <label className="form-label fw-semibold">
                                        Pasirinkite daiktą iš savo katalogo, kurį siūlote mainais:
                                    </label>
                                    <select
                                        className="form-select"
                                        value={selectedItemId}
                                        onChange={(e) =>
                                            setSelectedItemId(Number(e.target.value))
                                        }
                                        disabled={submitting}
                                    >
                                        {myItems.map((item) => (
                                            <option key={item.id} value={item.id}>
                                                {item.name} ({getConditionLabel(item.condition)})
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
                                        value={customNote}
                                        onChange={(e) => setCustomNote(e.target.value)}
                                        placeholder="Pvz., Galiu išsiųsti paštomatu jau rytoj!"
                                        disabled={submitting}
                                    />
                                </div>
                            </>
                        )}
                    </div>

                    <div className="modal-footer">
                        <button
                            type="button"
                            className="btn btn-secondary"
                            onClick={onClose}
                            disabled={submitting}
                        >
                            Atšaukti
                        </button>
                        {!loading && myItems.length > 0 && (
                            <button
                                type="button"
                                className="btn btn-success"
                                onClick={() => void handleConfirm()}
                                disabled={submitting || !selectedItemId}
                            >
                                {submitting
                                    ? "Siunčiama..."
                                    : "Siūlyti pasirinktą daiktą"}
                            </button>
                        )}
                    </div>
                </div>
            </div>
        </div>
    );
}
