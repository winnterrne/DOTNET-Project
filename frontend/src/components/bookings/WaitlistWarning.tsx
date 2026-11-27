import { useState, useEffect, useMemo } from 'react';
import { Clock, AlertTriangle, Hourglass, XCircle } from 'lucide-react';
import { useApp } from '../../store/AppContext';

interface WaitlistWarningProps {
  /** Thời điểm bắt đầu buổi học (ISO string) */
  sessionStartAt: string;
  /** Số giờ trước buổi học sẽ chốt hàng chờ (mặc định lấy từ settings.waitlistCutoffHours) */
  cutoffHours?: number;
  /** Vị trí trong hàng chờ (nếu có) */
  position?: number;
  /** Hiển thị dạng badge gọn trên dashboard/card */
  compact?: boolean;
}

function formatCountdown(ms: number): string {
  if (ms <= 0) return '00p 00s';
  const totalSeconds = Math.floor(ms / 1000);
  const days = Math.floor(totalSeconds / 86400);
  const hours = Math.floor((totalSeconds % 86400) / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;

  const pad = (n: number) => String(n).padStart(2, '0');
  if (days > 0) {
    return `${days} ngày ${pad(hours)}g ${pad(minutes)}p`;
  }
  if (hours > 0) {
    return `${pad(hours)}g ${pad(minutes)}p ${pad(seconds)}s`;
  }
  return `${pad(minutes)}p ${pad(seconds)}s`;
}

export function WaitlistWarning({
  sessionStartAt,
  cutoffHours,
  position,
  compact = false,
}: WaitlistWarningProps) {
  const { db } = useApp();
  const effectiveCutoffHours = cutoffHours ?? db.settings.waitlistCutoffHours ?? 2;

  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const timer = window.setInterval(() => {
      setNow(Date.now());
    }, 1000);
    return () => window.clearInterval(timer);
  }, []);

  const { cutoffMs, remainingMs, isExpired, isUrgent, cutoffLabel } = useMemo(() => {
    const startMs = new Date(sessionStartAt).getTime();
    const cutoff = startMs - effectiveCutoffHours * 3600 * 1000;
    const diff = cutoff - now;
    const expired = Number.isNaN(diff) || diff <= 0;
    const urgent = !expired && diff <= 30 * 60 * 1000; // <= 30 phút cuối
    const cutoffDate = new Date(cutoff);
    const label = Number.isNaN(cutoff)
      ? ''
      : `${cutoffDate.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} (${cutoffDate.toLocaleDateString('vi-VN')})`;

    return {
      cutoffMs: cutoff,
      remainingMs: diff,
      isExpired: expired,
      isUrgent: urgent,
      cutoffLabel: label,
    };
  }, [sessionStartAt, effectiveCutoffHours, now]);

  const countdownText = formatCountdown(remainingMs);
  const accentColor = isExpired ? '#ef4444' : isUrgent ? '#ea580c' : '#d97706';
  const bgColor = isExpired
    ? 'rgba(239, 68, 68, 0.10)'
    : isUrgent
      ? 'rgba(234, 88, 12, 0.12)'
      : 'rgba(245, 158, 11, 0.10)';
  const borderColor = isExpired
    ? 'rgba(239, 68, 68, 0.35)'
    : isUrgent
      ? 'rgba(234, 88, 12, 0.45)'
      : 'rgba(245, 158, 11, 0.35)';

  if (compact) {
    return (
      <span
        className="badge"
        style={{
          background: bgColor,
          color: accentColor,
          border: `1px solid ${borderColor}`,
          fontWeight: 600,
          display: 'inline-flex',
          alignItems: 'center',
          gap: 5,
          fontSize: '0.74rem',
          padding: '2px 8px',
          borderRadius: 999,
        }}
        title={
          isExpired
            ? 'Đã quá thời hạn chốt danh sách chờ'
            : `Tự động đóng hàng chờ trước ${effectiveCutoffHours}h (lúc ${cutoffLabel})`
        }
      >
        {isExpired ? <XCircle size={12} /> : <Hourglass size={12} />}
        {isExpired ? 'Đã chốt hàng chờ' : `Chốt sau ${countdownText}`}
      </span>
    );
  }

  return (
    <div
      className="p12 rounded col gap6"
      style={{
        background: bgColor,
        border: `1px solid ${borderColor}`,
      }}
      data-cutoff-ms={cutoffMs}
    >
      <div className="row items-center justify-between wrap" style={{ gap: 8 }}>
        <span
          className="row items-center gap6"
          style={{ fontWeight: 700, color: accentColor, fontSize: '0.88rem' }}
        >
          {isExpired ? (
            <XCircle size={16} />
          ) : isUrgent ? (
            <AlertTriangle size={16} />
          ) : (
            <Hourglass size={16} />
          )}
          {isExpired
            ? 'Đã quá hạn chốt danh sách chờ'
            : isUrgent
              ? 'Sắp chốt danh sách chờ!'
              : 'Đếm ngược chốt danh sách chờ'}
        </span>

        <span
          style={{
            fontFamily: 'ui-monospace, SFMono-Regular, Menlo, monospace',
            fontWeight: 700,
            fontSize: '0.88rem',
            padding: '2px 10px',
            borderRadius: 999,
            background: `${accentColor}22`,
            color: accentColor,
          }}
        >
          {isExpired ? 'EXPIRED' : countdownText}
        </span>
      </div>

      <div className="small muted row items-start gap6">
        <Clock size={14} style={{ flexShrink: 0, marginTop: 2, color: accentColor }} />
        <span>
          {isExpired ? (
            <>
              Lớp học còn dưới <b>{effectiveCutoffHours} giờ</b> trước giờ bắt đầu. Hàng chờ sẽ tự động chuyển sang trạng thái{' '}
              <b>EXPIRED</b> nếu chưa có chỗ trống.
            </>
          ) : (
            <>
              {position ? <>Bạn đang ở vị trí <b>#{position}</b>. </> : null}
              Hệ thống sẽ tự động đôn lên nếu có người hủy trước <b>{cutoffLabel}</b> (trước {effectiveCutoffHours}h). Sau mốc này, danh sách chờ sẽ đóng.
            </>
          )}
        </span>
      </div>
    </div>
  );
}
