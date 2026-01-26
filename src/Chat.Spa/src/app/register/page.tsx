"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { register } from "@/lib/api";

export default function RegisterPage() {
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  return (
    <div className="min-h-screen grid place-items-center px-4">
      <div className="w-full max-w-sm rounded-2xl bg-white p-6 shadow-sm border border-zinc-200 text-zinc-900 dark:bg-zinc-900 dark:border-zinc-700 dark:text-zinc-100">
        <h1 className="text-xl font-semibold">Register</h1>
        <p className="text-sm text-zinc-600 dark:text-zinc-300 mt-1">Create your account.</p>

        <form
          className="mt-5 space-y-3"
          onSubmit={async (e) => {
            e.preventDefault();
            setError(null);
            setBusy(true);
            try {
              const fd = new FormData(e.currentTarget);
              const userName = String(fd.get("userName") ?? "");
              const email = String(fd.get("email") ?? "");
              const password = String(fd.get("password") ?? "");
              await register(userName, email, password);
              router.replace("/rooms");
            } catch {
              setError("Registration failed.");
            } finally {
              setBusy(false);
            }
          }}
        >
          <input
            name="userName"
            className="w-full rounded-xl border border-zinc-200 px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-950 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500"
            placeholder="Username"
            autoComplete="username"
          />
          <input
            name="email"
            className="w-full rounded-xl border border-zinc-200 px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-950 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500"
            placeholder="Email"
            autoComplete="email"
          />
          <input
            name="password"
            className="w-full rounded-xl border border-zinc-200 px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-950 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500"
            placeholder="Password (min 8)"
            type="password"
            autoComplete="new-password"
          />

          {error && <div className="text-sm text-red-600">{error}</div>}

          <button
            className="w-full rounded-xl bg-emerald-600 py-2 text-sm font-medium text-white hover:bg-emerald-700 disabled:opacity-60"
            disabled={busy}
          >
            {busy ? "Creating…" : "Create account"}
          </button>
        </form>

        <div className="mt-4 text-sm text-zinc-600 dark:text-zinc-300">
          Already have an account?{" "}
          <Link className="text-emerald-700 hover:underline" href="/login">
            Login
          </Link>
        </div>
      </div>
    </div>
  );
}


