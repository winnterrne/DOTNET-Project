import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { CalendarDays, Inbox, Star, Users, Check, X, Plus, Trash2, Clock, ClipboardCheck, Save, Award, ArrowRight, ArrowLeft, UserCheck, MapPin, Info, CheckCircle2, AlertTriangle, ShieldCheck, Settings } from 'lucide-react';
import { useApp } from '../../store/AppContext';
import * as L from '../../store/logic';
import { Avatar, Badge, Empty, Modal, PageHead, StatCard, Stars, Tabs, ReasonModal } from '../../components/ui';
import { ptbLabel, cbLabel } from '../../components/labels';
import { addDays, todayStr, fmtDate, fmtTime, fmtDateTime, fmtWeekday } from '../../utils';
import { GYM_TIME_SLOTS, matchSlotId, getMondayStr, fullDayName, shortDayMonth } from '../member/MemberBooking';

const useTrainerStats = () => {
  const { db, user } = useApp();
  const tid = user!.id;
  const reviews = db.reviews.filter((r) => r.trainerId === tid);
  const avg = reviews.length ? reviews.reduce((a, r) => a + r.rating, 0) / reviews.length : 0;
  const now = Date.now();
  const pending = db.ptBookings.filter((b) => b.trainerId === tid && b.status === 'pending');
  const upcomingPT = db.ptBookings.filter((b) => b.trainerId === tid && b.status === 'confirmed' && new Date(b.endAt).getTime() > now - 3 * 3600000).sort((a, b) => a.startAt.localeCompare(b.startAt));
  const sessions = db.sessions.filter((s) => s.trainerId === tid).sort((a, b) => a.startAt.localeCompare(b.startAt));
  const upcomingSessions = sessions.filter((s) => s.status === 'scheduled' && new Date(s.startAt).getTime() > now);
  const toMark = sessions.filter((s) => s.status !== 'cancelled' && !s.attendanceConfirmed && new Date(s.startAt).getTime() < now);
  const ptDone = db.ptBookings.filter((b) => b.trainerId === tid && b.status === 'completed').length;
  return { reviews, avg, pending, upcomingPT, sessions, upcomingSessions, toMark, ptDone };
};

/* ================= Dashboard ================= */
export function TrainerHome() {
  const { db, user } = useApp();
  const s = useTrainerStats();
  const today = todayStr();
  const agenda = [
    ...s.upcomingSessions.filter((x) => x.date <= addDays(today, 2)).map((x) => ({ at: x.startAt, title: L.classById(db, x.classId)?.name ?? '', sub: `${x.room} · ${L.bookedCount(db, x.id)}/${L.classById(db, x.classId)?.capacity} học viên`, type: 'Lớp nhóm', color: L.classById(db, x.classId)?.color })),
    ...s.upcomingPT.filter((b) => b.startAt.slice(0, 10) <= addDays(today, 3)).map((b) => ({ at: b.startAt, title: `PT · ${L.userById(db, b.memberId)?.fullName}`, sub: b.note || L.branchById(db, b.branchId)?.name, type: '1-kèm-1', color: '#00d1b2' })),
  ].sort((a, b) => a.at.localeCompare(b.at));
  return (
    <>
      <div className="card hero-card mb16" style={{ padding: 28 }}>
        <div className="row between wrap">
          <div>
            <div className="muted">Chào HLV,</div>
            <h1 style={{ fontSize: 30 }}>{user!.fullName} 💪</h1>
            <div className="row wrap mt8">{user!.trainer?.specialties.map((x) => <Badge key={x} color="purple" plain>{x}</Badge>)}</div>
          </div>
          <div className="row"><Link to="/trainer/availability" className="btn"><Clock size={16} /> Cập nhật lịch rảnh</Link><Link to="/trainer/requests" className="btn primary"><Inbox size={16} /> Yêu cầu ({s.pending.length})</Link></div>
        </div>
      </div>
      <div className="grid g4 mb16">
        <StatCard icon={<Inbox size={22} />} label="Yêu cầu chờ xác nhận" value={s.pending.length} color="#ffb020" />
        <StatCard icon={<CalendarDays size={22} />} label="Buổi lớp sắp tới" value={s.upcomingSessions.length} color="#7c5cff" />
        <StatCard icon={<UserCheck size={22} />} label="Buổi PT đã dạy" value={s.ptDone} color="#00d1b2" />
        <StatCard icon={<Star size={22} />} label={`Đánh giá TB (${s.reviews.length})`} value={s.avg ? s.avg.toFixed(2) : '—'} color="#ff5c8a" />
      </div>
      <div className="grid g2">
        <div className="card">
          <div className="card-head"><h2><CalendarDays size={18} /> Lịch dạy sắp tới</h2></div>
          {agenda.length === 0 ? <Empty text="Không có lịch trong vài ngày tới" /> : (
            <div className="col">{agenda.slice(0, 7).map((a, i) => (
              <div className="list-item" key={i}>
                <div className="date-box" style={{ background: a.color + '22', borderColor: a.color + '66' }}><div className="d">{new Date(a.at).getDate()}</div><div className="m">{fmtTime(a.at)}</div></div>
                <div className="grow"><b>{a.title}</b><div className="small muted">{fmtWeekday(a.at)} · {a.sub}</div></div>
                <Badge color={a.type === 'Lớp nhóm' ? 'purple' : 'blue'} plain>{a.type}</Badge>
              </div>
            ))}</div>
          )}
        </div>
        <div className="card">
          <div className="card-head"><h2><ClipboardCheck size={18} /> Cần điểm danh</h2><Link to="/trainer/classes" className="btn ghost sm">Mở <ArrowRight size={14} /></Link></div>
          {s.toMark.length === 0 ? <Empty text="Đã điểm danh đầy đủ 🎉" /> : (
            <div className="col">{s.toMark.slice(-5).reverse().map((x) => (
              <div className="list-item" key={x.id}><div className="grow"><b>{L.classById(db, x.classId)?.name}</b><div className="small muted">{fmtDateTime(x.startAt)} · {L.bookedCount(db, x.id)} đăng ký</div></div><Badge color="amber">Chưa điểm danh</Badge></div>
            ))}</div>
          )}
          <div className="divider" />
          <h3 className="mb16">Đánh giá gần đây</h3>
          {s.reviews.slice(0, 3).map((r) => (
            <div key={r.id} className="mb16"><div className="row"><Stars value={r.rating} size={13} /><span className="small dim">{L.userById(db, r.memberId)?.fullName} · {fmtDate(r.createdAt)}</span></div><div className="small muted">{r.comment}</div></div>
          ))}
        </div>
      </div>
    </>
  );
}

