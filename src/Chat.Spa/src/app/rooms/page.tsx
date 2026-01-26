"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { createRoom, getCurrentUser, getRooms, logout } from "@/lib/api";
import type { RoomListItem, RoomStats } from "@/lib/types";
import { createChatConnection } from "@/lib/signalr";

export default function RoomsPage() {
  const router = useRouter();
  const [rooms, setRooms] = useState<RoomListItem[]>([]);
  const [loading, setLoading] = useState(true);

  const [stats, setStats] = useState<Record<string, number>>({});
  const [newRoomName, setNewRoomName] = useState("");
  const [createBusy, setCreateBusy] = useState(false);
  const [createError, setCreateError] = useState<string | null>(null);

  useEffect(() => {
    (async () => {
      try {
        await getCurrentUser();
      } catch {
        router.replace("/login");
        return;
      }

      const list = await getRooms();
      setRooms(list);
      setLoading(false);
    })();
  }, [router]);

  useEffect(() => {
    const conn = createChatConnection({
      onRoomStatsUpdated: (s: RoomStats[]) => {
        const map: Record<string, number> = {};
        for (const r of s) map[r.roomId] = r.connectedUsers;
        setStats(map);
      },
    });

    conn
      .start()
      .catch(() => {
        // Ignore; user may not be logged in yet.
      });

    return () => {
      conn.stop().catch(() => {});
    };
  }, []);

  const roomsWithStats = useMemo(
    () =>
      rooms.map((r) => ({
        ...r,
        connectedUsers: stats[r.id] ?? r.connectedUsers ?? 0,
      })),
    [rooms, stats],
  );

  return (
    <div className="min-h-screen">
      <header className="mx-auto max-w-3xl px-4 pt-6 pb-4 flex items-center justify-between">
        <div>
          <h1 className="text-xl font-semibold">Rooms</h1>
          <p className="text-sm text-zinc-600 dark:text-zinc-300">Pick a room to start chatting.</p>
        </div>
        <button
          className="text-sm text-zinc-700 hover:underline dark:text-zinc-200"
          onClick={async () => {
            await logout();
            router.replace("/login");
          }}
        >
          Logout
        </button>
      </header>

      <main className="mx-auto max-w-3xl px-4 pb-10">
        <form
          className="mb-4 flex gap-2 items-end"
          onSubmit={async (e) => {
            e.preventDefault();
            setCreateError(null);
            const name = newRoomName.trim();
            if (!name) {
              setCreateError("Room name is required.");
              return;
            }
            setCreateBusy(true);
            try {
              await createRoom(name);
              setNewRoomName("");
              const list = await getRooms();
              setRooms(list);
            } catch (err: any) {
              setCreateError(err?.message ?? "Failed to create room.");
            } finally {
              setCreateBusy(false);
            }
          }}
        >
          <div className="flex-1">
            <label className="block text-xs text-zinc-600 dark:text-zinc-300 mb-1">
              Create a new room
            </label>
            <input
              value={newRoomName}
              onChange={(e) => setNewRoomName(e.target.value)}
              className="w-full rounded-xl border border-zinc-200 px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-900 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500"
              placeholder="Room name (e.g., Design)"
              maxLength={128}
            />
            {createError && (
              <div className="mt-1 text-xs text-red-600">{createError}</div>
            )}
          </div>
          <button
            type="submit"
            disabled={createBusy}
            className="h-10 rounded-xl bg-emerald-600 px-4 text-sm font-medium text-white hover:bg-emerald-700 disabled:opacity-60"
          >
            {createBusy ? "Creating…" : "Create"}
          </button>
        </form>

        {loading ? (
          <div className="text-sm text-zinc-600 dark:text-zinc-300">Loading…</div>
        ) : (
          <div className="space-y-3">
            {roomsWithStats.map((r) => (
              <Link
                key={r.id}
                href={`/rooms/${r.id}`}
                className="block rounded-2xl border border-zinc-200 bg-white p-4 shadow-sm hover:bg-zinc-50 text-zinc-900 dark:bg-zinc-900 dark:border-zinc-700 dark:text-zinc-100 dark:hover:bg-zinc-800"
              >
                <div className="flex items-center justify-between">
                  <div className="font-medium">{r.name}</div>
                  <div className="text-xs text-zinc-500 dark:text-zinc-300">
                    {r.connectedUsers} online · {r.persistedMessageCount} msgs
                  </div>
                </div>
              </Link>
            ))}
          </div>
        )}
      </main>
    </div>
  );
}


