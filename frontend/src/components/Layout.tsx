import { useState, useRef, useEffect, useCallback } from 'react';
import type { ReactNode } from 'react';
import { NavLink, Outlet, useNavigate, Navigate, useLocation } from 'react-router-dom';
import {
  LayoutDashboard, User as UserIcon, Activity, CreditCard, CalendarDays, Dumbbell, ClipboardList, QrCode, Receipt, Wrench, Bell,
  LogOut, Menu, CalendarClock, Inbox, Star, ScanLine, Snowflake, History, Users, Building2, Package, BarChart3,
  CheckCircle2, AlertTriangle, Info, XCircle, KeyRound, Zap, Sun, Moon, Sparkles, BookOpen, Settings,
} from 'lucide-react';
import { useApp } from '../store/AppContext';
import { Avatar, Badge } from './ui';
import { roleLabel } from './labels';
import { timeAgo } from '../utils';
import { getAuthToken } from '../api/apiClient';
import {
  notificationsApi,
  mapNotificationType,
  resolveNotificationLink,
  NOTIFICATIONS_CHANGED_EVENT,
  NAV_COUNTS_CHANGED_EVENT,
  type NotificationApiDto,
} from '../api/notificationsApi';
import { ptApi } from '../api/ptApi';
import { membershipPlansApi } from '../api/membershipPlansApi';
import { equipmentsApi } from '../api/equipmentsApi';
import { startRealtimeConnection, stopRealtimeConnection } from '../services/realtimeService';
import type { Role, Notification } from '../types';

interface NavItem { to: string; label: string; icon: ReactNode; count?: number; end?: boolean }

