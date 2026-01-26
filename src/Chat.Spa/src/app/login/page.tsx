"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { login } from "@/lib/api";

export default function LoginPage() {
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  return (
    <div className="min-h-screen grid place-items-center px-4">
      <div className="w-full max-w-sm rounded-2xl bg-white p-6 shadow-sm border border-zinc-200 text-zinc-900 dark:bg-zinc-900 dark:border-zinc-700 dark:text-zinc-100">
        <h1 className="text-xl font-semibold">Login</h1>
        <p className="text-sm text-zinc-600 dark:text-zinc-300 mt-1">Use your username or email.</p>

        <form
          className="mt-5 space-y-3"
          onSubmit={async (e) => {
            e.preventDefault();
            setError(null);
            setBusy(true);
            try {
              const fd = new FormData(e.currentTarget);
              const userNameOrEmail = String(fd.get("userNameOrEmail") ?? "");
              const password = String(fd.get("password") ?? "");
              await login(userNameOrEmail, password);
              router.replace("/rooms");
            } catch {
              setError("Login failed.");
            } finally {
              setBusy(false);
            }
          }}
        >
          <input
            name="userNameOrEmail"
            className="w-full rounded-xl border border-zinc-200 px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-950 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500"
            placeholder="Username or email"
            autoComplete="username"
          />
          <input
            name="password"
            className="w-full rounded-xl border border-zinc-200 px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-950 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500"
            placeholder="Password"
            type="password"
            autoComplete="current-password"
          />

          {error && <div className="text-sm text-red-600">{error}</div>}

          <button
            className="w-full rounded-xl bg-emerald-600 py-2 text-sm font-medium text-white hover:bg-emerald-700 disabled:opacity-60"
            disabled={busy}
          >
            {busy ? "Signing in…" : "Sign in"}
          </button>
        </form>

        <div className="mt-4 text-sm text-zinc-600 dark:text-zinc-300">
          No account?{" "}
          <Link className="text-emerald-700 hover:underline" href="/register">
            Register
          </Link>
        </div>
      </div>
    </div>
  );
}


