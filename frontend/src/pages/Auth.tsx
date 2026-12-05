import { useEffect, useState } from 'react';
import { Link, useNavigate, Navigate } from 'react-router-dom';
import { Mail, Lock, User as UserIcon, Phone, Zap, ArrowRight, ScanLine, Dumbbell, CalendarCheck, TrendingUp } from 'lucide-react';
import { useApp, mapApiUserToAppUser } from '../store/AppContext';
import { homeOf } from '../components/Layout';
import { Badge } from '../components/ui';
import { authService } from '../api/auth.service';
import { branchesApi } from '../api/branchesApi';
import { isApiNetworkError } from '../api/apiClient';
import hero from '../assets/gym-hero.jpg';

function Hero() {
  return (
    <div className="auth-hero" style={{ backgroundImage: `url(${hero})` }}>
      <div className="brand" style={{ padding: 0 }}>
        <div className="brand-logo"><Zap size={22} color="#fff" fill="#fff" /></div>
        <div className="brand-name" style={{ fontSize: 22 }}>DFGym<span className="grad-text">Center</span></div>
      </div>
      <div>
        <Badge color="pink">Chuỗi phòng gym đa chi nhánh</Badge>
        <h1 style={{ fontSize: 44, lineHeight: 1.1, marginTop: 16, maxWidth: 520 }}>
          Tập luyện thông minh,<br /><span className="grad-text">bứt phá mỗi ngày.</span>
        </h1>
        <p className="muted" style={{ maxWidth: 460, marginTop: 14, fontSize: 15 }}>
          Đặt lớp nhóm, hẹn PT 1-kèm-1, check-in bằng QR và theo dõi tiến độ cơ thể — tất cả trong một nền tảng.
        </p>
        <div className="row wrap mt24" style={{ gap: 26 }}>
          {[
            [<CalendarCheck size={18} />, 'Lớp nhóm & waitlist'],
            [<Dumbbell size={18} />, 'PT 1-kèm-1'],
            [<TrendingUp size={18} />, 'Biểu đồ tiến độ'],
          ].map(([i, t], k) => (
            <div key={k} className="row small" style={{ gap: 8 }}><span style={{ color: '#ff8fb0' }}>{i}</span>{t}</div>
          ))}
        </div>
      </div>
    </div>
  );
}

