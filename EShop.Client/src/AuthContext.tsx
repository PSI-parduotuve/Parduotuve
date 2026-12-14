import { useEffect, useState } from "react";
import type { ReactNode } from "react";
import { AuthContext, type User } from "./AuthContextValue";

const API = "http://localhost:5145/api/auth";

const errorMessages: Record<string, string> = {
  DuplicateUserName: "Vartotojas su tokiu el. paštu jau egzistuoja.",
  DuplicateEmail: "Vartotojas su tokiu el. paštu jau egzistuoja.",
  InvalidEmail: "Neteisingas el. pašto formatas.",
  PasswordTooShort: "Slaptažodis turi būti bent 6 simbolių ilgio.",
  PasswordRequiresDigit: "Slaptažodyje turi būti bent vienas skaitmuo.",
  PasswordRequiresLower: "Slaptažodyje turi būti bent viena mažoji raidė.",
  PasswordRequiresUpper: "Slaptažodyje turi būti bent viena didžioji raidė.",
  PasswordRequiresNonAlphanumeric: "Slaptažodyje turi būti bent vienas simbolis (pvz., !).",
};

async function fetchUser(): Promise<User | null> {
  const res = await fetch(`${API}/me`, {
    credentials: "include",
  });
  if (!res.ok) return null;

  const data = await res.json();
  return {
    id: data.id,
    email: data.email,
    roles: data.roles ?? [],
  };
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(true);

  async function loadUser() {
    try {
      setUser(await fetchUser());
    } catch {
      setUser(null);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    let active = true;

    void fetchUser()
      .then((currentUser) => {
        if (active) setUser(currentUser);
      })
      .catch(() => {
        if (active) setUser(null);
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, []);

  async function login(email: string, password: string) {
    try {
      const res = await fetch(`${API}/login?useCookies=true`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "include",
        body: JSON.stringify({ email, password }),
      });
      if (!res.ok) {
        return "Neteisingas el. paštas arba slaptažodis.";
      }
      await loadUser();
      return null;
    } catch {
      return "Nepavyko prisijungti prie serverio.";
    }
  }

  // Returns error if registration failed, null if it worked
  async function register(email: string, password: string) {
    try {
      const res = await fetch(`${API}/register`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "include",
        body: JSON.stringify({ email, password }),
      });
      if (!res.ok) {
        const data = await res.json().catch(() => null);
        const codes = data?.errors ? Object.keys(data.errors) : [];
        if (codes.length > 0) {
          return codes
            .map((code) => errorMessages[code] ?? data.errors[code][0])
            .join(" ");
        }
        return "Registracija nepavyko.";
      }
      // Registration worked
      return await login(email, password);
    } catch {
      return "Nepavyko prisijungti prie serverio.";
    }
  }

  async function logout() {
    try {
      await fetch(`${API}/logout`, {
        method: "POST",
        credentials: "include",
      });
    } finally {
      setUser(null);
    }
  }

  return (
    <AuthContext.Provider value={{ user, loading, login, register, logout }}>
      {children}
    </AuthContext.Provider>
  );
}