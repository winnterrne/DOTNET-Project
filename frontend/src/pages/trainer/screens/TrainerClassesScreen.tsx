import { useCallback, useEffect, useMemo, useState } from 'react';
import { CalendarDays, MapPin, ClipboardCheck, RefreshCw, ArrowUpCircle, ArrowLeft, ArrowRight, AlertCircle, RotateCcw } from 'lucide-react';
import { useApp } from '../../../store/AppContext';
import * as L from '../../../store/logic';
import { Avatar, Badge, Empty, Modal, PageHead } from '../../../components/ui';
import { cbLabel } from '../../../components/labels';
import { addDays, diffDays, fmtDate, fmtDateTime, fmtTime, toDateStr, todayStr } from '../../../utils';
import { useTrainerStats } from './useTrainerStats';
import { GYM_TIME_SLOTS, matchSlotId, getMondayStr, fullDayName, shortDayMonth } from '../../member/MemberBooking';
import { classesApi, type ApiClassSessionDetailDto, type ApiClassSessionDto } from '../../../api/classesApi';
import { getAuthToken, isApiNetworkError } from '../../../api/apiClient';

function bookingStatusBadge(status: string): [string, string] {
  switch (status) {
    case 'Confirmed':
      return ['Đã đặt', 'green'];
    case 'Attended':
      return ['Đã tham gia', 'blue'];
    case 'NoShow':
      return ['Vắng mặt', 'red'];
    case 'Cancelled':
      return ['Đã hủy', 'gray'];
    case 'LateCancelled':
      return ['Hủy muộn', 'red'];
    case 'AutoCancelled':
      return ['Hủy tự động', 'purple'];
    default:
      return [status, 'gray'];
  }
}

