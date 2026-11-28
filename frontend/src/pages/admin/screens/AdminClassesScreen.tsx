import { useState, useEffect, useCallback, useMemo } from 'react';
import { Plus, Calendar, List, RefreshCw, Sparkles, Filter } from 'lucide-react';
import { useApp } from '../../../store/AppContext';
import { PageHead } from '../../../components/ui';
import {
  classService,
  type ClassDto,
  type SessionDto,
} from '../../../api/class.service';
import {
  ClassCalendar,
  ClassList,
  CreateClassForm,
  SessionEditModal,
} from '../../../components/classes';

export function AdminClassesScreen() {
  const { db, toast } = useApp();

  // Tab view: Calendar vs List
  const [activeTab, setActiveTab] = useState<'calendar' | 'list'>('calendar');

  // Dữ liệu từ API
  const [classes, setClasses] = useState<ClassDto[]>([]);
  const [sessions, setSessions] = useState<SessionDto[]>([]);
  const [loading, setLoading] = useState(true);

  // Bộ lọc
  const [selectedBranchId, setSelectedBranchId] = useState<string>('');
  const [selectedTrainerId, setSelectedTrainerId] = useState<string>('');

  // Modals state
  const [editingClass, setEditingClass] = useState<ClassDto | 'new' | null>(null);
  const [editingSession, setEditingSession] = useState<SessionDto | null>(null);

  // Danh sách chi nhánh & HLV từ DB
  const branches = useMemo(() => {
    return db.branches.map((b) => ({ id: b.id, name: b.name }));
  }, [db.branches]);

  const trainers = useMemo(() => {
    return db.users
      .filter((u) => u.role === 'trainer' && !u.locked)
      .map((u) => ({ id: u.id, name: u.fullName }));
  }, [db.users]);

  // Load danh sách lớp và buổi học từ API
  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [fetchedClasses, fetchedSessions] = await Promise.all([
        classService.getAllClasses(selectedBranchId || undefined),
        classService.getAllSessions({
          branchId: selectedBranchId || undefined,
          trainerId: selectedTrainerId || undefined,
        }),
      ]);

      setClasses(fetchedClasses);
      setSessions(fetchedSessions);
    } catch {
      // Fallback về mock data nếu backend chưa chạy hoặc lỗi kết nối
      const mockClasses: ClassDto[] = db.classes.map((c) => {
        const br = db.branches.find((b) => b.id === c.branchId);
        const tr = db.users.find((u) => u.id === c.trainerId);
        return {
          id: c.id,
          branchId: c.branchId,
          branchName: br?.name || '',
          trainerId: c.trainerId,
          trainerName: tr?.fullName || '',
          name: c.name,
          room: c.room,
          capacity: c.capacity,
          dayOfWeek: c.daysOfWeek?.[0] ?? 1,
          startTime: `${c.startTime}:00`,
          endTime: '08:30:00',
          totalSessionsCount: db.sessions.filter((s) => s.classId === c.id).length,
        };
      });

      const mockSessions: SessionDto[] = db.sessions.map((s) => {
        const cl = db.classes.find((c) => c.id === s.classId);
        const br = db.branches.find((b) => b.id === cl?.branchId);
        const tr = db.users.find((u) => u.id === s.trainerId);
        const bookingsCount = db.classBookings.filter((b) => b.sessionId === s.id && b.status === 'booked').length;
        const waitCount = db.classBookings.filter((b) => b.sessionId === s.id && b.status === 'waitlist').length;

        return {
          id: s.id,
          classId: s.classId,
          className: cl?.name || 'Lớp học',
          branchId: cl?.branchId || '',
          branchName: br?.name || '',
          room: s.room || cl?.room || '',
          trainerId: s.trainerId,
          trainerName: tr?.fullName || '',
          sessionDate: s.date || s.startAt.slice(0, 10),
          startAt: s.startAt,
          endAt: s.endAt,
          status: s.status === 'cancelled' ? 'CANCELLED' : s.status === 'completed' ? 'COMPLETED' : 'SCHEDULED',
          capacity: cl?.capacity || 20,
          bookedCount: bookingsCount,
          waitlistCount: waitCount,
        };
      });

      setClasses(mockClasses);
      setSessions(mockSessions);
    } finally {
      setLoading(false);
    }
  }, [db, selectedBranchId, selectedTrainerId]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  // Sinh lịch cho toàn bộ lớp học đang mở
  const [generatingAll, setGeneratingAll] = useState(false);
  const handleGenerateAll = async () => {
    if (!classes.length) {
      toast('Không có lớp học nào để sinh lịch.', 'warning');
      return;
    }
    setGeneratingAll(true);
    let totalGenerated = 0;
    try {
      for (const c of classes) {
        try {
          const res = await classService.generateSessions(c.id);
          totalGenerated += res.generatedCount;
        } catch {
          // Bỏ qua nếu có lỗi ở 1 lớp cụ thể
        }
      }
      toast(`Đã sinh thành công tổng cộng ${totalGenerated} buổi học mới theo chu kỳ!`, 'success');
      loadData();
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Lỗi khi sinh lịch';
      toast(msg, 'error');
    } finally {
      setGeneratingAll(false);
    }
  };

  return (
    <>
      <PageHead
        title="Quản lý Lớp học & Lịch tập (Group Classes)"
        desc="Theo dõi lịch tập trực quan qua FullCalendar (Tuần/Tháng), phân công HLV, phòng tập, sinh lịch tự động và xử lý đổi giờ / hủy buổi hoàn lượt."
        actions={
          <div className="row gap8">
            <button
              className="btn secondary sm"
              onClick={handleGenerateAll}
              disabled={generatingAll}
              title="Sinh tiếp các buổi học theo cấu hình CLASS_GENERATE_WEEKS_AHEAD cho tất cả các lớp"
            >
              <Sparkles size={16} /> {generatingAll ? 'Đang sinh lịch...' : 'Sinh tiếp lịch toàn bộ lớp'}
            </button>
            <button
              className="btn primary sm"
              onClick={() => setEditingClass('new')}
              id="btn-add-class"
            >
              <Plus size={16} /> Tạo lớp học mới
            </button>
          </div>
        }
      />

      {/* Switch Tab & Toolbar */}
      <div className="row justify-between items-center mt20 mb16 flex-wrap gap12">
        <div className="row gap6 p4 rounded" style={{ background: 'var(--surface-2)', border: '1px solid var(--border)' }}>
          <button
            type="button"
            className={`btn sm ${activeTab === 'calendar' ? 'primary' : 'ghost'}`}
            onClick={() => setActiveTab('calendar')}
          >
            <Calendar size={15} /> Lịch Buổi Học (FullCalendar)
          </button>
          <button
            type="button"
            className={`btn sm ${activeTab === 'list' ? 'primary' : 'ghost'}`}
            onClick={() => setActiveTab('list')}
          >
            <List size={15} /> Danh mục Lớp học ({classes.length})
          </button>
        </div>

        <button
          className="btn sm ghost"
          onClick={loadData}
          disabled={loading}
          title="Tải lại dữ liệu"
        >
          <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
        </button>
      </div>

      {/* Nội dung Tab */}
      {activeTab === 'calendar' ? (
        <ClassCalendar
          sessions={sessions}
          branches={branches}
          trainers={trainers}
          selectedBranchId={selectedBranchId}
          onBranchChange={setSelectedBranchId}
          selectedTrainerId={selectedTrainerId}
          onTrainerChange={setSelectedTrainerId}
          isAdmin={true}
          onSelectSession={(session) => setEditingSession(session)}
        />
      ) : (
        <ClassList
          classes={classes}
          branches={branches}
          selectedBranchId={selectedBranchId}
          onBranchChange={setSelectedBranchId}
          onEdit={(c) => setEditingClass(c)}
          onSessionsGenerated={loadData}
        />
      )}

      {/* Modal Tạo/Sửa lớp học */}
      {editingClass && (
        <CreateClassForm
          initialData={editingClass === 'new' ? null : editingClass}
          branches={branches}
          trainers={trainers}
          onClose={() => setEditingClass(null)}
          onSuccess={() => {
            loadData();
            setEditingClass(null);
          }}
        />
      )}

      {/* Modal Điều chỉnh / Hủy buổi học */}
      {editingSession && (
        <SessionEditModal
          session={editingSession}
          trainers={trainers}
          onClose={() => setEditingSession(null)}
          onSuccess={() => {
            loadData();
            setEditingSession(null);
          }}
        />
      )}
    </>
  );
}
