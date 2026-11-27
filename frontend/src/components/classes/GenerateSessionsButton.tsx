import { useState } from 'react';
import { CalendarPlus, Loader2, AlertCircle } from 'lucide-react';
import { classService, type GenerateSessionsResultDto } from '../../api/class.service';
import { useApp } from '../../store/AppContext';

interface GenerateSessionsButtonProps {
  classId: string;
  classNameTitle?: string;
  onSuccess?: (result: GenerateSessionsResultDto) => void;
  classNameBtn?: string;
  compact?: boolean;
}

export function GenerateSessionsButton({
  classId,
  classNameTitle,
  onSuccess,
  classNameBtn,
  compact = false,
}: GenerateSessionsButtonProps) {
  const { toast } = useApp();
  const [loading, setLoading] = useState(false);
  const [resultModal, setResultModal] = useState<GenerateSessionsResultDto | null>(null);

  const handleGenerate = async (e: React.MouseEvent) => {
    e.stopPropagation();
    setLoading(true);
    try {
      const res = await classService.generateSessions(classId);
      setResultModal(res);
      toast(
        `Đã sinh thành công ${res.generatedCount} buổi học${classNameTitle ? ` cho lớp "${classNameTitle}"` : ''}!`,
        'success'
      );
      if (onSuccess) {
        onSuccess(res);
      }
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi sinh lịch học';
      toast(msg, 'error');
    } finally {
      setLoading(false);
    }
  };

  return (
    <>
      <button
        type="button"
        className={classNameBtn || `btn sm ${compact ? 'ghost' : 'secondary'}`}
        onClick={handleGenerate}
        disabled={loading}
        title="Sinh các buổi học theo lịch lặp cho các tuần tiếp theo"
      >
        {loading ? <Loader2 size={14} className="spin" /> : <CalendarPlus size={14} />}
        {!compact && (loading ? 'Đang sinh lịch...' : 'Sinh tiếp lịch')}
      </button>

      {resultModal && (
        <div className="modal-backdrop" onClick={() => setResultModal(null)}>
          <div className="modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 520 }}>
            <div className="card-head">
              <h2>Kết quả sinh buổi học tự động</h2>
              <button className="btn sm ghost" onClick={() => setResultModal(null)}>✕</button>
            </div>

            <div className="col gap12 mt16">
              <div className="row items-center gap10 p12 rounded" style={{ background: 'rgba(16, 185, 129, 0.1)', border: '1px solid rgba(16, 185, 129, 0.3)' }}>
                <CalendarPlus size={24} style={{ color: 'var(--success, #10b981)' }} />
                <div>
                  <div style={{ fontWeight: 600 }}>Đã tạo mới {resultModal.generatedCount} buổi học</div>
                  <div className="small muted">
                    Lịch học đã được sinh đến ngày: {new Date(resultModal.generatedUpTo).toLocaleDateString('vi-VN')}
                  </div>
                </div>
              </div>

              {resultModal.conflictsSkipped.length > 0 && (
                <div className="col gap8 p12 rounded" style={{ background: 'rgba(239, 68, 68, 0.08)', border: '1px solid rgba(239, 68, 68, 0.25)' }}>
                  <div className="row items-center gap6 text-danger" style={{ fontWeight: 600, color: '#ef4444' }}>
                    <AlertCircle size={16} /> Bỏ qua {resultModal.conflictsSkipped.length} buổi do trùng lịch:
                  </div>
                  <ul className="small muted" style={{ paddingLeft: 20, margin: 0 }}>
                    {resultModal.conflictsSkipped.map((c, i) => (
                      <li key={i}>{c}</li>
                    ))}
                  </ul>
                </div>
              )}
            </div>

            <div className="row justify-end mt20">
              <button className="btn primary" onClick={() => setResultModal(null)}>Đóng</button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}

