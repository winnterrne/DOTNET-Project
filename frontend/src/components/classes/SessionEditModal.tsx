import { useState } from 'react';
import { Clock, UserCheck, AlertTriangle, Loader2, Calendar, MapPin, Users } from 'lucide-react';
import { classService, type SessionDto, type UpdateSessionRequest } from '../../api/class.service';
import { useApp } from '../../store/AppContext';

interface SessionEditModalProps {
  session: SessionDto;
  trainers?: Array<{ id: string; name: string }>;
  onClose: () => void;
  onSuccess: (updated: SessionDto) => void;
}

type TabType = 'reschedule' | 'trainer' | 'cancel';

export function SessionEditModal({
  session,
  trainers = [],
  onClose,
  onSuccess,
}: SessionEditModalProps) {
  const { toast } = useApp();
  const [tab, setTab] = useState<TabType>('reschedule');
  const [loading, setLoading] = useState(false);

  // 1. Đổi giờ
  const initialStartDate = session.startAt ? session.startAt.slice(0, 16) : '';
  const initialEndDate = session.endAt ? session.endAt.slice(0, 16) : '';
  const [startAt, setStartAt] = useState(initialStartDate);
  const [endAt, setEndAt] = useState(initialEndDate);

  // 2. Đổi HLV
  const [selectedTrainerId, setSelectedTrainerId] = useState(session.trainerId || '');

  // 3. Hủy buổi
  const [cancelReason, setCancelReason] = useState('');

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setLoading(true);

    try {
      const payload: UpdateSessionRequest = {};

      if (tab === 'reschedule') {
        if (!startAt || !endAt) {
          toast('Vui lòng chọn đầy đủ thời gian bắt đầu và kết thúc', 'warning');
          setLoading(false);
          return;
        }
        if (new Date(startAt) >= new Date(endAt)) {
          toast('Thời gian bắt đầu phải trước thời gian kết thúc', 'warning');
          setLoading(false);
          return;
        }
        payload.startAt = new Date(startAt).toISOString();
        payload.endAt = new Date(endAt).toISOString();
      } else if (tab === 'trainer') {
        if (!selectedTrainerId) {
          toast('Vui lòng chọn huấn luyện viên dạy thay', 'warning');
          setLoading(false);
          return;
        }
        if (selectedTrainerId === session.trainerId) {
          toast('Huấn luyện viên được chọn trùng với HLV hiện tại', 'warning');
          setLoading(false);
          return;
        }
        payload.trainerId = selectedTrainerId;
      } else if (tab === 'cancel') {
        payload.cancel = true;
        payload.cancelReason = cancelReason.trim() || 'Hủy bởi quản trị viên';
      }

      const updated = await classService.updateSession(session.id, payload);
      const actionMsg =
        tab === 'cancel'
          ? 'Đã hủy buổi học, hoàn lượt tập cho hội viên và gửi thông báo!'
          : tab === 'trainer'
          ? 'Đã phân công huấn luyện viên dạy thay và gửi thông báo!'
          : 'Đã đổi giờ buổi học và gửi thông báo!';

      toast(actionMsg, 'success');
      onSuccess(updated);
      onClose();
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Có lỗi xảy ra khi cập nhật buổi học';
      toast(msg, 'error');
    } finally {
      setLoading(false);
    }
  };

  const isCancelled = session.status === 'CANCELLED';

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 560 }}>
        <div className="card-head">
          <div>
            <h2 className="m0">Điều chỉnh Buổi học</h2>
            <div className="small muted mt4">
              Lớp: <b>{session.className}</b> · Ngày {new Date(session.sessionDate).toLocaleDateString('vi-VN')}
            </div>
          </div>
          <button className="btn sm ghost" onClick={onClose}>✕</button>
        </div>

        {/* Thông tin buổi học tóm tắt */}
        <div className="col gap6 p12 rounded mt12 mb16" style={{ background: 'var(--surface-2, #f3f4f6)', border: '1px solid var(--border)' }}>
          <div className="row items-center gap12 small">
            <span className="row items-center gap4"><Calendar size={14} /> {new Date(session.startAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} - {new Date(session.endAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })}</span>
            <span className="row items-center gap4"><MapPin size={14} /> {session.room} ({session.branchName})</span>
            <span className="row items-center gap4"><Users size={14} /> {session.bookedCount}/{session.capacity} đã đặt</span>
          </div>
          <div className="small muted">
            HLV hiện tại: <b>{session.trainerName}</b> · Trạng thái: <b style={{ color: isCancelled ? '#ef4444' : '#10b981' }}>{session.status}</b>
          </div>
        </div>

        {isCancelled ? (
          <div className="p16 rounded text-center" style={{ background: 'rgba(239, 68, 68, 0.1)', color: '#ef4444' }}>
            <AlertTriangle size={28} className="m-auto mb8" />
            <div style={{ fontWeight: 600 }}>Buổi học này đã bị hủy</div>
            <div className="small muted mt4">Không thể chỉnh sửa thời gian hoặc huấn luyện viên của buổi học đã hủy.</div>
          </div>
        ) : (
          <form onSubmit={handleSubmit}>
            {/* Tabs chọn hành động */}
            <div className="row gap8 mb16 p4 rounded" style={{ background: 'var(--surface-2)', border: '1px solid var(--border)' }}>
              <button
                type="button"
                className={`btn sm ${tab === 'reschedule' ? 'primary' : 'ghost'}`}
                style={{ flex: 1 }}
                onClick={() => setTab('reschedule')}
              >
                <Clock size={14} /> Đổi giờ
              </button>
              <button
                type="button"
                className={`btn sm ${tab === 'trainer' ? 'primary' : 'ghost'}`}
                style={{ flex: 1 }}
                onClick={() => setTab('trainer')}
              >
                <UserCheck size={14} /> HLV dạy thay
              </button>
              <button
                type="button"
                className={`btn sm ${tab === 'cancel' ? 'danger' : 'ghost'}`}
                style={{ flex: 1 }}
                onClick={() => setTab('cancel')}
              >
                <AlertTriangle size={14} /> Hủy buổi
              </button>
            </div>

            {/* Nội dung Tab 1: Đổi giờ */}
            {tab === 'reschedule' && (
              <div className="col gap12">
                <div className="col gap4">
                  <label className="small muted" style={{ fontWeight: 600 }}>Thời gian bắt đầu mới *</label>
                  <input
                    type="datetime-local"
                    className="input"
                    value={startAt}
                    onChange={(e) => setStartAt(e.target.value)}
                    required
                  />
                </div>
                <div className="col gap4">
                  <label className="small muted" style={{ fontWeight: 600 }}>Thời gian kết thúc mới *</label>
                  <input
                    type="datetime-local"
                    className="input"
                    value={endAt}
                    onChange={(e) => setEndAt(e.target.value)}
                    required
                  />
                </div>
                <div className="small muted">
                  * Hệ thống sẽ tự động kiểm tra trùng phòng và trùng lịch HLV trước khi áp dụng, đồng thời gửi thông báo tới HLV và {session.bookedCount} hội viên đã đăng ký.
                </div>
              </div>
            )}

            {/* Nội dung Tab 2: Đổi HLV */}
            {tab === 'trainer' && (
              <div className="col gap12">
                <div className="col gap4">
                  <label className="small muted" style={{ fontWeight: 600 }}>Chọn Huấn luyện viên dạy thay *</label>
                  <select
                    className="input"
                    value={selectedTrainerId}
                    onChange={(e) => setSelectedTrainerId(e.target.value)}
                    required
                  >
                    <option value="">-- Chọn HLV dạy thay --</option>
                    {trainers.map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.name} {t.id === session.trainerId ? '(Hiện tại)' : ''}
                      </option>
                    ))}
                  </select>
                </div>
                <div className="small muted">
                  * Hệ thống sẽ kiểm tra xem HLV mới có bị trùng lịch dạy lớp hoặc slot PT nào trong khung giờ này không. Nếu hợp lệ, thông báo phân công sẽ được gửi tới cả HLV cũ, HLV mới và hội viên.
                </div>
              </div>
            )}

            {/* Nội dung Tab 3: Hủy buổi */}
            {tab === 'cancel' && (
              <div className="col gap12">
                <div className="p12 rounded" style={{ background: 'rgba(239, 68, 68, 0.08)', border: '1px solid rgba(239, 68, 68, 0.3)' }}>
                  <div className="row items-center gap6 text-danger" style={{ fontWeight: 600, color: '#ef4444' }}>
                    <AlertTriangle size={18} /> Cảnh báo hủy buổi học
                  </div>
                  <div className="small muted mt6">
                    Khi xác nhận hủy:
                    <ul style={{ margin: '4px 0 0 16px', padding: 0 }}>
                      <li>Toàn bộ <b>{session.bookedCount}</b> học viên đã đặt chỗ sẽ được chuyển trạng thái sang <b>CANCELLED</b>.</li>
                      <li><b>Hoàn lại 1 lượt tập</b> vào thẻ hội viên của từng người.</li>
                      <li>Đóng danh sách chờ (Waitlist) của buổi học này.</li>
                      <li>Gửi thông báo tới HLV và tất cả học viên liên quan.</li>
                    </ul>
                  </div>
                </div>

                <div className="col gap4">
                  <label className="small muted" style={{ fontWeight: 600 }}>Lý do hủy buổi học</label>
                  <textarea
                    className="input"
                    rows={3}
                    placeholder="Nhập lý do hủy (ví dụ: HLV ốm đột xuất, bảo trì phòng tập, ngày lễ...)"
                    value={cancelReason}
                    onChange={(e) => setCancelReason(e.target.value)}
                  />
                </div>
              </div>
            )}

            <div className="row justify-end gap8 mt20">
              <button type="button" className="btn ghost" onClick={onClose} disabled={loading}>
                Đóng
              </button>
              <button
                type="submit"
                className={`btn ${tab === 'cancel' ? 'danger' : 'primary'}`}
                disabled={loading}
              >
                {loading ? <Loader2 size={16} className="spin" /> : null}
                {tab === 'cancel' ? 'Xác nhận Hủy buổi học' : 'Lưu thay đổi'}
              </button>
            </div>
          </form>
        )}
      </div>
    </div>
  );
}

