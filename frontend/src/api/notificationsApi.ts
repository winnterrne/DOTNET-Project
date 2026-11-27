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
