import * as signalR from '@microsoft/signalr';
import { getAuthToken } from '../api/apiClient';
import { emitNavCountsChanged, emitNotificationsChanged } from '../api/notificationsApi';

let connection: signalR.HubConnection | null = null;
let startPromise: Promise<void> | null = null;
let stopping = false;
let toastHandler: ((title: string, content?: string) => void) | null = null;

function resolveHubUrl(): string {
  const apiUrl = (import.meta.env.VITE_API_URL as string | undefined)?.trim();
  if (apiUrl) {
    if (apiUrl.startsWith('/')) {
      return '/hubs/notifications';
    }
    try {
      const parsed = new URL(apiUrl);
      return `${parsed.origin}/hubs/notifications`;
    } catch {
      // fallback below
    }
  }
  return import.meta.env.DEV
    ? '/hubs/notifications'
    : 'http://localhost:5111/hubs/notifications';
}

export async function startRealtimeConnection(
  onNotificationToast?: (title: string, content?: string) => void,
): Promise<void> {
  toastHandler = onNotificationToast ?? null;
  stopping = false;
  const token = getAuthToken();
  if (!token) return;

  if (connection && connection.state !== signalR.HubConnectionState.Disconnected) {
    return;
  }

  if (startPromise) {
    await startPromise;
    return;
  }

  const conn = new signalR.HubConnectionBuilder()
    .withUrl(resolveHubUrl(), {
      accessTokenFactory: () => getAuthToken() ?? '',
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(signalR.LogLevel.Warning)
    .build();

  conn.on('NotificationsUpdated', (payload?: { title?: string; content?: string } | null) => {
    emitNotificationsChanged();
    if (payload?.title && toastHandler) {
      toastHandler(payload.title, payload.content);
    }
  });

  conn.on('NavCountsUpdated', () => {
    emitNavCountsChanged();
  });

  conn.onreconnected(() => {
    emitNotificationsChanged();
    emitNavCountsChanged();
  });

  connection = conn;

  const currentStart = (async () => {
    try {
      await conn.start();
    } catch {
      // Nếu mất kết nối tạm thời hoặc bị abort khi unmount nhanh, bỏ qua lỗi negotiation
    }
  })();

  startPromise = currentStart;
  try {
    await currentStart;
  } finally {
    if (startPromise === currentStart) {
      startPromise = null;
    }
  }

  if (stopping && connection === conn) {
    connection = null;
    if (conn.state !== signalR.HubConnectionState.Disconnected) {
      try {
        await conn.stop();
      } catch {
        // ignore stop errors
      }
    }
  }
}

export async function stopRealtimeConnection(): Promise<void> {
  stopping = true;
  toastHandler = null;
  if (startPromise) {
    try {
      await startPromise;
    } catch {
      // ignore
    }
  }
  const current = connection;
  connection = null;
  if (!current || current.state === signalR.HubConnectionState.Disconnected) return;
  try {
    await current.stop();
  } catch {
    // ignore stop errors
  }
}
