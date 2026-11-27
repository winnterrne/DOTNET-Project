import { useState, useMemo, useRef } from 'react';
import FullCalendar from '@fullcalendar/react';
import dayGridPlugin from '@fullcalendar/react/daygrid';
import timeGridPlugin from '@fullcalendar/react/timegrid';
import interactionPlugin from '@fullcalendar/react/interaction';
import { Filter, Users, MapPin, AlertTriangle } from 'lucide-react';
import type { SessionDto } from '../../api/class.service';

interface ClassCalendarProps {
  sessions: SessionDto[];
  branches: Array<{ id: string; name: string }>;
  trainers: Array<{ id: string; name: string }>;
  onSelectSession: (session: SessionDto) => void;
  selectedBranchId?: string;
  onBranchChange?: (branchId: string) => void;
  selectedTrainerId?: string;
  onTrainerChange?: (trainerId: string) => void;
  isAdmin?: boolean;
}

export function ClassCalendar({
  sessions,
  branches,
  trainers,
  onSelectSession,
  selectedBranchId = '',
  onBranchChange,
  selectedTrainerId = '',
  onTrainerChange,
  isAdmin = false,
}: ClassCalendarProps) {
  const calendarRef = useRef<any>(null);
  const [statusFilter, setStatusFilter] = useState<string>('ALL');

  // Lọc danh sách buổi học theo các tiêu chí
  const filteredSessions = useMemo(() => {
    return sessions.filter((s) => {
      const matchBranch = !selectedBranchId || s.branchId === selectedBranchId;
      const matchTrainer = !selectedTrainerId || s.trainerId === selectedTrainerId;
      const matchStatus =
        statusFilter === 'ALL' ||
        (statusFilter === 'SCHEDULED' && s.status === 'SCHEDULED') ||
        (statusFilter === 'CANCELLED' && s.status === 'CANCELLED');
      return matchBranch && matchTrainer && matchStatus;
    });
  }, [sessions, selectedBranchId, selectedTrainerId, statusFilter]);

  // Chuyển SessionDto sang format events của FullCalendar
  const events = useMemo(() => {
    return filteredSessions.map((s) => {
      const isCancelled = s.status === 'CANCELLED';
      const isCompleted = s.status === 'COMPLETED';

      let bg = '#6366f1'; // Primary indigo
      if (isCancelled) bg = '#ef4444'; // Red
      else if (isCompleted) bg = '#10b981'; // Green

      return {
        id: s.id,
        title: s.className,
        start: s.startAt,
        end: s.endAt,
        backgroundColor: bg,
        borderColor: bg,
        textColor: '#ffffff',
        extendedProps: {
          session: s,
        },
      };
    });
  }, [filteredSessions]);

  const handleEventClick = (clickInfo: any) => {
    const s = clickInfo.event?.extendedProps?.session as SessionDto | undefined;
    if (s) {
      onSelectSession(s);
    }
  };

  const renderEventContent = (eventInfo: any) => {
    const s = eventInfo.event?.extendedProps?.session as SessionDto | undefined;
    const isCancelled = s?.status === 'CANCELLED';

    return (
      <div
        className="col"
        style={{
          padding: '2px 4px',
          overflow: 'hidden',
          lineHeight: '1.25',
          fontSize: '0.8rem',
        }}
      >
        <div className="row items-center justify-between" style={{ fontWeight: 600 }}>
          <span style={{ textDecoration: isCancelled ? 'line-through' : 'none' }}>
            {eventInfo.timeText} · {eventInfo.event?.title}
          </span>
          {isCancelled && <AlertTriangle size={12} color="#ffffff" />}
        </div>
        {s && (
          <div className="row items-center gap4 opacity-90" style={{ fontSize: '0.72rem' }}>
            <span>{s.room}</span>
            <span>·</span>
            <span>{s.trainerName}</span>
            <span>·</span>
            <span>{s.bookedCount}/{s.capacity}</span>
          </div>
        )}
      </div>
    );
  };

  const CalendarComponent = FullCalendar as any;

  return (
    <div className="col gap14">
      {/* Thanh bộ lọc */}
      <div
        className="card p12"
        style={{
          display: 'flex',
          flexWrap: 'wrap',
          gap: 12,
          alignItems: 'center',
          justifyContent: 'space-between',
        }}
      >
        <div className="row items-center gap8 flex-wrap">
          <span className="row items-center gap4 small muted" style={{ fontWeight: 600 }}>
            <Filter size={15} /> Bộ lọc:
          </span>

          {/* Lọc chi nhánh */}
          {onBranchChange && (
            <select
              className="input sm"
              style={{ minWidth: 160 }}
              value={selectedBranchId}
              onChange={(e) => onBranchChange(e.target.value)}
            >
              <option value="">Tất cả Chi nhánh</option>
              {branches.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          )}

          {/* Lọc Huấn luyện viên */}
          {onTrainerChange && (
            <select
              className="input sm"
              style={{ minWidth: 160 }}
              value={selectedTrainerId}
              onChange={(e) => onTrainerChange(e.target.value)}
            >
              <option value="">Tất cả Huấn luyện viên</option>
              {trainers.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.name}
                </option>
              ))}
            </select>
          )}

          {/* Lọc trạng thái */}
          <select
            className="input sm"
            style={{ minWidth: 140 }}
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
          >
            <option value="ALL">Tất cả trạng thái</option>
            <option value="SCHEDULED">Đang lên lịch (SCHEDULED)</option>
            <option value="CANCELLED">Đã hủy (CANCELLED)</option>
          </select>
        </div>

        {/* Legend chú thích màu */}
        <div className="row items-center gap12 small muted">
          <span className="row items-center gap4">
            <span style={{ width: 10, height: 10, borderRadius: '50%', background: '#6366f1' }} />
            Đang mở
          </span>
          <span className="row items-center gap4">
            <span style={{ width: 10, height: 10, borderRadius: '50%', background: '#ef4444' }} />
            Đã hủy
          </span>
          <span className="row items-center gap4">
            <span style={{ width: 10, height: 10, borderRadius: '50%', background: '#10b981' }} />
            Hoàn thành
          </span>
        </div>
      </div>

      {/* FullCalendar Container */}
      <div
        className="card p16"
        style={{
          background: 'var(--surface)',
          borderRadius: 'var(--radius, 8px)',
        }}
      >
        <CalendarComponent
          ref={calendarRef}
          plugins={[dayGridPlugin, timeGridPlugin, interactionPlugin]}
          initialView="timeGridWeek"
          headerToolbar={{
            left: 'prev,next today',
            center: 'title',
            right: 'dayGridMonth,timeGridWeek,timeGridDay',
          }}
          allDaySlot={false}
          slotMinTime="05:30:00"
          slotMaxTime="22:30:00"
          slotDuration="00:30:00"
          height="auto"
          events={events}
          eventClick={handleEventClick}
          eventContent={renderEventContent}
          nowIndicator={true}
          expandRows={true}
          slotEventOverlap={false}
        />
      </div>
    </div>
  );
}
