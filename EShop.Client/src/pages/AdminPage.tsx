
import { useEffect, useState } from "react";
import { useAuth } from "../AuthContextValue";
import { useNavigate, Link } from "react-router-dom";
import type { ItemDto, ItemCategory } from "../types";

const API = "http://localhost:5145/api";

type AdminUser = {
    id: string;
    userName: string | null;
    email: string | null;
    roles: string[];
    isBlocked: boolean;
};

type EditItemForm = {
    name: string;
    description: string;
    condition: string;
    size: string;
    color: string;
    manufacturer: string;
    model: string;
    material: string;
    dimensions: string;
    year: string;
    shoeSize: string;
    instrumentType: string;
};

const conditions = [
    { value: "New", label: "Nauja" },
    { value: "VeryGood", label: "Labai gera" },
    { value: "Good", label: "Gera" },
    { value: "Decent", label: "Patenkinama" },
    { value: "Used", label: "Naudota" },
    { value: "VeryUsed", label: "Labai naudota" },
];

const conditionValues = conditions.map((condition) => condition.value);

function getConditionValue(condition: number | string): string {
    if (typeof condition === "number") {
        return conditionValues[condition] ?? "Good";
    }

    if (conditionValues.includes(condition)) {
        return condition;
    }

    const numericValue = Number(condition);

    if (
        Number.isInteger(numericValue) &&
        numericValue >= 0 &&
        numericValue < conditionValues.length
    ) {
        return conditionValues[numericValue];
    }

    return "Good";
}

function createEditForm(item: ItemDto): EditItemForm {
    return {
        name: item.name ?? "",
        description: item.description ?? "",
        condition: getConditionValue(item.condition),
        size: item.size?.toString() ?? "",
        color: item.color ?? "",
        manufacturer: item.manufacturer ?? "",
        model: item.model ?? "",
        material: item.material ?? "",
        dimensions: item.dimensions ?? "",
        year: item.year?.toString() ?? "",
        shoeSize: item.shoeSize?.toString() ?? "",
        instrumentType: item.instrumentType ?? "",
    };
}

async function fetchAdminUsers(): Promise<AdminUser[]> {
    const response = await fetch(`${API}/admin/users`, {
        credentials: "include",
    });

    if (!response.ok) {
        throw new Error("Nepavyko gauti naudotojų.");
    }

    return response.json();
}

async function fetchAdminItems(): Promise<ItemDto[]> {
    const response = await fetch(`${API}/items`, {
        credentials: "include",
    });

    if (!response.ok) {
        throw new Error("Nepavyko gauti skelbimų.");
    }

    return response.json();
}

