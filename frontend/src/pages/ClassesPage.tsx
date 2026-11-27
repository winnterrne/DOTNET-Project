import { useState, useEffect, useCallback, useMemo } from 'react';
import { Calendar, Users, MapPin, Clock, CheckCircle2, AlertCircle } from 'lucide-react';
import { useApp } from '../store/AppContext';
import { PageHead } from '../components/ui';
import {
  classService,
  type ClassDto,
  type SessionDto,
} from '../api/class.service';
import { ClassCalendar } from '../components/classes';
import { ClassBookingButton } from '../components/bookings';

export function ClassesPage() {
  const { db, user } = useApp();

  const [sessions, setSessions] = useState<SessionDto[]>([]);
  const [loading, setLoading] = useState(true);

  // Filters
  const [selectedBranchId, setSelectedBranchId] = useState<string>('');
  const [selectedTrainerId, setSelectedTrainerId] = useState<string>('');
  const [selectedSession, setSelectedSession] = useState<SessionDto | null>(null);

  // Chi nhánh & HLV
  const branches = useMemo(() => {
    return db.branches.map((b) => ({ id: b.id, name: b.name }));
  }, [db.branches]);

  const trainers = useMemo(() => {
    return db.users
      .filter((u) => u.role === 'trainer' && !u.locked)
      .map((u) => ({ id: u.id, name: u.fullName }));
  }, [db.users]);

  // Load sessions
  const loadSessions = useCallback(async () => {
    setLoading(true);
    try {
      const fetched = await classService.getAllSessions({
        branchId: selectedBranchId || undefined,
        trainerId: selectedTrainerId || undefined,
      });
      setSessions(fetched);
    } catch {
      // Fallback về mock data nếu API offline
      const mockSessions: SessionDto[] = db.sessions.map((s) => {
        const cl = db.classes.find((c) => c.id === s.classId);
        const br = db.branches.find((b) => b.id === cl?.branchId);
        const tr = db.users.find((u) => u.id === s.trainerId);
        const bookingsCount = db.classBookings.filter((b) => b.sessionId === s.id && b.status === 'booked').length;
        const waitCount = db.classBookings.filter((b) => b.sessionId === s.id && b.status === 'waitlist').length;

        return {
          id: s.id,
          classId: s.classId,
          className: cl?.name || 'Lớp học',
          branchId: cl?.branchId || '',
          branchName: br?.name || '',
          room: s.room || cl?.room || '',
          trainerId: s.trainerId,
          trainerName: tr?.fullName || '',
          sessionDate: s.date || s.startAt.slice(0, 10),
          startAt: s.startAt,
          endAt: s.endAt,
          status: s.status === 'cancelled' ? 'CANCELLED' : s.status === 'completed' ? 'COMPLETED' : 'SCHEDULED',
          capacity: cl?.capacity || 20,
          bookedCount: bookingsCount,
          waitlistCount: waitCount,
        };
      });
      setSessions(mockSessions);
    } finally {
      setLoading(false);
    }
  }, [db, selectedBranchId, selectedTrainerId]);

  useEffect(() => {
    loadSessions();
  }, [loadSessions]);

  return (
    <div className="container" style={{ padding: '24px 16px', maxWidth: 1280, margin: '0 auto' }}>
      <PageHead
        title="Thời Khóa Biểu Lớp Học Nhóm (Group Fitness Schedule)"
        desc="Khám phá và đặt lịch tham gia các lớp Yoga, Zumba, HIIT, BodyPump... Xem lịch trực quan theo Tuần/Tháng."
      />

      <div className="mt20">
        <ClassCalendar
          sessions={sessions}
          branches={branches}
          trainers={trainers}
          selectedBranchId={selectedBranchId}
          onBranchChange={setSelectedBranchId}
          selectedTrainerId={selectedTrainerId}
          onTrainerChange={setSelectedTrainerId}
          isAdmin={false}
          onSelectSession={(session) => setSelectedSession(session)}
        />
      </div>

      {/* Modal chi tiết buổi học & đặt chỗ */}
      {selectedSession && (
        <div className="modal-backdrop" onClick={() => setSelectedSession(null)}>
          <div className="modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 500 }}>
            <div className="card-head">
              <h2 className="m0">{selectedSession.className}</h2>
              <button className="btn sm ghost" onClick={() => setSelectedSession(null)}>✕</button>
            </div>

            <div className="col gap12 mt16">
              {selectedSession.status === 'CANCELLED' ? (
                <div className="row items-center gap8 p12 rounded" style={{ background: 'rgba(239, 68, 68, 0.1)', color: '#ef4444' }}>
                  <AlertCircle size={20} />
                  <div>
                    <b>Buổi học này đã bị hủy</b>
                    <div className="small muted">Vui lòng chọn buổi học khác trong tuần.</div>
                  </div>
                </div>
              ) : (
                <div className="row items-center gap8 p12 rounded" style={{ background: 'rgba(16, 185, 129, 0.1)', color: '#10b981' }}>
                  <CheckCircle2 size={20} />
                  <div>
                    <b>Đang mở đăng ký</b>
                    <div className="small muted">
                      {selectedSession.bookedCount >= selectedSession.capacity
                        ? `Lớp đã đủ sĩ số (${selectedSession.bookedCount}/${selectedSession.capacity}). Có thể vào danh sách chờ.`
                        : `Còn ${Math.max(0, selectedSession.capacity - selectedSession.bookedCount)} chỗ trống (${selectedSession.bookedCount}/${selectedSession.capacity})`}
                    </div>
                  </div>
                </div>
              )}

              <div className="col gap8 p12 rounded" style={{ background: 'var(--surface-2)', border: '1px solid var(--border)' }}>
                <div className="row items-center gap8 small">
                  <Clock size={16} className="muted" />
                  <span>
                    <b>Thời gian:</b>{' '}
                    {new Date(selectedSession.startAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} -{' '}
                    {new Date(selectedSession.endAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })},{' '}
                    {new Date(selectedSession.sessionDate).toLocaleDateString('vi-VN')}
                  </span>
                </div>

                <div className="row items-center gap8 small">
                  <MapPin size={16} className="muted" />
                  <span>
                    <b>Địa điểm:</b> {selectedSession.room} · {selectedSession.branchName}
                  </span>
                </div>

                <div className="row items-center gap8 small">
                  <Users size={16} className="muted" />
                  <span>
                    <b>Huấn luyện viên:</b> {selectedSession.trainerName || 'Chưa gán'}
                  </span>
                </div>

                <div className="row items-center gap8 small">
                  <Users size={16} className="muted" />
                  <span>
                    <b>Sĩ số lớp:</b> {selectedSession.bookedCount}/{selectedSession.capacity} học viên
                    {selectedSession.waitlistCount > 0 && ` (${selectedSession.waitlistCount} đang trong hàng chờ)`}
                  </span>
                </div>
              </div>
            </div>

            <div className="row justify-between items-center gap8 mt24">
              <button className="btn ghost" onClick={() => setSelectedSession(null)}>Đóng</button>

              {selectedSession.status !== 'CANCELLED' && (
                <ClassBookingButton
                  sessionId={selectedSession.id}
                  capacity={selectedSession.capacity}
                  bookedCount={selectedSession.bookedCount}
                  classNameTitle={selectedSession.className}
                  onSuccess={() => {
                    loadSessions();
                    setSelectedSession(null);
                  }}
                />
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
