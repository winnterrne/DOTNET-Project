import { useState, useEffect, useCallback, useMemo } from 'react';
import { Calendar, Users, Dumbbell, Clock, RefreshCw } from 'lucide-react';
import { useApp } from '../store/AppContext';
import { PageHead } from '../components/ui';
import { bookingService, type MyScheduleItemDto } from '../api/booking.service';
import { MyBookingsTabs } from '../components/bookings';

export function MySchedulesPage() {
  const { db, user } = useApp();
  const [schedules, setSchedules] = useState<MyScheduleItemDto[]>([]);
  const [loading, setLoading] = useState(true);

  const loadSchedules = useCallback(async () => {
    setLoading(true);
    try {
      const fetched = await bookingService.getMySchedules();
      setSchedules(fetched);
    } catch {
      // Fallback về AppContext mock data nếu offline
      const now = Date.now();
      const uid = user?.id || '';

      const mockItems: MyScheduleItemDto[] = [];

      // 1. Mock Class bookings
      db.classBookings
        .filter((b) => b.memberId === uid)
        .forEach((b) => {
          const s = db.sessions.find((sess) => sess.id === b.sessionId);
          const c = db.classes.find((cls) => cls.id === s?.classId);
          const br = db.branches.find((branch) => branch.id === c?.branchId);
          const tr = db.users.find((u) => u.id === s?.trainerId);

          if (s && c) {
            const startMs = new Date(s.startAt).getTime();
            const hoursUntil = (startMs - now) / (1000 * 60 * 60);

            mockItems.push({
              id: b.id,
              bookingId: b.id,
              type: b.status === 'waitlist' ? 'Waitlist' : 'Class',
              title: c.name,
              startAt: s.startAt,
              endAt: s.endAt,
              branchName: br?.name || '',
              room: s.room || c.room,
              trainerName: tr?.fullName || '',
              status: b.status === 'waitlist' ? 'WAITING' : 'Confirmed',
              canCancel: startMs > now,
              isRefundable: hoursUntil >= 2,
              waitlistPosition: b.status === 'waitlist' ? 1 : undefined,
            });
          }
        });

      // 2. Mock PT bookings
      db.ptBookings
        .filter((b) => b.memberId === uid)
        .forEach((b) => {
          const tr = db.users.find((u) => u.id === b.trainerId);
          const br = db.branches.find((branch) => branch.id === tr?.branchId);
          const startMs = new Date(b.startAt).getTime();

          mockItems.push({
            id: b.id,
            bookingId: b.id,
            type: 'PersonalTrainer',
            title: `Tập với HLV ${tr?.fullName || 'Huấn luyện viên'}`,
            startAt: b.startAt,
            endAt: b.endAt,
            branchName: br?.name || 'Chi nhánh chính',
            room: 'Khu vực PT',
            trainerName: tr?.fullName || '',
            status: b.status === 'cancelled' ? 'Cancelled' : b.status === 'completed' ? 'Attended' : 'Confirmed',
            canCancel: startMs > now && b.status !== 'cancelled',
            isRefundable: true,
          });
        });

      setSchedules(mockItems);
    } finally {
      setLoading(false);
    }
  }, [db, user]);

  useEffect(() => {
    loadSchedules();
  }, [loadSchedules]);

  // Thống kê nhanh
  const stats = useMemo(() => {
    const now = Date.now();
    const upcoming = schedules.filter(
      (s) => new Date(s.startAt).getTime() > now && s.status !== 'Cancelled' && s.status !== 'CANCELLED'
    );
    const classes = upcoming.filter((s) => s.type === 'Class').length;
    const pts = upcoming.filter((s) => s.type === 'PersonalTrainer').length;
    const waitlists = schedules.filter((s) => s.type === 'Waitlist' || s.status === 'WAITING').length;

    return { total: upcoming.length, classes, pts, waitlists };
  }, [schedules]);

  return (
    <div className="container" style={{ padding: '24px 16px', maxWidth: 1100, margin: '0 auto' }}>
      <PageHead
        title="Lịch Tập Của Tôi (My Schedules)"
        desc="Theo dõi các buổi học lớp nhóm, lịch tập cá nhân với huấn luyện viên PT và vị trí danh sách chờ."
        actions={
          <button
            type="button"
            className="btn sm ghost"
            onClick={loadSchedules}
            disabled={loading}
          >
            <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
          </button>
        }
      />

      {/* Thống kê thẻ tóm tắt */}
      <div className="grid g4 gap12 mt20 mb20">
        <div className="card p16 col gap4" style={{ borderLeft: '4px solid var(--primary, #6366f1)' }}>
          <span className="small muted">Buổi sắp diễn ra</span>
          <div className="row items-center justify-between">
            <span style={{ fontSize: '1.6rem', fontWeight: 700 }}>{stats.total}</span>
            <Calendar size={22} className="muted" />
          </div>
        </div>

        <div className="card p16 col gap4" style={{ borderLeft: '4px solid #6366f1' }}>
          <span className="small muted">Buổi Lớp học nhóm</span>
          <div className="row items-center justify-between">
            <span style={{ fontSize: '1.6rem', fontWeight: 700, color: '#6366f1' }}>{stats.classes}</span>
            <Users size={22} color="#6366f1" />
          </div>
        </div>

        <div className="card p16 col gap4" style={{ borderLeft: '4px solid #10b981' }}>
          <span className="small muted">Buổi PT cá nhân</span>
          <div className="row items-center justify-between">
            <span style={{ fontSize: '1.6rem', fontWeight: 700, color: '#10b981' }}>{stats.pts}</span>
            <Dumbbell size={22} color="#10b981" />
          </div>
        </div>

        <div className="card p16 col gap4" style={{ borderLeft: '4px solid #eab308' }}>
          <span className="small muted">Đang trong hàng chờ</span>
          <div className="row items-center justify-between">
            <span style={{ fontSize: '1.6rem', fontWeight: 700, color: '#ca8a04' }}>{stats.waitlists}</span>
            <Clock size={22} color="#ca8a04" />
          </div>
        </div>
      </div>

      {/* Component MyBookingsTabs */}
      <MyBookingsTabs
        schedules={schedules}
        loading={loading}
        onRefresh={loadSchedules}
      />
    </div>
  );
}
