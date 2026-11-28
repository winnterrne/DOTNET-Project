import { useState, useMemo } from 'react';
import { Edit2, MapPin, Users, Clock, Calendar, Search } from 'lucide-react';
import type { ClassDto } from '../../api/class.service';
import { GenerateSessionsButton } from './GenerateSessionsButton';

const WEEKDAY_NAMES = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];

interface ClassListProps {
  classes: ClassDto[];
  branches: Array<{ id: string; name: string }>;
  onEdit: (c: ClassDto) => void;
  onSelectClass?: (c: ClassDto) => void;
  onSessionsGenerated?: () => void;
  selectedBranchId?: string;
  onBranchChange?: (branchId: string) => void;
}

export function ClassList({
  classes,
  branches,
  onEdit,
  onSelectClass,
  onSessionsGenerated,
  selectedBranchId = '',
  onBranchChange,
}: ClassListProps) {
  const [searchTerm, setSearchTerm] = useState('');

  const filteredClasses = useMemo(() => {
    return classes.filter((c) => {
      const matchBranch = !selectedBranchId || c.branchId === selectedBranchId;
      const matchSearch =
        !searchTerm ||
        c.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
        c.trainerName.toLowerCase().includes(searchTerm.toLowerCase()) ||
        c.room.toLowerCase().includes(searchTerm.toLowerCase());
      return matchBranch && matchSearch;
    });
  }, [classes, selectedBranchId, searchTerm]);

  return (
    <div className="col gap16">
      {/* Search & Filter Bar */}
      <div className="row gap12 items-center flex-wrap">
        <div className="row items-center gap8 input-wrap" style={{ flex: 1, minWidth: 220 }}>
          <Search size={16} className="muted" />
          <input
            type="text"
            className="input plain"
            placeholder="Tìm theo tên lớp, HLV, phòng..."
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
          />
        </div>

        {onBranchChange && (
          <select
            className="input"
            style={{ width: 200 }}
            value={selectedBranchId}
            onChange={(e) => onBranchChange(e.target.value)}
          >
            <option value="">Tất cả chi nhánh</option>
            {branches.map((b) => (
              <option key={b.id} value={b.id}>{b.name}</option>
            ))}
          </select>
        )}
      </div>

      {/* Grid Cards */}
      {filteredClasses.length === 0 ? (
        <div className="card text-center p32 muted">
          Không tìm thấy lớp học nào phù hợp.
        </div>
      ) : (
        <div className="grid g3 gap16">
          {filteredClasses.map((c) => {
            const dayName = WEEKDAY_NAMES[c.dayOfWeek] ?? `Thứ ${c.dayOfWeek}`;
            const timeRange = `${c.startTime.slice(0, 5)} - ${c.endTime.slice(0, 5)}`;

            return (
              <div
                key={c.id}
                className="card hover cursor-pointer"
                style={{
                  borderLeft: '4px solid var(--primary, #6366f1)',
                  display: 'flex',
                  flexDirection: 'column',
                  justifyContent: 'space-between',
                }}
                onClick={() => onSelectClass?.(c)}
              >
                <div>
                  <div className="card-head" style={{ marginBottom: 8 }}>
                    <div>
                      <span className="badge purple" style={{ fontSize: '0.75rem' }}>
                        {c.branchName}
                      </span>
                      <h3 className="m0 mt6" style={{ fontSize: '1.1rem' }}>{c.name}</h3>
                    </div>

                    <button
                      className="btn sm ghost"
                      title="Chỉnh sửa lớp học"
                      onClick={(e) => {
                        e.stopPropagation();
                        onEdit(c);
                      }}
                    >
                      <Edit2 size={14} /> Sửa
                    </button>
                  </div>

                  <div className="col gap6 small mt8">
                    <div className="row items-center gap6 text-muted">
                      <Users size={14} /> <b>HLV:</b> {c.trainerName || 'Chưa phân công'}
                    </div>
                    <div className="row items-center gap6 text-muted">
                      <MapPin size={14} /> <b>Phòng:</b> {c.room}
                    </div>
                    <div className="row items-center gap6 text-muted">
                      <Calendar size={14} /> <b>Lịch lặp:</b> Mỗi {dayName}
                    </div>
                    <div className="row items-center gap6 text-muted">
                      <Clock size={14} /> <b>Khung giờ:</b> {timeRange}
                    </div>
                    <div className="row items-center gap6 text-muted">
                      <Users size={14} /> <b>Sức chứa:</b> {c.capacity} học viên
                    </div>
                  </div>
                </div>

                <div className="divider mt12 mb12" />

                <div className="row justify-between items-center">
                  <span className="small muted">
                    {c.totalSessionsCount ? `${c.totalSessionsCount} buổi đã tạo` : 'Lớp định kỳ'}
                  </span>

                  <GenerateSessionsButton
                    classId={c.id}
                    classNameTitle={c.name}
                    onSuccess={onSessionsGenerated}
                  />
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}

