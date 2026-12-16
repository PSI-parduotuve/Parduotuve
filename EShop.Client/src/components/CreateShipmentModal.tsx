import { useState } from "react";
import type { FormEvent } from "react";
import type { DeliveryMethod } from "../types";
import { createShipment } from "../services/shipmentService";

interface Props {
    itemId: number;
    itemName?: string | null;
    defaultReceiverId?: string;
    tradeOfferId?: number;
    onClose: () => void;
    onCreated: () => void;
}

export default function CreateShipmentModal({
    itemId,
    itemName,
    defaultReceiverId = "",
    tradeOfferId,
    onClose,
    onCreated,
}: Props) {
    const [receiverEmail, setReceiverEmail] = useState("");
    const [method, setMethod] = useState<DeliveryMethod>("ParcelLocker");
    const [recipientName, setRecipientName] = useState("");
    const [phoneNumber, setPhoneNumber] = useState("");
    const [destination, setDestination] = useState("");
    const [submitting, setSubmitting] = useState(false);
    const [error, setError] = useState<string | null>(null);

    async function handleSubmit(e: FormEvent) {
        e.preventDefault();
        setError(null);
        setSubmitting(true);

        try {
            await createShipment({
                itemId,
                receiverId: defaultReceiverId || undefined,
                receiverEmail: defaultReceiverId ? undefined : receiverEmail.trim(),
                method,
                recipientName,
                phoneNumber,
                destination,
                tradeOfferId,
            });
            onCreated();
            onClose();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko sukurti siuntos.");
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
                <form className="modal-content" onSubmit={handleSubmit}>
                    <div className="modal-header">
                        <h5 className="modal-title">
                            Sukurti siuntą {itemName ? `– ${itemName}` : `(#${itemId})`}
                        </h5>
                        <button type="button" className="btn-close" onClick={onClose} />
                    </div>

                    <div className="modal-body">
                        {error && <div className="alert alert-danger py-2">{error}</div>}

                        {!defaultReceiverId && (
                            <div className="mb-3">
                                <label className="form-label">Gavėjo el. paštas:</label>
                                <input
                                    type="email"
                                    className="form-control"
                                    value={receiverEmail}
                                    onChange={(e) => setReceiverEmail(e.target.value)}
                                    placeholder="Pvz., jonas@example.com"
                                    required
                                />
                            </div>
                        )}

                        <div className="mb-3">
                            <label className="form-label">Pristatymo būdas:</label>
                            <select
                                className="form-select"
                                value={method}
                                onChange={(e) => setMethod(e.target.value as DeliveryMethod)}
                            >
                                <option value="ParcelLocker">Paštomatas</option>
                                <option value="Courier">Kurjeris į namus</option>
                                <option value="PostOffice">Pašto skyrius</option>
                            </select>
                        </div>

                        <div className="mb-3">
                            <label className="form-label">Gavėjo vardas ir pavardė:</label>
                            <input
                                type="text"
                                className="form-control"
                                value={recipientName}
                                onChange={(e) => setRecipientName(e.target.value)}
                                placeholder="Pvz., Jonas Jonaitis"
                                required
                            />
                        </div>

                        <div className="mb-3">
                            <label className="form-label">Gavėjo telefono numeris:</label>
                            <input
                                type="tel"
                                className="form-control"
                                value={phoneNumber}
                                onChange={(e) => setPhoneNumber(e.target.value)}
                                placeholder="+37060000000"
                                required
                            />
                        </div>

                        <div className="mb-3">
                            <label className="form-label">
                                {method === "ParcelLocker"
                                    ? "Paštomato pavadinimas / adresas:"
                                    : "Pristatymo adresas:"}
                            </label>
                            <input
                                type="text"
                                className="form-control"
                                value={destination}
                                onChange={(e) => setDestination(e.target.value)}
                                placeholder={
                                    method === "ParcelLocker"
                                        ? "Pvz., Vilnius Akropolis Omniva"
                                        : "Pvz., Gedimino pr. 1, Vilnius"
                                }
                                required
                            />
                        </div>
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
                        <button
                            type="submit"
                            className="btn btn-primary"
                            disabled={submitting}
                        >
                            {submitting ? "Kuriama..." : "Patvirtinti siuntą"}
                        </button>
                    </div>
                </form>
            </div>
        </div>
    );
}
