import { useEffect, useState, useCallback, useMemo } from 'react';
import { Check, X, RefreshCw, CalendarDays, ArrowLeft, ArrowRight, RotateCcw, MapPin } from 'lucide-react';
import { useApp } from '../../../store/AppContext';
import * as L from '../../../store/logic';
import { Avatar, Badge, Modal, PageHead, ReasonModal } from '../../../components/ui';
import { ptbLabel } from '../../../components/labels';

function ptStatusBadge(rawStatus: string): [string, string] {
  const key = rawStatus.toLowerCase();
  switch (key) {
    case 'attended':
    case 'completed':
      return ptbLabel.completed;
    case 'noshow':
    case 'no_show':
      return ptbLabel.no_show;
    case 'latecancelled':
    case 'late_cancelled':
      return ptbLabel.late_cancelled;
    case 'autocancelled':
    case 'auto_cancelled':
      return ptbLabel.auto_cancelled;
    default:
      return ptbLabel[key as keyof typeof ptbLabel] ?? [rawStatus, 'gray'];
  }
}
import { addDays, diffDays, fmtDate, fmtDateTime, fmtTime, fmtWeekday, toDateStr, todayStr } from '../../../utils';
import { GYM_TIME_SLOTS, matchSlotId, getMondayStr, fullDayName, shortDayMonth } from '../../member/MemberBooking';
import { ptApi, type ApiTrainerPtRequestDto } from '../../../api/ptApi';
import { emitAppDataChanged } from '../../../api/notificationsApi';
import { isApiNetworkError } from '../../../api/apiClient';

interface NormalizedPtBooking {
  id: string;
  memberName: string;
  memberPhone: string;
  branchName: string;
  startAt: string;
  endAt: string;
  status: string;
  note?: string;
  sourceType: string;
  checkedIn: boolean;
}

