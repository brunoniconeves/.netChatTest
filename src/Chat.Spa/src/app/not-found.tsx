import Link from "next/link";

export default function NotFound() {
  return (
    <div className="min-h-screen grid place-items-center bg-zinc-100 dark:bg-zinc-950">
      <div className="text-center px-4">
        <h1 className="text-6xl font-bold text-zinc-900 dark:text-zinc-100 mb-4">404</h1>
        <p className="text-xl text-zinc-600 dark:text-zinc-400 mb-8">
          Page not found
        </p>
        <Link
          href="/rooms"
          className="inline-block rounded-2xl bg-emerald-600 px-6 py-3 text-sm font-medium text-white hover:bg-emerald-700 transition-colors"
        >
          Go to Rooms
        </Link>
      </div>
    </div>
  );
}

