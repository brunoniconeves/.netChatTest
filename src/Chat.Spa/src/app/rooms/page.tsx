"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { getCurrentUser, getRooms, logout } from "@/lib/api";
import type { RoomListItem, RoomStats } from "@/lib/types";
import { createChatConnection } from "@/lib/signalr";

export default function RoomsPage() {
  const router = useRouter();
  const [rooms, setRooms] = useState<RoomListItem[]>([]);
  const [loading, setLoading] = useState(true);

  const [stats, setStats] = useState<Record<string, number>>({});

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


