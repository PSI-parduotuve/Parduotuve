import { NavLink, useNavigate } from "react-router-dom";
import { useAuth } from "../AuthContextValue";
import OnlineUsers from "./OnlineUsers";

export default function NavMenu() {
  const { user, loading, logout } = useAuth();
  const navigate = useNavigate();

  async function handleLogout() {
    await logout();
    navigate("/");
  }

  return (
    <header className="navbar navbar-expand-lg navbar-dark bg-dark px-4 py-2 mb-4 shadow-sm">
      <div className="container-fluid d-flex justify-content-between align-items-center">
        <NavLink className="navbar-brand fw-bold fs-4 text-white text-decoration-none" to="/">
          Mainų platforma
        </NavLink>

        <nav className="d-flex gap-3">
          <NavLink
            to="/"
            className={({ isActive }) => `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"}`}
          >
            Pradžia
          </NavLink>
          <NavLink
            to="/items"
            className={({ isActive }) => `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"}`}
          >
            Daiktai
          </NavLink>

          {!loading && user && (
            <>
              <NavLink
                to="/my-items"
                className={({ isActive }) => `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"}`}
              >
                Mano daiktai
              </NavLink>
              <NavLink
                to="/chats"
                className={({ isActive }) =>
                  `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"
                  }`
                }
              >
                Pokalbiai
              </NavLink>
              <NavLink
                to="/shipments"
                className={({ isActive }) =>
                  `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"
                  }`
                }
              >
                Siuntos
              </NavLink>
            </>
          )}

          {(user?.roles.includes("Moderator") ||
            user?.roles.includes("Admin")) && (
              <NavLink
                to="/moderation"
                className={({ isActive }) =>
                  `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"
                  }`
                }
              >
                Moderavimas
              </NavLink>
            )}
          {user?.roles.includes("Admin") && (
            <NavLink
              to="/admin"
              className={({ isActive }) =>
                `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"
                }`
              }
            >
              Administravimas
            </NavLink>
          )}

          {!loading &&
            (user ? (
              <>
                <OnlineUsers />
                <span className="text-white-50 align-self-center small">
                  {user.email}
                </span>

                <button
                  onClick={handleLogout}
                  className="nav-link px-3 py-1 rounded text-white-50 border-0 bg-transparent"
                >
                  Atsijungti
                </button>
              </>
            ) : (
              <NavLink
                to="/login"
                className={({ isActive }) => `nav-link px-3 py-1 rounded ${isActive ? "active text-white" : "text-white-50"}`}
              >
                Prisijungti
              </NavLink>
            ))}
        </nav>
      </div>

      <style>{`
        .nav-link.active {
          color: #ffffff !important;
          background-color: rgba(255, 255, 255, 0.15);
          font-weight: 600;
        }
        .nav-link:hover {
          color: #ffffff !important;
        }
      `}</style>
    </header>
  );
}