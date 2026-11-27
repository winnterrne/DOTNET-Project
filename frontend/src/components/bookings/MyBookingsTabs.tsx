import { useState, useMemo } from 'react';
import {
  Calendar,
  Clock,
  MapPin,
  User,
  AlertTriangle,
  XCircle,
  Loader2,
  CheckCircle2,
  Dumbbell,
  Users,
} from 'lucide-react';
import { bookingService, type MyScheduleItemDto } from '../../api/booking.service';
import { useApp } from '../../store/AppContext';
import { WaitlistStatus } from './WaitlistStatus';
import { WaitlistWarning } from './WaitlistWarning';

interface MyBookingsTabsProps {
  schedules: MyScheduleItemDto[];
  loading?: boolean;
  onRefresh: () => void;
}

type TabKey = 'class' | 'pt';
type SubFilter = 'upcoming' | 'all';

export function MyBookingsTabs({ schedules, loading = false, onRefresh }: MyBookingsTabsProps) {
  const { toast } = useApp();
  const [activeTab, setActiveTab] = useState<TabKey>('class');
  const [subFilter, setSubFilter] = useState<SubFilter>('upcoming');

  // Modal hủy lịch dùng chung
  const [cancellingItem, setCancellingItem] = useState<MyScheduleItemDto | null>(null);
  const [cancelReason, setCancelReason] = useState('');
  const [cancelLoading, setCancelLoading] = useState(false);

  // Phân loại danh sách theo Tab
  const classItems = useMemo(() => {
    return schedules.filter((s) => s.type === 'Class' || s.type === 'Waitlist');
  }, [schedules]);

  const ptItems = useMemo(() => {
    return schedules.filter((s) => s.type === 'PersonalTrainer');
  }, [schedules]);

  const currentItems = activeTab === 'class' ? classItems : ptItems;

  const filteredItems = useMemo(() => {
    const now = new Date().getTime();
    if (subFilter === 'upcoming') {
      return currentItems.filter((item) => {
        const itemTime = new Date(item.startAt).getTime();
        return itemTime > now && item.status !== 'Cancelled' && item.status !== 'CANCELLED';
      });
    }
    return currentItems;
  }, [currentItems, subFilter]);

  // Xử lý Hủy lịch dùng chung cho cả Lớp và PT
  const handleConfirmCancel = async () => {
    if (!cancellingItem) return;
    const targetId = cancellingItem.bookingId || cancellingItem.id;
    if (!targetId) return;

    setCancelLoading(true);
    try {
      const res = await bookingService.cancelBooking(targetId, cancelReason.trim());

      let msg = res.message;
      if (res.promotedWaitlist && res.promotedMemberName) {
        msg += ` Hệ thống đã tự động đôn ${res.promotedMemberName} từ danh sách chờ lên thay thế.`;
      }

      toast(msg, res.isRefunded ? 'success' : 'warning');
      setCancellingItem(null);
      setCancelReason('');
      onRefresh();
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi hủy lịch';
      toast(msg, 'error');
    } finally {
      setCancelLoading(false);
    }
  };

  return (
    <div className="col gap16">
      {/* Tab Switcher & Sub-filter */}
      <div className="row justify-between items-center flex-wrap gap12">
        {/* Main Tabs: Lớp học vs Lịch PT */}
        <div
          className="row gap6 p4 rounded"
          style={{ background: 'var(--surface-2)', border: '1px solid var(--border)' }}
        >
          <button
            type="button"
            className={`btn sm ${activeTab === 'class' ? 'primary' : 'ghost'}`}
            onClick={() => setActiveTab('class')}
          >
            <Users size={15} /> Tab Lớp học ({classItems.length})
          </button>
          <button
            type="button"
            className={`btn sm ${activeTab === 'pt' ? 'primary' : 'ghost'}`}
            onClick={() => setActiveTab('pt')}
          >
            <Dumbbell size={15} /> Tab Lịch PT ({ptItems.length})
          </button>
        </div>

        {/* Sub-filter: Sắp diễn ra vs Tất cả */}
        <div className="row gap6">
          <button
            type="button"
            className={`btn sm ${subFilter === 'upcoming' ? 'secondary' : 'ghost'}`}
            onClick={() => setSubFilter('upcoming')}
          >
            Sắp diễn ra
          </button>
          <button
            type="button"
            className={`btn sm ${subFilter === 'all' ? 'secondary' : 'ghost'}`}
            onClick={() => setSubFilter('all')}
          >
            Tất cả lịch sử
          </button>
        </div>
      </div>

      {/* Danh sách lịch tập */}
      {loading ? (
        <div className="card text-center p32">
          <Loader2 size={28} className="spin m-auto mb8 text-muted" />
          <div className="small muted">Đang tải lịch tập của bạn...</div>
        </div>
      ) : filteredItems.length === 0 ? (
        <div className="card text-center p32 muted">
          {subFilter === 'upcoming'
            ? `Bạn không có buổi ${activeTab === 'class' ? 'học lớp nhóm' : 'tập PT'} nào sắp tới.`
            : `Chưa có lịch sử buổi ${activeTab === 'class' ? 'học lớp' : 'tập PT'} nào.`}
        </div>
      ) : (
        <div className="grid g2 gap16">
          {filteredItems.map((item) => {
            const isWaitlist = item.type === 'Waitlist' || item.status === 'WAITING';
            const isCancelled = item.status === 'Cancelled' || item.status === 'CANCELLED';
            const isAttended = item.status === 'Attended';
            const startDate = new Date(item.startAt);
            const endDate = new Date(item.endAt);
            const isPast = startDate.getTime() < Date.now();

            return (
              <div
                key={item.id}
                className="card col justify-between"
                style={{
                  borderLeft: `4px solid ${
                    isCancelled ? '#ef4444' : isWaitlist ? '#eab308' : isAttended ? '#10b981' : 'var(--primary, #6366f1)'
                  }`,
                }}
              >
                <div>
                  <div className="card-head" style={{ marginBottom: 8 }}>
                    <div>
                      <div className="row items-center gap8">
                        <span
                          className="badge"
                          style={{
                            fontSize: '0.72rem',
                            background: activeTab === 'class' ? 'rgba(99, 102, 241, 0.15)' : 'rgba(16, 185, 129, 0.15)',
                            color: activeTab === 'class' ? '#6366f1' : '#10b981',
                          }}
                        >
                          {activeTab === 'class' ? (isWaitlist ? 'Hàng chờ lớp' : 'Lớp nhóm') : 'PT 1-1'}
                        </span>

                        {isWaitlist ? (
                          <WaitlistStatus position={item.waitlistPosition || 1} compact />
                        ) : isCancelled ? (
                          <span className="badge danger" style={{ fontSize: '0.72rem' }}>Đã hủy</span>
                        ) : isAttended ? (
                          <span className="badge success" style={{ fontSize: '0.72rem' }}>Đã tham gia</span>
                        ) : isPast ? (
                          <span className="badge ghost" style={{ fontSize: '0.72rem' }}>Đã kết thúc</span>
                        ) : (
                          <span className="badge purple" style={{ fontSize: '0.72rem' }}>Đã xác nhận</span>
                        )}
                      </div>

                      <h3 className="m0 mt8" style={{ fontSize: '1.1rem' }}>
                        {item.title}
                      </h3>
                    </div>
                  </div>

                  <div className="col gap6 small mt10">
                    <div className="row items-center gap6 text-muted">
                      <Clock size={14} />
                      <b>Thời gian:</b>{' '}
                      {startDate.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} -{' '}
                      {endDate.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })},{' '}
                      {startDate.toLocaleDateString('vi-VN')}
                    </div>

                    <div className="row items-center gap6 text-muted">
                      <MapPin size={14} />
                      <b>Địa điểm:</b> {item.room} · {item.branchName}
                    </div>

                    <div className="row items-center gap6 text-muted">
                      <User size={14} />
                      <b>Huấn luyện viên:</b> {item.trainerName || 'Chưa phân công'}
                    </div>

                    {isWaitlist && (
                      <div className="col gap8 mt6">
                        <WaitlistStatus
                          position={item.waitlistPosition || 1}
                          priorityLevel={item.waitlistPriority}
                        />
                        <WaitlistWarning
                          sessionStartAt={item.startAt}
                          position={item.waitlistPosition}
                        />
                      </div>
                    )}
                  </div>
                </div>

                <div className="divider mt12 mb12" />

                <div className="row justify-between items-center">
                  <div className="small muted">
                    {!isPast && !isCancelled && !isWaitlist && (
                      item.isRefundable ? (
                        <span className="row items-center gap4" style={{ color: '#10b981' }}>
                          <CheckCircle2 size={13} /> Hoàn lượt nếu hủy
                        </span>
                      ) : (
                        <span className="row items-center gap4 text-danger" style={{ color: '#ef4444' }}>
                          <AlertTriangle size={13} /> Sát giờ - không hoàn lượt
                        </span>
                      )
                    )}
                  </div>

                  {/* Nút Hủy lịch DÙNG CHUNG cho cả Lớp và PT */}
                  {item.canCancel && !isCancelled && !isPast && (
                    <button
                      type="button"
                      className="btn sm danger"
                      onClick={() => setCancellingItem(item)}
                      title="Hủy đặt chỗ cho buổi tập này"
                    >
                      <XCircle size={14} /> Hủy lịch
                    </button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {/* Modal Hủy lịch dùng chung kèm CẢNH BÁO NẾU HỦY SÁT GIỜ */}
      {cancellingItem && (
        <div className="modal-backdrop" onClick={() => !cancelLoading && setCancellingItem(null)}>
          <div className="modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 480 }}>
            <div className="card-head">
              <h2 className="m0">Xác nhận Hủy Lịch Đặt</h2>
              <button
                className="btn sm ghost"
                onClick={() => setCancellingItem(null)}
                disabled={cancelLoading}
              >
                ✕
              </button>
            </div>

            <div className="col gap14 mt12">
              <div className="p10 rounded small" style={{ background: 'var(--surface-2)', border: '1px solid var(--border)' }}>
                <div><b>Buổi tập:</b> {cancellingItem.title}</div>
                <div><b>Thời gian:</b> {new Date(cancellingItem.startAt).toLocaleString('vi-VN')}</div>
                <div><b>Địa điểm:</b> {cancellingItem.room} · {cancellingItem.branchName}</div>
              </div>

              {/* CẢNH BÁO NẾU HỦY SÁT GIỜ */}
              {!cancellingItem.isRefundable ? (
                <div
                  className="p12 rounded col gap6"
                  style={{
                    background: 'rgba(239, 68, 68, 0.1)',
                    border: '1px solid rgba(239, 68, 68, 0.35)',
                    color: '#ef4444',
                  }}
                >
                  <div className="row items-center gap6" style={{ fontWeight: 700, fontSize: '0.95rem' }}>
                    <AlertTriangle size={18} /> CẢNH BÁO HỦY SÁT GIỜ
                  </div>
                  <div className="small" style={{ lineHeight: 1.45, color: 'var(--text, #374151)' }}>
                    Buổi học sẽ bắt đầu trong vòng <b>2 giờ tới</b> (quá thời hạn hủy miễn phí).
                    Theo quy định của trung tâm:
                    <ul style={{ margin: '4px 0 0 16px', padding: 0 }}>
                      <li><b style={{ color: '#ef4444' }}>LƯỢT TẬP SẼ KHÔNG ĐƯỢC HOÀN LẠI</b> vào gói tập của bạn.</li>
                      <li>Hệ thống vẫn sẽ tự động đôn người đầu tiên trong danh sách chờ lên thay thế.</li>
                    </ul>
                  </div>
                </div>
              ) : (
                <div
                  className="p12 rounded row items-center gap8 small"
                  style={{
                    background: 'rgba(16, 185, 129, 0.1)',
                    border: '1px solid rgba(16, 185, 129, 0.3)',
                    color: '#10b981',
                  }}
                >
                  <CheckCircle2 size={18} style={{ flexShrink: 0 }} />
                  <span>
                    Bạn đang hủy trước thời hạn quy định. <b>1 lượt tập sẽ được hoàn lại</b> vào thẻ hội viên của bạn.
                  </span>
                </div>
              )}

              <div className="col gap4">
                <label className="small muted" style={{ fontWeight: 600 }}>Lý do hủy (tùy chọn):</label>
                <textarea
                  className="input"
                  rows={2}
                  placeholder="Nhập lý do bận, ốm, thay đổi lịch trình..."
                  value={cancelReason}
                  onChange={(e) => setCancelReason(e.target.value)}
                />
              </div>
            </div>

            <div className="row justify-end gap8 mt20">
              <button
                type="button"
                className="btn ghost"
                onClick={() => setCancellingItem(null)}
                disabled={cancelLoading}
              >
                Giữ lại lịch
              </button>
              <button
                type="button"
                className="btn danger"
                onClick={handleConfirmCancel}
                disabled={cancelLoading}
              >
                {cancelLoading && <Loader2 size={14} className="spin" />}
                Xác nhận Hủy
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