export default function AdminPage() {
    const { user, loading } = useAuth();
    const navigate = useNavigate();

    // Naudotojų valdymo būsenos
    const [users, setUsers] = useState<AdminUser[]>([]);
    const [selectedRoles, setSelectedRoles] =
        useState<Record<string, string>>({});
    const [loadingUsers, setLoadingUsers] = useState(true);

    // Skelbimų valdymo būsenos
    const [items, setItems] = useState<ItemDto[]>([]);
    const [loadingItems, setLoadingItems] = useState(true);

    // Skelbimo redagavimo būsenos
    const [editingItem, setEditingItem] = useState<ItemDto | null>(null);
    const [editForm, setEditForm] = useState<EditItemForm | null>(null);
    const [savingItem, setSavingItem] = useState(false);

    // Bendros būsenos
    const [error, setError] = useState<string | null>(null);
    const [success, setSuccess] = useState<string | null>(null);

    const isAdmin = user?.roles.includes("Admin") ?? false;

    // Gaunami visi naudotojai
    async function loadUsers() {
        try {
            const data = await fetchAdminUsers();
            setError(null);
            setUsers(data);

            const roles: Record<string, string> = {};

            data.forEach((u) => {
                roles[u.id] = u.roles[0] ?? "";
            });

            setSelectedRoles(roles);
        } catch (error) {
            setError(
                error instanceof Error
                    ? error.message
                    : "Nepavyko prisijungti prie serverio."
            );
        } finally {
            setLoadingUsers(false);
        }
    }

    // Gaunami visi skelbimai
    async function loadItems() {
        try {
            const data = await fetchAdminItems();
            setError(null);
            setItems(data);
        } catch (error) {
            setError(
                error instanceof Error
                    ? error.message
                    : "Nepavyko prisijungti prie serverio."
            );
        } finally {
            setLoadingItems(false);
        }
    }

    // Patikrinama, ar naudotojas yra administratorius
    useEffect(() => {
        if (loading) return;

        if (!isAdmin) {
            navigate("/");
            return;
        }

        let active = true;

        void Promise.all([fetchAdminUsers(), fetchAdminItems()])
            .then(([loadedUsers, loadedItems]) => {
                if (!active) return;

                setUsers(loadedUsers);
                setSelectedRoles(
                    Object.fromEntries(
                        loadedUsers.map((adminUser) => [
                            adminUser.id,
                            adminUser.roles[0] ?? "",
                        ])
                    )
                );
                setItems(loadedItems);
                setError(null);
            })
            .catch((error: unknown) => {
                if (!active) return;
                setError(
                    error instanceof Error
                        ? error.message
                        : "Nepavyko prisijungti prie serverio."
                );
            })
            .finally(() => {
                if (active) {
                    setLoadingUsers(false);
                    setLoadingItems(false);
                }
            });

        return () => {
            active = false;
        };
    }, [loading, isAdmin, navigate]);

    // Keičiama naudotojo rolė
    async function changeRole(userId: string) {
        const newRole = selectedRoles[userId];

        if (!newRole) {
            setError("Pasirinkite rolę.");
            return;
        }

        setError(null);
        setSuccess(null);

        try {
            const response = await fetch(
                `${API}/admin/users/${userId}/role`,
                {
                    method: "PUT",
                    headers: {
                        "Content-Type": "application/json",
                    },
                    credentials: "include",
                    body: JSON.stringify({ newRole }),
                }
            );

            if (!response.ok) {
                setError("Nepavyko pakeisti naudotojo rolės.");
                return;
            }

            setSuccess("Naudotojo rolė sėkmingai pakeista.");
            setLoadingUsers(true);
            await loadUsers();
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        }
    }

    // Naudotojas užblokuojamas arba atblokuojamas
    async function toggleBlock(u: AdminUser) {
        const action = u.isBlocked ? "atblokuoti" : "užblokuoti";

        if (
            !window.confirm(
                `Ar tikrai norite ${action} naudotoją ${u.email}?`
            )
        ) {
            return;
        }

        setError(null);
        setSuccess(null);

        try {
            const endpoint = u.isBlocked ? "unblock" : "block";

            const response = await fetch(
                `${API}/admin/users/${u.id}/${endpoint}`,
                {
                    method: "POST",
                    credentials: "include",
                }
            );

            if (!response.ok) {
                setError(`Nepavyko ${action} naudotojo.`);
                return;
            }

            setSuccess(
                u.isBlocked
                    ? "Naudotojas atblokuotas."
                    : "Naudotojas užblokuotas."
            );

            setLoadingUsers(true);
            await loadUsers();
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        }
    }

    // Atidaroma skelbimo redagavimo forma
    function startEditing(item: ItemDto) {
        setEditingItem(item);
        setEditForm(createEditForm(item));
        setError(null);
        setSuccess(null);
    }

    // Uždaryta redagavimo forma
    function cancelEditing() {
        setEditingItem(null);
        setEditForm(null);
        setError(null);
    }

    // Atnaujinamas formos laukas
    function updateEditField(
        field: keyof EditItemForm,
        value: string
    ) {
        setEditForm((previous) => {
            if (!previous) return previous;

            return {
                ...previous,
                [field]: value,
            };
        });
    }

    // Išsaugomi skelbimo pakeitimai
    async function saveItem() {
        if (!editingItem || !editForm) return;

        if (!editForm.name.trim()) {
            setError("Skelbimo pavadinimas yra privalomas.");
            return;
        }

        setSavingItem(true);
        setError(null);
        setSuccess(null);

        const payload = {
            name: editForm.name.trim(),
            description: editForm.description.trim() || null,
            condition: editForm.condition,

            size: editForm.size ? Number(editForm.size) : null,
            color: editForm.color.trim() || null,
            manufacturer: editForm.manufacturer.trim() || null,

            model: editForm.model.trim() || null,

            material: editForm.material.trim() || null,
            dimensions: editForm.dimensions.trim() || null,

            year: editForm.year ? Number(editForm.year) : null,

            shoeSize: editForm.shoeSize
                ? Number(editForm.shoeSize)
                : null,

            instrumentType: editForm.instrumentType.trim() || null,
        };

        try {
            const response = await fetch(
                `${API}/items/${editingItem.id}`,
                {
                    method: "PATCH",
                    headers: {
                        "Content-Type": "application/json",
                    },
                    credentials: "include",
                    body: JSON.stringify(payload),
                }
            );

            if (!response.ok) {
                const message = await response.text();

                setError(
                    message || "Nepavyko išsaugoti skelbimo pakeitimų."
                );
                return;
            }

            setLoadingItems(true);
            await loadItems();

            setEditingItem(null);
            setEditForm(null);
            setSuccess("Skelbimas sėkmingai atnaujintas.");
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        } finally {
            setSavingItem(false);
        }
    }

    // Ištrinamas pasirinktas skelbimas
    async function deleteItem(item: ItemDto) {
        const confirmed = window.confirm(
            `Ar tikrai norite ištrinti skelbimą „${item.name}“?`
        );

        if (!confirmed) return;

        setError(null);
        setSuccess(null);

        try {
            const response = await fetch(`${API}/items/${item.id}`, {
                method: "DELETE",
                credentials: "include",
            });

            if (!response.ok) {
                setError("Nepavyko ištrinti skelbimo.");
                return;
            }

            setItems((previous) =>
                previous.filter((current) => current.id !== item.id)
            );

            if (editingItem?.id === item.id) {
                cancelEditing();
            }

            setSuccess("Skelbimas sėkmingai ištrintas.");
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        }
    }

    if (loading) {
        return (
            <p className= "container" >
            Kraunami duomenys...
        </p>
        );
    }

    if (!user) {
        return (
            <p className= "container" >
            Nesate prisijungusi.
            </p>
        );
    }

    if (!isAdmin) {
        return (
            <p className= "container" >
            Neturite administratoriaus teisių.
            </p>
        );
    }

    // Savininko el. pašto paieška pagal OwnerId
    function getOwnerEmail(ownerId?: string) {
        if (!ownerId) return "Nežinomas naudotojas";

        const owner = users.find((u) => u.id === ownerId);

        return owner?.email ?? owner?.userName ?? "Nežinomas naudotojas";
    }

    // Tikrinama skelbimo kategorija
    const category = editingItem?.itemType as ItemCategory | undefined;

    return (
        <div className= "container" >
        <h2 className="mb-4" >
            Administratoriaus valdymas
                </h2>

    {
        error && (
            <div className="alert alert-warning" >
            { error }
                </div>
            )
    }

    {
        success && (
            <div className="alert alert-success" >
            { success }
                </div>
            )
    }

    {/* NAUDOTOJŲ VALDYMAS */ }

    <h3 className="mb-3" >
        Naudotojų valdymas
            </h3>

    {
        loadingUsers && (
            <p>Kraunami naudotojai...</p>
            )
    }

    {
        !loadingUsers && users.length === 0 && (
            <p className="text-muted" >
                Naudotojų nėra.
                </p>
            )
    }

    <div className="d-flex flex-column gap-3" >
    {
        users.map((u) => (
            <div className= "card" key = { u.id } >
            <div className="card-body" >
        <h5 className="card-title" >
        { u.email ?? u.userName }
        </h5>

        < p className = "mb-2" >
        Dabartinė rolė: { " "}
                                {
                u.roles.length > 0
                    ? u.roles.join(", ")
                    : "Nėra rolės"
            }
            </p>

            <p>
                                Būsena: { " "}
        < span
                                    className = {
                u.isBlocked
                    ? "text-danger fw-bold"
                    : "text-success fw-bold"
            }
            >
            {
                u.isBlocked
                    ? "Užblokuotas"
                    : "Aktyvus"
            }
            </span>
            </p>

            < div className = "d-flex flex-wrap gap-2" >
            <select
                                    className="form-select w-auto"
                                    value = { selectedRoles[u.id] ?? "" }
                                    onChange = {(e) =>
            setSelectedRoles((previous) => ({
                ...previous,
                [u.id]: e.target.value,
            }))
                                    }
        >
        <option value="" >
            Pasirinkite rolę
                </option>

                < option value = "User" >
                    User
                    </option>

                    < option value = "Moderator" >
                        Moderator
                        </option>

                        < option value = "Admin" >
                            Admin
                            </option>
                            </select>

                            < button
    type = "button"
    className = "btn btn-primary"
    disabled = {
                                        !selectedRoles[u.id] ||
        selectedRoles[u.id] ===
        (u.roles[0] ?? "")
}
onClick = {() => void changeRole(u.id)}
                                >
    Keisti rolę
        </button>

        < button
type = "button"
className = {`btn ${u.isBlocked
        ? "btn-success"
        : "btn-danger"
    }`}
onClick = {() => void toggleBlock(u)}
                                >
{
    u.isBlocked
        ? "Atblokuoti"
        : "Užblokuoti"
}
    </button>
    </div>
    </div>
    </div>
                ))}
</div>

{/* SKELBIMŲ VALDYMAS */ }

<hr className="my-5" />

    <h3 className="mb-3" >
        Skelbimų valdymas
            </h3>

{
    loadingItems && (
        <p>Kraunami skelbimai...</p>
            )
}

{
    !loadingItems && items.length === 0 && (
        <p className="text-muted" >
            Skelbimų nėra.
                </p>
            )
}

<div className="d-flex flex-column gap-3" >
{
    items.map((item) => (
        <div className= "card" key = { item.id } >
        <div className="card-body" >
    <h5 className="card-title" >
    { item.name }
    </h5>

    < p className = "mb-1" >
    Kategorija: { " "}
                                { item.itemType ?? "Nenurodyta" }
        </p>

        < p className = "mb-3" >
        Savininkas: { " "}
                                { getOwnerEmail(item.ownerId)
}
    </p>

    < div className = "d-flex flex-wrap gap-2" >
        <Link
                                    to={ `/item/${item.id}` }
className = "btn btn-outline-primary"
    >
    Peržiūrėti
    </Link>

    < button
type = "button"
className = "btn btn-warning"
onClick = {() => startEditing(item)}
                                >
    Redaguoti
    </button>

    < button
type = "button"
className = "btn btn-danger"
onClick = {() => void deleteItem(item)}
                                >
    Ištrinti
    </button>
    </div>
    </div>
    </div>
                ))}
</div>

{/* SKELBIMO REDAGAVIMO FORMA */ }

{
    editingItem && editForm && (
        <div className="card my-5" >
            <div className="card-body" >
                <h3 className="mb-4" >
                    Redaguoti skelbimą
                        </h3>

                        < div className = "mb-3" >
                            <label className="form-label" >
                                Pavadinimas
                                </label>

                                < input
    type = "text"
    className = "form-control"
    value = { editForm.name }
    onChange = {(e) =>
    updateEditField("name", e.target.value)
}
                            />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Aprašymas
            </label>

            < textarea
className = "form-control"
rows = { 4}
value = { editForm.description }
onChange = {(e) =>
updateEditField(
    "description",
    e.target.value
)
                                }
                            />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Būklė
            </label>

            < select
className = "form-select"
value = { editForm.condition }
onChange = {(e) =>
updateEditField(
    "condition",
    e.target.value
)
                                }
                            >
{
    conditions.map((condition) => (
        <option
                                        key= { condition.value }
                                        value = { condition.value }
        >
        { condition.label }
        </option>
    ))
}
    </select>
    </div>

{/* DRABUŽIŲ LAUKAI */ }

{
    category === "Clothing" && (
        <>
        <div className="mb-3" >
            <label className="form-label" >
                Dydis
                </label>

                < input
    type = "number"
    className = "form-control"
    value = { editForm.size }
    onChange = {(e) =>
    updateEditField(
        "size",
        e.target.value
    )
}
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Spalva
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.color }
onChange = {(e) =>
updateEditField(
    "color",
    e.target.value
)
                                        }
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Medžiaga / gamintojas
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.manufacturer }
onChange = {(e) =>
updateEditField(
    "manufacturer",
    e.target.value
)
                                        }
                                    />
    </div>
    </>
                        )}

{/* ELEKTRONIKOS LAUKAI */ }

{
    category === "Electronics" && (
        <>
        <div className="mb-3" >
            <label className="form-label" >
                Gamintojas
                </label>

                < input
    type = "text"
    className = "form-control"
    value = { editForm.manufacturer }
    onChange = {(e) =>
    updateEditField(
        "manufacturer",
        e.target.value
    )
}
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Modelis
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.model }
onChange = {(e) =>
updateEditField(
    "model",
    e.target.value
)
                                        }
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Spalva
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.color }
onChange = {(e) =>
updateEditField(
    "color",
    e.target.value
)
                                        }
                                    />
    </div>
    </>
                        )}

