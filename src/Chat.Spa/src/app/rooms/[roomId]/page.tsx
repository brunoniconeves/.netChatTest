"use client";

import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { getCurrentUser, getRoom, getRoomMessages } from "@/lib/api";
import { formatChatTimestamp } from "@/lib/format";
import type { CurrentUser, PersistedChatMessage, RealtimeMessage } from "@/lib/types";
import { createChatConnection } from "@/lib/signalr";
import RoomNotFound from "./not-found";

type TimelineItem =
  | (RealtimeMessage & { kind: "realtime" })
  | (PersistedChatMessage & { kind: "persisted"; authorType: "User" });

export default function RoomPage() {
  const router = useRouter();
  const params = useParams<{ roomId: string }>();
  const roomId = params.roomId;

  const [me, setMe] = useState<CurrentUser | null>(null);
  const [roomName, setRoomName] = useState<string>("Room");
  const [onlineUsers, setOnlineUsers] = useState<string[]>([]);
  const [showUsersPopover, setShowUsersPopover] = useState(false);
  const [items, setItems] = useState<TimelineItem[]>([]);
  const [ready, setReady] = useState(false);
  const [draft, setDraft] = useState("");
  const [suggestIndex, setSuggestIndex] = useState(0);
  const [roomNotFound, setRoomNotFound] = useState(false);
  const bottomRef = useRef<HTMLDivElement | null>(null);
  const inputRef = useRef<HTMLTextAreaElement | null>(null);

  const connectionRef = useRef<ReturnType<typeof createChatConnection> | null>(null);

  useEffect(() => {
    (async () => {
      try {
        const u = await getCurrentUser();
        setMe(u);
      } catch {
        router.replace("/login");
        return;
      }

      try {
        const room = await getRoom(roomId);
        setRoomName(room.name);
      } catch (err) {
        // Check if it's a 404 (room not found)
        const errorMessage = err instanceof Error ? err.message : String(err);
        if (errorMessage.includes("404") || errorMessage.includes("Not Found") || errorMessage.includes("HTTP 404")) {
          setRoomNotFound(true);
          setReady(true);
          return;
        }
        // For other errors, continue - hub will show "Room not found" if invalid
      }

      try {
        const msgs = await getRoomMessages(roomId);
        setItems(
          msgs.map((m) => ({
            ...m,
            kind: "persisted",
            authorType: "User",
          })),
        );
      } catch (err) {
        // If messages also fail with 404, room doesn't exist
        const errorMessage = err instanceof Error ? err.message : String(err);
        if (errorMessage.includes("404") || errorMessage.includes("Not Found") || errorMessage.includes("HTTP 404")) {
          setRoomNotFound(true);
          setReady(true);
          return;
        }
        // For other errors, continue anyway
      }
      setReady(true);
    })();
  }, [roomId, router]);

  useEffect(() => {
    if (!ready) return;

    const conn = createChatConnection({
      onMessageReceived: (rid, msg) => {
        if (rid !== roomId) return;
        setItems((prev) => [...prev, { ...msg, kind: "realtime" }]);
      },
      onOnlineUsersUpdated: (rid, users) => {
        if (rid !== roomId) return;
        setOnlineUsers(users);
      },
      onSystemNotice: (rid, t) => {
        if (rid !== roomId) return;
        const sys: RealtimeMessage = {
          id: crypto.randomUUID(),
          roomId: rid,
          userId: "00000000-0000-0000-0000-000000000000",
          userName: "System",
          text: t,
          createdAtUtc: new Date().toISOString(),
          authorType: "System",
        };
        setItems((prev) => [...prev, { ...sys, kind: "realtime" }]);
      },
    });

    connectionRef.current = conn;

    (async () => {
      try {
        await conn.start();
        await conn.invoke("JoinRoom", roomId);
        const users = (await conn.invoke("GetOnlineUsers", roomId)) as string[];
        setOnlineUsers(users ?? []);
      } catch {
        // ignored (unauthorized or server down)
      }
    })();

    return () => {
      (async () => {
        try {
          await conn.invoke("LeaveRoom", roomId);
        } catch {}
        await conn.stop().catch(() => {});
      })();
    };
  }, [ready, roomId]);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [items.length]);

  const resizeInput = () => {
    const el = inputRef.current;
    if (!el) return;

    // Reset to measure natural height.
    el.style.height = "auto";

    const cs = window.getComputedStyle(el);
    const lineHeight = Number.parseFloat(cs.lineHeight || "20") || 20;
    const paddingTop = Number.parseFloat(cs.paddingTop || "0") || 0;
    const paddingBottom = Number.parseFloat(cs.paddingBottom || "0") || 0;
    const maxHeight = lineHeight * 5 + paddingTop + paddingBottom; // up to 5 lines

    const next = Math.min(el.scrollHeight, maxHeight);
    el.style.height = `${next}px`;
    el.style.overflowY = el.scrollHeight > maxHeight ? "auto" : "hidden";
  };

  const suggestions = useMemo(() => {
    const value = draft.trimStart();
    if (!value.startsWith("/")) return [];

    const all = [
      {
        command: "/stock=",
        help: "Fetch a stock quote (example: /stock=AAPL.US)",
      },
    ];

    const lowered = value.toLowerCase();
    return all.filter((x) => x.command.toLowerCase().startsWith(lowered));
  }, [draft]);

  const applySuggestion = (command: string) => {
    const el = inputRef.current;
    if (!el) return;
    el.value = command;
    setDraft(command);
    setSuggestIndex(0);
    // Put caret at end.
    el.focus();
    el.setSelectionRange(command.length, command.length);
    resizeInput();
  };

  const visibleItems = useMemo(() => items.slice(-50), [items]);

  if (roomNotFound) {
    return <RoomNotFound />;
  }

  return (
    <div className="min-h-screen flex flex-col">
      <header className="bg-emerald-700 text-white">
        <div className="mx-auto max-w-3xl px-4 py-3 flex items-start justify-between">
          <div className="flex items-start gap-3">
            <Link className="text-sm/none opacity-90 hover:opacity-100" href="/rooms">
              ← Rooms
            </Link>
            <div>
              <div className="font-semibold leading-5">{roomName}</div>
              <div className="mt-1 relative inline-block">
                <span
                  className="inline-flex items-center rounded-full bg-zinc-200/90 px-2 py-0.5 text-[11px] font-medium text-zinc-700 dark:bg-zinc-800 dark:text-zinc-200"
                  onMouseEnter={() => setShowUsersPopover(true)}
                  onMouseLeave={() => setShowUsersPopover(false)}
                >
                  {onlineUsers.length} online
                </span>

                {showUsersPopover && (
                  <div
                    className="absolute z-10 mt-2 w-64 rounded-xl border border-zinc-200 bg-white p-2 shadow-lg text-zinc-900 dark:bg-zinc-900 dark:border-zinc-700 dark:text-zinc-100"
                    onMouseEnter={() => setShowUsersPopover(true)}
                    onMouseLeave={() => setShowUsersPopover(false)}
                  >
                    <div className="text-xs font-semibold text-zinc-600 dark:text-zinc-300 px-1 py-1">
                      Online users
                    </div>
                    {onlineUsers.length === 0 ? (
                      <div className="text-sm text-zinc-600 dark:text-zinc-300 px-1 py-2">
                        No one online.
                      </div>
                    ) : (
                      <ul className="max-h-56 overflow-auto fancy-scrollbar">
                        {onlineUsers.map((u) => (
                          <li key={u} className="px-2 py-1.5 rounded-lg hover:bg-zinc-50 dark:hover:bg-zinc-800 text-sm">
                            {u}
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                )}
              </div>
            </div>
          </div>
          <div className="text-xs opacity-90">{me?.userName}</div>
        </div>
      </header>

      <main className="flex-1">
        <div className="mx-auto max-w-3xl px-4 py-4 space-y-2">
          {visibleItems.map((m) => {
            const isMine = m.authorType === "User" && me?.userId && m.userId === me.userId;
            const isBot = m.authorType === "Bot";
            const isSystem = m.authorType === "System";
            const ts = formatChatTimestamp(m.createdAtUtc);

            if (isSystem) {
              return (
                <div key={m.id} className="text-center text-xs text-zinc-500 dark:text-zinc-300 py-1">
                  {m.text}
                </div>
              );
            }

            return (
              <div key={m.id} className={`flex ${isMine ? "justify-end" : "justify-start"}`}>
                <div
                  className={[
                    "max-w-[85%] rounded-2xl px-3 py-2 text-sm shadow-sm border",
                    "text-zinc-900 dark:text-zinc-100",
                    isMine
                      ? "bg-emerald-100 border-emerald-200 dark:bg-emerald-950 dark:border-emerald-800"
                      : "bg-white border-zinc-200 dark:bg-zinc-900 dark:border-zinc-700",
                    isBot ? "border-blue-200 bg-blue-50 dark:border-blue-800 dark:bg-blue-950" : "",
                  ].join(" ")}
                >
                  <div className="flex items-center gap-2">
                    {isBot && (
                      <div className="h-5 w-5 rounded-full bg-blue-600 text-white grid place-items-center text-[10px] font-bold">
                        B
                      </div>
                    )}
                    <div className="text-[11px] text-zinc-600 dark:text-zinc-300">
                      {isMine ? "You" : m.userName}
                    </div>
                  </div>
                  <div className="mt-1 whitespace-pre-wrap">{m.text}</div>
                  {ts && (
                    <div className={`mt-1 text-[10px] ${isMine ? "text-right" : "text-left"} text-zinc-500 dark:text-zinc-400`}>
                      {ts}
                    </div>
                  )}
                </div>
              </div>
            );
          })}
          <div ref={bottomRef} />
        </div>
      </main>

      <footer className="border-t border-zinc-200 bg-white dark:bg-zinc-950 dark:border-zinc-800">
        <div className="mx-auto max-w-3xl px-4 py-3 flex gap-2 items-end relative">
          <div className="flex-1 relative">
            {suggestions.length > 0 && (
              <div className="absolute bottom-full mb-2 w-full">
                <div className="rounded-2xl border border-zinc-200 bg-white shadow-sm overflow-hidden dark:bg-zinc-900 dark:border-zinc-700">
                  {suggestions.map((s, idx) => (
                    <button
                      key={s.command}
                      type="button"
                      className={[
                        "w-full text-left px-3 py-2 text-sm",
                        idx === suggestIndex
                          ? "bg-emerald-50 text-emerald-900 dark:bg-emerald-950/50 dark:text-emerald-100"
                          : "text-zinc-900 hover:bg-zinc-50 dark:text-zinc-100 dark:hover:bg-zinc-800",
                      ].join(" ")}
                      onMouseDown={(e) => {
                        // Prevent textarea blur
                        e.preventDefault();
                      }}
                      onClick={() => applySuggestion(s.command)}
                    >
                      <div className="font-medium">{s.command}</div>
                      <div className="text-xs text-zinc-500 dark:text-zinc-300">{s.help}</div>
                    </button>
                  ))}
                </div>
              </div>
            )}

            <textarea
              ref={inputRef}
              className="w-full min-h-10 resize-none rounded-2xl border border-zinc-200 pl-3 pr-5 py-2 text-sm leading-5 outline-none focus:ring-2 focus:ring-emerald-200 bg-white text-zinc-900 placeholder:text-zinc-400 dark:bg-zinc-900 dark:text-zinc-100 dark:border-zinc-700 dark:placeholder:text-zinc-500 fancy-scrollbar overflow-y-hidden overflow-x-hidden"
              rows={1}
              placeholder="Message… (or /stock=AAPL.US)"
              onInput={(e) => {
                setDraft((e.currentTarget as HTMLTextAreaElement).value);
                setSuggestIndex(0);
                resizeInput();
              }}
              onKeyDown={(e) => {
                if (suggestions.length === 0) return;

                if (e.key === "Escape") {
                  setDraft("");
                  setSuggestIndex(0);
                  return;
                }

                if (e.key === "ArrowDown") {
                  e.preventDefault();
                  setSuggestIndex((i) => Math.min(i + 1, suggestions.length - 1));
                  return;
                }
                if (e.key === "ArrowUp") {
                  e.preventDefault();
                  setSuggestIndex((i) => Math.max(i - 1, 0));
                  return;
                }

                if (e.key === "Tab" || e.key === "Enter") {
                  // Accept suggestion when command is being typed; keep Enter for sending only if no suggestions.
                  e.preventDefault();
                  applySuggestion(suggestions[suggestIndex]?.command ?? suggestions[0]!.command);
                }
              }}
            />
          </div>
          <button
            className="h-10 self-end rounded-2xl bg-emerald-600 px-5 text-sm font-medium text-white hover:bg-emerald-700 mb-2"
            onClick={async () => {
              const t = inputRef.current?.value ?? "";
              if (inputRef.current) {
                inputRef.current.value = "";
                setDraft("");
                setSuggestIndex(0);
                resizeInput();
              }
              try {
                await connectionRef.current?.invoke("SendMessage", roomId, t);
              } catch {
                // ignore; server will send SystemNotice if needed
              }
            }}
          >
            Send
          </button>
        </div>
      </footer>
    </div>
  );
}


