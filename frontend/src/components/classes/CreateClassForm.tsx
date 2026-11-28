import { useState } from 'react';
import { Loader2, Info } from 'lucide-react';
import {
  classService,
  type ClassDto,
  type CreateClassRequest,
  type UpdateClassRequest,
} from '../../api/class.service';
import { useApp } from '../../store/AppContext';

interface CreateClassFormProps {
  initialData?: ClassDto | null;
  branches: Array<{ id: string; name: string }>;
  trainers: Array<{ id: string; name: string }>;
  onClose: () => void;
  onSuccess: (savedClass: ClassDto) => void;
}

const WEEKDAYS = [
  { value: 0, label: 'Chủ nhật' },
  { value: 1, label: 'Thứ Hai' },
  { value: 2, label: 'Thứ Ba' },
  { value: 3, label: 'Thứ Tư' },
  { value: 4, label: 'Thứ Năm' },
  { value: 5, label: 'Thứ Sáu' },
  { value: 6, label: 'Thứ Bảy' },
];

export function CreateClassForm({
  initialData,
  branches,
  trainers,
  onClose,
  onSuccess,
}: CreateClassFormProps) {
  const { toast } = useApp();
  const isEdit = !!initialData?.id;

  const [name, setName] = useState(initialData?.name || '');
  const [branchId, setBranchId] = useState(initialData?.branchId || (branches[0]?.id ?? ''));
  const [trainerId, setTrainerId] = useState(initialData?.trainerId || (trainers[0]?.id ?? ''));
  const [room, setRoom] = useState(initialData?.room || 'Phòng Studio 1');
  const [capacity, setCapacity] = useState(initialData?.capacity || 20);
  const [dayOfWeek, setDayOfWeek] = useState(initialData?.dayOfWeek ?? 1);
  const [startTime, setStartTime] = useState(
    initialData?.startTime ? initialData.startTime.slice(0, 5) : '07:00'
  );
  const [endTime, setEndTime] = useState(
    initialData?.endTime ? initialData.endTime.slice(0, 5) : '08:30'
  );
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    if (!name.trim()) {
      toast('Vui lòng nhập tên lớp học', 'warning');
      return;
    }
    if (!branchId) {
      toast('Vui lòng chọn chi nhánh', 'warning');
      return;
    }
    if (!trainerId) {
      toast('Vui lòng chọn huấn luyện viên', 'warning');
      return;
    }
    if (startTime >= endTime) {
      toast('Giờ bắt đầu phải trước giờ kết thúc', 'warning');
      return;
    }

    setLoading(true);
    try {
      let result: ClassDto;
      const formattedStartTime = startTime.length === 5 ? `${startTime}:00` : startTime;
      const formattedEndTime = endTime.length === 5 ? `${endTime}:00` : endTime;

      if (isEdit && initialData) {
        const updatePayload: UpdateClassRequest = {
          name: name.trim(),
          branchId,
          trainerId,
          room: room.trim(),
          capacity: Number(capacity),
          dayOfWeek: Number(dayOfWeek),
          startTime: formattedStartTime,
          endTime: formattedEndTime,
        };
        result = await classService.updateClass(initialData.id, updatePayload);
        toast('Cập nhật lớp học thành công! Các buổi học sinh tiếp theo sẽ áp dụng theo lịch mới.', 'success');
      } else {
        const createPayload: CreateClassRequest = {
          name: name.trim(),
          branchId,
          trainerId,
          room: room.trim(),
          capacity: Number(capacity),
          dayOfWeek: Number(dayOfWeek),
          startTime: formattedStartTime,
          endTime: formattedEndTime,
        };
        result = await classService.createClass(createPayload);
        toast('Tạo lớp học mới thành công!', 'success');
      }

      onSuccess(result);
      onClose();
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi lưu lớp học';
      toast(msg, 'error');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 560 }}>
        <div className="card-head">
          <h2 className="m0">{isEdit ? 'Chỉnh sửa Lớp học' : 'Tạo mới Lớp học Nhóm'}</h2>
          <button className="btn sm ghost" onClick={onClose}>✕</button>
        </div>

        {isEdit && (
          <div className="row items-center gap8 p10 rounded mt12 mb16" style={{ background: 'rgba(59, 130, 246, 0.1)', border: '1px solid rgba(59, 130, 246, 0.3)' }}>
            <Info size={18} style={{ color: '#3b82f6', flexShrink: 0 }} />
            <div className="small muted">
              <b>Lưu ý:</b> Chỉnh sửa thông tin lịch lặp sẽ <b>chỉ áp dụng cho các buổi học được sinh sau này</b>. Các buổi học đã sinh trước đó giữ nguyên.
            </div>
          </div>
        )}

        <form onSubmit={handleSubmit} className="col gap14 mt12">
          <div className="col gap4">
            <label className="small muted" style={{ fontWeight: 600 }}>Tên lớp học *</label>
            <input
              type="text"
              className="input"
              placeholder="VD: Yoga Hatha Buổi Sáng, BodyPump Cardio..."
              value={name}
              onChange={(e) => setName(e.target.value)}
              required
            />
          </div>

          <div className="grid g2 gap12">
            <div className="col gap4">
              <label className="small muted" style={{ fontWeight: 600 }}>Chi nhánh *</label>
              <select
                className="input"
                value={branchId}
                onChange={(e) => setBranchId(e.target.value)}
                required
              >
                <option value="">-- Chọn chi nhánh --</option>
                {branches.map((b) => (
                  <option key={b.id} value={b.id}>{b.name}</option>
                ))}
              </select>
            </div>

            <div className="col gap4">
              <label className="small muted" style={{ fontWeight: 600 }}>Huấn luyện viên phụ trách *</label>
              <select
                className="input"
                value={trainerId}
                onChange={(e) => setTrainerId(e.target.value)}
                required
              >
                <option value="">-- Chọn HLV --</option>
                {trainers.map((t) => (
                  <option key={t.id} value={t.id}>{t.name}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid g2 gap12">
            <div className="col gap4">
              <label className="small muted" style={{ fontWeight: 600 }}>Phòng tập / Studio *</label>
              <input
                type="text"
                className="input"
                placeholder="VD: Phòng Studio 1, Phòng GroupX..."
                value={room}
                onChange={(e) => setRoom(e.target.value)}
                required
              />
            </div>

            <div className="col gap4">
              <label className="small muted" style={{ fontWeight: 600 }}>Sức chứa (học viên) *</label>
              <input
                type="number"
                min={1}
                max={100}
                className="input"
                value={capacity}
                onChange={(e) => setCapacity(Number(e.target.value))}
                required
              />
            </div>
          </div>

          <div className="col gap4">
            <label className="small muted" style={{ fontWeight: 600 }}>Lịch lặp lại vào thứ *</label>
            <select
              className="input"
              value={dayOfWeek}
              onChange={(e) => setDayOfWeek(Number(e.target.value))}
              required
            >
              {WEEKDAYS.map((w) => (
                <option key={w.value} value={w.value}>{w.label}</option>
              ))}
            </select>
          </div>

          <div className="grid g2 gap12">
            <div className="col gap4">
              <label className="small muted" style={{ fontWeight: 600 }}>Giờ bắt đầu *</label>
              <input
                type="time"
                className="input"
                value={startTime}
                onChange={(e) => setStartTime(e.target.value)}
                required
              />
            </div>

            <div className="col gap4">
              <label className="small muted" style={{ fontWeight: 600 }}>Giờ kết thúc *</label>
              <input
                type="time"
                className="input"
                value={endTime}
                onChange={(e) => setEndTime(e.target.value)}
                required
              />
            </div>
          </div>

          <div className="row justify-end gap8 mt16">
            <button type="button" className="btn ghost" onClick={onClose} disabled={loading}>
              Hủy
            </button>
            <button type="submit" className="btn primary" disabled={loading}>
              {loading ? <Loader2 size={16} className="spin" /> : null}
              {isEdit ? 'Lưu thay đổi' : 'Tạo lớp học'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

