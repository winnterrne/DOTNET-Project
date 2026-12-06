import { useCallback, useEffect, useState } from 'react';
import { Settings, BookOpen, Activity, Save, Plus, Edit2, Trash2, RefreshCw } from 'lucide-react';
import { useApp } from '../../../store/AppContext';
import { Badge, ConfirmModal, Empty, Modal, PageHead, Tabs } from '../../../components/ui';
import {
  systemSettingsApi,
  type BackendSystemSetting,
} from '../../../api/systemSettingsApi';
import {
  gymRulesApi,
  type BackendGymRule,
  type UpsertGymRulePayload,
} from '../../../api/gymRulesApi';
import {
  bodyMeasurementsApi,
  type ApiMetricTypeDto,
} from '../../../api/bodyMeasurementsApi';
import { branchesApi, type BranchApiDto } from '../../../api/branchesApi';

const SETTING_META: Record<string, { label: string; desc: string; inputType: 'number' | 'text' }> = {
  CANCEL_DEADLINE_HOURS: {
    label: 'Hạn hủy lịch hợp lệ (giờ)',
    desc: 'Hủy lớp nhóm hoặc lịch PT trước ít nhất N giờ để được hoàn lượt (PDF: 4 giờ).',
    inputType: 'number',
  },
  WAITLIST_CUTOFF_HOURS: {
    label: 'Khóa đôn Waitlist tự động (giờ)',
    desc: 'Ngừng tự động đôn danh sách chờ trước giờ học N giờ để tránh sát giờ (PDF: 8 giờ).',
    inputType: 'number',
  },
  MAX_WAITLIST_SIZE: {
    label: 'Số lượng Waitlist tối đa mỗi lớp',
    desc: 'Số học viên tối đa được xếp hàng chờ khi lớp đầy (mặc định: 10).',
    inputType: 'number',
  },
  AUTO_CHECKOUT_TIME: {
    label: 'Giờ tự động Check-out cuối ngày (HH:mm)',
    desc: 'Thời điểm hệ thống tự đóng phiên check-in quên quét thẻ ra (mặc định: 22:30).',
    inputType: 'text',
  },
  REMINDER_BEFORE_HOURS: {
    label: 'Nhắc lịch trước giờ tập (giờ)',
    desc: 'Hệ thống gửi thông báo nhắc lịch trước buổi tập N giờ (mặc định: 2 giờ).',
    inputType: 'number',
  },
  EXPIRY_REMINDER_DAYS: {
    label: 'Cảnh báo sắp hết hạn gói (ngày)',
    desc: 'Cảnh báo trước N ngày khi gói tập hội viên sắp hết hạn (mặc định: 7 ngày).',
    inputType: 'number',
  },
  LOW_PT_SESSIONS_THRESHOLD: {
    label: 'Ngưỡng cảnh báo sắp hết buổi PT (buổi)',
    desc: 'Thông báo khi số buổi PT còn lại <= N buổi (mặc định: 2 buổi).',
    inputType: 'number',
  },
  PT_CONFIRM_TIMEOUT_HOURS: {
    label: 'Thời hạn HLV xác nhận lịch PT (giờ)',
    desc: 'Tự hủy và hoàn buổi nếu HLV chưa phản hồi trước giờ tập N giờ; đồng thời chặn đặt PT sát giờ dưới N giờ.',
    inputType: 'number',
  },
  PAYMENT_TIMEOUT_MINUTES: {
    label: 'Thời gian hết hạn giao dịch PENDING (phút)',
    desc: 'Tự động chuyển các giao dịch chờ thanh toán quá N phút sang FAILED (mặc định: 15 phút).',
    inputType: 'number',
  },
  CLASS_GENERATE_WEEKS_AHEAD: {
    label: 'Số tuần tự động sinh lịch lớp nhóm',
    desc: 'Job hàng tuần tự động sinh trước buổi học cho N tuần tiếp theo (mặc định: 4 tuần).',
    inputType: 'number',
  },
  CHURN_THRESHOLD_DAYS: {
    label: 'Ngưỡng đánh dấu hội viên rời đi (ngày)',
    desc: 'Quá hạn gói N ngày không gia hạn sẽ được tính vào tỷ lệ rời bỏ (Churn rate, mặc định: 30 ngày).',
    inputType: 'number',
  },
};

