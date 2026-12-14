
import { useEffect, useState } from "react";
import { useAuth } from "../AuthContextValue";
import { Link, useNavigate } from "react-router-dom";

type Report = {
    id: number;
    itemId: number;
    reason: string;
    createdAt: string;
    status: string;
};

type ReportedItem = {
    itemId: number;
    name: string;
    description?: string;
    ownerId?: string;
    reportCount: number;
    reports: Report[];
};

type ReportedComment = {
    commentId: number;
    itemId: number;
    itemName: string;
    commentText: string;
    reportCount: number;
    reports: Report[];
};

const API = "http://localhost:5145/api";

async function fetchReports() {
    const [itemsResponse, commentsResponse] = await Promise.all([
        fetch(`${API}/reports`, {
            credentials: "include",
        }),
        fetch(`${API}/reports/comments`, {
            credentials: "include",
        }),
    ]);

    if (
        [itemsResponse.status, commentsResponse.status].some(
            (status) => status === 401 || status === 403
        )
    ) {
        throw new Error("Neturite moderatoriaus teisių.");
    }

    if (!itemsResponse.ok || !commentsResponse.ok) {
        throw new Error("Nepavyko gauti pranešimų.");
    }

    return {
        items: (await itemsResponse.json()) as ReportedItem[],
        comments: (await commentsResponse.json()) as ReportedComment[],
    };
}

export default function Moderation() {
    const { user, loading } = useAuth();
    const navigate = useNavigate();

    // Moderator ir Admin gali naudotis moderavimo puslapiu.
    const canModerate =
        user?.roles.includes("Moderator") ||
        user?.roles.includes("Admin");

    const [items, setItems] = useState<ReportedItem[]>([]);
    const [comments, setComments] = useState<ReportedComment[]>([]);
    const [error, setError] = useState<string | null>(null);

    const loadReports = async () => {
        try {
            const reports = await fetchReports();
            setItems(reports.items);
            setComments(reports.comments);
            setError(null);
        } catch (error) {
            setError(
                error instanceof Error
                    ? error.message
                    : "Nepavyko prisijungti prie serverio."
            );
        }
    };

    useEffect(() => {
        if (loading) return;

        if (!user || !canModerate) {
            navigate("/");
            return;
        }

        let active = true;

        void fetchReports()
            .then((reports) => {
                if (!active) return;
                setItems(reports.items);
                setComments(reports.comments);
                setError(null);
            })
            .catch((error: unknown) => {
                if (!active) return;
                setError(
                    error instanceof Error
                        ? error.message
                        : "Nepavyko prisijungti prie serverio."
                );
            });

        return () => {
            active = false;
        };
    }, [loading, user, canModerate, navigate]);

    const dismiss = async (reportId: number) => {
        try {
            const response = await fetch(
                `${API}/reports/${reportId}/dismiss`,
                {
                    method: "POST",
                    credentials: "include",
                }
            );

            if (response.ok) {
                void loadReports();
            } else {
                setError("Nepavyko atmesti pranešimo.");
            }
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        }
    };

    const deleteItem = async (itemId: number) => {
        if (!window.confirm("Ar tikrai norite ištrinti šį skelbimą?")) {
            return;
        }

        try {
            const response = await fetch(`${API}/items/${itemId}`, {
                method: "DELETE",
                credentials: "include",
            });

            if (response.ok) {
                void loadReports();
            } else {
                setError("Nepavyko ištrinti skelbimo.");
            }
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        }
    };

    const deleteComment = async (
        itemId: number,
        commentId: number
    ) => {
        if (!window.confirm("Ar tikrai norite ištrinti šį komentarą?")) {
            return;
        }

        try {
            const response = await fetch(
                `${API}/items/${itemId}/comments/${commentId}`,
                {
                    method: "DELETE",
                    credentials: "include",
                }
            );

            if (response.ok) {
                void loadReports();
            } else {
                setError("Nepavyko ištrinti komentaro.");
            }
        } catch {
            setError("Nepavyko prisijungti prie serverio.");
        }
    };

    if (loading || !canModerate) {
        return null;
    }

    return (
        <div className= "container" >
        <h2 className="mb-4" > Moderavimas </h2>

    {
        error && (
            <div className="alert alert-warning" >
            { error }
                </div>
      )
    }

    {
        items.length === 0 &&
        comments.length === 0 &&
        !error && (
            <p className="text-muted" >
                Aktyvių pranešimų nėra.
          </p>
        )
    }

    {
        items.length > 0 && (
            <section>
            <h3 className="mb-3" > Skelbimų pranešimai </h3>

                < div className = "d-flex flex-column gap-3" >
                {
                    items.map((item) => (
                        <div className= "card" key = { item.itemId } >
                        <div className="card-body" >
                    <h5 className="card-title" >
                    <Link to={`/item/${item.itemId}`} >
                { item.name }
                    </Link>

                    < span className = "badge text-bg-warning ms-2" >
                    { item.reportCount } praneš.
                    </span>
                        </h5>

                        < p className = "card-text" >
                        { item.description }
                            </p>

        {
            item.reports.map((report) => (
                <div
                      className= "border-top pt-2 mt-2"
                      key = { report.id }
                >
                <div>{ report.reason } </div>

                < small className = "text-muted" >
                {
                    new Date(
                        report.createdAt
                    ).toLocaleString()
                }
                </small>

                < div className = "mt-2 d-flex gap-2" >
                <button
                          className="btn btn-outline-secondary btn-sm"
                          onClick = {() =>
                void dismiss(report.id)
                          }
                        >
            Atmesti pranešimą
                </button>

                < button
        className = "btn btn-danger btn-sm"
        onClick = {() =>
        void deleteItem(item.itemId)
    }
                        >
        Ištrinti skelbimą
            </button>
            </div>
            </div>
                  ))
}
</div>
    </div>
            ))}
</div>
    </section>
      )}

{
    comments.length > 0 && (
        <section className="mt-5" >
            <h3 className="mb-3" > Komentarų pranešimai </h3>

                < div className = "d-flex flex-column gap-3" >
                {
                    comments.map((comment) => (
                        <div
                className= "card"
                key = { comment.commentId }
                        >
                        <div className="card-body" >
                    <h5 className="card-title" >
                    <Link to={`/item/${comment.itemId}`} >
                { comment.itemName }
                    </Link>

                    < span className = "badge text-bg-warning ms-2" >
                    { comment.reportCount } praneš.
                    </span>
                        </h5>

                        < p className = "card-text" >
                        { comment.commentText }
                            </p>

    {
        comment.reports.map((report) => (
            <div
                      className= "border-top pt-2 mt-2"
                      key = { report.id }
            >
            <div>{ report.reason } </div>

            < small className = "text-muted" >
            {
                new Date(
                    report.createdAt
                ).toLocaleString()
            }
            </small>

            < div className = "mt-2 d-flex gap-2" >
            <button
                          className="btn btn-outline-secondary btn-sm"
                          onClick = {() =>
            void dismiss(report.id)
                          }
                        >
        Atmesti pranešimą
            </button>

            < button
    className = "btn btn-danger btn-sm"
    onClick = {() =>
    void deleteComment(
        comment.itemId,
        comment.commentId
    )
}
                        >
    Ištrinti komentarą
        </button>
        </div>
        </div>
                  ))}
</div>
    </div>
            ))}
</div>
    </section>
      )}
</div>
  );
}
