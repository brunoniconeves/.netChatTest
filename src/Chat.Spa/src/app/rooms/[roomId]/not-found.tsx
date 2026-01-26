import Link from "next/link";

export default function RoomNotFound() {
  return (
    <div className="min-h-screen flex flex-col bg-zinc-100 dark:bg-zinc-950">
      <header className="bg-emerald-700 text-white">
        <div className="mx-auto max-w-3xl px-4 py-3">
          <Link className="text-sm/none opacity-90 hover:opacity-100" href="/rooms">
            ← Rooms
          </Link>
        </div>
      </header>

      <main className="flex-1 grid place-items-center">
        <div className="text-center px-4 max-w-md">
          <h1 className="text-4xl font-bold text-zinc-900 dark:text-zinc-100 mb-3">
            Room not found
          </h1>
          <p className="text-lg text-zinc-600 dark:text-zinc-400 mb-8">
            The chat room you're looking for doesn't exist or has been removed.
          </p>
          <Link
            href="/rooms"
            className="inline-block rounded-2xl bg-emerald-600 px-6 py-3 text-sm font-medium text-white hover:bg-emerald-700 transition-colors"
          >
            Back to Rooms
          </Link>
        </div>
      </main>
    </div>
  );
}

