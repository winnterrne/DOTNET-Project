import { useState } from 'react';
import { CheckCircle2, Clock, Loader2, Users } from 'lucide-react';
import { bookingService, type BookingResultDto } from '../../api/booking.service';
import { useApp } from '../../store/AppContext';
import { WaitlistStatus } from './WaitlistStatus';

interface ClassBookingButtonProps {
  sessionId: string;
  capacity: number;
  bookedCount: number;
  classNameTitle?: string;
  isBooked?: boolean;
  isWaitlisted?: boolean;
  waitlistPosition?: number;
  onSuccess?: (res: BookingResultDto) => void;
  size?: 'sm' | 'md';
}

export function ClassBookingButton({
  sessionId,
  capacity,
  bookedCount,
  classNameTitle,
  isBooked = false,
  isWaitlisted = false,
  waitlistPosition,
  onSuccess,
  size = 'md',
}: ClassBookingButtonProps) {
  const { user, toast } = useApp();
  const [loading, setLoading] = useState(false);
  const [confirmModal, setConfirmModal] = useState(false);

  const isFull = bookedCount >= capacity;
  const remainingSpots = Math.max(0, capacity - bookedCount);

  const handleBook = async () => {
    if (!user) {
      toast('Vui lòng đăng nhập để đặt chỗ lớp học.', 'info');
      return;
    }

    setLoading(true);
    setConfirmModal(false);

    try {
      const res = await bookingService.bookClass({
        classSessionId: sessionId,
      });

      if (res.isWaitlist) {
        toast(
          `Lớp học đã đủ sĩ số. Bạn đã được xếp vào danh sách chờ ở vị trí #${res.waitlistPosition}!`,
          'info'
        );
      } else {
        toast('Đặt chỗ lớp học thành công! Chúc bạn có buổi tập hiệu quả.', 'success');
      }

      if (onSuccess) {
        onSuccess(res);
      }
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi đặt chỗ';
      toast(msg, 'error');
    } finally {
      setLoading(false);
    }
  };

  // 1. Trường hợp đã đặt chỗ thành công
  if (isBooked) {
    return (
      <button
        type="button"
        disabled
        className={`btn ${size === 'sm' ? 'sm' : ''}`}
        style={{
          background: 'rgba(16, 185, 129, 0.12)',
          color: '#10b981',
          borderColor: 'rgba(16, 185, 129, 0.3)',
          cursor: 'default',
        }}
      >
        <CheckCircle2 size={15} /> Đã đặt chỗ
      </button>
    );
  }

  // 2. Trường hợp đang trong danh sách chờ
  if (isWaitlisted) {
    return <WaitlistStatus position={waitlistPosition || 1} compact />;
  }

  return (
    <>
      <div className="row items-center gap8">
        {/* Sĩ số lớp */}
        <span
          className="row items-center gap4 small muted"
          title={`Sĩ số lớp: ${bookedCount}/${capacity}`}
        >
          <Users size={14} />
          {isFull ? (
            <span style={{ color: '#ef4444', fontWeight: 600 }}>Hết chỗ ({bookedCount}/{capacity})</span>
          ) : (
            <span>Còn {remainingSpots} chỗ</span>
          )}
        </span>

        {/* Nút đặt chỗ hoặc vào hàng chờ */}
        <button
          type="button"
          disabled={loading}
          className={`btn ${size === 'sm' ? 'sm' : ''} ${isFull ? 'secondary' : 'primary'}`}
          onClick={() => setConfirmModal(true)}
          style={
            isFull
              ? {
                  background: 'rgba(234, 179, 8, 0.15)',
                  color: '#ca8a04',
                  borderColor: 'rgba(234, 179, 8, 0.4)',
                }
              : undefined
          }
        >
          {loading ? (
            <Loader2 size={14} className="spin" />
          ) : isFull ? (
            <Clock size={14} />
          ) : null}
          {isFull ? 'Vào danh sách chờ' : 'Đặt chỗ'}
        </button>
      </div>

      {/* Modal xác nhận đặt chỗ / vào hàng chờ */}
      {confirmModal && (
        <div className="modal-backdrop" onClick={() => setConfirmModal(false)}>
          <div className="modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 440 }}>
            <div className="card-head">
              <h2>{isFull ? 'Đăng ký Danh sách chờ' : 'Xác nhận Đặt chỗ'}</h2>
              <button className="btn sm ghost" onClick={() => setConfirmModal(false)}>✕</button>
            </div>

            <div className="col gap12 mt12">
              {isFull ? (
                <div
                  className="p12 rounded small"
                  style={{ background: 'rgba(234, 179, 8, 0.1)', color: '#a16207' }}
                >
                  Lớp học <b>{classNameTitle || 'này'}</b> hiện đã đủ sĩ số ({bookedCount}/{capacity}). Bạn có muốn đăng ký vào danh sách chờ không?
                  <div className="mt8">
                    Khi có người hủy chỗ, hệ thống sẽ tự động xét duyệt theo thứ tự ưu tiên và đôn bạn lên danh sách chính thức.
                  </div>
                </div>
              ) : (
                <div className="small muted">
                  Bạn có chắc chắn muốn đặt chỗ cho lớp <b>{classNameTitle || 'học này'}</b>? Hệ thống sẽ trừ 1 lượt tập từ gói tập còn hiệu lực của bạn.
                </div>
              )}
            </div>

            <div className="row justify-end gap8 mt20">
              <button
                type="button"
                className="btn ghost"
                onClick={() => setConfirmModal(false)}
                disabled={loading}
              >
                Hủy
              </button>
              <button
                type="button"
                className={`btn ${isFull ? 'secondary' : 'primary'}`}
                onClick={handleBook}
                disabled={loading}
              >
                {loading && <Loader2 size={14} className="spin" />}
                {isFull ? 'Xác nhận vào hàng chờ' : 'Xác nhận đặt chỗ'}
              </button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
