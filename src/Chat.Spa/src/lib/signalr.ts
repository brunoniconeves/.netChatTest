import * as signalR from "@microsoft/signalr";
import type { RealtimeMessage, RoomStats } from "@/lib/types";

const HUB_URL = process.env.NEXT_PUBLIC_HUB_URL ?? "/hubs/chat";

export type ChatHubHandlers = {
  onRoomStatsUpdated?: (stats: RoomStats[]) => void;
  onMessageReceived?: (roomId: string, msg: RealtimeMessage) => void;
  onSystemNotice?: (roomId: string, text: string) => void;
  onOnlineUsersUpdated?: (roomId: string, users: string[]) => void;
};

export function createChatConnection(handlers: ChatHubHandlers) {
  const connection = new signalR.HubConnectionBuilder()
    .withUrl(HUB_URL, { withCredentials: true })
    .withAutomaticReconnect()
    .configureLogging(signalR.LogLevel.Information)
    .build();

  connection.on("RoomStatsUpdated", (rooms: RoomStats[]) => handlers.onRoomStatsUpdated?.(rooms));
  connection.on("MessageReceived", (roomId: string, message: RealtimeMessage) =>
    handlers.onMessageReceived?.(roomId, message),
  );
  connection.on("SystemNotice", (roomId: string, text: string) => handlers.onSystemNotice?.(roomId, text));
  connection.on("OnlineUsersUpdated", (roomId: string, users: string[]) =>
    handlers.onOnlineUsersUpdated?.(roomId, users),
  );

  return connection;
}