export function TrainerClassesScreen() {
  const { db, user, toast } = useApp();
  const [weekIdx, setWeekIdx] = useState(0);
  const [statusFilter, setStatusFilter] = useState<'all' | 'mark' | 'up' | 'done'>('all');
  const [sel, setSel] = useState<string | null>(null);
  const [apiMode, setApiMode] = useState<boolean>(!!getAuthToken());
  const [loading, setLoading] = useState<boolean>(false);
  const [apiSessions, setApiSessions] = useState<ApiClassSessionDto[]>([]);

  const s = useTrainerStats();

  const loadTrainerSessions = useCallback(async () => {
    if (!getAuthToken()) {
      setApiMode(false);
      return;
    }
    setLoading(true);
    try {
      const data = await classesApi.getTrainerMySessions('all');
      setApiSessions(data);
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) {
        setApiMode(false);
      } else {
        toast((err as Error).message, 'error');
      }
    } finally {
      setLoading(false);
    }
  }, [toast]);

  useEffect(() => {
    loadTrainerSessions();
  }, [loadTrainerSessions]);

  const currentMonday = getMondayStr(todayStr(), 0);
  const monday = getMondayStr(todayStr(), weekIdx);
  const days = useMemo(() => Array.from({ length: 7 }, (_, i) => addDays(monday, i)), [monday]);
  const today = todayStr();

  const {
    weekSessions,
    visibleWeekSessions,
    weekCounts,
    overdueSessions,
    classNamesSummary,
  } = useMemo(() => {
    const normalized: ApiClassSessionDto[] = apiMode
      ? apiSessions
      : s.sessions.map((x): ApiClassSessionDto => {
          const c = L.classById(db, x.classId)!;
          const bk = L.sessionBookings(db, x.id);
          const booked = bk.filter((b) => ['booked', 'attended', 'no_show'].includes(b.status)).length;
          const att = bk.filter((b) => b.status === 'attended').length;
          return {
            id: x.id,
            classId: x.classId,
            className: c.name,
            category: c.category,
            color: c.color,
            branchId: c.branchId,
            branchName: L.branchById(db, c.branchId)?.name ?? '',
            trainerId: x.trainerId,
            trainerUserId: x.trainerId,
            trainerName: user!.fullName,
            room: x.room,
            capacity: c.capacity,
            sessionDate: x.date,
            startAt: x.startAt,
            endAt: x.endAt,
            durationMinutes: c.durationMin,
            status: x.status === 'cancelled' ? 'CANCELLED' : x.attendanceConfirmed ? 'COMPLETED' : 'SCHEDULED',
            bookedCount: booked,
            availableSlots: Math.max(0, c.capacity - booked),
            waitlistCount: L.waitlistOf(db, x.id).length,
            attendanceConfirmed: x.attendanceConfirmed,
            attendedCount: att,
            canJoinWaitlist: false,
            hoursUntilStart: 0,
            averageRating: 5,
            reviewCount: 0,
          };
        });

    const now = Date.now();
    const weekSet = new Set(days);

    const inWeek = normalized
      .filter((x) => weekSet.has(toDateStr(new Date(x.startAt))))
      .sort((a, b) => a.startAt.localeCompare(b.startAt));

    const isMark = (x: ApiClassSessionDto) =>
      !['CANCELLED', 'COMPLETED'].includes(x.status) && !x.attendanceConfirmed && new Date(x.startAt).getTime() <= now;
    const isUp = (x: ApiClassSessionDto) =>
      !['CANCELLED', 'COMPLETED'].includes(x.status) && !x.attendanceConfirmed && new Date(x.startAt).getTime() > now;
    const isDone = (x: ApiClassSessionDto) =>
      x.status === 'COMPLETED' || x.attendanceConfirmed;

    const visible = inWeek.filter((x) => {
      if (statusFilter === 'mark') return isMark(x);
      if (statusFilter === 'up') return isUp(x);
      if (statusFilter === 'done') return isDone(x);
      return true;
    });

    const overdue = normalized
      .filter((x) => isMark(x) && toDateStr(new Date(x.startAt)) < monday)
      .sort((a, b) => b.startAt.localeCompare(a.startAt));

    const names = apiMode
      ? Array.from(new Set(normalized.map((x) => x.className)))
      : db.classes.filter((c) => c.trainerId === user!.id && c.active).map((c) => c.name);

    return {
      weekSessions: inWeek,
      visibleWeekSessions: visible,
      weekCounts: {
        all: inWeek.length,
        mark: inWeek.filter(isMark).length,
        up: inWeek.filter(isUp).length,
        done: inWeek.filter(isDone).length,
      },
      overdueSessions: overdue,
      classNamesSummary: names.length > 0 ? `Phụ trách ${names.length} lớp: ${names.join(', ')}` : 'Chưa có buổi học được phân công',
    };
  }, [apiMode, apiSessions, db, days, monday, s.sessions, statusFilter, user]);

  const nowMs = Date.now();

  const jumpToDateWeek = (isoStart: string) => {
    const targetMon = getMondayStr(toDateStr(new Date(isoStart)), 0);
    setWeekIdx(Math.round(diffDays(currentMonday, targetMon) / 7));
  };

  return (
    <>
      <PageHead
        title="Lớp dạy & điểm danh"
        desc={classNamesSummary}
        actions={
          <div className="row wrap" style={{ gap: 8 }}>
            {weekIdx !== 0 && (
              <button className="btn sm" onClick={() => setWeekIdx(0)} id="classes-week-today">
                <RotateCcw size={14} /> Tuần này
              </button>
            )}
            {apiMode && (
              <button className="btn sm" onClick={loadTrainerSessions} disabled={loading}>
                <RefreshCw size={14} className={loading ? 'spin' : ''} /> {loading ? 'Đang tải...' : 'Làm mới'}
              </button>
            )}
          </div>
        }
      />

      {overdueSessions.length > 0 && (
        <div
          className="card mb16 row between wrap"
          style={{
            padding: '10px 16px',
            background: 'rgba(255, 176, 32, 0.08)',
            borderColor: 'rgba(255, 176, 32, 0.3)',
            gap: 10,
          }}
        >
          <div className="row small" style={{ gap: 8, color: '#f59e0b' }}>
            <AlertCircle size={16} />
            <span>
              Còn <b>{overdueSessions.length} buổi ở tuần trước</b> chưa chốt điểm danh (gần nhất: {fmtDate(toDateStr(new Date(overdueSessions[0].startAt)))}).
            </span>
          </div>
          <button
            type="button"
            className="btn sm"
            onClick={() => {
              jumpToDateWeek(overdueSessions[0].startAt);
              setStatusFilter('mark');
            }}
          >
            Xem tuần đó
          </button>
        </div>
      )}

      <div className="tkb-wrapper">
        <div className="tkb-toolbar">
          <div className="tkb-header-bar" style={{ paddingBottom: 10, marginBottom: 0 }}>
            <div className="tkb-header-title">
              <CalendarDays size={16} color="var(--primary)" />
              <span>THỜI KHÓA BIỂU LỚP DẠY &amp; ĐIỂM DANH – HLV {user!.fullName.toUpperCase()} ({fmtDate(days[0])} – {fmtDate(days[6])})</span>
            </div>
            <div className="tkb-legend">
              <span className="tkb-legend-item">
                <span className="tkb-swatch" style={{ background: '#f59e0b' }} /> Cần điểm danh
              </span>
              <span className="tkb-legend-item">
                <span className="tkb-swatch" style={{ background: '#10b981' }} /> Đã điểm danh
              </span>
              <span className="tkb-legend-item">
                <span className="tkb-swatch" style={{ background: '#38bdf8' }} /> Sắp tới
              </span>
            </div>
          </div>

          <div className="tkb-toolbar-row" style={{ justifyContent: 'space-between' }}>
            <div className="chips" style={{ gap: 8 }}>
              <button type="button" className={`chip ${statusFilter === 'all' ? 'on' : ''}`} onClick={() => setStatusFilter('all')}>
                Tất cả trong tuần ({weekCounts.all})
              </button>
              <button type="button" className={`chip ${statusFilter === 'mark' ? 'on' : ''}`} onClick={() => setStatusFilter('mark')}>
                Cần điểm danh ({weekCounts.mark})
              </button>
              <button type="button" className={`chip ${statusFilter === 'up' ? 'on' : ''}`} onClick={() => setStatusFilter('up')}>
                Sắp tới ({weekCounts.up})
              </button>
              <button type="button" className={`chip ${statusFilter === 'done' ? 'on' : ''}`} onClick={() => setStatusFilter('done')}>
                Đã điểm danh ({weekCounts.done})
              </button>
            </div>
            <span className="small dim">Bấm vào từng lớp học để mở bảng điểm danh &amp; đôn waitlist</span>
          </div>
        </div>

        <div className="tkb-table-scroll">
          <table className="tkb-table">
            <thead>
              <tr>
                <th className="tkb-nav-col">
                  <button
                    type="button"
                    className="tkb-nav-btn"
                    onClick={() => setWeekIdx((w) => w - 1)}
                    title="Tuần trước"
                    id="classes-prev-week"
                  >
                    <ArrowLeft size={15} />
                  </button>
                </th>
                {days.map((d) => {
                  const isToday = d === today;
                  const countDay = weekSessions.filter((x) => toDateStr(new Date(x.startAt)) === d && x.status !== 'CANCELLED').length;
                  return (
                    <th key={d} className={isToday ? 'is-today' : ''}>
                      <div>
                        <span>{fullDayName(d)}</span>
                        <span className="tkb-day-sub">({shortDayMonth(d)})</span>
                      </div>
                      <div className="small dim" style={{ fontSize: 11, fontWeight: 500, marginTop: 2 }}>
                        {countDay > 0 ? `${countDay} buổi dạy` : 'Trống'}
                      </div>
                    </th>
                  );
                })}
                <th className="tkb-nav-col">
                  <button
                    type="button"
                    className="tkb-nav-btn"
                    onClick={() => setWeekIdx((w) => w + 1)}
                    title="Tuần kế tiếp"
                    id="classes-next-week"
                  >
                    <ArrowRight size={15} />
                  </button>
                </th>
              </tr>
            </thead>
            <tbody>
              {GYM_TIME_SLOTS.map((slotDef) => (
                <tr key={slotDef.id}>
                  <td className="tkb-slot-cell">
                    <div className="tkb-slot-badge">{slotDef.label}</div>
                  </td>
                  {days.map((d) => {
                    const isToday = d === today;
                    const cellItems = visibleWeekSessions.filter(
                      (x) => toDateStr(new Date(x.startAt)) === d && matchSlotId(x.startAt) === slotDef.id,
                    );
                    return (
                      <td key={`${slotDef.id}-${d}`} className={`tkb-data-cell ${isToday ? 'is-today-col' : ''}`}>
                        {cellItems.map((x) => {
                          const started = new Date(x.startAt).getTime() <= nowMs;
                          const isCancelled = x.status === 'CANCELLED';
                          const isDone = x.status === 'COMPLETED' || x.attendanceConfirmed;
                          const isReady = !isCancelled && !isDone && started;
                          const eventClass = isCancelled
                            ? 'tkb-event'
                            : isDone
                              ? 'tkb-event is-mine'
                              : isReady
                                ? 'tkb-event is-full'
                                : 'tkb-event';
                          const tagLabel = isCancelled
                            ? 'Đã hủy'
                            : isDone
                              ? `${x.attendedCount}/${x.bookedCount} có mặt`
                              : isReady
                                ? 'Điểm danh'
                                : `${x.bookedCount}/${x.capacity}`;

                          return (
                            <div
                              key={x.id}
                              className={eventClass}
                              style={isCancelled ? { opacity: 0.55, ['--ev-color' as string]: '#94a3b8' } : undefined}
                              onClick={() => setSel(x.id)}
                              id={`trainer-session-${x.id}`}
                              title="Bấm để xem danh sách & điểm danh"
                            >
                              <div className="tkb-ev-title">{x.className}</div>
                              <div className="tkb-ev-line">
                                <MapPin size={11} style={{ display: 'inline', marginRight: 3 }} />
                                {x.room} · {x.branchName}
                              </div>
                              <div className="tkb-ev-line">
                                Sĩ số: <b>{x.bookedCount}/{x.capacity}</b>
                                {x.waitlistCount > 0 && (
                                  <span style={{ color: '#f59e0b', fontWeight: 700 }}> · Chờ: {x.waitlistCount}</span>
                                )}
                              </div>
                              <div className="tkb-ev-time">
                                <span>🕒 {fmtTime(x.startAt)} → {fmtTime(x.endAt)}</span>
                                <span className="tkb-ev-tag">{tagLabel}</span>
                              </div>
                            </div>
                          );
                        })}
                      </td>
                    );
                  })}
                  <td className="tkb-time-cell">
                    <div className="tkb-time-badge">{slotDef.timeLabel}</div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {sel && (
        <AttendanceModal
          sessionId={sel}
          apiMode={apiMode}
          onSaved={loadTrainerSessions}
          onClose={() => setSel(null)}
        />
      )}
    </>
  );
}

function AttendanceModal({
  sessionId,
  apiMode,
  onSaved,
  onClose,
}: {
  sessionId: string;
  apiMode: boolean;
  onSaved: () => Promise<void>;
  onClose: () => void;
}) {
  const { db, act, toast } = useApp();
  const [detail, setDetail] = useState<ApiClassSessionDetailDto | null>(null);
  const [loading, setLoading] = useState<boolean>(apiMode);
  const [saving, setSaving] = useState<boolean>(false);
  const [promotingId, setPromotingId] = useState<string | null>(null);
  const [selectedIds, setSelectedIds] = useState<string[]>([]);

  const reloadDetail = useCallback(async () => {
    if (!apiMode) return;
    const d = await classesApi.getSessionDetail(sessionId);
    setDetail(d);
    setSelectedIds(
      d.roster
        .filter((r) => r.bookingStatus === 'Attended' || (r.bookingStatus === 'Confirmed' && r.hasCheckedInAtBranch))
        .map((r) => r.bookingId),
    );
  }, [apiMode, sessionId]);

  useEffect(() => {
    if (!apiMode) {
      const s = L.sessionById(db, sessionId);
      if (s) {
        const c = L.classById(db, s.classId)!;
        const bookings = L.sessionBookings(db, s.id).filter((b) => ['booked', 'attended', 'no_show'].includes(b.status));
        const checked = (mid: string, b: { checkedIn: boolean }) => b.checkedIn || L.hasCheckinOn(db, mid, c.branchId, s.date);
        setSelectedIds(
          bookings.filter((b) => b.status === 'attended' || (b.status === 'booked' && checked(b.memberId, b))).map((b) => b.memberId),
        );
      }
      return;
    }

    let cancelled = false;
    setLoading(true);
    classesApi
      .getSessionDetail(sessionId)
      .then((d) => {
        if (cancelled) return;
        setDetail(d);
        setSelectedIds(
          d.roster
            .filter((r) => r.bookingStatus === 'Attended' || (r.bookingStatus === 'Confirmed' && r.hasCheckedInAtBranch))
            .map((r) => r.bookingId),
        );
      })
      .catch((err) => {
        if (!cancelled) toast((err as Error).message, 'error');
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [apiMode, db, sessionId, toast]);

  if (apiMode) {
    const started = detail ? new Date(detail.startAt).getTime() <= Date.now() : false;
    const canSubmit = !!detail && started && detail.status !== 'CANCELLED';
    const openSeats = detail ? Math.max(0, detail.capacity - detail.bookedCount) : 0;

    const saveApi = async (closeAfter = true) => {
      if (!detail) return;
      setSaving(true);
      try {
        const res = await classesApi.confirmAttendance(detail.id, { attendedBookingIds: selectedIds });
        toast(res.message, res.rejectedNotCheckedInCount > 0 ? 'warning' : 'success');
        await onSaved();
        if (closeAfter) {
          onClose();
        } else {
          await reloadDetail();
        }
      } catch (err) {
        toast((err as Error).message, 'error');
      } finally {
        setSaving(false);
      }
    };

    const handleStandbyPromote = async (waitlistEntryId: string) => {
      if (!detail) return;
      setPromotingId(waitlistEntryId);
      try {
        const res = await classesApi.standbyPromote(detail.id, waitlistEntryId);
        toast(res.message, 'success');
        await onSaved();
        await reloadDetail();
      } catch (err) {
        toast((err as Error).message, 'error');
      } finally {
        setPromotingId(null);
      }
    };

    return (
      <Modal
        wide
        title={detail ? `${detail.className} · ${fmtDateTime(detail.startAt)}` : 'Điểm danh buổi học'}
        onClose={onClose}
        footer={
          canSubmit ? (
            <>
              <button className="btn" onClick={onClose}>
                Đóng
              </button>
              {detail.waitlist.length > 0 && (
                <button className="btn" disabled={saving} onClick={() => saveApi(false)} id="attendance-save-stay">
                  <ClipboardCheck size={16} /> {saving ? 'Đang lưu...' : 'Lưu & cập nhật chỗ trống'}
                </button>
              )}
              <button className="btn primary" disabled={saving} onClick={() => saveApi(true)} id="attendance-save">
                <ClipboardCheck size={16} /> {saving ? 'Đang lưu...' : 'Xác nhận danh sách tham gia'}
              </button>
            </>
          ) : undefined
        }
      >
        {loading ? (
          <div className="muted">Đang tải danh sách học viên & dữ liệu check-in...</div>
        ) : !detail ? (
          <Empty text="Không tải được chi tiết buổi học" />
        ) : (
          <>
            {!started && <div className="card mb16 small muted">Buổi học chưa bắt đầu – điểm danh sẽ mở khi đến giờ học.</div>}
            {detail.roster.length === 0 ? (
              <Empty text="Chưa có học viên đăng ký" />
            ) : (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Có mặt</th>
                      <th>Hội viên</th>
                      <th>Check-in tại CN</th>
                      <th>Trạng thái</th>
                    </tr>
                  </thead>
                  <tbody>
                    {detail.roster.map((r) => {
                      const badge = bookingStatusBadge(r.bookingStatus);
                      return (
                        <tr key={r.bookingId}>
                          <td>
                            <label className="check">
                              <input
                                type="checkbox"
                                disabled={!canSubmit}
                                checked={selectedIds.includes(r.bookingId)}
                                onChange={(e) =>
                                  setSelectedIds(
                                    e.target.checked
                                      ? [...selectedIds, r.bookingId]
                                      : selectedIds.filter((x) => x !== r.bookingId),
                                  )
                                }
                              />
                            </label>
                          </td>
                          <td>
                            <div className="row">
                              <Avatar user={{ fullName: r.memberName, avatarColor: detail.color }} size="sm" />
                              <div>
                                <b>{r.memberName}</b>
                                <div className="small dim">{r.cardCode || r.memberEmail}</div>
                              </div>
                            </div>
                          </td>
                          <td>
                            {r.hasCheckedInAtBranch ? (
                              <Badge color="green">
                                Đã check-in{r.checkInAt ? ` (${fmtTime(r.checkInAt)})` : ''}
                              </Badge>
                            ) : (
                              <Badge color="gray">Chưa check-in</Badge>
                            )}
                          </td>
                          <td>
                            <Badge color={badge[1]}>{badge[0]}</Badge>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
            <div className="small dim mt8">
              * Chỉ hội viên đã check-in hợp lệ tại chi nhánh trong ngày mới được ghi nhận tham gia và mở quyền đánh giá.
            </div>
            {detail.waitlist.length > 0 && (
              <>
                <div className="row between wrap mt16 mb12" style={{ gap: 8 }}>
                  <h3>Danh sách chờ ({detail.waitlist.length})</h3>
                  <Badge color={openSeats > 0 ? 'green' : 'amber'}>
                    Chỗ trống hiện tại: {openSeats} / {detail.capacity}
                  </Badge>
                </div>
                <div className="small dim mb12">
                  * Theo quy định T-8h, chỉ đôn dự bị cho hội viên waitlist <b>đã check-in tại chi nhánh hôm nay</b> khi lớp còn chỗ trống (hoặc sau khi lưu vắng mặt).
                </div>
                <div className="col" style={{ gap: 8 }}>
                  {detail.waitlist.map((w) => {
                    const canPromote = canSubmit && openSeats > 0 && w.hasCheckedInAtBranch && promotingId !== w.id;
                    return (
                      <div className="list-item" key={w.id}>
                        <Badge color="amber" plain>#{w.position}</Badge>
                        <div className="grow">
                          <div className="row wrap" style={{ gap: 8 }}>
                            <b>{w.memberName}</b>
                            {w.hasCheckedInAtBranch ? (
                              <Badge color="green">
                                Đã check-in{w.checkInAt ? ` (${fmtTime(w.checkInAt)})` : ''}
                              </Badge>
                            ) : (
                              <Badge color="gray">Chưa check-in tại CN</Badge>
                            )}
                          </div>
                          <div className="small dim">
                            {w.planName || 'Gói tập'} · ưu tiên {w.priorityLevel} · {fmtDateTime(w.registeredAt)}
                          </div>
                        </div>
                        <button
                          className={`btn sm ${canPromote ? 'primary' : 'ghost'}`}
                          disabled={!canPromote}
                          onClick={() => handleStandbyPromote(w.id)}
                          id={`standby-promote-${w.id}`}
                          title={
                            !canSubmit
                              ? 'Chỉ đôn khi buổi học đang diễn ra'
                              : openSeats <= 0
                                ? 'Lớp chưa có chỗ trống (hãy lưu điểm danh Vắng mặt trước)'
                                : !w.hasCheckedInAtBranch
                                  ? 'Hội viên chưa check-in tại chi nhánh'
                                  : 'Đôn hội viên dự bị này vào lớp ngay'
                          }
                        >
                          <ArrowUpCircle size={14} />
                          {promotingId === w.id ? 'Đang đôn...' : 'Đôn dự bị'}
                        </button>
                      </div>
                    );
                  })}
                </div>
              </>
            )}
          </>
        )}
      </Modal>
    );
  }

  // Fallback offline
  const s = L.sessionById(db, sessionId)!;
  const c = L.classById(db, s.classId)!;
  const bookings = L.sessionBookings(db, s.id).filter((b) => ['booked', 'attended', 'no_show'].includes(b.status));
  const waitlist = L.waitlistOf(db, s.id);
  const checked = (mid: string, b: { checkedIn: boolean }) => b.checkedIn || L.hasCheckinOn(db, mid, c.branchId, s.date);
  const started = new Date(s.startAt).getTime() <= Date.now();
  const saveOffline = () => {
    act(
      (d) => L.confirmAttendance(d, s.id, selectedIds),
      (rej) => (rej ? `Đã lưu điểm danh. ${rej} hội viên chưa check-in hợp lệ bị ghi vắng.` : 'Đã xác nhận danh sách tham gia'),
    );
    onClose();
  };

  return (
    <Modal
      wide
      title={`${c.name} · ${fmtDateTime(s.startAt)}`}
      onClose={onClose}
      footer={
        started && s.status !== 'cancelled' ? (
          <>
            <button className="btn" onClick={onClose}>
              Đóng
            </button>
            <button className="btn primary" onClick={saveOffline} id="attendance-save">
              <ClipboardCheck size={16} /> Xác nhận danh sách tham gia
            </button>
          </>
        ) : undefined
      }
    >
      {!started && <div className="card mb16 small muted">Buổi học chưa bắt đầu – điểm danh sẽ mở khi đến giờ học.</div>}
      {bookings.length === 0 ? (
        <Empty text="Chưa có học viên đăng ký" />
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Có mặt</th>
                <th>Hội viên</th>
                <th>Check-in tại CN</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {bookings.map((b) => {
                const m = L.userById(db, b.memberId);
                const ok = checked(b.memberId, b);
                return (
                  <tr key={b.id}>
                    <td>
                      <label className="check">
                        <input
                          type="checkbox"
                          disabled={!started || s.status === 'cancelled'}
                          checked={selectedIds.includes(b.memberId)}
                          onChange={(e) =>
                            setSelectedIds(
                              e.target.checked ? [...selectedIds, b.memberId] : selectedIds.filter((x) => x !== b.memberId),
                            )
                          }
                        />
                      </label>
                    </td>
                    <td>
                      <div className="row">
                        <Avatar user={m} size="sm" />
                        <div>
                          <b>{m?.fullName}</b>
                          <div className="small dim">{m?.cardCode}</div>
                        </div>
                      </div>
                    </td>
                    <td>{ok ? <Badge color="green">Đã check-in</Badge> : <Badge color="gray">Chưa check-in</Badge>}</td>
                    <td>
                      <Badge color={cbLabel[b.status][1]}>{cbLabel[b.status][0]}</Badge>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      <div className="small dim mt8">* Chỉ hội viên đã check-in hợp lệ tại chi nhánh trong ngày mới được ghi nhận tham gia và mở quyền đánh giá.</div>
      {waitlist.length > 0 && (
        <>
          <h3 className="mt16 mb16">Danh sách chờ ({waitlist.length})</h3>
          <div className="col">
            {waitlist.map((b, i) => (
              <div className="row small" key={b.id}>
                <Badge color="amber" plain>
                  #{i + 1}
                </Badge>
                {L.userById(db, b.memberId)?.fullName}
                <span className="dim">
                  · ưu tiên {b.priority} · {fmtDateTime(b.createdAt)}
                </span>
              </div>
            ))}
          </div>
        </>
      )}
    </Modal>
  );
}

export default TrainerClassesScreen;