export function TrainerRequestsScreen() {
  const { db, user, act, toast } = useApp();
  const [weekIdx, setWeekIdx] = useState(0);
  const [statusFilter, setStatusFilter] = useState<'all' | 'pending' | 'confirmed' | 'history'>('all');
  const [selectedBookingId, setSelectedBookingId] = useState<string | null>(null);
  const [reject, setReject] = useState<string | null>(null);
  const [cancel, setCancel] = useState<string | null>(null);
  const [loading, setLoading] = useState<boolean>(false);
  const [apiRequests, setApiRequests] = useState<ApiTrainerPtRequestDto[] | null>(null);

  const fetchRequests = useCallback(async () => {
    setLoading(true);
    try {
      const data = await ptApi.getTrainerPtRequests();
      setApiRequests(data);
    } catch (err) {
      if (!isApiNetworkError(err)) {
        console.warn('Lỗi tải yêu cầu PT từ API, dùng dữ liệu local:', err);
      }
      setApiRequests(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchRequests();
  }, [fetchRequests]);

  const currentMonday = getMondayStr(todayStr(), 0);
  const monday = getMondayStr(todayStr(), weekIdx);
  const days = Array.from({ length: 7 }, (_, i) => addDays(monday, i));
  const today = todayStr();

  const normalizedAll = useMemo<NormalizedPtBooking[]>(() => {
    if (apiRequests) {
      return apiRequests.map((b) => ({
        id: b.id,
        memberName: b.memberName || 'Hội viên',
        memberPhone: b.memberPhone || '',
        branchName: b.branchName || '',
        startAt: b.startAt,
        endAt: b.endAt,
        status: b.status.toLowerCase(),
        note: b.note,
        sourceType: b.sourceType || 'pt_package',
        checkedIn: b.checkedIn,
      }));
    }
    return db.ptBookings
      .filter((b) => b.trainerId === user!.id)
      .map((b) => ({
        id: b.id,
        memberName: L.userById(db, b.memberId)?.fullName || 'Hội viên',
        memberPhone: L.userById(db, b.memberId)?.phone || '',
        branchName: L.branchById(db, b.branchId)?.name || '',
        startAt: b.startAt,
        endAt: b.endAt,
        status: b.status.toLowerCase(),
        note: b.note,
        sourceType: b.source?.type ?? 'membership_free',
        checkedIn: b.checkedIn,
      }));
  }, [apiRequests, db, user]);

  const { weekAll, visibleWeekItems, weekCounts, allPending } = useMemo(() => {
    const weekSet = new Set(days);
    const inWeek = normalizedAll
      .filter((b) => weekSet.has(toDateStr(new Date(b.startAt))))
      .sort((a, b) => a.startAt.localeCompare(b.startAt));

    const visible = inWeek.filter((b) => {
      if (statusFilter === 'pending') return b.status === 'pending';
      if (statusFilter === 'confirmed') return b.status === 'confirmed';
      if (statusFilter === 'history') return !['pending', 'confirmed'].includes(b.status);
      return true;
    });

    return {
      weekAll: inWeek,
      visibleWeekItems: visible,
      weekCounts: {
        all: inWeek.length,
        pending: inWeek.filter((b) => b.status === 'pending').length,
        confirmed: inWeek.filter((b) => b.status === 'confirmed').length,
        history: inWeek.filter((b) => !['pending', 'confirmed'].includes(b.status)).length,
      },
      allPending: normalizedAll
        .filter((b) => b.status === 'pending')
        .sort((a, b) => a.startAt.localeCompare(b.startAt)),
    };
  }, [days, normalizedAll, statusFilter]);

  const selectedBooking = useMemo(
    () => normalizedAll.find((b) => b.id === selectedBookingId) ?? null,
    [normalizedAll, selectedBookingId],
  );

  const handleRespond = async (bookingId: string, accept: boolean, reason?: string) => {
    try {
      await ptApi.respondPtRequest(bookingId, accept, reason);
      toast(accept ? 'Đã xác nhận lịch hẹn' : 'Đã từ chối và hoàn buổi cho hội viên', 'success');
      setSelectedBookingId(null);
      await fetchRequests();
      emitAppDataChanged();
    } catch (err) {
      if (isApiNetworkError(err)) {
        act((d) => L.respondPT(d, bookingId, accept, reason), accept ? 'Đã xác nhận lịch hẹn' : 'Đã từ chối và hoàn buổi cho hội viên');
        setSelectedBookingId(null);
      } else {
        toast((err as Error).message, 'error');
      }
    }
  };

  const handleComplete = async (bookingId: string, attended: boolean) => {
    try {
      await ptApi.completePtSession(bookingId, attended);
      toast(attended ? 'Đã xác nhận hoàn thành buổi tập' : 'Đã ghi nhận vắng mặt', 'success');
      setSelectedBookingId(null);
      await fetchRequests();
      emitAppDataChanged();
    } catch (err) {
      if (isApiNetworkError(err)) {
        act((d) => L.completePT(d, bookingId, attended), attended ? 'Đã xác nhận hoàn thành buổi tập' : 'Đã ghi nhận vắng mặt');
        setSelectedBookingId(null);
      } else {
        toast((err as Error).message, 'error');
      }
    }
  };

  const handleCancelByTrainer = async (bookingId: string, reason: string) => {
    try {
      await ptApi.cancelPtSessionByTrainer(bookingId, reason);
      toast('Đã hủy lịch và hoàn buổi cho hội viên', 'success');
      setSelectedBookingId(null);
      await fetchRequests();
      emitAppDataChanged();
    } catch (err) {
      if (isApiNetworkError(err)) {
        act((d) => L.cancelPTByTrainer(d, bookingId, reason), 'Đã hủy lịch và hoàn buổi cho hội viên');
        setSelectedBookingId(null);
      } else {
        toast((err as Error).message, 'error');
      }
    }
  };

  const jumpToDateWeek = (isoStart: string) => {
    const targetMon = getMondayStr(toDateStr(new Date(isoStart)), 0);
    setWeekIdx(Math.round(diffDays(currentMonday, targetMon) / 7));
  };

  const nowMs = Date.now();

  return (
    <>
      <PageHead
        title="Lịch hẹn 1-kèm-1"
        actions={
          <div className="row wrap" style={{ gap: 8 }}>
            {weekIdx !== 0 && (
              <button className="btn sm" onClick={() => setWeekIdx(0)}>
                <RotateCcw size={14} /> Tuần này
              </button>
            )}
            <button className="btn ghost sm" onClick={fetchRequests} disabled={loading}>
              <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
            </button>
          </div>
        }
      />

      {allPending.length > 0 && (
        <div
          className="card mb16 row between wrap"
          style={{
            padding: '10px 16px',
            background: 'rgba(255, 176, 32, 0.08)',
            borderColor: 'rgba(255, 176, 32, 0.3)',
            gap: 10,
          }}
        >
          <div className="small" style={{ color: '#f59e0b' }}>
            Bạn có <b>{allPending.length} yêu cầu PT đang chờ xác nhận</b> (gần nhất: {fmtDateTime(allPending[0].startAt)} · {allPending[0].memberName}).
          </div>
          <div className="row" style={{ gap: 8 }}>
            <button
              type="button"
              className="btn sm"
              onClick={() => {
                jumpToDateWeek(allPending[0].startAt);
                setStatusFilter('pending');
              }}
            >
              Xem trên TKB
            </button>
            <button
              type="button"
              className="btn sm primary"
              onClick={() => setSelectedBookingId(allPending[0].id)}
            >
              Xử lý nhanh
            </button>
          </div>
        </div>
      )}

      <div className="tkb-wrapper">
        <div className="tkb-toolbar">
          <div className="tkb-header-bar" style={{ paddingBottom: 10, marginBottom: 0 }}>
            <div className="tkb-header-title">
              <CalendarDays size={16} color="var(--primary)" />
              <span>THỜI KHÓA BIỂU LỊCH HẸN PT 1-KÈM-1 – HLV {user!.fullName.toUpperCase()} ({fmtDate(days[0])} – {fmtDate(days[6])})</span>
            </div>
            <div className="tkb-legend">
              <span className="tkb-legend-item">
                <span className="tkb-swatch" style={{ background: '#f59e0b' }} /> Chờ xác nhận
              </span>
              <span className="tkb-legend-item">
                <span className="tkb-swatch" style={{ background: '#a855f7' }} /> Đã xác nhận (PT)
              </span>
              <span className="tkb-legend-item">
                <span className="tkb-swatch" style={{ background: '#10b981' }} /> Hoàn thành
              </span>
            </div>
          </div>

          <div className="tkb-toolbar-row" style={{ justifyContent: 'space-between' }}>
            <div className="chips" style={{ gap: 8 }}>
              <button type="button" className={`chip ${statusFilter === 'all' ? 'on' : ''}`} onClick={() => setStatusFilter('all')}>
                Tất cả trong tuần ({weekCounts.all})
              </button>
              <button type="button" className={`chip ${statusFilter === 'pending' ? 'on' : ''}`} onClick={() => setStatusFilter('pending')}>
                Chờ xác nhận ({weekCounts.pending})
              </button>
              <button type="button" className={`chip ${statusFilter === 'confirmed' ? 'on' : ''}`} onClick={() => setStatusFilter('confirmed')}>
                Đã xác nhận · Điểm danh ({weekCounts.confirmed})
              </button>
              <button type="button" className={`chip ${statusFilter === 'history' ? 'on' : ''}`} onClick={() => setStatusFilter('history')}>
                Lịch sử ({weekCounts.history})
              </button>
            </div>
            <span className="small dim">Bấm vào buổi PT trên lịch để xác nhận hoặc điểm danh</span>
          </div>
        </div>

        <div className="tkb-table-scroll">
          <table className="tkb-table">
            <thead>
              <tr>
                <th className="tkb-nav-col">
                  <button type="button" className="tkb-nav-btn" onClick={() => setWeekIdx((w) => w - 1)} title="Tuần trước">
                    <ArrowLeft size={15} />
                  </button>
                </th>
                {days.map((d) => {
                  const isToday = d === today;
                  const countDay = weekAll.filter((b) => toDateStr(new Date(b.startAt)) === d).length;
                  return (
                    <th key={d} className={isToday ? 'is-today' : ''}>
                      <div>
                        <span>{fullDayName(d)}</span>
                        <span className="tkb-day-sub">({shortDayMonth(d)})</span>
                      </div>
                      <div className="small dim" style={{ fontSize: 11, fontWeight: 500, marginTop: 2 }}>
                        {countDay > 0 ? `${countDay} buổi PT` : 'Trống'}
                      </div>
                    </th>
                  );
                })}
                <th className="tkb-nav-col">
                  <button type="button" className="tkb-nav-btn" onClick={() => setWeekIdx((w) => w + 1)} title="Tuần kế tiếp">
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
                    const cellItems = visibleWeekItems.filter(
                      (b) => toDateStr(new Date(b.startAt)) === d && matchSlotId(b.startAt) === slotDef.id,
                    );
                    return (
                      <td key={`${slotDef.id}-${d}`} className={`tkb-data-cell ${isToday ? 'is-today-col' : ''}`}>
                        {cellItems.map((b) => {
                          const started = new Date(b.startAt).getTime() <= nowMs;
                          const isPending = b.status === 'pending';
                          const isConfirmed = b.status === 'confirmed';
                          const isDone = ['completed', 'attended'].includes(b.status);
                          const isMuted = ['cancelled', 'late_cancelled', 'latecancelled', 'auto_cancelled', 'autocancelled', 'rejected', 'no_show', 'noshow'].includes(b.status);
                          const eventClass = isPending
                            ? 'tkb-event is-full'
                            : isDone
                              ? 'tkb-event is-mine'
                              : isConfirmed
                                ? 'tkb-event is-pt'
                                : 'tkb-event';

                          const tagText = isPending
                            ? (started ? 'Quá hạn' : 'Chờ duyệt')
                            : isConfirmed
                              ? (started ? 'Điểm danh' : 'Đã nhận')
                              : ptStatusBadge(b.status)[0];

                          return (
                            <div
                              key={b.id}
                              className={eventClass}
                              style={isMuted ? { opacity: 0.55, ['--ev-color' as string]: '#94a3b8' } : undefined}
                              onClick={() => setSelectedBookingId(b.id)}
                              id={`pt-slot-${b.id}`}
                              title="Bấm để xem chi tiết & thao tác"
                            >
                              <div className="tkb-ev-title">PT: {b.memberName}</div>
                              <div className="tkb-ev-line">
                                <MapPin size={11} style={{ display: 'inline', marginRight: 3 }} />
                                {b.branchName}
                              </div>
                              {isConfirmed && (
                                <div className="tkb-ev-line" style={{ color: b.checkedIn ? '#10b981' : undefined, fontWeight: b.checkedIn ? 600 : 400 }}>
                                  {b.checkedIn ? '✓ Đã check-in tại CN' : 'Chưa check-in'}
                                </div>
                              )}
                              <div className="tkb-ev-time">
                                <span>🕒 {fmtTime(b.startAt)} → {fmtTime(b.endAt)}</span>
                                <span className="tkb-ev-tag">{tagText}</span>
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

      {selectedBooking && (
        <Modal
          title={`Buổi PT 1-kèm-1 · ${selectedBooking.memberName}`}
          onClose={() => setSelectedBookingId(null)}
          footer={
            <>
              <button className="btn" onClick={() => setSelectedBookingId(null)}>Đóng</button>
              {selectedBooking.status === 'pending' && (
                new Date(selectedBooking.startAt).getTime() > nowMs ? (
                  <>
                    <button
                      className="btn danger"
                      onClick={() => setReject(selectedBooking.id)}
                      id={`reject-${selectedBooking.id}`}
                    >
                      <X size={14} /> Từ chối
                    </button>
                    <button
                      className="btn success"
                      onClick={() => handleRespond(selectedBooking.id, true)}
                      id={`accept-${selectedBooking.id}`}
                    >
                      <Check size={14} /> Xác nhận lịch
                    </button>
                  </>
                ) : (
                  <span className="small muted">Khung giờ đã quá hạn xác nhận</span>
                )
              )}
              {selectedBooking.status === 'confirmed' && (
                new Date(selectedBooking.startAt).getTime() <= nowMs ? (
                  <>
                    <button className="btn" onClick={() => handleComplete(selectedBooking.id, false)}>
                      Vắng mặt
                    </button>
                    <button
                      className="btn success"
                      onClick={() => handleComplete(selectedBooking.id, true)}
                      id={`complete-${selectedBooking.id}`}
                    >
                      <Check size={14} /> Hoàn thành buổi tập
                    </button>
                  </>
                ) : (
                  <button className="btn danger" onClick={() => setCancel(selectedBooking.id)}>
                    <X size={14} /> Hủy lịch hẹn
                  </button>
                )
              )}
            </>
          }
        >
          <div className="col" style={{ gap: 14 }}>
            <div className="row" style={{ gap: 12 }}>
              <Avatar user={{ fullName: selectedBooking.memberName, avatarColor: '#4f46e5' }} />
              <div className="grow">
                <div className="bold" style={{ fontSize: 16 }}>{selectedBooking.memberName}</div>
                <div className="small muted">{selectedBooking.memberPhone || 'Không có SĐT'}</div>
              </div>
              <Badge color={selectedBooking.sourceType === 'membership_free' ? 'pink' : 'blue'} plain>
                {selectedBooking.sourceType === 'membership_free' ? 'Buổi tặng' : 'Gói PT'}
              </Badge>
            </div>

            <div className="card" style={{ background: 'var(--surface-2)', padding: 14 }}>
              <div className="kv">
                <span>Thời gian</span>
                <b>{fmtWeekday(selectedBooking.startAt)}, {fmtDateTime(selectedBooking.startAt)} – {fmtTime(selectedBooking.endAt)}</b>
              </div>
              <div className="kv">
                <span>Chi nhánh</span>
                <b>{selectedBooking.branchName}</b>
              </div>
              <div className="kv">
                <span>Trạng thái</span>
                <Badge color={ptStatusBadge(selectedBooking.status)[1]}>
                  {ptStatusBadge(selectedBooking.status)[0]}
                </Badge>
              </div>
              <div className="kv">
                <span>Check-in tại CN</span>
                <Badge color={selectedBooking.checkedIn ? 'green' : 'gray'}>
                  {selectedBooking.checkedIn ? 'Đã check-in' : 'Chưa check-in'}
                </Badge>
              </div>
            </div>

            {selectedBooking.note && (
              <div className="small" style={{ color: '#a78bfa', padding: '10px 12px', borderRadius: 8, background: 'rgba(124, 92, 255, 0.08)' }}>
                <b>Ghi chú của hội viên:</b> “{selectedBooking.note}”
              </div>
            )}
          </div>
        </Modal>
      )}

      {reject && (
        <ReasonModal
          title="Từ chối lịch hẹn"
          label="Lý do (gửi đến hội viên)"
          confirmText="Từ chối"
          danger
          onClose={() => setReject(null)}
          onConfirm={(r) => {
            handleRespond(reject, false, r);
            setReject(null);
          }}
        />
      )}
      {cancel && (
        <ReasonModal
          title="Hủy lịch hẹn đã xác nhận"
          label="Lý do"
          confirmText="Hủy lịch"
          danger
          required
          onClose={() => setCancel(null)}
          onConfirm={(r) => {
            handleCancelByTrainer(cancel, r);
            setCancel(null);
          }}
        />
      )}
    </>
  );
}

export default TrainerRequestsScreen;