export function Login() {
  const { user, login, toast } = useApp();
  const nav = useNavigate();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);

  if (user) return <Navigate to={homeOf(user.role)} replace />;

  const submit = async (e?: React.FormEvent, em = email, pw = password) => {
    e?.preventDefault();
    if (submitting) return;
    setSubmitting(true);
    try {
      const res = await authService.login({ email: em.trim(), password: pw });
      const mapped = mapApiUserToAppUser(res.user);
      login(mapped);
      toast(`Xin chào, ${mapped.fullName}!`);
      nav(homeOf(mapped.role));
    } catch (err) {
      toast(
        isApiNetworkError(err)
          ? 'Không thể kết nối tới máy chủ Backend API. Vui lòng khởi động API.'
          : (err as Error).message,
        'error',
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="auth-wrap">
      <Hero />
      <div className="auth-form">
        <div className="auth-box">
          <h1>Đăng nhập</h1>
          <p className="muted mt8">Chào mừng trở lại! Đăng nhập để tiếp tục hành trình tập luyện.</p>
          <form className="col mt24" style={{ gap: 14 }} onSubmit={submit}>
            <div className="field">
              <label>Email tài khoản</label>
              <div className="input-icon"><Mail size={17} /><input id="login-email" className="input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="ban@email.com" required /></div>
            </div>
            <div className="field">
              <label>Mật khẩu</label>
              <div className="input-icon"><Lock size={17} /><input id="login-password" className="input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} placeholder="••••••" required /></div>
            </div>
            <button className="btn primary lg block mt8" id="login-submit" disabled={submitting}>
              {submitting ? 'Đang đăng nhập...' : <>Đăng nhập <ArrowRight size={18} /></>}
            </button>
          </form>
          <p className="muted mt16" style={{ textAlign: 'center' }}>
            Chưa có tài khoản? <Link to="/register" className="grad-text bold" id="go-register">Đăng ký tài khoản mới</Link>
          </p>
          <div className="divider" />
          <div className="col" style={{ gap: 8 }}>
            <Link to="/kiosk" className="btn ghost block" id="go-kiosk"><ScanLine size={17} /> Mở máy quét check-in (Kiosk)</Link>
            <Link to="/admin/login" className="small muted" style={{ textAlign: 'center' }} id="go-admin-login">
              Cổng đăng nhập Quản trị / Lễ tân / HLV →
            </Link>
          </div>
        </div>
      </div>
    </div>
  );
}

export function StaffAdminLogin() {
  const { user, login, toast } = useApp();
  const nav = useNavigate();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);

  if (user) return <Navigate to={homeOf(user.role)} replace />;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (submitting) return;
    setSubmitting(true);
    try {
      const res = await authService.login({ email: email.trim(), password });
      const mapped = mapApiUserToAppUser(res.user);
      if (mapped.role === 'member') {
        authService.logout();
        toast('Tài khoản Hội viên vui lòng đăng nhập tại cổng Hội viên.', 'warning');
        return;
      }
      login(mapped);
      toast(`Đăng nhập thành công (${mapped.fullName})`);
      nav(homeOf(mapped.role));
    } catch (err) {
      toast(
        isApiNetworkError(err)
          ? 'Không thể kết nối tới máy chủ Backend API. Vui lòng khởi động API.'
          : (err as Error).message,
        'error',
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="auth-wrap">
      <Hero />
      <div className="auth-form">
        <div className="auth-box">
          <Badge color="purple">Cổng Vận hành Nội bộ</Badge>
          <h1 className="mt12">Quản trị & Nhân sự</h1>
          <p className="muted mt8">Dành riêng cho Quản trị viên (Admin), Lễ tân (Staff) và Huấn luyện viên (Trainer).</p>
          <form className="col mt24" style={{ gap: 14 }} onSubmit={submit}>
            <div className="field">
              <label>Email nhân sự</label>
              <div className="input-icon">
                <Mail size={17} />
                <input id="admin-login-email" className="input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="admin@dfgymcenter.vn" required />
              </div>
            </div>
            <div className="field">
              <label>Mật khẩu</label>
              <div className="input-icon">
                <Lock size={17} />
                <input id="admin-login-password" className="input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} placeholder="••••••" required />
              </div>
            </div>
            <button className="btn primary lg block mt8" id="admin-login-submit" disabled={submitting}>
              {submitting ? 'Đang xác thực...' : <>Đăng nhập hệ thống quản trị <ArrowRight size={18} /></>}
            </button>
          </form>
          <div className="divider" />
          <div className="row between">
            <Link to="/login" className="small muted">← Về cổng Hội viên</Link>
            <Link to="/kiosk" className="small muted">Mở Kiosk QR</Link>
          </div>
        </div>
      </div>
    </div>
  );
}

export function Register() {
  const { user, login, toast } = useApp();
  const nav = useNavigate();
  const [branchOptions, setBranchOptions] = useState<{ id: string; name: string }[]>([]);
  const [submitting, setSubmitting] = useState(false);
  const [f, setF] = useState({
    role: 'member' as 'member' | 'trainer',
    branchId: '',
    specialty: 'Gym, HIIT, Cardio',
    experienceYears: 2,
    fullName: '',
    email: '',
    phone: '',
    password: '',
    confirm: '',
    gender: 'male' as 'male' | 'female' | 'other',
    dob: '2000-01-01',
  });

  useEffect(() => {
    branchesApi
      .getAll()
      .then((list) => {
        if (list.length > 0) {
          setBranchOptions(list.map((b) => ({ id: b.id, name: b.name })));
          setF((prev) => ({
            ...prev,
            branchId: list.some((b) => b.id === prev.branchId) ? prev.branchId : list[0].id,
          }));
        }
      })
      .catch(() => {
        toast('Không tải được danh sách chi nhánh từ máy chủ Backend API.', 'error');
      });
  }, [toast]);

  if (user) return <Navigate to={homeOf(user.role)} replace />;
  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
    setF({ ...f, [k]: k === 'experienceYears' ? +e.target.value : e.target.value });

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (f.password !== f.confirm) return toast('Mật khẩu xác nhận không khớp', 'error');
    if (f.role === 'trainer' && !f.branchId) return toast('Huấn luyện viên bắt buộc phải chọn Chi nhánh!', 'error');
    setSubmitting(true);
    try {
      const res = await authService.register({
        email: f.email.trim(),
        fullName: f.fullName.trim(),
        password: f.password,
        phone: f.phone.trim(),
        role: f.role === 'trainer' ? 'TRAINER' : 'MEMBER',
        branchId: f.role === 'trainer' ? f.branchId : undefined,
        gender: f.gender,
        dateOfBirth: f.dob,
        specialty: f.role === 'trainer' ? f.specialty : undefined,
        experienceYears: f.role === 'trainer' ? f.experienceYears : undefined,
      });
      const mapped = mapApiUserToAppUser(res.user);
      login(mapped);
      toast('Đăng ký thành công!');
      nav(mapped.role === 'trainer' ? '/trainer/profile' : '/member/profile');
    } catch (err) {
      toast(
        isApiNetworkError(err)
          ? 'Không thể kết nối tới máy chủ Backend API. Vui lòng khởi động API.'
          : (err as Error).message,
        'error',
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="auth-wrap">
      <Hero />
      <div className="auth-form">
        <form className="auth-box" onSubmit={submit}>
          <h1>{f.role === 'trainer' ? 'Đăng ký Huấn luyện viên (PT)' : 'Tạo tài khoản Hội viên mới'}</h1>
          <p className="muted mt8">
            {f.role === 'trainer'
              ? 'Gia nhập đội ngũ Huấn luyện viên chuyên môn cao tại chuỗi phòng gym DFGymCenter.'
              : 'Đăng ký tài khoản để bắt đầu trải nghiệm tập luyện và các tiện ích tại phòng gym.'}
          </p>
          <div className="form-grid mt24">
            <div className="field full">
              <label>Loại tài khoản đăng ký</label>
              <div className="chips">
                <button
                  type="button"
                  className={`chip ${f.role === 'member' ? 'on' : ''}`}
                  onClick={() => setF({ ...f, role: 'member' })}
                  id="reg-role-member"
                >
                  Hội viên (MEMBER)
                </button>
                <button
                  type="button"
                  className={`chip ${f.role === 'trainer' ? 'on' : ''}`}
                  onClick={() => setF({ ...f, role: 'trainer', branchId: f.branchId || branchOptions[0]?.id || '' })}
                  id="reg-role-trainer"
                >
                  Huấn luyện viên (TRAINER)
                </button>
              </div>
            </div>
            {f.role === 'trainer' && (
              <>
                <div className="field full">
                  <label>Chi nhánh làm việc chính (Bắt buộc) *</label>
                  <select className="input" value={f.branchId} onChange={set('branchId')} required id="reg-branch">
                    {branchOptions.map((b) => (
                      <option key={b.id} value={b.id}>{b.name}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>Chuyên môn đào tạo</label>
                  <input className="input" value={f.specialty} onChange={set('specialty')} placeholder="Gym, Yoga, HIIT, Boxing..." />
                </div>
                <div className="field">
                  <label>Số năm kinh nghiệm</label>
                  <input type="number" min={0} className="input" value={f.experienceYears} onChange={set('experienceYears')} />
                </div>
              </>
            )}
            <div className="field full"><label>Họ và tên</label><div className="input-icon"><UserIcon size={17} /><input id="reg-name" className="input" value={f.fullName} onChange={set('fullName')} required placeholder="Nguyễn Văn A" /></div></div>
            <div className="field"><label>Email đăng nhập</label><div className="input-icon"><Mail size={17} /><input id="reg-email" type="email" className="input" value={f.email} onChange={set('email')} required placeholder="example@email.com" /></div></div>
            <div className="field"><label>Số điện thoại</label><div className="input-icon"><Phone size={17} /><input id="reg-phone" className="input" value={f.phone} onChange={set('phone')} required pattern="0[0-9]{9}" title="10 chữ số, bắt đầu bằng 0" placeholder="0901234567" /></div></div>
            <div className="field"><label>Giới tính</label><select className="input" value={f.gender} onChange={set('gender')}><option value="male">Nam</option><option value="female">Nữ</option><option value="other">Khác</option></select></div>
            <div className="field"><label>Ngày sinh</label><input type="date" className="input" value={f.dob} onChange={set('dob')} /></div>
            <div className="field"><label>Mật khẩu</label><input id="reg-password" type="password" className="input" value={f.password} onChange={set('password')} required minLength={6} placeholder="Tối thiểu 6 ký tự" /></div>
            <div className="field"><label>Xác nhận mật khẩu</label><input id="reg-confirm" type="password" className="input" value={f.confirm} onChange={set('confirm')} required placeholder="Nhập lại mật khẩu" /></div>
          </div>
          <button className="btn primary lg block mt24" id="reg-submit" disabled={submitting}>
            {submitting ? 'Đang đăng ký...' : <>{f.role === 'trainer' ? 'Đăng ký Huấn luyện viên' : 'Đăng ký Hội viên'} <ArrowRight size={18} /></>}
          </button>
          <p className="muted mt16" style={{ textAlign: 'center' }}>Đã có tài khoản? <Link to="/login" className="grad-text bold">Đăng nhập</Link></p>
        </form>
      </div>
    </div>
  );
}

export const LoginForm = Login;
export const RegisterForm = Register;
