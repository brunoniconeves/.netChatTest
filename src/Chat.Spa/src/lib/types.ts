export type CurrentUser = {
  userId: string;
  userName: string;
  email?: string | null;
};

export type RoomListItem = {
  id: string;
  name: string;
  connectedUsers: number;
  persistedMessageCount: number;
};

export type PersistedChatMessage = {
  id: string;
  roomId: string;
  userId: string;
  userName: string;
  text: string;
  createdAtUtc: string;
};

export type RealtimeMessage = {
  id: string;
  roomId: string;
  userId: string;
  userName: string;
  text: string;
  createdAtUtc: string;
  authorType: "User" | "Bot" | "System";
};

export type RoomStats = {
  roomId: string;
  connectedUsers: number;
};

export type RoomDetails = {
  id: string;
  name: string;
  slug: string;
  connectedUsers: number;
  persistedMessageCount: number;
};