export function AdminSettingsScreen() {
  const { toast } = useApp();
  const [tab, setTab] = useState<'params' | 'rules' | 'metrics'>('params');

  // Tab 1: System Settings
  const [settings, setSettings] = useState<BackendSystemSetting[]>([]);
  const [draftValues, setDraftValues] = useState<Record<string, string>>({});
  const [loadingSettings, setLoadingSettings] = useState(true);
  const [savingSettings, setSavingSettings] = useState(false);

  // Tab 2: Gym Rules
  const [rules, setRules] = useState<BackendGymRule[]>([]);
  const [branches, setBranches] = useState<BranchApiDto[]>([]);
  const [ruleModal, setRuleModal] = useState<BackendGymRule | 'new' | null>(null);
  const [deleteRuleTarget, setDeleteRuleTarget] = useState<BackendGymRule | null>(null);
  const [ruleForm, setRuleForm] = useState<UpsertGymRulePayload>({
    title: '',
    content: '',
    category: 'GENERAL',
    branchId: '',
    isActive: true,
  });

  // Tab 3: Metric Types
  const [metrics, setMetrics] = useState<ApiMetricTypeDto[]>([]);
  const [metricModal, setMetricModal] = useState<ApiMetricTypeDto | 'new' | null>(null);
  const [metricForm, setMetricForm] = useState({ code: '', name: '', unit: 'kg', isActive: true });

  const loadAll = useCallback(async () => {
    setLoadingSettings(true);
    try {
      const [st, rl, mt, br] = await Promise.all([
        systemSettingsApi.getSettings().catch(() => [] as BackendSystemSetting[]),
        gymRulesApi.getRules({ includeInactive: true }).catch(() => [] as BackendGymRule[]),
        bodyMeasurementsApi.getMetricTypes(true).catch(() => [] as ApiMetricTypeDto[]),
        branchesApi.getAll().catch(() => [] as BranchApiDto[]),
      ]);
      setSettings(st);
      const map: Record<string, string> = {};
      for (const s of st) map[s.settingKey] = s.settingValue;
      setDraftValues(map);
      setRules(rl);
      setMetrics(mt);
      setBranches(br);
    } finally {
      setLoadingSettings(false);
    }
  }, []);

  useEffect(() => {
    loadAll();
  }, [loadAll]);

  const saveSettings = async () => {
    setSavingSettings(true);
    try {
      const keys = Array.from(new Set([...Object.keys(SETTING_META), ...settings.map((s) => s.settingKey)]));
      const payload = keys
        .filter((k) => draftValues[k] !== undefined && draftValues[k] !== '')
        .map((k) => ({ settingKey: k, settingValue: String(draftValues[k]).trim() }));
      await systemSettingsApi.updateSettings(payload);
      toast('Đã lưu cấu hình tham số hệ thống', 'success');
      await loadAll();
    } catch (e) {
      toast((e as Error).message, 'error');
    } finally {
      setSavingSettings(false);
    }
  };

  const openRuleModal = (r: BackendGymRule | 'new') => {
    if (r === 'new') {
      setRuleForm({ title: '', content: '', category: 'GENERAL', branchId: '', isActive: true });
    } else {
      setRuleForm({
        title: r.title,
        content: r.content,
        category: (r.category || 'GENERAL').toUpperCase(),
        branchId: r.branchId ?? '',
        isActive: r.isActive,
      });
    }
    setRuleModal(r);
  };

  const saveRule = async () => {
    if (!ruleForm.title.trim() || !ruleForm.content.trim()) {
      toast('Vui lòng nhập tiêu đề và nội dung nội quy', 'error');
      return;
    }
    try {
      const payload: UpsertGymRulePayload = {
        ...ruleForm,
        title: ruleForm.title.trim(),
        content: ruleForm.content.trim(),
        branchId: ruleForm.branchId || null,
      };
      if (ruleModal === 'new') {
        await gymRulesApi.createRule(payload);
        toast('Đã thêm nội quy mới', 'success');
      } else if (ruleModal) {
        await gymRulesApi.updateRule(ruleModal.id, payload);
        toast('Đã cập nhật nội quy', 'success');
      }
      setRuleModal(null);
      await loadAll();
    } catch (e) {
      toast((e as Error).message, 'error');
    }
  };

  const confirmDeleteRule = async () => {
    if (!deleteRuleTarget) return;
    const target = deleteRuleTarget;
    setDeleteRuleTarget(null);
    try {
      await gymRulesApi.deleteRule(target.id);
      toast('Đã xóa nội quy', 'success');
      await loadAll();
    } catch (e) {
      toast((e as Error).message, 'error');
    }
  };

  const openMetricModal = (m: ApiMetricTypeDto | 'new') => {
    if (m === 'new') {
      setMetricForm({ code: '', name: '', unit: 'kg', isActive: true });
    } else {
      setMetricForm({ code: m.code, name: m.name, unit: m.unit, isActive: m.isActive });
    }
    setMetricModal(m);
  };

  const saveMetric = async () => {
    if (!metricForm.code.trim() || !metricForm.name.trim()) {
      toast('Vui lòng nhập mã và tên chỉ số', 'error');
      return;
    }
    try {
      if (metricModal === 'new') {
        await bodyMeasurementsApi.createMetricType(metricForm);
        toast('Đã thêm chỉ số đo mới', 'success');
      } else if (metricModal) {
        await bodyMeasurementsApi.updateMetricType(metricModal.id, metricForm);
        toast('Đã cập nhật chỉ số đo', 'success');
      }
      setMetricModal(null);
      await loadAll();
    } catch (e) {
      toast((e as Error).message, 'error');
    }
  };

  const orderedKeys = Array.from(new Set([...Object.keys(SETTING_META), ...settings.map((s) => s.settingKey)]));

  return (
    <>
      <PageHead
        title="Cấu hình Hệ thống & Nội quy"
        actions={
          <button className="btn sm" onClick={loadAll} disabled={loadingSettings}>
            <RefreshCw size={14} className={loadingSettings ? 'spin' : ''} /> Làm mới
          </button>
        }
      />

      <Tabs
        value={tab}
        onChange={setTab}
        tabs={[
          { id: 'params', label: <><Settings size={15} /> Tham số hệ thống</> },
          { id: 'rules', label: <><BookOpen size={15} /> Nội quy phòng tập</> },
          { id: 'metrics', label: <><Activity size={15} /> Chỉ số cơ thể</> },
        ]}
      />

      {tab === 'params' && (
        <div className="card">
          <div className="card-head">
            <div>
              <h2>Tham số quy tắc nghiệp vụ</h2>
              <div className="small muted">Áp dụng trực tiếp cho đặt/hủy lịch, Waitlist T-8h, Auto Check-out và nhắc nhở tự động.</div>
            </div>
            <button className="btn primary" onClick={saveSettings} disabled={savingSettings} id="save-settings">
              <Save size={16} /> {savingSettings ? 'Đang lưu...' : 'Lưu cấu hình'}
            </button>
          </div>
          <div className="grid g2" style={{ gap: 16 }}>
            {orderedKeys.map((key) => {
              const meta = SETTING_META[key];
              const existing = settings.find((s) => s.settingKey === key);
              const val = draftValues[key] ?? existing?.settingValue ?? '';
              return (
                <div className="field" key={key} style={{ padding: 12, borderRadius: 10, background: 'rgba(255,255,255,0.03)', border: '1px solid var(--border)' }}>
                  <label className="bold">{meta?.label ?? key}</label>
                  <input
                    className="input mt4"
                    type={meta?.inputType ?? 'text'}
                    value={val}
                    onChange={(e) => setDraftValues((prev) => ({ ...prev, [key]: e.target.value }))}
                    id={`setting-${key}`}
                  />
                  <span className="small dim mt4">{meta?.desc || existing?.description || key}</span>
                </div>
              );
            })}
          </div>
        </div>
      )}

      {tab === 'rules' && (
        <div className="card">
          <div className="card-head">
            <div>
              <h2>Danh sách Nội quy phòng tập</h2>
              <div className="small muted">Đồng bộ trực tiếp với trang Nội quy của Hội viên và Huấn luyện viên.</div>
            </div>
            <button className="btn primary sm" onClick={() => openRuleModal('new')} id="btn-add-rule">
              <Plus size={15} /> Thêm nội quy
            </button>
          </div>
          {rules.length === 0 ? (
            <Empty text="Chưa có nội quy tùy chỉnh nào trong cơ sở dữ liệu" />
          ) : (
            <div className="col" style={{ gap: 10 }}>
              {rules.map((r) => (
                <div className="list-item" key={r.id}>
                  <div className="grow">
                    <div className="row wrap" style={{ gap: 8 }}>
                      <b>{r.title}</b>
                      <Badge color="purple" plain>{r.category}</Badge>
                      <Badge color={r.isActive ? 'green' : 'gray'}>{r.isActive ? 'Đang hiển thị' : 'Tạm ẩn'}</Badge>
                      {r.branchName && <Badge color="blue" plain>{r.branchName}</Badge>}
                    </div>
                    <div className="small muted mt4">{r.content}</div>
                  </div>
                  <div className="row" style={{ gap: 6 }}>
                    <button className="btn sm ghost" onClick={() => openRuleModal(r)}>
                      <Edit2 size={14} /> Sửa
                    </button>
                    <button className="btn sm ghost" style={{ color: 'var(--red)' }} onClick={() => setDeleteRuleTarget(r)}>
                      <Trash2 size={14} />
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {tab === 'metrics' && (
        <div className="card">
          <div className="card-head">
            <div>
              <h2>Danh mục Chỉ số đo InBody</h2>
              <div className="small muted">Quản lý các đơn vị và mã chỉ số đo lường tiến độ cơ thể hội viên.</div>
            </div>
            <button className="btn primary sm" onClick={() => openMetricModal('new')} id="btn-add-metric-type">
              <Plus size={15} /> Thêm chỉ số
            </button>
          </div>
          {metrics.length === 0 ? (
            <Empty text="Chưa có chỉ số đo nào" />
          ) : (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr><th>Mã</th><th>Tên chỉ số</th><th>Đơn vị</th><th>Trạng thái</th><th style={{ textAlign: 'right' }}>Thao tác</th></tr>
                </thead>
                <tbody>
                  {metrics.map((m) => (
                    <tr key={m.id}>
                      <td style={{ fontFamily: 'monospace' }}>{m.code}</td>
                      <td><b>{m.name}</b></td>
                      <td>{m.unit}</td>
                      <td><Badge color={m.isActive ? 'green' : 'gray'}>{m.isActive ? 'Hoạt động' : 'Tạm ẩn'}</Badge></td>
                      <td style={{ textAlign: 'right' }}>
                        <button className="btn sm ghost" onClick={() => openMetricModal(m)}>
                          <Edit2 size={14} /> Sửa
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {ruleModal && (
        <Modal
          title={ruleModal === 'new' ? 'Thêm nội quy phòng tập' : 'Cập nhật nội quy'}
          onClose={() => setRuleModal(null)}
          footer={
            <>
              <button className="btn" onClick={() => setRuleModal(null)}>Hủy</button>
              <button className="btn primary" onClick={saveRule}>Lưu nội quy</button>
            </>
          }
        >
          <div className="form-grid">
            <div className="field full">
              <label>Tiêu đề *</label>
              <input className="input" value={ruleForm.title} onChange={(e) => setRuleForm({ ...ruleForm, title: e.target.value })} />
            </div>
            <div className="field">
              <label>Danh mục</label>
              <select className="input" value={ruleForm.category || 'GENERAL'} onChange={(e) => setRuleForm({ ...ruleForm, category: e.target.value })}>
                <option value="GENERAL">Quy định chung</option>
                <option value="ATTIRE">Trang phục & Giày tập</option>
                <option value="CHECKIN">Thẻ & Check-in</option>
                <option value="BOOKING">Đặt & Hủy lịch</option>
                <option value="TRAINER">Quy tắc PT / HLV</option>
                <option value="SAFETY">An toàn & Thiết bị</option>
                <option value="FREEZE">Bảo lưu gói</option>
                <option value="ETIQUETTE">Văn hóa ứng xử</option>
              </select>
            </div>
            <div className="field">
              <label>Chi nhánh áp dụng</label>
              <select className="input" value={ruleForm.branchId || ''} onChange={(e) => setRuleForm({ ...ruleForm, branchId: e.target.value })}>
                <option value="">Toàn hệ thống</option>
                {branches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
              </select>
            </div>
            <div className="field full">
              <label>Nội dung chi tiết *</label>
              <textarea className="input" rows={4} value={ruleForm.content} onChange={(e) => setRuleForm({ ...ruleForm, content: e.target.value })} />
            </div>
            <div className="field full">
              <label className="check">
                <input type="checkbox" checked={ruleForm.isActive ?? true} onChange={(e) => setRuleForm({ ...ruleForm, isActive: e.target.checked })} />
                Đang hiển thị cho Hội viên
              </label>
            </div>
          </div>
        </Modal>
      )}

      {deleteRuleTarget && (
        <ConfirmModal
          title="Xóa nội quy"
          message={`Xác nhận xóa nội quy "${deleteRuleTarget.title}"?`}
          confirmText="Xóa"
          danger
          onClose={() => setDeleteRuleTarget(null)}
          onConfirm={confirmDeleteRule}
        />
      )}

      {metricModal && (
        <Modal
          title={metricModal === 'new' ? 'Thêm chỉ số đo cơ thể' : 'Chỉnh sửa chỉ số đo'}
          onClose={() => setMetricModal(null)}
          footer={
            <>
              <button className="btn" onClick={() => setMetricModal(null)}>Hủy</button>
              <button className="btn primary" onClick={saveMetric}>Lưu chỉ số</button>
            </>
          }
        >
          <div className="form-grid">
            <div className="field">
              <label>Mã chỉ số *</label>
              <input className="input" value={metricForm.code} disabled={metricModal !== 'new'} onChange={(e) => setMetricForm({ ...metricForm, code: e.target.value })} placeholder="WEIGHT, BODY_FAT..." />
            </div>
            <div className="field">
              <label>Đơn vị *</label>
              <input className="input" value={metricForm.unit} onChange={(e) => setMetricForm({ ...metricForm, unit: e.target.value })} placeholder="kg, %, cm..." />
            </div>
            <div className="field full">
              <label>Tên hiển thị *</label>
              <input className="input" value={metricForm.name} onChange={(e) => setMetricForm({ ...metricForm, name: e.target.value })} placeholder="Cân nặng, Tỷ lệ mỡ..." />
            </div>
            <div className="field full">
              <label className="check">
                <input type="checkbox" checked={metricForm.isActive} onChange={(e) => setMetricForm({ ...metricForm, isActive: e.target.checked })} />
                Đang hoạt động
              </label>
            </div>
          </div>
        </Modal>
      )}
    </>
  );
}

export default AdminSettingsScreen;