export { TrainerRequestsScreen as TrainerRequests } from './screens/TrainerRequestsScreen';
export { TrainerAvailabilityScreen as TrainerAvailability } from './screens/TrainerAvailabilityScreen';
export { TrainerClassesScreen as TrainerClasses } from './screens/TrainerClassesScreen';

export { TrainerReviewsScreen as TrainerReviews } from './screens/TrainerReviewsScreen';

/* ================= Hồ sơ chuyên môn ================= */
export function TrainerProfile() {
  const { db, user, act } = useApp();
  const t = user!.trainer!;
  const [f, setF] = useState({ fullName: user!.fullName, phone: user!.phone, bio: t.bio, exp: t.experienceYears, spec: t.specialties.join(', '), cert: t.certifications.join(', '), branches: t.branchIds });
  const save = () =>
    act((d) => {
      const u = d.users.find((x) => x.id === user!.id)!;
      if (!f.branches.length) throw new Error('Chọn ít nhất một chi nhánh làm việc');
      u.fullName = f.fullName;
      u.phone = f.phone;
      u.trainer = { bio: f.bio, experienceYears: +f.exp, specialties: f.spec.split(',').map((x) => x.trim()).filter(Boolean), certifications: f.cert.split(',').map((x) => x.trim()).filter(Boolean), branchIds: f.branches };
    }, 'Đã cập nhật hồ sơ chuyên môn');
  return (
    <>
      <PageHead title="Hồ sơ chuyên môn" desc="Thông tin hiển thị cho hội viên khi chọn HLV." />
      <div className="grid g3">
        <div className="card" style={{ textAlign: 'center' }}>
          <div style={{ display: 'flex', justifyContent: 'center' }}><Avatar user={user!} size="lg" /></div>
          <h2 className="mt16">{f.fullName}</h2>
          <div className="row wrap mt8" style={{ justifyContent: 'center' }}>{f.spec.split(',').filter((x) => x.trim()).map((x) => <Badge key={x} color="purple" plain>{x.trim()}</Badge>)}</div>
          <div className="row mt16" style={{ justifyContent: 'center' }}><Award size={16} color="#ffc857" /> {f.exp} năm kinh nghiệm</div>
          <p className="small muted mt16">{f.bio}</p>
        </div>
        <div className="card span2">
          <div className="form-grid">
            <div className="field"><label>Họ tên</label><input className="input" value={f.fullName} onChange={(e) => setF({ ...f, fullName: e.target.value })} /></div>
            <div className="field"><label>Số điện thoại</label><input className="input" value={f.phone} onChange={(e) => setF({ ...f, phone: e.target.value })} /></div>
            <div className="field"><label>Số năm kinh nghiệm</label><input type="number" className="input" value={f.exp} onChange={(e) => setF({ ...f, exp: +e.target.value })} /></div>
            <div className="field"><label>Chuyên môn (phân tách dấu phẩy)</label><input className="input" value={f.spec} onChange={(e) => setF({ ...f, spec: e.target.value })} id="trainer-spec" /></div>
            <div className="field full"><label>Chứng chỉ</label><input className="input" value={f.cert} onChange={(e) => setF({ ...f, cert: e.target.value })} /></div>
            <div className="field full"><label>Giới thiệu</label><textarea className="input" value={f.bio} onChange={(e) => setF({ ...f, bio: e.target.value })} /></div>
            <div className="field full"><label>Chi nhánh làm việc</label><div className="chips">{db.branches.map((b) => <button key={b.id} className={`chip ${f.branches.includes(b.id) ? 'on' : ''}`} onClick={() => setF({ ...f, branches: f.branches.includes(b.id) ? f.branches.filter((x) => x !== b.id) : [...f.branches, b.id] })}>{b.name}</button>)}</div></div>
          </div>
          <div className="row mt16" style={{ justifyContent: 'flex-end' }}><button className="btn primary" onClick={save} id="trainer-save"><Save size={16} /> Lưu hồ sơ</button></div>
        </div>
      </div>
    </>
  );
}
export { Users };
