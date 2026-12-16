import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { useAuth } from "../AuthContextValue";
import type { DeliveryMethod, ShipmentResponse, ShipmentStatus } from "../types";
import {
    cancelShipment,
    confirmReceived,
    getMyShipments,
    markAsShipped,
    simulateArrival,
} from "../services/shipmentService";

const methodLabels: Record<DeliveryMethod, string> = {
    ParcelLocker: "Paštomatas",
    Courier: "Kurjeris",
    PostOffice: "Pašto skyrius",
};

const statusConfig: Record<ShipmentStatus, { label: string; badge: string }> = {
    Created: { label: "Paruošta siuntimui", badge: "bg-warning text-dark" },
    Shipped: { label: "Išsiųsta", badge: "bg-primary" },
    Arrived: { label: "Atvyko, laukia atsiėmimo", badge: "bg-info text-dark" },
    Delivered: { label: "Pristatyta", badge: "bg-success" },
    Cancelled: { label: "Atšaukta", badge: "bg-secondary" },
};

export default function Shipments() {
    const { user, loading: authLoading } = useAuth();
    const navigate = useNavigate();

    const [shipments, setShipments] = useState<ShipmentResponse[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [success, setSuccess] = useState<string | null>(null);
    const [trackingInputs, setTrackingInputs] = useState<Record<number, string>>({});
    const [busyId, setBusyId] = useState<number | null>(null);

    async function loadShipments() {
        try {
            const data = await getMyShipments();
            setShipments(data);
            setError(null);
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko gauti siuntų.");
        } finally {
            setLoading(false);
        }
    }

    useEffect(() => {
        if (authLoading) return;
        if (!user) {
            navigate("/login");
            return;
        }

        let active = true;

        void getMyShipments()
            .then((data) => {
                if (!active) return;
                setShipments(data);
                setError(null);
            })
            .catch((err: unknown) => {
                if (!active) return;
                setError(
                    err instanceof Error
                        ? err.message
                        : "Nepavyko gauti siuntų."
                );
            })
            .finally(() => {
                if (active) setLoading(false);
            });

        return () => {
            active = false;
        };
    }, [authLoading, user, navigate]);

    async function handleShip(id: number) {
        setBusyId(id);
        setError(null);
        setSuccess(null);
        try {
            await markAsShipped(id, trackingInputs[id]);
            setSuccess("Siunta pažymėta kaip išsiųsta!");
            setLoading(true);
            await loadShipments();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko išsiųsti siuntos.");
        } finally {
            setBusyId(null);
        }
    }

    async function handleSimulateArrival(id: number) {
        setBusyId(id);
        setError(null);
        setSuccess(null);
        try {
            await simulateArrival(id);
            setSuccess("Siunta atvyko į paskirties vietą (simuliacija).");
            await loadShipments();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko simuliuoti atvykimo.");
        } finally {
            setBusyId(null);
        }
    }

    async function handleConfirmReceived(id: number) {
        if (!window.confirm("Ar tikrai gavote šią siuntą?")) return;
        setBusyId(id);
        setError(null);
        setSuccess(null);
        try {
            await confirmReceived(id);
            setSuccess("Siunta pažymėta kaip gauta!");
            await loadShipments();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko patvirtinti gavimo.");
        } finally {
            setBusyId(null);
        }
    }

    async function handleCancel(id: number) {
        if (!window.confirm("Ar tikrai norite atšaukti šią siuntą?")) return;
        setBusyId(id);
        setError(null);
        setSuccess(null);
        try {
            await cancelShipment(id);
            setSuccess("Siunta atšaukta.");
            setLoading(true);
            await loadShipments();
        } catch (err) {
            setError(err instanceof Error ? err.message : "Nepavyko atšaukti siuntos.");
        } finally {
            setBusyId(null);
        }
    }

    if (authLoading || loading) {
        return <div className="container mt-4">Kraunamos siuntos...</div>;
    }

    const outgoingActive = shipments.filter(
        (s) => s.senderId === user?.id && s.status !== "Delivered" && s.status !== "Cancelled"
    );

    const incomingActive = shipments.filter(
        (s) => s.receiverId === user?.id && s.status !== "Delivered" && s.status !== "Cancelled"
    );

    const receivedShipments = shipments.filter(
        (s) => s.status === "Delivered" && s.receiverId === user?.id
    );

    const givenAwayShipments = shipments.filter(
        (s) => s.status === "Delivered" && s.senderId === user?.id
    );

    const renderCard = (s: ShipmentResponse, isOutgoing: boolean) => {
        const st = statusConfig[s.status];

        return (
            <div key={s.id} className="card mb-3 shadow-sm">
                <div className="card-body">
                    <div className="d-flex justify-content-between align-items-start flex-wrap gap-2 mb-2">
                        <div>
                            <h5 className="card-title mb-1">
                                {s.itemName ?? `Prekė #${s.itemId}`}
                            </h5>
                            <span className={`badge ${st.badge}`}>{st.label}</span>
                        </div>
                        <small className="text-muted">
                            {new Date(s.createdAt).toLocaleDateString()}
                        </small>
                    </div>

                    <div className="small mb-2">
                        <div>
                            <strong>Būdas:</strong> {methodLabels[s.method]}
                        </div>
                        <div>
                            <strong>Gavėjas:</strong> {s.recipientName} ({s.phoneNumber})
                        </div>
                        <div>
                            <strong>Adresas / paštomatas:</strong> {s.destination}
                        </div>
                        {s.trackingCode && (
                            <div className="mt-1">
                                <strong>Sekimo kodas:</strong>{" "}
                                <span className="badge bg-info text-dark">{s.trackingCode}</span>
                            </div>
                        )}
                        {s.shippedAt && (
                            <div className="text-muted">
                                Išsiųsta: {new Date(s.shippedAt).toLocaleString()}
                            </div>
                        )}
                        {s.deliveredAt && (
                            <div className="text-success fw-semibold">
                                Pristatyta: {new Date(s.deliveredAt).toLocaleString()}
                            </div>
                        )}
                    </div>

                    {isOutgoing && s.status === "Created" && (
                        <div className="border-top pt-3 mt-2 d-flex flex-wrap gap-2 align-items-center">
                            <input
                                type="text"
                                className="form-control form-control-sm"
                                style={{ maxWidth: "200px" }}
                                placeholder="Sekimo kodas (nebūtina)"
                                value={trackingInputs[s.id] ?? ""}
                                onChange={(e) =>
                                    setTrackingInputs((prev) => ({
                                        ...prev,
                                        [s.id]: e.target.value,
                                    }))
                                }
                            />
                            <button
                                type="button"
                                className="btn btn-primary btn-sm"
                                disabled={busyId === s.id}
                                onClick={() => void handleShip(s.id)}
                            >
                                Išsiųsta
                            </button>
                            <button
                                type="button"
                                className="btn btn-outline-danger btn-sm"
                                disabled={busyId === s.id}
                                onClick={() => void handleCancel(s.id)}
                            >
                                Atšaukti
                            </button>
                        </div>
                    )}

                    {s.status === "Shipped" && (
                        <div className="border-top pt-3 mt-2">
                            <button
                                type="button"
                                className="btn btn-outline-secondary btn-sm"
                                disabled={busyId === s.id}
                                onClick={() => void handleSimulateArrival(s.id)}
                            >
                                Simuliuoti atvykimą (demo)
                            </button>
                        </div>
                    )}

                    {s.status === "Arrived" && s.receiverId === user?.id && (
                        <div className="border-top pt-3 mt-2">
                            <button
                                type="button"
                                className="btn btn-success btn-sm"
                                disabled={busyId === s.id}
                                onClick={() => void handleConfirmReceived(s.id)}
                            >
                                Gavau siuntą
                            </button>
                        </div>
                    )}
                </div>
            </div>
        );
    };

    return (
        <div className="container mt-4">
            <h2 className="mb-4">Mano siuntos ir mainų istorija</h2>

            {error && <div className="alert alert-danger">{error}</div>}
            {success && <div className="alert alert-success">{success}</div>}

            <div className="row">
                <div className="col-md-6 col-xl-3 mb-4">
                    <h5 className="mb-3">Siunčiamos ({outgoingActive.length})</h5>
                    {outgoingActive.length === 0 ? (
                        <p className="text-muted small">Aktyvių siunčiamų siuntų nėra.</p>
                    ) : (
                        outgoingActive.map((s) => renderCard(s, true))
                    )}
                </div>

                <div className="col-md-6 col-xl-3 mb-4">
                    <h5 className="mb-3">Gaunamos ({incomingActive.length})</h5>
                    {incomingActive.length === 0 ? (
                        <p className="text-muted small">Šiuo metu siuntų nelaukiate.</p>
                    ) : (
                        incomingActive.map((s) => renderCard(s, false))
                    )}
                </div>

                <div className="col-md-6 col-xl-3 mb-4">
                    <h5 className="mb-3 text-success">
                        Jau gautos ({receivedShipments.length})
                    </h5>
                    {receivedShipments.length === 0 ? (
                        <p className="text-muted small">Dar nesate gavę siuntų.</p>
                    ) : (
                        receivedShipments.map((s) => renderCard(s, false))
                    )}
                </div>

                <div className="col-md-6 col-xl-3 mb-4">
                    <h5 className="mb-3 text-primary">
                        Atiduotos ({givenAwayShipments.length})
                    </h5>
                    {givenAwayShipments.length === 0 ? (
                        <p className="text-muted small">Dar nesate atidavę siuntų.</p>
                    ) : (
                        givenAwayShipments.map((s) => renderCard(s, false))
                    )}
                </div>
            </div>
        </div>
    );
}
