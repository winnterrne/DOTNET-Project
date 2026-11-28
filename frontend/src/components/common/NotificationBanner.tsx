import { useState, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Bell,
  CheckCircle2,
  AlertTriangle,
  XCircle,
  Info,
  X,
  ChevronLeft,
  ChevronRight,
  ArrowRight,
} from 'lucide-react';
import { useApp } from '../../store/AppContext';
import type { Notification } from '../../types';

const TYPE_META: Record<
  Notification['type'],
  { color: string; bg: string; border: string; icon: typeof Info }
> = {
  danger: {
    color: '#ef4444',
    bg: 'rgba(239, 68, 68, 0.10)',
    border: 'rgba(239, 68, 68, 0.35)',
    icon: XCircle,
  },
  warning: {
    color: '#f59e0b',
    bg: 'rgba(245, 158, 11, 0.10)',
    border: 'rgba(245, 158, 11, 0.35)',
    icon: AlertTriangle,
  },
  success: {
    color: '#10b981',
    bg: 'rgba(16, 185, 129, 0.10)',
    border: 'rgba(16, 185, 129, 0.35)',
    icon: CheckCircle2,
  },
  info: {
    color: '#3b82f6',
    bg: 'rgba(59, 130, 246, 0.10)',
    border: 'rgba(59, 130, 246, 0.35)',
    icon: Info,
  },
};

const TYPE_PRIORITY: Record<Notification['type'], number> = {
  danger: 0,
  warning: 1,
  success: 2,
  info: 3,
};

interface NotificationBannerProps {
  /** Chỉ hiển thị các loại thông báo nhất định nếu cần */
  types?: Notification['type'][];
}

export function NotificationBanner({ types }: NotificationBannerProps) {
  const { db, user, act } = useApp();
  const navigate = useNavigate();
  const [index, setIndex] = useState(0);

  const unreadList = useMemo(() => {
    if (!user) return [];
    return db.notifications
      .filter((n) => n.userId === user.id && !n.read && (!types || types.includes(n.type)))
      .sort((a, b) => {
        const pDiff = TYPE_PRIORITY[a.type] - TYPE_PRIORITY[b.type];
        if (pDiff !== 0) return pDiff;
        return b.createdAt.localeCompare(a.createdAt);
      });
  }, [db.notifications, user, types]);

  if (unreadList.length === 0) return null;

  const safeIndex = index >= unreadList.length ? 0 : index;
  const current = unreadList[safeIndex];
  const meta = TYPE_META[current.type] ?? TYPE_META.info;
  const Icon = meta.icon;

  const markRead = (id: string) => {
    act((d) => {
      const target = d.notifications.find((n) => n.id === id);
      if (target) target.read = true;
    });
    if (safeIndex >= unreadList.length - 1 && safeIndex > 0) {
      setIndex(safeIndex - 1);
    }
  };

  const handleOpen = () => {
    markRead(current.id);
    navigate(current.link || '/notifications');
  };

  return (
    <div
      className="card mb16"
      role="status"
      aria-live="polite"
      style={{
        padding: '12px 16px',
        background: meta.bg,
        border: `1px solid ${meta.border}`,
        borderLeft: `4px solid ${meta.color}`,
      }}
    >
      <div className="row between wrap" style={{ gap: 12, alignItems: 'center' }}>
        <div className="row" style={{ gap: 12, flex: 1, minWidth: 220, alignItems: 'flex-start' }}>
          <div
            style={{
              width: 34,
              height: 34,
              borderRadius: 10,
              background: `${meta.color}22`,
              color: meta.color,
              display: 'grid',
              placeItems: 'center',
              flexShrink: 0,
            }}
          >
            <Icon size={18} />
          </div>
          <div style={{ minWidth: 0 }}>
            <div className="row wrap" style={{ gap: 8, alignItems: 'center' }}>
              <span className="bold" style={{ fontSize: 14, color: meta.color }}>
                {current.title}
              </span>
              {unreadList.length > 1 && (
                <span
                  className="small"
                  style={{
                    padding: '1px 7px',
                    borderRadius: 999,
                    background: `${meta.color}20`,
                    color: meta.color,
                    fontWeight: 600,
                  }}
                >
                  <Bell size={11} style={{ verticalAlign: 'middle', marginRight: 3 }} />
                  {safeIndex + 1}/{unreadList.length} mới
                </span>
              )}
            </div>
            <div className="small muted" style={{ marginTop: 2 }}>
              {current.message}
            </div>
          </div>
        </div>

        <div className="row" style={{ gap: 6, flexShrink: 0 }}>
          {unreadList.length > 1 && (
            <>
              <button
                type="button"
                className="icon-btn"
                title="Thông báo trước"
                onClick={() => setIndex((safeIndex - 1 + unreadList.length) % unreadList.length)}
              >
                <ChevronLeft size={15} />
              </button>
              <button
                type="button"
                className="icon-btn"
                title="Thông báo tiếp theo"
                onClick={() => setIndex((safeIndex + 1) % unreadList.length)}
              >
                <ChevronRight size={15} />
              </button>
            </>
          )}
          <button type="button" className="btn sm ghost" onClick={handleOpen}>
            Xem chi tiết <ArrowRight size={13} />
          </button>
          <button
            type="button"
            className="icon-btn"
            title="Đánh dấu đã đọc"
            aria-label="Đóng thông báo"
            onClick={() => markRead(current.id)}
          >
            <X size={15} />
          </button>
        </div>
      </div>
    </div>
  );
}