{/* BALDŲ LAUKAI */ }

{
    category === "Furniture" && (
        <>
        <div className="mb-3" >
            <label className="form-label" >
                Medžiaga
                </label>

                < input
    type = "text"
    className = "form-control"
    value = { editForm.material }
    onChange = {(e) =>
    updateEditField(
        "material",
        e.target.value
    )
}
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Matmenys
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.dimensions }
onChange = {(e) =>
updateEditField(
    "dimensions",
    e.target.value
)
                                        }
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Spalva
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.color }
onChange = {(e) =>
updateEditField(
    "color",
    e.target.value
)
                                        }
                                    />
    </div>
    </>
                        )}

{/* TRANSPORTO LAUKAI */ }

{
    category === "Transport" && (
        <>
        <div className="mb-3" >
            <label className="form-label" >
                Gamintojas
                </label>

                < input
    type = "text"
    className = "form-control"
    value = { editForm.manufacturer }
    onChange = {(e) =>
    updateEditField(
        "manufacturer",
        e.target.value
    )
}
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Modelis
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.model }
onChange = {(e) =>
updateEditField(
    "model",
    e.target.value
)
                                        }
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Pagaminimo metai
                </label>

                < input
type = "number"
className = "form-control"
value = { editForm.year }
onChange = {(e) =>
updateEditField(
    "year",
    e.target.value
)
                                        }
                                    />
    </div>
    </>
                        )}

