import { useCallback, useEffect, useState } from 'react';
import {
  Sparkles, Flame, Droplets, Copy, Check, AlertTriangle,
  History, Activity, Utensils, RefreshCw,
} from 'lucide-react';
import {
  nutritionApi,
  type ApiNutritionContextDto,
  type ApiNutritionPlanDto,
} from '../../api/nutritionApi';
import { getAuthToken, isApiNetworkError } from '../../api/apiClient';
import { Badge, Empty, PageHead, StatCard } from '../../components/ui';
import { fmtDateTime } from '../../utils';

const GOAL_OPTIONS = [
  { id: 'FAT_LOSS', label: 'Giảm mỡ & Siết cơ' },
  { id: 'MUSCLE_GAIN', label: 'Tăng cơ nạc' },
  { id: 'MAINTAIN', label: 'Duy trì vóc dáng' },
  { id: 'ENDURANCE', label: 'Tăng sức bền' },
];

const ACTIVITY_OPTIONS = [
  { id: 'SEDENTARY', label: 'Ít vận động (văn phòng)' },
  { id: 'LIGHT', label: 'Nhẹ (1–2 buổi/tuần)' },
  { id: 'MODERATE', label: 'Vừa (3–4 buổi/tuần)' },
  { id: 'ACTIVE', label: 'Nhiều (5–6 buổi/tuần)' },
  { id: 'VERY_ACTIVE', label: 'Cường độ cao mỗi ngày' },
];

const GENDER_LABELS: Record<string, string> = {
  male: 'Nam',
  nam: 'Nam',
  m: 'Nam',
  female: 'Nữ',
  nu: 'Nữ',
  nữ: 'Nữ',
  f: 'Nữ',
  other: 'Khác',
};

function formatGenderVi(g?: string | null): string {
  if (!g || !g.trim()) return 'Chưa rõ';
  return GENDER_LABELS[g.trim().toLowerCase()] ?? g;
}

const DIET_STYLE_OPTIONS = [
  { id: 'EAT_CLEAN', label: 'Eat Clean' },
  { id: 'HIGH_PROTEIN', label: 'High Protein' },
  { id: 'LOW_CARB', label: 'Low Carb' },
  { id: 'VEGETARIAN', label: 'Ăn chay' },
];