function useNav(role: Role, pathname: string): { section: string; items: NavItem[] }[] {
  const { user } = useApp();
  const [counts, setCounts] = useState({ pt: 0, freeze: 0, eq: 0 });
  const userId = user?.id;
  const userBranchId = user?.branchId;

  const loadCounts = useCallback(async () => {
    if (!getAuthToken() || !userId) return;
    try {
      if (role === 'trainer') {
        const reqs = await ptApi.getTrainerPtRequests();
        setCounts((c) => ({ ...c, pt: reqs.filter((r) => r.status.toLowerCase() === 'pending').length }));
      } else if (role === 'receptionist') {
        const [freezes, reps] = await Promise.all([
          membershipPlansApi.getAllFreezeRequests('Pending').catch(() => []),
          equipmentsApi.getReports().catch(() => []),
        ]);
        setCounts({
          pt: 0,
          freeze: freezes.filter((f) => f.status.toLowerCase() === 'pending').length,
          eq: reps.filter((r) => r.status === 'pending' && (!userBranchId || r.branchId === userBranchId)).length,
        });
      } else if (role === 'admin') {
        const reps = await equipmentsApi.getReports().catch(() => []);
        setCounts((c) => ({ ...c, eq: reps.filter((r) => r.status === 'pending').length }));
      }
    } catch {
      /* ignore nav badge fetch errors */
    }
  }, [role, userId, userBranchId]);

  useEffect(() => {
    void loadCounts();

    const onRefresh = () => {
      void loadCounts();
    };
    const onVisibility = () => {
      if (document.visibilityState === 'visible') {
        void loadCounts();
      }
    };

    window.addEventListener(NAV_COUNTS_CHANGED_EVENT, onRefresh);
    window.addEventListener('focus', onRefresh);
    document.addEventListener('visibilitychange', onVisibility);
    const timer = window.setInterval(() => {
      if (document.visibilityState === 'visible') {
        void loadCounts();
      }
    }, 60000);

    return () => {
      window.removeEventListener(NAV_COUNTS_CHANGED_EVENT, onRefresh);
      window.removeEventListener('focus', onRefresh);
      document.removeEventListener('visibilitychange', onVisibility);
      window.clearInterval(timer);
    };
  }, [loadCounts, pathname]);

  const s = 18;
  switch (role) {
    case 'member':
      return [
        { section: 'Tổng quan', items: [
          { to: '/member', label: 'Trang chủ', icon: <LayoutDashboard size={s} />, end: true },
          { to: '/member/card', label: 'Thẻ hội viên', icon: <QrCode size={s} /> },
        ] },
        { section: 'Tập luyện', items: [
          { to: '/member/classes', label: 'Lớp học nhóm', icon: <CalendarDays size={s} /> },
          { to: '/member/pt', label: 'Đặt lịch PT', icon: <Dumbbell size={s} /> },
          { to: '/member/bookings', label: 'Lịch của tôi', icon: <ClipboardList size={s} /> },
          { to: '/member/progress', label: 'Tiến độ & chỉ số', icon: <Activity size={s} /> },
          { to: '/member/nutrition-ai', label: 'Thực đơn AI', icon: <Sparkles size={s} /> },
        ] },
        { section: 'Tài khoản', items: [
          { to: '/member/memberships', label: 'Gói tập', icon: <CreditCard size={s} /> },
          { to: '/member/payments', label: 'Lịch sử giao dịch', icon: <Receipt size={s} /> },
          { to: '/member/equipment', label: 'Báo thiết bị hỏng', icon: <Wrench size={s} /> },
          { to: '/member/rules', label: 'Nội quy phòng tập', icon: <BookOpen size={s} /> },
          { to: '/member/profile', label: 'Hồ sơ cá nhân', icon: <UserIcon size={s} /> },
        ] },
      ];
    case 'trainer':
      return [
        { section: 'Tổng quan', items: [{ to: '/trainer', label: 'Trang chủ', icon: <LayoutDashboard size={s} />, end: true }] },
        { section: 'Công việc', items: [
          { to: '/trainer/requests', label: 'Lịch hẹn 1-kèm-1', icon: <Inbox size={s} />, count: counts.pt },
          { to: '/trainer/availability', label: 'Lịch rảnh', icon: <CalendarClock size={s} /> },
          { to: '/trainer/classes', label: 'Lớp dạy & điểm danh', icon: <CalendarDays size={s} /> },
          { to: '/trainer/reviews', label: 'Đánh giá của tôi', icon: <Star size={s} /> },
        ] },
        { section: 'Tài khoản', items: [{ to: '/trainer/profile', label: 'Hồ sơ chuyên môn', icon: <UserIcon size={s} /> }] },
      ];
    case 'receptionist':
      return [
        { section: 'Tổng quan', items: [{ to: '/staff', label: 'Trang chủ', icon: <LayoutDashboard size={s} />, end: true }] },
        { section: 'Vận hành', items: [
          { to: '/staff/checkin', label: 'Check-in / Check-out', icon: <ScanLine size={s} /> },
          { to: '/staff/member-cards', label: 'Cấp / Khóa thẻ hội viên', icon: <CreditCard size={s} /> },
          { to: '/staff/history', label: 'Lịch sử check-in', icon: <History size={s} /> },
          { to: '/staff/freeze', label: 'Yêu cầu freeze', icon: <Snowflake size={s} />, count: counts.freeze },
          { to: '/staff/equipment', label: 'Thiết bị & sự cố', icon: <Wrench size={s} />, count: counts.eq },
          { to: '/staff/members', label: 'Tra cứu hội viên', icon: <Users size={s} /> },
        ] },
        { section: 'Tài khoản', items: [{ to: '/account', label: 'Tài khoản', icon: <KeyRound size={s} /> }] },
      ];
    case 'admin':
      return [
        { section: 'Tổng quan', items: [
          { to: '/admin', label: 'Dashboard', icon: <LayoutDashboard size={s} />, end: true },
          { to: '/admin/reports', label: 'Báo cáo & thống kê', icon: <BarChart3 size={s} /> },
        ] },
        { section: 'Quản lý', items: [
          { to: '/admin/users', label: 'Tài khoản & phân quyền', icon: <Users size={s} /> },
          { to: '/admin/branches', label: 'Chi nhánh', icon: <Building2 size={s} /> },
          { to: '/admin/plans', label: 'Danh mục gói tập', icon: <Package size={s} /> },
          { to: '/admin/classes', label: 'Lớp học nhóm', icon: <CalendarDays size={s} /> },
          { to: '/admin/equipment', label: 'Thiết bị', icon: <Wrench size={s} />, count: counts.eq },
          { to: '/admin/payments', label: 'Lịch sử giao dịch', icon: <Receipt size={s} /> },
          { to: '/admin/checkins', label: 'Lịch sử check-in', icon: <History size={s} /> },
          { to: '/admin/settings', label: 'Cấu hình hệ thống', icon: <Settings size={s} /> },
        ] },
        { section: 'Tài khoản', items: [{ to: '/account', label: 'Tài khoản', icon: <KeyRound size={s} /> }] },
      ];
  }
}

export const ntfStyle: Record<Notification['type'], { c: string; i: ReactNode }> = {
  success: { c: '#2ed47a', i: <CheckCircle2 size={17} /> },
  warning: { c: '#ffb020', i: <AlertTriangle size={17} /> },
  danger: { c: '#ff4d6d', i: <XCircle size={17} /> },
  info: { c: '#3fa9ff', i: <Info size={17} /> },
};