{/* AVALYNĖS LAUKAI */ }

{
    category === "Footwear" && (
        <>
        <div className="mb-3" >
            <label className="form-label" >
                Avalynės dydis
                    </label>

                    < input
    type = "number"
    className = "form-control"
    value = { editForm.shoeSize }
    onChange = {(e) =>
    updateEditField(
        "shoeSize",
        e.target.value
    )
}
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Gamintojas
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.manufacturer }
onChange = {(e) =>
updateEditField(
    "manufacturer",
    e.target.value
)
                                        }
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Spalva
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.color }
onChange = {(e) =>
updateEditField(
    "color",
    e.target.value
)
                                        }
                                    />
    </div>
    </>
                        )}

{/* MUZIKOS INSTRUMENTŲ LAUKAI */ }

{
    category === "Instrument" && (
        <>
        <div className="mb-3" >
            <label className="form-label" >
                Instrumento tipas
                    </label>

                    < input
    type = "text"
    className = "form-control"
    value = { editForm.instrumentType }
    onChange = {(e) =>
    updateEditField(
        "instrumentType",
        e.target.value
    )
}
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Gamintojas
            </label>

            < input
type = "text"
className = "form-control"
value = { editForm.manufacturer }
onChange = {(e) =>
updateEditField(
    "manufacturer",
    e.target.value
)
                                        }
                                    />
    </div>

    < div className = "mb-3" >
        <label className="form-label" >
            Pagaminimo metai
                </label>

                < input
type = "number"
className = "form-control"
value = { editForm.year }
onChange = {(e) =>
updateEditField(
    "year",
    e.target.value
)
                                        }
                                    />
    </div>
    </>
                        )}

<div className="d-flex flex-wrap gap-2 mt-4" >
    <button
                                type="button"
className = "btn btn-success"
disabled = { savingItem }
onClick = {() => void saveItem()}
                            >
{
    savingItem
    ? "Saugoma..."
        : "Išsaugoti pakeitimus"
}
    </button>

    < button
type = "button"
className = "btn btn-secondary"
disabled = { savingItem }
onClick = { cancelEditing }
    >
    Atšaukti
    </button>
    </div>
    </div>
    </div>
            )}
</div>
    );
}
