import { request } from './apiClient';
import type { Notification, Role } from '../types';

export interface NotificationApiDto {
  id: string;
  userId: string;
  type: string;
  title: string;
  content: string;
  isRead: boolean;
  createdAt: string;
  refType?: string | null;
  refId?: string | null;
}

export const NOTIFICATIONS_CHANGED_EVENT = 'dfgym:notifications-changed';
export const NAV_COUNTS_CHANGED_EVENT = 'dfgym:nav-counts-changed';

export function emitNotificationsChanged() {
  window.dispatchEvent(new Event(NOTIFICATIONS_CHANGED_EVENT));
}

export function emitNavCountsChanged() {
  window.dispatchEvent(new Event(NAV_COUNTS_CHANGED_EVENT));
}

export function emitAppDataChanged() {
  emitNotificationsChanged();
  emitNavCountsChanged();
}

/** Đăng ký tự động làm mới dữ liệu khi có SignalR event, focus hoặc quay lại tab. */
export function subscribeRealtimeRefresh(
  onRefresh: () => void,
  events: readonly string[] = [NOTIFICATIONS_CHANGED_EVENT, NAV_COUNTS_CHANGED_EVENT],
): () => void {
  const handleRefresh = () => onRefresh();
  const handleVisibility = () => {
    if (document.visibilityState === 'visible') {
      onRefresh();
    }
  };

  for (const eventName of events) {
    window.addEventListener(eventName, handleRefresh);
  }
  window.addEventListener('focus', handleRefresh);
  document.addEventListener('visibilitychange', handleVisibility);

  return () => {
    for (const eventName of events) {
      window.removeEventListener(eventName, handleRefresh);
    }
    window.removeEventListener('focus', handleRefresh);
    document.removeEventListener('visibilitychange', handleVisibility);
  };
}

export function mapNotificationType(type?: string): Notification['type'] {
  const t = type?.toLowerCase() ?? '';
  if (
    t.includes('success') ||
    t.includes('confirmed') ||
    t.includes('approved') ||
    t.includes('promoted')
  ) {
    return 'success';
  }
  if (
    t.includes('danger') ||
    t.includes('error') ||
    t.includes('failed') ||
    t.includes('payment_failed') ||
    t.includes('rejected') ||
    t.includes('expired') ||
    t.includes('timeout')
  ) {
    return 'danger';
  }
  if (
    t.includes('warning') ||
    t.includes('cancelled') ||
    t.includes('noshow') ||
    t.includes('no_show') ||
    t.includes('waitlist_joined') ||
    t.includes('freeze_request') ||
    t.includes('expiring') ||
    t.includes('low_sessions') ||
    t.includes('equipment_issue')
  ) {
    return 'warning';
  }
  return 'info';
}

export function resolveNotificationLink(n: NotificationApiDto, role?: Role): string | null {
  const ref = n.refType?.toLowerCase();
  const type = n.type?.toLowerCase() ?? '';
  if (!ref) return null;

  if (ref.includes('equipment')) {
    if (role === 'admin') return '/admin/equipment';
    if (role === 'receptionist') return '/staff/equipment';
    return '/member/equipment';
  }
  if (ref.includes('freeze')) {
    if (role === 'receptionist') return '/staff/freeze';
    if (role === 'trainer') return '/trainer/requests';
    if (role === 'admin') return '/admin/reports';
    return '/member/memberships';
  }
  if (ref.includes('payment')) {
    if (role === 'admin') return '/admin/reports';
    if (role === 'receptionist') return '/staff/members';
    if (type.includes('failed') || type.includes('error') || type.includes('danger')) {
      return '/member/memberships';
    }
    return '/member/payments';
  }
  if (ref.includes('membership')) {
    if (role === 'receptionist') return '/staff/members';
    if (role === 'admin') return '/admin/plans';
    return '/member/memberships';
  }
  if (ref.includes('card')) {
    if (role === 'receptionist') return '/staff/member-cards';
    if (role === 'admin') return '/admin/users';
    return '/member/card';
  }
  if (ref.includes('rule')) {
    return !role || role === 'member' ? '/member/rules' : '/rules';
  }
  if (
    ref.includes('classsession') ||
    ref.includes('trainersessionreminder') ||
    ref.includes('class') ||
    ref === 'session'
  ) {
    if (role === 'trainer') return '/trainer/classes';
    if (role === 'admin') return '/admin/classes';
    if (role === 'receptionist') return '/staff';
    return '/member/bookings';
  }
  if (
    ref.includes('bookingreminder') ||
    ref.includes('trainerbookingreminder') ||
    ref.includes('booking') ||
    ref.includes('waitlist')
  ) {
    if (role === 'trainer') return '/trainer/requests';
    if (role === 'admin') return '/admin/reports';
    if (role === 'receptionist') return '/staff/checkin';
    return '/member/bookings';
  }
  if (ref.includes('checkin')) {
    if (role === 'receptionist') return '/staff/history';
    if (role === 'admin') return '/admin/checkins';
    return '/member/card';
  }
  if (ref.includes('review')) {
    if (role === 'trainer') return '/trainer/reviews';
    if (role === 'admin') return '/admin/reports';
    return '/member/bookings';
  }
  return null;
}

export const notificationsApi = {
  getAll: (unreadOnly = false) =>
    request<NotificationApiDto[]>(`/notifications${unreadOnly ? '?unreadOnly=true' : ''}`),
  getUnreadCount: () => request<{ count: number }>('/notifications/unread-count'),
  markAsRead: async (id: string) => {
    await request<void>(`/notifications/${id}/read`, { method: 'PATCH' });
    emitNotificationsChanged();
  },
  markAllAsRead: async () => {
    await request<void>('/notifications/read-all', { method: 'PATCH' });
    emitNotificationsChanged();
  },
  deleteAll: async () => {
    await request<void>('/notifications', { method: 'DELETE' });
    emitNotificationsChanged();
  },
};
