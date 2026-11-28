import { Clock, Info } from 'lucide-react';

interface WaitlistStatusProps {
  position?: number;
  priorityLevel?: number;
  compact?: boolean;
}

export function WaitlistStatus({
  position = 1,
  priorityLevel,
  compact = false,
}: WaitlistStatusProps) {
  if (compact) {
    return (
      <span
        className="badge"
        style={{
          background: 'rgba(234, 179, 8, 0.15)',
          color: '#ca8a04',
          border: '1px solid rgba(234, 179, 8, 0.4)',
          fontWeight: 600,
          display: 'inline-flex',
          alignItems: 'center',
          gap: 4,
          fontSize: '0.75rem',
          padding: '2px 8px',
          borderRadius: 999,
        }}
        title={`Vị trí #${position} trong danh sách chờ. Sẽ tự động đôn lên khi có người hủy.`}
      >
        <Clock size={12} /> Hàng chờ #{position}
      </span>
    );
  }

  return (
    <div
      className="p12 rounded col gap6"
      style={{
        background: 'rgba(234, 179, 8, 0.08)',
        border: '1px solid rgba(234, 179, 8, 0.3)',
      }}
    >
      <div className="row items-center justify-between">
        <span
          className="row items-center gap6"
          style={{ fontWeight: 600, color: '#ca8a04', fontSize: '0.9rem' }}
        >
          <Clock size={16} /> Đang trong Hàng Chờ #{position}
        </span>
        {priorityLevel && (
          <span className="small muted">Ưu tiên mức {priorityLevel}</span>
        )}
      </div>
      <div className="small muted row items-start gap6">
        <Info size={14} style={{ flexShrink: 0, marginTop: 2, color: '#ca8a04' }} />
        <span>
          Lớp học hiện đã đủ sĩ số. Khi có hội viên hủy chỗ, hệ thống sẽ tự động kiểm tra điều kiện gói tập và đôn bạn lên danh sách chính thức.
        </span>
      </div>
    </div>
  );
}