function NotificationBell() {
  const { user } = useApp();
  const nav = useNavigate();
  const loc = useLocation();
  const [open, setOpen] = useState(false);
  const [list, setList] = useState<NotificationApiDto[]>([]);
  const ref = useRef<HTMLDivElement>(null);

  const loadNotifications = useCallback(async () => {
    if (!user || !getAuthToken()) return;
    try {
      const data = await notificationsApi.getAll();
      setList(data);
    } catch {
      // bỏ qua nếu chưa đăng nhập hoặc token hết hạn
    }
  }, [user]);

  useEffect(() => {
    void loadNotifications();

    const onRefresh = () => {
      void loadNotifications();
    };
    const onVisibility = () => {
      if (document.visibilityState === 'visible') {
        void loadNotifications();
      }
    };

    window.addEventListener(NOTIFICATIONS_CHANGED_EVENT, onRefresh);
    window.addEventListener('focus', onRefresh);
    document.addEventListener('visibilitychange', onVisibility);
    const timer = window.setInterval(() => {
      if (document.visibilityState === 'visible') {
        void loadNotifications();
      }
    }, 60000);

    return () => {
      window.removeEventListener(NOTIFICATIONS_CHANGED_EVENT, onRefresh);
      window.removeEventListener('focus', onRefresh);
      document.removeEventListener('visibilitychange', onVisibility);
      window.clearInterval(timer);
    };
  }, [loadNotifications, loc.pathname]);

  useEffect(() => {
    if (open) void loadNotifications();
  }, [open, loadNotifications]);

  useEffect(() => {
    const h = (e: MouseEvent) => ref.current && !ref.current.contains(e.target as Node) && setOpen(false);
    document.addEventListener('mousedown', h);
    return () => document.removeEventListener('mousedown', h);
  }, []);

  const unread = list.filter((n) => !n.isRead).length;

  const markAll = async () => {
    try {
      await notificationsApi.markAllAsRead();
      setList((prev) => prev.map((n) => ({ ...n, isRead: true })));
    } catch {
      // ignore
    }
  };

  const openN = async (n: NotificationApiDto) => {
    if (!n.isRead) {
      try {
        await notificationsApi.markAsRead(n.id);
        setList((prev) => prev.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
      } catch {
        // ignore
      }
    }
    setOpen(false);
    const link = resolveNotificationLink(n, user?.role);
    if (link) nav(link);
  };

  return (
    <div style={{ position: 'relative' }} ref={ref}>
      <button className="icon-btn" onClick={() => setOpen(!open)} id="notification-bell" aria-label="Thông báo">
        <Bell size={18} />
        {unread > 0 && <span className="dot">{unread > 9 ? '9+' : unread}</span>}
      </button>
      {open && (
        <div className="dropdown">
          <div className="row between" style={{ padding: '14px 16px', borderBottom: '1px solid var(--border)' }}>
            <h3>Thông báo</h3>
            <button className="btn ghost sm" onClick={markAll} disabled={!unread}>Đánh dấu đã đọc</button>
          </div>
          {list.length === 0 && <div className="empty">Chưa có thông báo</div>}
          {list.slice(0, 8).map((n) => {
            const st = ntfStyle[mapNotificationType(n.type)];
            return (
              <div key={n.id} className={`ntf-item ${n.isRead ? '' : 'unread'}`} onClick={() => openN(n)}>
                <div className="ntf-icon" style={{ background: st.c + '22', color: st.c }}>{st.i}</div>
                <div style={{ minWidth: 0 }}>
                  <div className="bold" style={{ fontSize: 13.5 }}>{n.title}</div>
                  <div className="small muted">{n.content}</div>
                  <div className="small dim mt8" style={{ marginTop: 4 }}>{timeAgo(n.createdAt)}</div>
                </div>
              </div>
            );
          })}
          <button className="btn ghost block" style={{ borderRadius: 0, padding: 12 }} onClick={() => { setOpen(false); nav('/notifications'); }}>
            Xem tất cả thông báo
          </button>
        </div>
      )}
    </div>
  );
}

export function Layout({ role }: { role: Role }) {
  const { user, logout, theme, toggleTheme, toast } = useApp();
  const nav = useNavigate();
  const loc = useLocation();
  const [open, setOpen] = useState(false);
  const [desktopCollapsed, setDesktopCollapsed] = useState<boolean>(
    () => localStorage.getItem('dfgym_sidebar_collapsed') === '1',
  );
  const sections = useNav(role, loc.pathname);
  const userId = user?.id;

  const handleToggleMenu = () => {
    if (window.innerWidth <= 960) {
      setOpen((prev) => !prev);
    } else {
      setDesktopCollapsed((prev) => {
        const next = !prev;
        localStorage.setItem('dfgym_sidebar_collapsed', next ? '1' : '0');
        return next;
      });
    }
  };

  useEffect(() => setOpen(false), [loc.pathname]);

  useEffect(() => {
    if (!userId || !getAuthToken()) {
      void stopRealtimeConnection();
      return;
    }

    void startRealtimeConnection((title) => {
      toast(title, 'info');
    });

    return () => {
      void stopRealtimeConnection();
    };
  }, [userId, toast]);

  if (!user) return <Navigate to="/login" replace />;
  if (user.role !== role) return <Navigate to={homeOf(user.role)} replace />;

  return (
    <div className={`app ${desktopCollapsed ? 'sidebar-collapsed' : ''}`}>
      <aside className={`sidebar ${open ? 'open' : ''}`}>
        <div className="brand">
          <div className="brand-logo"><Zap size={22} color="#fff" fill="#fff" /></div>
          <div>
            <div className="brand-name">DFGym<span className="grad-text">Center</span></div>
            <div className="brand-sub">{roleLabel[role][0]}</div>
          </div>
        </div>
        <nav className="nav">
          {sections.map((sec) => (
            <div key={sec.section}>
              <div className="nav-section">{sec.section}</div>
              {sec.items.map((it) => (
                <NavLink key={it.to} to={it.to} end={it.end} id={`nav-${it.to.replace(/\//g, '-').slice(1)}`}>
                  {it.icon}
                  {it.label}
                  {!!it.count && <span className="count">{it.count}</span>}
                </NavLink>
              ))}
            </div>
          ))}
          <div className="nav-section">Khác</div>
          <NavLink to="/notifications"><Bell size={18} />Thông báo</NavLink>
        </nav>
        <div className="sidebar-foot col">
          <button className="btn ghost sm" style={{ justifyContent: 'flex-start' }} onClick={() => { logout(); nav('/login'); }} id="logout-btn">
            <LogOut size={15} /> Đăng xuất
          </button>
        </div>
      </aside>
      <div className={`backdrop-mobile ${open ? 'open' : ''}`} onClick={() => setOpen(false)} />
      <div className="main">
        <header className="topbar">
          <button
            type="button"
            className="icon-btn menu-btn"
            onClick={handleToggleMenu}
            aria-label="Ẩn hoặc hiện menu điều hướng"
            title={desktopCollapsed ? 'Mở thanh điều hướng' : 'Thu gọn thanh điều hướng'}
          >
            <Menu size={18} />
          </button>
          <div className="small muted">
            {new Date().toLocaleDateString('vi-VN', { weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric' })}
          </div>
          {user.branchName && <Badge color="purple">{user.branchName}</Badge>}
          <div className="spacer" />
          <button
            className="btn ghost sm theme-toggle-btn"
            onClick={toggleTheme}
            title={theme === 'light' ? 'Chuyển sang giao diện tối dịu mắt' : 'Chuyển sang giao diện sáng dịu mắt'}
            aria-label="Đổi theme"
            style={{ borderRadius: 999, padding: '6px 12px', gap: 6 }}
          >
            {theme === 'light' ? (
              <>
                <Moon size={16} color="var(--primary)" />
                <span className="small bold">Tối dịu</span>
              </>
            ) : (
              <>
                <Sun size={16} color="#f59e0b" />
                <span className="small bold">Sáng dịu</span>
              </>
            )}
          </button>
          <NotificationBell />
          <div
            className="row"
            style={{ gap: 10, cursor: 'pointer' }}
            onClick={() => nav('/account')}
            title="Xem & chỉnh sửa hồ sơ cá nhân"
          >
            <Avatar user={user} />
            <div style={{ lineHeight: 1.25 }}>
              <div className="bold" style={{ fontSize: 13.5 }}>{user.fullName}</div>
              <div className="small dim">{user.email}</div>
            </div>
          </div>
        </header>
        <main className="content" key={loc.pathname}>
          <Outlet />
        </main>
      </div>
    </div>
  );
}

export const homeOf = (r: Role) => ({ member: '/member', trainer: '/trainer', receptionist: '/staff', admin: '/admin' })[r];

/** Layout dùng chung cho các trang mọi vai trò (thông báo, tài khoản) */
export function SharedLayout() {
  const { user } = useApp();
  if (!user) return <Navigate to="/login" replace />;
  return <Layout role={user.role} />;
}

export const ProtectedRoute = Layout;