export function MemberNutritionAI() {
  const [context, setContext] = useState<ApiNutritionContextDto | null>(null);
  const [plans, setPlans] = useState<ApiNutritionPlanDto[]>([]);
  const [selectedPlan, setSelectedPlan] = useState<ApiNutritionPlanDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [generating, setGenerating] = useState(false);
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState('');

  const [goal, setGoal] = useState('FAT_LOSS');
  const [activityLevel, setActivityLevel] = useState('MODERATE');
  const [dietStyle, setDietStyle] = useState('EAT_CLEAN');
  const [dietaryNotes, setDietaryNotes] = useState('');

  const loadData = useCallback(async () => {
    if (!getAuthToken()) {
      setLoading(false);
      return;
    }
    setLoading(true);
    setError('');
    try {
      const [ctx, history] = await Promise.all([
        nutritionApi.getContext(),
        nutritionApi.getMyPlans(),
      ]);
      setContext(ctx);
      setPlans(history);
      if (history.length > 0) {
        setSelectedPlan((prev) => prev ?? history[0]);
      }
    } catch (err) {
      if (!isApiNetworkError(err)) {
        setError(err instanceof Error ? err.message : 'Không thể tải dữ liệu dinh dưỡng AI.');
      }
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadData();
    const onChanged = () => {
      void loadData();
    };
    window.addEventListener('dfgym:measurements-changed', onChanged);
    window.addEventListener('focus', onChanged);
    return () => {
      window.removeEventListener('dfgym:measurements-changed', onChanged);
      window.removeEventListener('focus', onChanged);
    };
  }, [loadData]);

  const handleGenerate = async () => {
    setError('');
    setGenerating(true);
    try {
      const created = await nutritionApi.generate({
        goal,
        activityLevel,
        dietStyle,
        dietaryNotes: dietaryNotes.trim() || undefined,
      });
      setPlans((prev) => [created, ...prev]);
      setSelectedPlan(created);
      const latestCtx = await nutritionApi.getContext().catch(() => null);
      if (latestCtx) setContext(latestCtx);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Không thể tạo thực đơn AI.');
    } finally {
      setGenerating(false);
    }
  };

  const handleCopy = async () => {
    if (!selectedPlan) return;
    const lines = [
      `THỰC ĐƠN DINH DƯỠNG (${GOAL_OPTIONS.find((x) => x.id === selectedPlan.goal)?.label ?? selectedPlan.goal})`,
      `Calo mục tiêu: ${selectedPlan.dailyCalories} kcal | P: ${selectedPlan.proteinG}g · C: ${selectedPlan.carbG}g · F: ${selectedPlan.fatG}g | Nước: ${selectedPlan.waterLiters}L`,
      '',
      ...selectedPlan.meals.map((m) => `- ${m.timeSlot} (${m.mealName}): ${m.dishes} [${m.calories} kcal · ${m.macros}]`),
      '',
      `Lời khuyên: ${selectedPlan.advice}`,
    ];
    await navigator.clipboard.writeText(lines.join('\n'));
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <>
      <PageHead
        title="AI Gợi ý Dinh dưỡng & Thực đơn"
        actions={
          <button className="btn ghost sm" onClick={loadData} disabled={loading}>
            <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
          </button>
        }
      />

      {error && (
        <div className="card mb16" style={{ borderColor: '#ff4d6d', color: '#ff8aa0' }}>
          <div className="row"><AlertTriangle size={16} /> <span>{error}</span></div>
        </div>
      )}

      <div className="grid g3 mb16">
        <div className="card">
          <div className="card-head">
            <h3><Activity size={16} /> Chỉ số từ mốc đo gần nhất</h3>
            {context?.hasMeasurement ? <Badge color="green">Đã đồng bộ</Badge> : <Badge color="amber">Chưa có mốc đo</Badge>}
          </div>
          {!context?.hasMeasurement ? (
            <Empty text="Bạn cần có ít nhất 1 mốc đo chỉ số cơ thể (InBody) ở mục Tiến độ & chỉ số." />
          ) : (
            <div className="col small">
              <div className="row between"><span className="muted">Cân nặng</span><b>{context.weightKg ?? '—'} kg</b></div>
              <div className="row between"><span className="muted">Chiều cao</span><b>{context.heightCm ?? '—'} cm</b></div>
              <div className="row between"><span className="muted">BMI / % Mỡ</span><b>{context.bmi ?? '—'} / {context.bodyFatPercent ?? '—'}%</b></div>
              <div className="row between"><span className="muted">Cơ nạc</span><b>{context.muscleMassKg ?? '—'} kg</b></div>
              <div className="row between"><span className="muted">Tuổi / Giới tính</span><b>{context.age} · {formatGenderVi(context.gender)}</b></div>
              {context.measuredAt && <div className="dim mt8">Đo lúc: {fmtDateTime(context.measuredAt)}</div>}
            </div>
          )}
        </div>

        <div className="card span2">
          <div className="card-head">
            <h3><Sparkles size={16} /> Thiết lập mục tiêu dinh dưỡng</h3>
          </div>
          <div className="form-grid">
            <div className="field">
              <label>Mục tiêu thể hình</label>
              <select className="input" value={goal} onChange={(e) => setGoal(e.target.value)}>
                {GOAL_OPTIONS.map((g) => <option key={g.id} value={g.id}>{g.label}</option>)}
              </select>
            </div>
            <div className="field">
              <label>Mức độ vận động</label>
              <select className="input" value={activityLevel} onChange={(e) => setActivityLevel(e.target.value)}>
                {ACTIVITY_OPTIONS.map((a) => <option key={a.id} value={a.id}>{a.label}</option>)}
              </select>
            </div>
            <div className="field full">
              <label>Phong cách ăn uống</label>
              <div className="chips">
                {DIET_STYLE_OPTIONS.map((s) => (
                  <button
                    key={s.id}
                    type="button"
                    className={`chip ${dietStyle === s.id ? 'on' : ''}`}
                    onClick={() => setDietStyle(s.id)}
                  >
                    {s.label}
                  </button>
                ))}
              </div>
            </div>
            <div className="field full">
              <label>Ghi chú cá nhân / thực phẩm dị ứng</label>
              <input
                className="input"
                placeholder="Ví dụ: Dị ứng hải sản, không uống sữa tươi..."
                value={dietaryNotes}
                onChange={(e) => setDietaryNotes(e.target.value)}
              />
            </div>
          </div>
          <div className="row mt16" style={{ justifyContent: 'flex-end' }}>
            <button
              className="btn primary"
              onClick={handleGenerate}
              disabled={generating || !context?.hasMeasurement}
            >
              <Sparkles size={16} /> {generating ? 'Đang tạo thực đơn AI...' : 'Tạo thực đơn 5 bữa'}
            </button>
          </div>
        </div>
      </div>

      {selectedPlan && (
        <>
          <div className="grid g4 mb16">
            <StatCard icon={<Flame size={20} />} label="Calo mục tiêu / ngày" value={`${selectedPlan.dailyCalories} kcal`} color="#ff7a45" sub={`BMR ${selectedPlan.bmr} · TDEE ${selectedPlan.tdee}`} />
            <StatCard icon={<Utensils size={20} />} label="Protein (Đạm)" value={`${selectedPlan.proteinG} g`} color="#7c5cff" />
            <StatCard icon={<Utensils size={20} />} label="Carbs / Fats" value={`${selectedPlan.carbG}g / ${selectedPlan.fatG}g`} color="#2ed47a" />
            <StatCard icon={<Droplets size={20} />} label="Nước uống khuyến nghị" value={`${selectedPlan.waterLiters} L`} color="#3fa9ff" />
          </div>

          <div className="card mb16">
            <div className="card-head">
              <div>
                <h3>Thực đơn 5 bữa trong ngày</h3>
                <div className="small muted mt4">
                  <Badge color={selectedPlan.usedAi ? 'purple' : 'blue'} plain>
                    {selectedPlan.usedAi ? 'Gemini AI' : 'Gợi ý chuẩn Mifflin-St Jeor'}
                  </Badge>{' '}
                  · Tạo lúc {fmtDateTime(selectedPlan.createdAt)}
                </div>
              </div>
              <button className="btn sm" onClick={handleCopy}>
                {copied ? <Check size={14} /> : <Copy size={14} />} {copied ? 'Đã sao chép' : 'Sao chép nhanh'}
              </button>
            </div>
            <div className="col">
              {selectedPlan.meals.map((m, idx) => (
                <div className="list-item" key={idx}>
                  <Badge color="purple" plain>{m.timeSlot}</Badge>
                  <div className="grow">
                    <b>{m.mealName}</b>
                    <div className="small muted">{m.dishes}</div>
                  </div>
                  <div style={{ textAlign: 'right' }}>
                    <b>{m.calories} kcal</b>
                    <div className="small dim">{m.macros}</div>
                  </div>
                </div>
              ))}
            </div>
            <div className="divider" />
            <p className="small muted"><b>Lời khuyên dinh dưỡng:</b> {selectedPlan.advice}</p>
            <div className="small dim mt8" style={{ color: '#ffc857' }}>
              <AlertTriangle size={13} style={{ display: 'inline', marginRight: 6 }} />
              {selectedPlan.disclaimer}
            </div>
          </div>
        </>
      )}

      <div className="card">
        <div className="card-head">
          <h3><History size={16} /> Lịch sử thực đơn đã lưu ({plans.length})</h3>
        </div>
        {plans.length === 0 ? (
          <Empty text="Chưa có thực đơn dinh dưỡng nào được lưu." />
        ) : (
          <div className="col" style={{ maxHeight: 300, overflowY: 'auto', paddingRight: 4 }}>
            {plans.map((p) => (
              <div
                key={p.id}
                className="list-item"
                style={{ cursor: 'pointer', borderColor: selectedPlan?.id === p.id ? 'var(--primary)' : undefined }}
                onClick={() => setSelectedPlan(p)}
              >
                <div className="grow">
                  <b>{GOAL_OPTIONS.find((g) => g.id === p.goal)?.label ?? p.goal} · {DIET_STYLE_OPTIONS.find((s) => s.id === p.dietStyle)?.label ?? p.dietStyle}</b>
                  <div className="small muted">
                    {p.dailyCalories} kcal (P {p.proteinG}g / C {p.carbG}g / F {p.fatG}g) · {fmtDateTime(p.createdAt)}
                  </div>
                </div>
                <Badge color={selectedPlan?.id === p.id ? 'purple' : 'gray'}>
                  {selectedPlan?.id === p.id ? 'Đang xem' : 'Xem lại'}
                </Badge>
              </div>
            ))}
          </div>
        )}
      </div>
    </>
  );
}
