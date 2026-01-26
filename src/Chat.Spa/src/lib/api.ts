import type { CurrentUser, PersistedChatMessage, RoomDetails, RoomListItem } from "@/lib/types";

const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL ?? "";

async function jsonFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${API_BASE}${path}`, {
    ...init,
    credentials: "include",
    headers: {
      "Content-Type": "application/json",
      ...(init?.headers ?? {}),
    },
  });

  if (res.status === 401) {
    throw new Error("unauthorized");
  }

  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `HTTP ${res.status}`);
  }

  // Many endpoints return 204
  if (res.status === 204) {
    return undefined as unknown as T;
  }

  return (await res.json()) as T;
}

export async function register(userName: string, email: string, password: string) {
  await jsonFetch<void>("/api/auth/register", {
    method: "POST",
    body: JSON.stringify({ userName, email, password }),
  });
}

export async function login(userNameOrEmail: string, password: string) {
  await jsonFetch<void>("/api/auth/login", {
    method: "POST",
    body: JSON.stringify({ userName: userNameOrEmail, password }),
  });
}

export async function logout() {
  await jsonFetch<void>("/api/auth/logout", { method: "POST" });
}

export async function getCurrentUser(): Promise<CurrentUser> {
  return await jsonFetch<CurrentUser>("/api/user");
}

export async function getRooms(): Promise<RoomListItem[]> {
  return await jsonFetch<RoomListItem[]>("/api/rooms");
}

export async function createRoom(name: string): Promise<RoomListItem> {
  return await jsonFetch<RoomListItem>("/api/rooms", {
    method: "POST",
    body: JSON.stringify({ name }),
  });
}

export async function getRoomMessages(roomId: string): Promise<PersistedChatMessage[]> {
  return await jsonFetch<PersistedChatMessage[]>(
    `/api/rooms/${encodeURIComponent(roomId)}/messages?take=50`,
  );
}

export async function getRoom(roomId: string): Promise<RoomDetails> {
  return await jsonFetch<RoomDetails>(`/api/rooms/${encodeURIComponent(roomId)}`);
}


