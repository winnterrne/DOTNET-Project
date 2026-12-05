import { useState, useEffect, useCallback, useMemo, useRef } from 'react';
import { equipmentsApi } from '../../api/equipmentsApi';
import { checkinsApi, type ApiCheckinDto, type ApiCheckinOperationResultDto, type ApiStaffDashboardDto } from '../../api/checkinsApi';
import { membershipPlansApi, type ApiFreezeRequestDto } from '../../api/membershipPlansApi';
import { emitAppDataChanged } from '../../api/notificationsApi';
import { branchesApi, type BranchApiDto } from '../../api/branchesApi';
import { classesApi, type ApiClassSessionDto } from '../../api/classesApi';
import { getAuthToken, isApiNetworkError, request } from '../../api/apiClient';
import { userService, type ApiMemberDto, type ApiMemberDetailDto } from '../../api/user.service';
import { Link } from 'react-router-dom';
import { ScanLine, LogIn, LogOut, CheckCircle2, XCircle, Users, Snowflake, Wrench, History, Search, Keyboard, Check, X, Plus, Building2, Download, Zap, ArrowLeft, RefreshCw, Camera, CameraOff, ImageUp, Pencil, Trash2, Eye } from 'lucide-react';
import { QrCameraScanner, scanQrFromImageFile } from '../../components/QrCameraScanner';
import { useApp } from '../../store/AppContext';
import * as L from '../../store/logic';
import { Avatar, Badge, Empty, Modal, PageHead, StatCard, Tabs, ReasonModal } from '../../components/ui';
import { reqLabel, reportLabel, eqLabel, mStatusLabel } from '../../components/labels';
import { fmtDate, fmtDateTime, fmtTime, todayStr, atTime } from '../../utils';
import type { CheckIn, ReportStatus, EquipmentStatus, Equipment, EquipmentReport } from '../../types';

/* ================= Dashboard lễ tân ================= */
export function StaffHome() {
  const { db, user, toast } = useApp();
  const br = user!.branchId ?? '';
  const today = todayStr();
  const [apiMode, setApiMode] = useState<boolean>(!!getAuthToken());
  const [dash, setDash] = useState<ApiStaffDashboardDto | null>(null);
  const [apiSessions, setApiSessions] = useState<ApiClassSessionDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);

  const loadDashboard = useCallback(async () => {
    if (!getAuthToken()) {
      setApiMode(false);
      return;
    }
    setLoading(true);
    try {
      const d = await checkinsApi.getStaffDashboard(br || undefined);
      setDash(d);
      const ses = await classesApi.getSessions({
        branchId: d.branchId,
        from: atTime(today, '00:00'),
        to: atTime(today, '23:59'),
      }).catch(() => [] as ApiClassSessionDto[]);
      setApiSessions(ses.sort((a, b) => a.startAt.localeCompare(b.startAt)));
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) setApiMode(false);
    } finally {
      setLoading(false);
    }
  }, [br, today]);

  useEffect(() => {
    loadDashboard();
  }, [loadDashboard]);

  const handleQuickCheckout = async (checkinId: string) => {
    try {
      const r = await checkinsApi.checkOutById(checkinId);
      toast(r.message || 'Check-out thành công', 'success');
      await loadDashboard();
    } catch (err) {
      toast((err as Error).message, 'error');
    }
  };

  if (apiMode && dash) {
    return (
      <>
        <PageHead
          title={`Quầy lễ tân · ${dash.branchName}`}
          desc={`Tổng quan vận hành trong ngày (${dash.operatingHours}).`}
          actions={
            <div className="row" style={{ gap: 8 }}>
              <button className="btn sm" onClick={loadDashboard} disabled={loading}>
                <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
              </button>
              <Link to="/staff/checkin" className="btn primary"><ScanLine size={16} /> Check-in / out</Link>
            </div>
          }
        />
        <div className="grid g4 mb16">
          <StatCard icon={<Users size={22} />} label="Đang có mặt" value={<span className="row"><span className="live-dot" /> {dash.presentCount}</span>} color="#2ed47a" />
          <StatCard icon={<LogIn size={22} />} label="Lượt check-in hôm nay" value={dash.todayCheckinCount} color="#7c5cff" sub={`${dash.todayManualCheckinCount} lượt nhập thủ công`} />
          <StatCard icon={<Snowflake size={22} />} label="Yêu cầu freeze chờ duyệt" value={dash.pendingFreezeCount} color="#3fa9ff" />
          <StatCard icon={<Wrench size={22} />} label="Sự cố thiết bị đang mở" value={dash.openEquipmentIssueCount} color="#ff5c8a" />
        </div>
        <div className="grid g2">
          <div className="card">
            <div className="card-head"><h2><Users size={18} /> Hội viên đang tập</h2></div>
            {dash.presentMembers.length === 0 ? <Empty text="Chưa có ai trong phòng tập" /> : (
              <div className="col">
                {dash.presentMembers.map((c) => (
                  <div className="list-item" key={c.id}>
                    <Avatar user={{ fullName: c.memberName, avatarColor: '#7c5cff' }} size="sm" />
                    <div className="grow">
                      <b>{c.memberName}</b>
                      <div className="small dim">{c.cardCode || c.memberPhone} · vào lúc {fmtTime(c.checkInAt)}</div>
                    </div>
                    {c.method.toLowerCase() === 'manual' && <Badge color="amber" plain>Thủ công</Badge>}
                    <button className="btn sm" onClick={() => handleQuickCheckout(c.id)}>Check-out</button>
                  </div>
                ))}
              </div>
            )}
          </div>
          <div className="card">
            <div className="card-head"><h2>Lớp học hôm nay</h2></div>
            {apiSessions.length === 0 ? <Empty text="Không có lớp hôm nay" /> : (
              <div className="col">
                {apiSessions.map((s) => (
                  <div className="list-item" key={s.id}>
                    <div className="date-box" style={{ background: s.color + '22', borderColor: s.color + '66' }}>
                      <div className="d" style={{ fontSize: 15 }}>{fmtTime(s.startAt)}</div>
                    </div>
                    <div className="grow">
                      <b>{s.className}</b>
                      <div className="small dim">{s.room} · HLV {s.trainerName}</div>
                    </div>
                    <Badge color={s.status === 'CANCELLED' ? 'red' : 'gray'}>
                      {s.status === 'CANCELLED' ? 'Đã hủy' : `${s.bookedCount}/${s.capacity}`}
                    </Badge>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </>
    );
  }

  const todayCI = db.checkins.filter((c) => c.branchId === br && c.checkInAt.slice(0, 10) <= today && new Date(c.checkInAt).toLocaleDateString('sv-SE') === today);
  const present = db.checkins.filter((c) => c.branchId === br && c.result === 'success' && !c.checkOutAt);
  const freezes = db.freezeRequests.filter((f) => f.status === 'pending');
  const reports = db.equipmentReports.filter((r) => r.branchId === br && ['pending', 'in_progress'].includes(r.status));
  const sessionsToday = db.sessions.filter((s) => s.date === today && L.classById(db, s.classId)?.branchId === br).sort((a, b) => a.startAt.localeCompare(b.startAt));
  return (
    <>
      <PageHead title={`Quầy lễ tân · ${L.branchById(db, br)?.name}`} actions={<Link to="/staff/checkin" className="btn primary"><ScanLine size={16} /> Check-in / out</Link>} />
      <div className="grid g4 mb16">
        <StatCard icon={<Users size={22} />} label="Đang có mặt" value={<span className="row"><span className="live-dot" /> {present.length}</span>} color="#2ed47a" />
        <StatCard icon={<LogIn size={22} />} label="Lượt check-in hôm nay" value={todayCI.filter((c) => c.result === 'success').length} color="#7c5cff" sub={`${todayCI.filter((c) => c.result === 'denied').length} lượt bị từ chối`} />
        <StatCard icon={<Snowflake size={22} />} label="Yêu cầu freeze chờ duyệt" value={freezes.length} color="#3fa9ff" />
        <StatCard icon={<Wrench size={22} />} label="Sự cố thiết bị đang mở" value={reports.length} color="#ff5c8a" />
      </div>
      <div className="grid g2">
        <div className="card">
          <div className="card-head"><h2><Users size={18} /> Hội viên đang tập</h2></div>
          {present.length === 0 ? <Empty text="Chưa có ai trong phòng tập" /> : <div className="col">{present.map((c) => { const m = L.userById(db, c.memberId); return <div className="list-item" key={c.id}><Avatar user={m} size="sm" /><div className="grow"><b>{m?.fullName}</b><div className="small dim">{m?.cardCode} · vào lúc {fmtTime(c.checkInAt)}</div></div>{c.method === 'manual' && <Badge color="amber" plain>Thủ công</Badge>}</div>; })}</div>}
        </div>
        <div className="card">
          <div className="card-head"><h2>Lớp học hôm nay</h2></div>
          {sessionsToday.length === 0 ? <Empty text="Không có lớp hôm nay" /> : <div className="col">{sessionsToday.map((s) => { const c = L.classById(db, s.classId)!; return <div className="list-item" key={s.id}><div className="date-box" style={{ background: c.color + '22', borderColor: c.color + '66' }}><div className="d" style={{ fontSize: 15 }}>{fmtTime(s.startAt)}</div></div><div className="grow"><b>{c.name}</b><div className="small dim">{s.room} · HLV {L.userById(db, s.trainerId)?.fullName}</div></div><Badge color={s.status === 'cancelled' ? 'red' : 'gray'}>{s.status === 'cancelled' ? 'Đã hủy' : `${L.bookedCount(db, s.id)}/${c.capacity}`}</Badge></div>; })}</div>}
        </div>
      </div>
    </>
  );
}

/* ================= Máy quét & thủ công ================= */
type Result = {
  ok: boolean;
  title: string;
  record?: CheckIn;
  memberId?: string;
  msg?: string;
  apiResult?: ApiCheckinOperationResultDto;
};

function ResultPanel({ r }: { r: Result }) {
  const { db } = useApp();
  if (r.apiResult) {
    const ar = r.apiResult;
    const msColor = ar.membershipStatus === 'ACTIVE' ? 'green' : ar.membershipStatus === 'FROZEN' ? 'purple' : 'amber';
    return (
      <div className={`result-panel ${r.ok ? 'ok' : 'no'}`}>
        <div className="row" style={{ alignItems: 'flex-start' }}>
          {r.ok ? <CheckCircle2 size={34} color="#2ed47a" style={{ flexShrink: 0 }} /> : <XCircle size={34} color="#ff4d6d" style={{ flexShrink: 0 }} />}
          <div style={{ minWidth: 0 }}>
            <h2>{r.title}</h2>
            {r.msg && <div className="muted">{r.msg}</div>}
          </div>
        </div>
        {ar.memberName && (
          <div className="row wrap mt16">
            <Avatar user={{ fullName: ar.memberName, avatarColor: r.ok ? '#00d1b2' : '#ff4d6d' }} />
            <div className="grow" style={{ minWidth: 0 }}>
              <b>{ar.memberName}</b>
              <div className="small muted">
                {ar.cardCode || 'Thủ công'} ·{' '}
                {ar.planName ? `${ar.planName}${ar.planEndDate ? ` · HSD ${fmtDate(ar.planEndDate.slice(0, 10))}` : ''}` : 'Không có gói hiệu lực'}
              </div>
            </div>
            {ar.membershipStatus && <Badge color={msColor}>{ar.membershipStatus}</Badge>}
          </div>
        )}
        {ar.autoAttendedBooking && ar.attendedBookingSummary && (
          <div className="small mt12" style={{ color: '#2ed47a', fontWeight: 600 }}>
            ✓ Đã ghi nhận check-in buổi tập: {ar.attendedBookingSummary}
          </div>
        )}
      </div>
    );
  }

  const m = L.userById(db, r.memberId);
  const ms = m ? L.membershipOn(db, m.id) : undefined;
  const plan = ms ? L.planById(db, ms.planId) : undefined;
  return (
    <div className={`result-panel ${r.ok ? 'ok' : 'no'}`}>
      <div className="row" style={{ alignItems: 'flex-start' }}>
        {r.ok ? <CheckCircle2 size={34} color="#2ed47a" style={{ flexShrink: 0 }} /> : <XCircle size={34} color="#ff4d6d" style={{ flexShrink: 0 }} />}
        <div style={{ minWidth: 0 }}><h2>{r.title}</h2>{r.msg && <div className="muted">{r.msg}</div>}</div>
      </div>
      {m && (
        <div className="row wrap mt16">
          <Avatar user={m} />
          <div className="grow" style={{ minWidth: 0 }}><b>{m.fullName}</b><div className="small muted">{m.cardCode} · {plan ? `${plan.name} · HSD ${fmtDate(ms!.endDate)}` : 'Không có gói hiệu lực'}</div></div>
          {ms && <Badge color={mStatusLabel[L.membershipStatus(db, ms)][1]}>{mStatusLabel[L.membershipStatus(db, ms)][0]}</Badge>}
        </div>
      )}
    </div>
  );
}

function Scanner({
  branchId,
  staffId,
  apiMode,
  activeCheckins,
  quickCards,
  onCompleted,
}: {
  branchId: string;
  staffId?: string;
  apiMode: boolean;
  activeCheckins?: ApiCheckinDto[];
  quickCards?: { code: string; name: string }[];
  onCompleted?: () => void;
}) {
  const { db, act, toast } = useApp();
  const [code, setCode] = useState('');
  const [res, setRes] = useState<Result | null>(null);
  const [busy, setBusy] = useState(false);
  const [cameraOn, setCameraOn] = useState(false);
  const [cameraErr, setCameraErr] = useState<string | null>(null);
  const [scanMode, setScanMode] = useState<'auto' | 'in' | 'out'>('auto');
  const inputRef = useRef<HTMLInputElement>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const focusInputOnDesktop = useCallback(() => {
    if (typeof window !== 'undefined' && window.matchMedia?.('(pointer: fine)').matches) {
      setTimeout(() => inputRef.current?.focus(), 0);
    }
  }, []);

  useEffect(() => {
    focusInputOnDesktop();
  }, [focusInputOnDesktop]);

  const members = db.users.filter((u) => u.role === 'member').slice(0, 10);

  const resolveModeForCode = useCallback(
    (rawCode: string): 'in' | 'out' => {
      if (scanMode !== 'auto') return scanMode;
      const upper = rawCode.trim().toUpperCase();
      if (apiMode) {
        const isOpen = !!activeCheckins?.some((a) => a.cardCode?.toUpperCase() === upper);
        return isOpen ? 'out' : 'in';
      }
      const localMember = db.users.find((u) => u.cardCode?.toUpperCase() === upper);
      return localMember && L.openCheckin(db, localMember.id) ? 'out' : 'in';
    },
    [scanMode, apiMode, activeCheckins, db],
  );

  const run = async (mode: 'in' | 'out', c = code) => {
    const trimmed = c.trim();
    if (!trimmed || busy) return;

    if (apiMode) {
      setBusy(true);
      try {
        const apiRes = mode === 'in'
          ? await checkinsApi.checkInByCard(trimmed, branchId, 'QR')
          : await checkinsApi.checkOutByCard(trimmed);

        setRes({
          ok: apiRes.allowed,
          title: apiRes.allowed
            ? (apiRes.action === 'CHECK_OUT' ? 'Check-out thành công' : 'Check-in thành công')
            : (mode === 'out' ? 'Từ chối check-out' : 'Từ chối check-in'),
          msg: apiRes.message,
          apiResult: apiRes,
        });
        onCompleted?.();
      } catch (err) {
        toast((err as Error).message, 'error');
      } finally {
        setBusy(false);
        setCode('');
        if (!cameraOn) {
          focusInputOnDesktop();
        }
      }
      return;
    }

    if (mode === 'in') {
      const r = act((d) => L.checkIn(d, { code: trimmed, branchId, method: 'card' }));
      if (r) setRes(r.record.result === 'success' ? { ok: true, title: 'Check-in thành công', memberId: r.member.id, msg: 'Chào mừng bạn đến tập!', record: r.record } : { ok: false, title: 'Từ chối check-in', memberId: r.member.id, msg: r.record.denyReason });
      else setRes({ ok: false, title: 'Không nhận diện được thẻ' });
    } else {
      const r = act((d) => L.checkOut(d, { code: trimmed, method: 'card', staffId }));
      if (r) {
        const mins = Math.round((new Date(r.record.checkOutAt!).getTime() - new Date(r.record.checkInAt).getTime()) / 60000);
        setRes({ ok: true, title: 'Check-out thành công', memberId: r.member.id, msg: `Thời lượng tập: ${Math.floor(mins / 60)}h${String(mins % 60).padStart(2, '0')}p. Hẹn gặp lại!` });
      }
    }
    setCode('');
    if (!cameraOn) {
      focusInputOnDesktop();
    }
  };

  const handleQrDecoded = (decodedText: string) => {
    const trimmed = decodedText.trim();
    if (!trimmed) return;
    setCameraErr(null);
    void run(resolveModeForCode(trimmed), trimmed);
  };

  const handleUploadQrFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    try {
      const decoded = await scanQrFromImageFile(file);
      const trimmed = decoded.trim();
      if (!trimmed) throw new Error('Empty QR');
      setCameraErr(null);
      await run(resolveModeForCode(trimmed), trimmed);
    } catch {
      toast('Không tìm thấy mã QR hợp lệ trong ảnh.', 'error');
    }
  };

  return (
    <div className="grid g2 scanner-grid">
      <div className="scanner-main">
        <div className="scanner">
          <QrCameraScanner
            active={cameraOn}
            disabled={busy}
            onDecoded={handleQrDecoded}
            onError={(m) => {
              setCameraErr(m);
              toast(m, 'error');
            }}
            onActiveChange={setCameraOn}
          />
          {[[0, 0], [1, 0], [0, 1], [1, 1]].map(([x, y], i) => (
            <span key={i} className="corner" style={{ [x ? 'right' : 'left']: 20, [y ? 'bottom' : 'top']: 20, borderRight: x ? undefined : 'none', borderLeft: x ? 'none' : undefined, borderBottom: y ? undefined : 'none', borderTop: y ? 'none' : undefined, borderRadius: 6, pointerEvents: 'none', zIndex: 2 } as React.CSSProperties} />
          ))}
          <div className="line" />
          {!cameraOn && (
            <div style={{ textAlign: 'center', zIndex: 2, padding: '0 16px' }}>
              <ScanLine size={44} color="#00d1b2" />
              <div className="muted mt8">Đưa thẻ / mã QR vào vùng quét</div>
            </div>
          )}
        </div>
        <div className="scanner-toolbar mt12">
          <div className="scanner-toolbar-actions">
            <button
              type="button"
              id="toggle-qr-camera"
              className={`btn sm ${cameraOn ? 'danger' : 'primary'}`}
              onClick={() => {
                setCameraErr(null);
                setCameraOn((prev) => !prev);
              }}
            >
              {cameraOn ? <><CameraOff size={15} /> Tắt Camera</> : <><Camera size={15} /> Bật Camera QR</>}
            </button>
            <button
              type="button"
              id="upload-qr-image"
              className="btn sm"
              disabled={busy}
              onClick={() => fileInputRef.current?.click()}
            >
              <ImageUp size={15} /> Quét từ ảnh QR
            </button>
          </div>
          <input
            ref={fileInputRef}
            type="file"
            accept="image/*"
            style={{ display: 'none' }}
            onChange={handleUploadQrFile}
          />
          <div className="chips scanner-mode-chips">
            {[
              { id: 'auto' as const, label: 'Tự động' },
              { id: 'in' as const, label: 'Vào' },
              { id: 'out' as const, label: 'Ra' },
            ].map((m) => (
              <button
                key={m.id}
                type="button"
                className={`chip ${scanMode === m.id ? 'on' : ''}`}
                onClick={() => setScanMode(m.id)}
              >
                {m.label}
              </button>
            ))}
          </div>
        </div>
        {cameraErr && (
          <div className="small mt8" style={{ color: '#ff4d6d' }}>
            {cameraErr}
          </div>
        )}
        <div className="scanner-input-row mt16">
          <input ref={inputRef} className="input grow" placeholder="Mã thẻ hoặc quét USB QR (VD: DF-1001)" value={code} onChange={(e) => setCode(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && run(resolveModeForCode(code))} id="scan-code" />
          <div className="scanner-input-actions">
            <button className="btn success" disabled={busy} onClick={() => run('in')} id="scan-in"><LogIn size={16} /> Vào</button>
            <button className="btn" disabled={busy} onClick={() => run('out')} id="scan-out"><LogOut size={16} /> Ra</button>
          </div>
        </div>
        <div className="small dim mt16 mb16" style={{ marginBottom: 6 }}>Mô phỏng quẹt thẻ nhanh:</div>
        <div className="chips">
          {apiMode
            ? (quickCards && quickCards.length > 0 ? quickCards : [
                { code: 'DF-1001', name: 'Hoàng Nam' },
                { code: 'DF-1002', name: 'Minh Anh' },
              ]).map((item) => {
                const isOpen = !!activeCheckins?.some((a) => a.cardCode?.toUpperCase() === item.code.toUpperCase());
                return (
                  <button
                    key={item.code}
                    className="chip"
                    onClick={() => run(isOpen ? 'out' : 'in', item.code)}
                    title={item.name}
                  >
                    {item.code} · {item.name.split(' ').at(-1)} {isOpen ? '(Ra)' : ''}
                  </button>
                );
              })
            : members.map((m) => (
                <button key={m.id} className="chip" onClick={() => run(L.openCheckin(db, m.id) ? 'out' : 'in', m.cardCode!)} title={m.fullName}>
                  {m.cardCode} · {m.fullName.split(' ').at(-1)}
                </button>
              ))}
        </div>
      </div>
      <div className={`scanner-result${res ? ' has-result' : ''}`}>{res ? <ResultPanel r={res} /> : <div className="card" style={{ height: '100%' }}><Empty text="Kết quả quét sẽ hiển thị tại đây" icon={<ScanLine size={40} />} /></div>}</div>
    </div>
  );
}

export function StaffCheckin() {
  const { db, user, act, toast } = useApp();
  const [br, setBr] = useState(user!.branchId ?? '');
  const [branchInfo, setBranchInfo] = useState<BranchApiDto | null>(null);
  const [tab, setTab] = useState<'scan' | 'manual'>('scan');
  const [q, setQ] = useState('');
  const [reason, setReason] = useState('Quên thẻ');
  const [res, setRes] = useState<Result | null>(null);
  const [apiMode, setApiMode] = useState<boolean>(!!getAuthToken());
  const [activeList, setActiveList] = useState<ApiCheckinDto[]>([]);
  const [apiMembers, setApiMembers] = useState<ApiMemberDto[]>([]);

  const refreshActiveAndBranch = useCallback(async () => {
    if (!getAuthToken()) {
      setApiMode(false);
      return;
    }
    try {
      const [brList, dash] = await Promise.all([
        branchesApi.getAll(),
        checkinsApi.getStaffDashboard(br || undefined),
      ]);
      const targetBrId = dash.branchId || br || brList[0]?.id || '';
      setBr(targetBrId);
      const bObj = brList.find((x) => x.id === targetBrId) ?? brList[0] ?? null;
      setBranchInfo(bObj);
      setActiveList(dash.presentMembers);
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) setApiMode(false);
    }
  }, [br]);

  useEffect(() => {
    refreshActiveAndBranch();
  }, [refreshActiveAndBranch]);

  useEffect(() => {
    if (!apiMode || !getAuthToken()) return;
    checkinsApi
      .searchMembers(q.trim() || undefined)
      .then((list) => setApiMembers(list))
      .catch(() => {});
  }, [apiMode, q]);

  const foundLocal = q.trim().length >= 2
    ? db.users.filter((u) => u.role === 'member' && (u.fullName.toLowerCase().includes(q.toLowerCase()) || u.phone.includes(q) || u.cardCode?.toLowerCase().includes(q.toLowerCase()) || u.email.includes(q.toLowerCase()))).slice(0, 8)
    : [];

  const manualIn = async (mid: string) => {
    if (apiMode) {
      try {
        const apiRes = await checkinsApi.checkInManual(mid, br || undefined, reason);
        setRes({
          ok: apiRes.allowed,
          title: apiRes.allowed ? 'Đã check-in thủ công' : 'Từ chối check-in',
          msg: apiRes.message,
          apiResult: apiRes,
        });
        await refreshActiveAndBranch();
      } catch (err) {
        toast((err as Error).message, 'error');
      }
      return;
    }
    const r = act((d) => L.checkIn(d, { code: mid, branchId: br, method: 'manual', staffId: user!.id, reason }));
    if (r) setRes(r.record.result === 'success' ? { ok: true, title: 'Đã check-in thủ công', memberId: mid, msg: `Lý do: ${reason}` } : { ok: false, title: 'Từ chối check-in', memberId: mid, msg: r.record.denyReason });
  };

  const manualOut = async (mid: string) => {
    if (apiMode) {
      try {
        const apiRes = await checkinsApi.checkOutManual(mid);
        setRes({
          ok: apiRes.allowed,
          title: apiRes.allowed ? 'Đã check-out thủ công' : 'Không thể check-out',
          msg: apiRes.message,
          apiResult: apiRes,
        });
        await refreshActiveAndBranch();
      } catch (err) {
        toast((err as Error).message, 'error');
      }
      return;
    }
    const r = act((d) => L.checkOut(d, { code: mid, method: 'manual', staffId: user!.id }));
    if (r) setRes({ ok: true, title: 'Đã check-out thủ công', memberId: mid });
  };

  const localPresent = db.checkins.filter((c) => c.branchId === br && c.result === 'success' && !c.checkOutAt);
  const displayBranchName = apiMode ? (branchInfo?.name || 'Chi nhánh') : L.branchById(db, br)?.name;
  const displayCloseTime = apiMode
    ? (branchInfo?.operatingHours?.split(/[-–]/)[1]?.trim() || '22:00')
    : L.branchById(db, br)?.closeTime;
  const quickCards = useMemo(
    () => apiMembers.filter((m) => m.cardCode).slice(0, 8).map((m) => ({ code: m.cardCode!, name: m.fullName })),
    [apiMembers],
  );

  return (
    <>
      <PageHead
        title="Check-in / Check-out"
        desc={<>Chi nhánh <b>{displayBranchName}</b> · <span className="live-dot" /> {apiMode ? activeList.length : localPresent.length} người đang có mặt · Tự động check-out lúc {displayCloseTime}</>}
      />
      <Tabs value={tab} onChange={setTab} tabs={[{ id: 'scan', label: <><ScanLine size={15} /> Quét thẻ / QR</> }, { id: 'manual', label: <><Keyboard size={15} /> Nhập thủ công</> }]} />
      {tab === 'scan' ? (
        <Scanner
          branchId={br}
          staffId={user!.id}
          apiMode={apiMode}
          activeCheckins={activeList}
          quickCards={quickCards}
          onCompleted={refreshActiveAndBranch}
        />
      ) : (
        <div className="grid g2">
          <div className="card">
            <div className="field"><label>Tìm hội viên (tên, SĐT, email, mã thẻ)</label><div className="input-icon"><Search size={17} /><input className="input" value={q} onChange={(e) => setQ(e.target.value)} placeholder="Nhập tên / SĐT / mã thẻ..." id="manual-search" /></div></div>
            <div className="field mt16"><label>Lý do nhập thủ công</label><div className="chips">{['Quên thẻ', 'Thẻ bị hỏng', 'Máy quét lỗi', 'Khác'].map((r) => <button key={r} className={`chip ${reason === r ? 'on' : ''}`} onClick={() => setReason(r)}>{r}</button>)}</div></div>
            <div className="col mt16">
              {apiMode ? (
                <>
                  {apiMembers.slice(0, 8).map((m) => {
                    const isOpen = activeList.some((a) => a.memberId === m.id);
                    return (
                      <div className="list-item" key={m.id}>
                        <Avatar user={{ fullName: m.fullName, avatarColor: '#7c5cff' }} size="sm" />
                        <div className="grow">
                          <b>{m.fullName}</b>
                          <div className="small dim">{m.cardCode || 'Chưa có thẻ'} · {m.phone || m.email}</div>
                        </div>
                        {isOpen ? (
                          <button className="btn sm" onClick={() => manualOut(m.id)}><LogOut size={14} /> Check-out</button>
                        ) : (
                          <button className="btn sm success" onClick={() => manualIn(m.id)} id={`manual-in-${m.id}`}><LogIn size={14} /> Check-in</button>
                        )}
                      </div>
                    );
                  })}
                  {q.trim().length >= 2 && apiMembers.length === 0 && <Empty text="Không tìm thấy hội viên" />}
                </>
              ) : (
                <>
                  {foundLocal.map((m) => {
                    const open = L.openCheckin(db, m.id);
                    return (
                      <div className="list-item" key={m.id}>
                        <Avatar user={m} size="sm" />
                        <div className="grow"><b>{m.fullName}</b><div className="small dim">{m.cardCode} · {m.phone}</div></div>
                        {open ? <button className="btn sm" onClick={() => manualOut(m.id)}><LogOut size={14} /> Check-out</button> : <button className="btn sm success" onClick={() => manualIn(m.id)} id={`manual-in-${m.id}`}><LogIn size={14} /> Check-in</button>}
                      </div>
                    );
                  })}
                  {q.length >= 2 && foundLocal.length === 0 && <Empty text="Không tìm thấy hội viên" />}
                </>
              )}
            </div>
          </div>
          <div>{res ? <ResultPanel r={res} /> : <div className="card"><Empty text="Hệ thống áp dụng cùng điều kiện như quét thẻ và ghi nhận nhân viên thực hiện + lý do." /></div>}</div>
        </div>
      )}
    </>
  );
}

/* ================= Kiosk (public) ================= */
export function Kiosk() {
  const { db } = useApp();
  const [apiMode, setApiMode] = useState<boolean>(true);
  const [branches, setBranches] = useState<BranchApiDto[]>([]);
  const [br, setBr] = useState(db.branches[0]?.id ?? '');
  const [activeList, setActiveList] = useState<ApiCheckinDto[]>([]);

  const loadKiosk = useCallback(async (selectedBranchId?: string) => {
    try {
      const brList = await branchesApi.getAll();
      setBranches(brList);
      const targetId = selectedBranchId && brList.some((b) => b.id === selectedBranchId)
        ? selectedBranchId
        : brList[0]?.id ?? '';
      if (targetId) {
        setBr(targetId);
        const active = await checkinsApi.getActive(targetId);
        setActiveList(active);
      }
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) setApiMode(false);
    }
  }, []);

  useEffect(() => {
    loadKiosk();
  }, [loadKiosk]);

  useEffect(() => {
    if (!apiMode || !br) return;
    checkinsApi.getActive(br).then(setActiveList).catch(() => {});
  }, [apiMode, br]);

  const curApiBr = branches.find((b) => b.id === br);

  return (
    <div className="kiosk-shell">
      <div className="kiosk-header mb16">
        <div className="brand" style={{ padding: 0 }}><div className="brand-logo"><Zap size={22} color="#fff" fill="#fff" /></div><div><div className="brand-name">DFGym<span className="grad-text">Center</span></div><div className="brand-sub">Kiosk check-in</div></div></div>
        <div className="kiosk-header-actions">
          <select className="input kiosk-branch-select" value={br} onChange={(e) => setBr(e.target.value)} id="kiosk-branch">
            {(apiMode ? branches : db.branches).map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
          </select>
          <Link to="/login" className="btn kiosk-exit-btn"><ArrowLeft size={16} /> Thoát</Link>
        </div>
      </div>
      <div className="card mb16 kiosk-status-bar">
        <span className="live-dot" />
        <div className="small">
          {apiMode ? (
            <><b>{activeList.length}</b> người đang tập tại <b>{curApiBr?.name}</b> · Giờ mở cửa {curApiBr?.operatingHours}</>
          ) : (
            <><b>{L.presentCount(db, br)}</b> người đang tập tại <b>{L.branchById(db, br)?.name}</b> · Giờ mở cửa {L.branchById(db, br)?.openTime}–{L.branchById(db, br)?.closeTime}</>
          )}
        </div>
      </div>
      <Scanner
        branchId={br}
        apiMode={apiMode}
        activeCheckins={activeList}
        onCompleted={() => br && checkinsApi.getActive(br).then(setActiveList).catch(() => {})}
      />
    </div>
  );
}

/* ================= Lịch sử check-in (lễ tân & admin) ================= */
export function CheckinHistory() {
  const { db, user, toast } = useApp();
  const isAdmin = user!.role === 'admin';
  const [br, setBr] = useState(isAdmin ? 'all' : user!.branchId ?? 'all');
  const [res, setRes] = useState<'all' | 'success' | 'denied'>('all');
  const [method, setMethod] = useState<'all' | 'card' | 'manual' | 'qr'>('all');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [q, setQ] = useState('');
  const [apiMode, setApiMode] = useState<boolean>(!!getAuthToken());
  const [apiBranches, setApiBranches] = useState<BranchApiDto[]>([]);
  const [apiList, setApiList] = useState<ApiCheckinDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);

  const loadHistory = useCallback(async () => {
    if (!getAuthToken()) {
      setApiMode(false);
      return;
    }
    setLoading(true);
    try {
      const [brList, hist] = await Promise.all([
        branchesApi.getAll(),
        checkinsApi.getHistory({
          branchId: br === 'all' ? undefined : br,
          method: method === 'all' ? undefined : method,
          fromDate: fromDate || undefined,
          toDate: toDate || undefined,
          search: q.trim() || undefined,
        }),
      ]);
      setApiBranches(brList);
      setApiList(hist);
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) setApiMode(false);
      else toast((err as Error).message, 'error');
    } finally {
      setLoading(false);
    }
  }, [br, method, fromDate, toDate, q, toast]);

  useEffect(() => {
    loadHistory();
  }, [loadHistory]);

  const handleAutoCheckout = async () => {
    try {
      const r = await checkinsApi.runAutoCheckout();
      toast(r.message, 'info');
      await loadHistory();
    } catch (err) {
      toast((err as Error).message, 'error');
    }
  };

  const handleCheckoutById = async (id: string) => {
    try {
      const r = await checkinsApi.checkOutById(id);
      toast(r.message || 'Check-out thành công', 'success');
      await loadHistory();
    } catch (err) {
      toast((err as Error).message, 'error');
    }
  };

  if (apiMode) {
    const visibleList = res === 'denied' ? [] : apiList;
    const manualCount = visibleList.filter((c) => c.method.toLowerCase() === 'manual').length;

    const exportCsv = () => {
      const rows = [['Hội viên', 'Mã thẻ', 'Chi nhánh', 'Vào', 'Ra', 'Hình thức', 'Ghi chú', 'Nhân viên']].concat(
        visibleList.map((c) => [
          c.memberName,
          c.cardCode ?? '',
          c.branchName,
          fmtDateTime(c.checkInAt),
          c.checkOutAt ? fmtDateTime(c.checkOutAt) : 'Đang tập',
          c.method,
          c.note ?? '',
          c.recordedByName ?? '',
        ]),
      );
      const blob = new Blob(['\ufeff' + rows.map((r) => r.map((x) => `"${x}"`).join(',')).join('\n')], { type: 'text/csv' });
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = 'lich-su-checkin.csv';
      a.click();
    };

    return (
      <>
        <PageHead
          title="Lịch sử check-in"
          desc={`${visibleList.length} lượt · ${manualCount} nhập thủ công`}
          actions={
            <div className="row" style={{ gap: 8 }}>
              <button className="btn sm" onClick={handleAutoCheckout} title="Đóng các lượt check-in quá giờ đóng cửa chi nhánh">
                Chạy Auto Check-out
              </button>
              <button className="btn" onClick={exportCsv}><Download size={16} /> Xuất CSV</button>
            </div>
          }
        />
        <div className="row wrap mb16">
          {isAdmin && (
            <select className="input" style={{ width: 200 }} value={br} onChange={(e) => setBr(e.target.value)}>
              <option value="all">Tất cả chi nhánh</option>
              {apiBranches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          )}
          <select className="input" style={{ width: 160 }} value={method} onChange={(e) => setMethod(e.target.value as typeof method)}>
            <option value="all">Mọi hình thức</option>
            <option value="qr">Quét QR</option>
            <option value="card">Quét thẻ</option>
            <option value="manual">Thủ công</option>
          </select>
          <input type="date" className="input" style={{ width: 155 }} title="Từ ngày" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
          <input type="date" className="input" style={{ width: 155 }} title="Đến ngày" value={toDate} onChange={(e) => setToDate(e.target.value)} />
          <div className="input-icon grow" style={{ minWidth: 200 }}>
            <Search size={17} />
            <input className="input" placeholder="Tìm hội viên, SĐT, mã thẻ..." value={q} onChange={(e) => setQ(e.target.value)} />
          </div>
        </div>
        <div className="table-wrap">
          <table>
            <thead><tr><th>Hội viên</th><th>Chi nhánh</th><th>Vào</th><th>Ra</th><th>Hình thức</th><th>Kết quả</th><th>Ghi chú</th></tr></thead>
            <tbody>
              {visibleList.slice(0, 200).map((c) => {
                const isManual = c.method.toLowerCase() === 'manual';
                return (
                  <tr key={c.id}>
                    <td>
                      <div className="row">
                        <Avatar user={{ fullName: c.memberName, avatarColor: '#7c5cff' }} size="sm" />
                        <div><b>{c.memberName}</b><div className="small dim">{c.cardCode}</div></div>
                      </div>
                    </td>
                    <td className="small">{c.branchName}</td>
                    <td className="small">{fmtDateTime(c.checkInAt)}</td>
                    <td className="small">
                      {c.checkOutAt ? (
                        <>{fmtTime(c.checkOutAt)} {c.isAutoCheckout && <Badge color="gray" plain>Tự động</Badge>}</>
                      ) : (
                        <div className="row" style={{ gap: 6 }}>
                          <Badge color="green">Đang tập</Badge>
                          <button className="btn sm" onClick={() => handleCheckoutById(c.id)}>Check-out</button>
                        </div>
                      )}
                    </td>
                    <td>{isManual ? <Badge color="amber" plain>Thủ công</Badge> : <Badge color="blue" plain>{c.method}</Badge>}</td>
                    <td><Badge color="green">Hợp lệ</Badge></td>
                    <td className="small muted">
                      {c.note || ''}
                      {isManual && c.recordedByName ? ` · NV ${c.recordedByName}` : ''}
                      {c.attendedClassName ? ` · Lớp: ${c.attendedClassName}` : ''}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          {!loading && visibleList.length === 0 && <Empty text="Không có dữ liệu" icon={<History size={40} />} />}
        </div>
      </>
    );
  }

  const list = db.checkins.filter((c) => {
    const dStr = new Date(c.checkInAt).toLocaleDateString('sv-SE');
    return (br === 'all' || c.branchId === br) && (res === 'all' || c.result === res) && (method === 'all' || c.method === method) && (!fromDate || dStr >= fromDate) && (!toDate || dStr <= toDate) && (!q || L.userById(db, c.memberId)?.fullName.toLowerCase().includes(q.toLowerCase()) || L.userById(db, c.memberId)?.cardCode?.toLowerCase().includes(q.toLowerCase()));
  });
  const exportCsv = () => {
    const rows = [['Hội viên', 'Mã thẻ', 'Chi nhánh', 'Vào', 'Ra', 'Hình thức', 'Kết quả', 'Lý do', 'Nhân viên']].concat(
      list.map((c) => [L.userById(db, c.memberId)?.fullName ?? '', L.userById(db, c.memberId)?.cardCode ?? '', L.branchById(db, c.branchId)?.name ?? '', fmtDateTime(c.checkInAt), fmtDateTime(c.checkOutAt), c.method, c.result, c.denyReason ?? c.reason ?? '', L.userById(db, c.staffId)?.fullName ?? '']),
    );
    const blob = new Blob(['\ufeff' + rows.map((r) => r.map((x) => `"${x}"`).join(',')).join('\n')], { type: 'text/csv' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = 'lich-su-checkin.csv';
    a.click();
  };
  return (
    <>
      <PageHead title="Lịch sử check-in" desc={`${list.length} lượt · ${list.filter((c) => c.result === 'denied').length} bị từ chối · ${list.filter((c) => c.method === 'manual').length} nhập thủ công`} actions={<button className="btn" onClick={exportCsv}><Download size={16} /> Xuất CSV</button>} />
      <div className="row wrap mb16">
        {isAdmin && <select className="input" style={{ width: 200 }} value={br} onChange={(e) => setBr(e.target.value)}><option value="all">Tất cả chi nhánh</option>{db.branches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}</select>}
        <select className="input" style={{ width: 160 }} value={res} onChange={(e) => setRes(e.target.value as typeof res)}><option value="all">Mọi kết quả</option><option value="success">Hợp lệ</option><option value="denied">Bị từ chối</option></select>
        <select className="input" style={{ width: 160 }} value={method} onChange={(e) => setMethod(e.target.value as typeof method)}><option value="all">Mọi hình thức</option><option value="card">Quét thẻ</option><option value="manual">Thủ công</option></select>
        <input type="date" className="input" style={{ width: 155 }} title="Từ ngày" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
        <input type="date" className="input" style={{ width: 155 }} title="Đến ngày" value={toDate} onChange={(e) => setToDate(e.target.value)} />
        <div className="input-icon grow" style={{ minWidth: 200 }}><Search size={17} /><input className="input" placeholder="Tìm hội viên..." value={q} onChange={(e) => setQ(e.target.value)} /></div>
      </div>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Hội viên</th><th>Chi nhánh</th><th>Vào</th><th>Ra</th><th>Hình thức</th><th>Kết quả</th><th>Ghi chú</th></tr></thead>
          <tbody>
            {list.slice(0, 200).map((c) => {
              const m = L.userById(db, c.memberId);
              return (
                <tr key={c.id}>
                  <td><div className="row"><Avatar user={m} size="sm" /><div><b>{m?.fullName}</b><div className="small dim">{m?.cardCode}</div></div></div></td>
                  <td className="small">{L.branchById(db, c.branchId)?.name}</td>
                  <td className="small">{fmtDateTime(c.checkInAt)}</td>
                  <td className="small">{c.checkOutAt ? <>{fmtTime(c.checkOutAt)} {c.checkoutMethod === 'auto' && <Badge color="gray" plain>Tự động</Badge>}{c.checkoutMethod === 'manual' && <Badge color="amber" plain>Thủ công</Badge>}</> : c.result === 'success' ? <Badge color="green">Đang tập</Badge> : '—'}</td>
                  <td>{c.method === 'card' ? <Badge color="blue" plain>Quét thẻ</Badge> : <Badge color="amber" plain>Thủ công</Badge>}</td>
                  <td><Badge color={c.result === 'success' ? 'green' : 'red'}>{c.result === 'success' ? 'Hợp lệ' : 'Từ chối'}</Badge></td>
                  <td className="small muted">{c.denyReason ?? (c.method === 'manual' ? `${c.reason} · NV ${L.userById(db, c.staffId)?.fullName}` : '')}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
        {list.length === 0 && <Empty text="Không có dữ liệu" icon={<History size={40} />} />}
      </div>
    </>
  );
}

/* ================= Freeze ================= */
export function StaffFreeze() {
  const { db, user, act, toast } = useApp();
  const isAdmin = user!.role === 'admin';
  const [br, setBr] = useState(isAdmin ? 'all' : user!.branchId ?? 'all');
  const [tab, setTab] = useState<'pending' | 'done'>('pending');
  const [reject, setReject] = useState<string | null>(null);
  const [apiMode, setApiMode] = useState<boolean>(!!getAuthToken());
  const [apiBranches, setApiBranches] = useState<BranchApiDto[]>([]);
  const [apiList, setApiList] = useState<ApiFreezeRequestDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);

  const loadFreezes = useCallback(async () => {
    if (!getAuthToken()) {
      setApiMode(false);
      return;
    }
    setLoading(true);
    try {
      const [brList, data] = await Promise.all([
        isAdmin ? branchesApi.getAll().catch(() => [] as BranchApiDto[]) : Promise.resolve([] as BranchApiDto[]),
        membershipPlansApi.getAllFreezeRequests(undefined, br === 'all' ? undefined : br),
      ]);
      if (isAdmin) setApiBranches(brList);
      setApiList(data);
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) setApiMode(false);
      else toast((err as Error).message, 'error');
    } finally {
      setLoading(false);
    }
  }, [br, isAdmin, toast]);

  useEffect(() => {
    loadFreezes();
  }, [loadFreezes]);

  const handleApiFreeze = async (id: string, approve: boolean, note?: string, days?: number) => {
    try {
      await membershipPlansApi.handleFreezeRequest(id, { approve, note });
      toast(
        approve ? `Đã duyệt – hạn gói được cộng thêm ${days ?? ''} ngày` : 'Đã từ chối yêu cầu',
        approve ? 'success' : 'info',
      );
      await loadFreezes();
      emitAppDataChanged();
    } catch (err) {
      toast((err as Error).message, 'error');
    }
  };

  if (apiMode) {
    const pendingList = apiList.filter((f) => f.status.toLowerCase() === 'pending');
    const doneList = apiList.filter((f) => f.status.toLowerCase() !== 'pending');
    const shown = tab === 'pending' ? pendingList : doneList;

    return (
      <>
        <PageHead
          title="Yêu cầu tạm ngưng (freeze)"
          actions={
            <div className="row wrap" style={{ gap: 8 }}>
              {isAdmin && (
                <select className="input" style={{ width: 200 }} value={br} onChange={(e) => setBr(e.target.value)}>
                  <option value="all">Tất cả chi nhánh</option>
                  {apiBranches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
                </select>
              )}
              <button className="btn sm" onClick={loadFreezes} disabled={loading}>
                <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
              </button>
            </div>
          }
        />
        <Tabs
          value={tab}
          onChange={setTab}
          tabs={[
            { id: 'pending', label: 'Chờ duyệt', count: pendingList.length },
            { id: 'done', label: 'Đã xử lý' },
          ]}
        />
        {shown.length === 0 ? (
          <div className="card"><Empty text="Không có yêu cầu" icon={<Snowflake size={40} />} /></div>
        ) : (
          <div className="grid g2">
            {shown.map((f) => {
              const stLower = f.status.toLowerCase();
              const badge: [string, string] = stLower === 'approved' ? ['Đã duyệt', 'green'] : stLower === 'rejected' ? ['Từ chối', 'red'] : ['Chờ duyệt', 'amber'];
              return (
                <div className="card" key={f.id}>
                  <div className="row">
                    <Avatar user={{ fullName: f.memberName, avatarColor: '#3fa9ff' }} />
                    <div className="grow">
                      <b>{f.memberName}</b>
                      <div className="small dim">{f.memberPhone || '—'} · gửi {fmtDateTime(f.createdAt)}</div>
                    </div>
                    <Badge color={badge[1]}>{badge[0]}</Badge>
                  </div>
                  <div className="mt16">
                    <div className="kv"><span>Gói</span><span>{f.planName}{f.branchName ? ` · ${f.branchName}` : ''} (HSD {fmtDate(f.planEndDate.slice(0, 10))})</span></div>
                    <div className="kv"><span>Khoảng tạm ngưng</span><span>{fmtDate(f.fromDate.slice(0, 10))} → {fmtDate(f.toDate.slice(0, 10))} ({f.days} ngày)</span></div>
                    <div className="kv"><span>Đã dùng</span><span>{f.freezeCountUsed}/{f.maxFreezeTimes} lần · {f.freezeDaysUsed}/{f.maxFreezeDays} ngày</span></div>
                    {stLower === 'pending' && (
                      <div className="kv">
                        <span>Lịch bị ảnh hưởng</span>
                        <span style={{ color: f.affectedBookingsCount ? '#ffc857' : undefined }}>{f.affectedBookingsCount} lịch sẽ tự hủy</span>
                      </div>
                    )}
                    <div className="kv"><span>Lý do</span><span>{f.reason}</span></div>
                    {stLower !== 'pending' && (
                      <>
                        <div className="kv">
                          <span>Xử lý bởi</span>
                          <span>{f.handledByName || 'Nhân viên lễ tân'}{f.handledAt ? ` · ${fmtDateTime(f.handledAt)}` : ''}</span>
                        </div>
                        {f.note && <div className="kv"><span>Ghi chú xử lý</span><span>{f.note}</span></div>}
                      </>
                    )}
                  </div>
                  {stLower === 'pending' && (
                    <div className="row mt16" style={{ justifyContent: 'flex-end' }}>
                      <button className="btn danger sm" onClick={() => setReject(f.id)}><X size={14} /> Từ chối</button>
                      <button className="btn success sm" onClick={() => handleApiFreeze(f.id, true, undefined, f.days)} id={`approve-${f.id}`}>
                        <Check size={14} /> Duyệt
                      </button>
                    </div>
                  )}
                </div>
              );
            })}
          </div>
        )}
        {reject && (
          <ReasonModal
            title="Từ chối yêu cầu freeze"
            label="Lý do"
            confirmText="Từ chối"
            danger
            required
            onClose={() => setReject(null)}
            onConfirm={(r) => {
              const id = reject;
              setReject(null);
              handleApiFreeze(id, false, r);
            }}
          />
        )}
      </>
    );
  }

  const list = db.freezeRequests.filter((f) => (tab === 'pending' ? f.status === 'pending' : f.status !== 'pending'));
  return (
    <>
      <PageHead title="Yêu cầu tạm ngưng (freeze)" />
      <Tabs value={tab} onChange={setTab} tabs={[{ id: 'pending', label: 'Chờ duyệt', count: db.freezeRequests.filter((f) => f.status === 'pending').length }, { id: 'done', label: 'Đã xử lý' }]} />
      {list.length === 0 ? <div className="card"><Empty text="Không có yêu cầu" icon={<Snowflake size={40} />} /></div> : (
        <div className="grid g2">
          {list.map((f) => {
            const m = L.userById(db, f.memberId);
            const ms = db.memberships.find((x) => x.id === f.membershipId)!;
            const p = L.planById(db, ms.planId)!;
            const affected = db.classBookings.filter((b) => b.memberId === f.memberId && ['booked', 'waitlist'].includes(b.status) && (() => { const s = L.sessionById(db, b.sessionId)!; return s.date >= f.startDate && s.date <= f.endDate; })()).length + db.ptBookings.filter((b) => b.memberId === f.memberId && ['pending', 'confirmed'].includes(b.status) && new Date(b.startAt).toLocaleDateString('sv-SE') >= f.startDate && new Date(b.startAt).toLocaleDateString('sv-SE') <= f.endDate).length;
            return (
              <div className="card" key={f.id}>
                <div className="row"><Avatar user={m} /><div className="grow"><b>{m?.fullName}</b><div className="small dim">{m?.phone} · gửi {fmtDateTime(f.createdAt)}</div></div><Badge color={reqLabel[f.status][1]}>{reqLabel[f.status][0]}</Badge></div>
                <div className="mt16">
                  <div className="kv"><span>Gói</span><span>{p.name} (HSD {fmtDate(ms.endDate)})</span></div>
                  <div className="kv"><span>Khoảng tạm ngưng</span><span>{fmtDate(f.startDate)} → {fmtDate(f.endDate)} ({f.days} ngày)</span></div>
                  <div className="kv"><span>Đã dùng</span><span>{ms.freezeCountUsed}/{p.maxFreezeTimes} lần · {ms.freezeDaysUsed}/{p.maxFreezeDays} ngày</span></div>
                  {f.status === 'pending' && <div className="kv"><span>Lịch bị ảnh hưởng</span><span style={{ color: affected ? '#ffc857' : undefined }}>{affected} lịch sẽ tự hủy</span></div>}
                  <div className="kv"><span>Lý do</span><span>{f.reason}</span></div>
                  {f.status !== 'pending' && <div className="kv"><span>Xử lý bởi</span><span>{L.userById(db, f.handledBy)?.fullName} · {fmtDateTime(f.handledAt)}{f.note ? ` · ${f.note}` : ''}</span></div>}
                </div>
                {f.status === 'pending' && (
                  <div className="row mt16" style={{ justifyContent: 'flex-end' }}>
                    <button className="btn danger sm" onClick={() => setReject(f.id)}><X size={14} /> Từ chối</button>
                    <button className="btn success sm" onClick={() => act((d) => L.handleFreeze(d, f.id, user!.id, true, ''), 'Đã duyệt – hạn gói được cộng thêm ' + f.days + ' ngày')} id={`approve-${f.id}`}><Check size={14} /> Duyệt</button>
                  </div>
                )}
              </div>
            );
          })}
        </div>
      )}
      {reject && <ReasonModal title="Từ chối yêu cầu freeze" label="Lý do" confirmText="Từ chối" danger required onClose={() => setReject(null)} onConfirm={(r) => { act((d) => L.handleFreeze(d, reject, user!.id, false, r), 'Đã từ chối yêu cầu'); setReject(null); }} />}
    </>
  );
}

/* ================= Thiết bị (lễ tân & admin) ================= */
/* ================= Thiết bị (lễ tân & admin) ================= */
type BadgeColor = Parameters<typeof Badge>[0]['color'];

const getEqInfo = (status: string): [string, BadgeColor] =>
  (eqLabel as Record<string, [string, BadgeColor]>)[status] ?? [status, 'gray'];

const getReportInfo = (status: string): [string, BadgeColor] =>
  (reportLabel as Record<string, [string, BadgeColor]>)[status] ?? [status, 'gray'];

const ALL_EQ_STATUSES: EquipmentStatus[] = ['active', 'broken', 'repairing', 'retired'];

const getEquipmentTransitionRule = (
  eq: Equipment,
  target: EquipmentStatus,
  activeIssueCount: number,
): { allowed: boolean; reason?: string } => {
  if (target === eq.status) return { allowed: false, reason: 'Trạng thái hiện tại' };
  if (eq.status === 'retired') return { allowed: false, reason: 'Thiết bị đã thanh lý, không thể thay đổi trạng thái' };
  if (eq.status === 'active' && target === 'retired') {
    return {
      allowed: false,
      reason: 'Không thanh lý trực tiếp thiết bị đang hoạt động tốt; hãy chuyển sang Đang sửa hoặc Hỏng trước',
    };
  }
  if (eq.status === 'broken' && target === 'active') {
    return {
      allowed: false,
      reason: activeIssueCount > 0
        ? 'Cần xử lý phiếu sự cố hoặc chuyển sang Đang sửa trước'
        : 'Cần chuyển sang Đang sửa trước khi Hoạt động tốt',
    };
  }
  if (eq.status === 'repairing' && target === 'broken') {
    return {
      allowed: false,
      reason: 'Thiết bị đang sửa không thể chuyển ngược sang Hỏng; hãy hoàn tất về Hoạt động tốt hoặc chuyển Thanh lý',
    };
  }
  if (target === 'active' && activeIssueCount > 0) {
    return {
      allowed: false,
      reason: `Đang còn ${activeIssueCount} phiếu sự cố chưa xử lý xong`,
    };
  }
  return { allowed: true };
};

export function EquipmentManage() {
  const { db, user, toast } = useApp();
  const isAdmin = user!.role === 'admin';
  const [tab, setTab] = useState<'reports' | 'list' | 'summary'>(isAdmin ? 'summary' : 'reports');
  const [br, setBr] = useState(isAdmin ? 'all' : user!.branchId ?? 'all');
  const [branches, setBranches] = useState<{ id: string; name: string }[]>([]);
  const [allEqs, setAllEqs] = useState<Equipment[]>([]);
  const [allReports, setAllReports] = useState<EquipmentReport[]>([]);
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState('');
  const [upd, setUpd] = useState<EquipmentReport | null>(null);
  const [viewRep, setViewRep] = useState<EquipmentReport | null>(null);
  const [add, setAdd] = useState(false);
  const [editEq, setEditEq] = useState<Equipment | null>(null);
  const [delEq, setDelEq] = useState<Equipment | null>(null);
  const [deletingEq, setDeletingEq] = useState(false);
  const [rec, setRec] = useState(false);
  const [eqSearch, setEqSearch] = useState('');
  const [eqStatusFilter, setEqStatusFilter] = useState<'all' | EquipmentStatus>('all');
  const [pendingStatus, setPendingStatus] = useState<{
    id: string;
    name: string;
    code?: string;
    from: EquipmentStatus;
    to: EquipmentStatus;
    openIssues: number;
  } | null>(null);
  const [statusErr, setStatusErr] = useState('');
  const [updatingStatus, setUpdatingStatus] = useState(false);

  const loadData = useCallback(async () => {
    setLoading(true);
    setErr('');
    try {
      const [brList, eqList, repList] = await Promise.all([
        request<{ id: string; name: string }[]>('/branches').catch(() => db.branches),
        equipmentsApi.getAll(),
        equipmentsApi.getReports(),
      ]);
      setBranches(brList);
      setAllEqs(eqList);
      setAllReports(repList);
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Không thể tải dữ liệu thiết bị');
    } finally {
      setLoading(false);
    }
  }, [db.branches]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  const validBr = br === 'all' || branches.some((b) => b.id === br) ? br : 'all';
  const inBr = (b?: string) => validBr === 'all' || !b || b === validBr;
  const reports = allReports.filter((r) => inBr(r.branchId ?? allEqs.find((e) => e.id === r.equipmentId)?.branchId));
  const eqs = allEqs.filter((e) => inBr(e.branchId));
  const filteredEqs = eqs.filter((e) => {
    if (eqStatusFilter !== 'all' && e.status !== eqStatusFilter) return false;
    if (eqSearch.trim()) {
      const term = eqSearch.trim().toLowerCase();
      return e.name.toLowerCase().includes(term) || e.code.toLowerCase().includes(term) || e.category.toLowerCase().includes(term);
    }
    return true;
  });

  const branchName = (id?: string) =>
    branches.find((b) => b.id === id)?.name ?? L.branchById(db, id ?? '')?.name ?? '—';

  const confirmDeleteEquipment = async () => {
    if (!delEq) return;
    setDeletingEq(true);
    try {
      const res = await equipmentsApi.remove(delEq.id);
      toast(res.message || 'Đã xóa thiết bị', 'success');
      setDelEq(null);
      await loadData();
      emitAppDataChanged();
    } catch (e) {
      toast(e instanceof Error ? e.message : 'Xóa thiết bị thất bại', 'error');
    } finally {
      setDeletingEq(false);
    }
  };

  const confirmChangeStatus = async () => {
    if (!pendingStatus) return;
    setUpdatingStatus(true);
    setErr('');
    setStatusErr('');
    try {
      const updated = await equipmentsApi.updateStatus(pendingStatus.id, pendingStatus.to);
      setAllEqs((prev) => prev.map((item) => (item.id === updated.id ? { ...item, status: updated.status } : item)));
      setPendingStatus(null);
      await loadData();
      emitAppDataChanged();
    } catch (e) {
      setStatusErr(e instanceof Error ? e.message : 'Cập nhật trạng thái thất bại');
    } finally {
      setUpdatingStatus(false);
    }
  };

  return (
    <>
      <PageHead
        title="Thiết bị & sự cố"
        actions={<>
          {isAdmin && (
            <select className="input" style={{ width: 200 }} value={br} onChange={(e) => setBr(e.target.value)}>
              <option value="all">Tất cả chi nhánh</option>
              {branches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          )}
          <button className="btn" onClick={() => setRec(true)} id="record-broken"><Wrench size={16} /> Ghi nhận sự cố</button>
          {isAdmin && <button className="btn primary" onClick={() => setAdd(true)} id="add-equipment"><Plus size={16} /> Thêm thiết bị</button>}
        </>}
      />

      {err && <div className="card mb16" style={{ borderColor: 'var(--red)', color: 'var(--red)', padding: 12 }}>{err}</div>}

      <Tabs
        value={tab}
        onChange={setTab}
        tabs={[
          ...(isAdmin ? [{ id: 'summary' as const, label: 'Tổng quan' }] : []),
          { id: 'reports', label: 'Phản ánh / sự cố', count: reports.filter((r) => r.status === 'pending').length },
          { id: 'list', label: 'Danh sách thiết bị' },
        ]}
      />

      {loading ? (
        <div className="card" style={{ padding: 24 }}>Đang tải dữ liệu thiết bị...</div>
      ) : (
        <>
          {tab === 'summary' && (
            <>
              <div className="grid g4 mb16">
                {ALL_EQ_STATUSES.map((s) => (
                  <StatCard
                    key={s}
                    icon={<Wrench size={22} />}
                    label={getEqInfo(s)[0]}
                    value={eqs.filter((e) => e.status === s).length}
                    color={{ active: '#2ed47a', broken: '#ff4d6d', repairing: '#ffb020', retired: '#6d7290' }[s]}
                  />
                ))}
              </div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Chi nhánh</th><th>Tổng</th><th>Hoạt động</th><th>Hỏng</th><th>Đang sửa</th><th>Thanh lý</th><th>Sự cố mở</th><th>Tỷ lệ sẵn sàng</th></tr></thead>
                  <tbody>
                    {branches.map((b) => {
                      const l = allEqs.filter((e) => e.branchId === b.id);
                      const act2 = l.filter((e) => e.status === 'active').length;
                      const usable = l.filter((e) => e.status !== 'retired').length;
                      const openReps = allReports.filter(
                        (r) => (r.branchId ?? allEqs.find((e) => e.id === r.equipmentId)?.branchId) === b.id && ['pending', 'in_progress'].includes(r.status),
                      ).length;
                      return (
                        <tr key={b.id}>
                          <td><b>{b.name}</b></td>
                          <td>{l.length}</td>
                          <td>{act2}</td>
                          <td style={{ color: '#ff8aa0' }}>{l.filter((e) => e.status === 'broken').length}</td>
                          <td style={{ color: '#ffc857' }}>{l.filter((e) => e.status === 'repairing').length}</td>
                          <td>{l.filter((e) => e.status === 'retired').length}</td>
                          <td>{openReps}</td>
                          <td><b>{usable ? Math.round((act2 / usable) * 100) : 0}%</b></td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </>
          )}

          {tab === 'reports' && (reports.length === 0 ? <div className="card"><Empty text="Không có phản ánh" /></div> : (
            <div className="table-wrap">
              <table>
                <thead><tr><th>Thiết bị</th><th>Chi nhánh</th><th>Người báo</th><th>Mô tả</th><th>Thời gian</th><th>Trạng thái</th><th></th></tr></thead>
                <tbody>
                  {reports.map((r) => {
                    const e = allEqs.find((x) => x.id === r.equipmentId);
                    const [repText, repColor] = getReportInfo(r.status);
                    const lastNote = r.updates?.at(-1)?.note;
                    return (
                      <tr key={r.id}>
                        <td><b>{e?.name ?? 'Thiết bị'}</b><div className="small dim">{e?.code}</div></td>
                        <td className="small">{branchName(r.branchId ?? e?.branchId)}</td>
                        <td className="small">{r.reporterName || 'Nhân viên'}</td>
                        <td className="small muted" style={{ maxWidth: 260 }}>
                          {r.description}
                          {lastNote && lastNote !== r.description && <div className="dim">{lastNote}</div>}
                        </td>
                        <td className="small">{fmtDateTime(r.createdAt)}</td>
                        <td><Badge color={repColor}>{repText}</Badge></td>
                        <td>
                          <div className="row" style={{ gap: 6 }}>
                            <button className="btn ghost sm" onClick={() => setViewRep(r)} title="Xem nhật ký xử lý">Chi tiết</button>
                            {r.status !== 'resolved' && r.status !== 'rejected' && (
                              <button className="btn sm" onClick={() => setUpd(r)} id={`update-${r.id}`}>Cập nhật</button>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          ))}

          {tab === 'list' && (
            <>
              <div className="row wrap mb12" style={{ gap: 8 }}>
                <div className="input-icon grow" style={{ maxWidth: 320 }}>
                  <Search size={16} />
                  <input className="input" placeholder="Tìm theo mã, tên, loại thiết bị..." value={eqSearch} onChange={(e) => setEqSearch(e.target.value)} />
                </div>
                <select className="input" style={{ width: 180 }} value={eqStatusFilter} onChange={(e) => setEqStatusFilter(e.target.value as 'all' | EquipmentStatus)}>
                  <option value="all">Mọi tình trạng</option>
                  {ALL_EQ_STATUSES.map((s) => (
                    <option key={s} value={s}>{getEqInfo(s)[0]}</option>
                  ))}
                </select>
              </div>
              {isAdmin && (
                <div className="small dim mb12">
                  Quy tắc chuyển trạng thái: Hoạt động tốt → Đang sửa / Hỏng · Hỏng → Đang sửa / Thanh lý · Đang sửa → Hoạt động tốt (khi hết sự cố mở) / Thanh lý · Thanh lý → Đã khóa.
                </div>
              )}
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Mã</th><th>Thiết bị</th><th>Loại</th><th>Chi nhánh</th><th>Ngày nhập</th><th>Tình trạng</th>{isAdmin && <th>Đổi trạng thái</th>}{isAdmin && <th>Thao tác</th>}</tr></thead>
                  <tbody>
                    {filteredEqs.map((e) => {
                      const [eqText, eqColor] = getEqInfo(e.status);
                      const openIssuesOnEq = allReports.filter(
                        (r) => r.equipmentId === e.id && (r.status === 'pending' || r.status === 'in_progress')
                      ).length;
                      return (
                        <tr key={e.id}>
                          <td className="small" style={{ fontFamily: 'monospace' }}>{e.code}</td>
                          <td><b>{e.name}</b></td>
                          <td className="small">{e.category}</td>
                          <td className="small">{branchName(e.branchId)}</td>
                          <td className="small">{fmtDate(e.addedAt)}</td>
                          <td>
                            <Badge color={eqColor}>{eqText}</Badge>
                            {openIssuesOnEq > 0 && <div className="small dim mt4">{openIssuesOnEq} sự cố đang mở</div>}
                          </td>
                          {isAdmin && (
                            <td>
                              {e.status === 'retired' ? (
                                <span className="small dim">Đã khóa</span>
                              ) : (
                                <select
                                  className="input"
                                  style={{ width: 195, padding: '6px 10px' }}
                                  value={e.status}
                                  onChange={(ev) => {
                                    const next = ev.target.value as EquipmentStatus;
                                    const rule = getEquipmentTransitionRule(e, next, openIssuesOnEq);
                                    if (!rule.allowed) {
                                      if (next !== e.status && rule.reason) setErr(rule.reason);
                                      return;
                                    }
                                    setErr('');
                                    setStatusErr('');
                                    setPendingStatus({
                                      id: e.id,
                                      name: e.name,
                                      code: e.code,
                                      from: e.status,
                                      to: next,
                                      openIssues: openIssuesOnEq,
                                    });
                                  }}
                                >
                                  {ALL_EQ_STATUSES.map((s) => {
                                    const rule = getEquipmentTransitionRule(e, s, openIssuesOnEq);
                                    const disabled = s !== e.status && !rule.allowed;
                                    return (
                                      <option key={s} value={s} disabled={disabled} title={rule.reason}>
                                        {getEqInfo(s)[0]}{disabled ? ' (Bị khóa)' : ''}
                                      </option>
                                    );
                                  })}
                                </select>
                              )}
                            </td>
                          )}
                          {isAdmin && (
                            <td>
                              <div className="row" style={{ gap: 6 }}>
                                <button className="btn ghost sm" title="Sửa thiết bị" onClick={() => setEditEq(e)}><Pencil size={14} /></button>
                                <button className="btn danger sm" title="Xóa / Thanh lý" onClick={() => setDelEq(e)}><Trash2 size={14} /></button>
                              </div>
                            </td>
                          )}
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </>
          )}
        </>
      )}

      {pendingStatus && (
        <Modal
          title="Xác nhận đổi trạng thái thiết bị"
          onClose={() => { if (!updatingStatus) { setPendingStatus(null); setStatusErr(''); } }}
          footer={
            <>
              <button className="btn" disabled={updatingStatus} onClick={() => { setPendingStatus(null); setStatusErr(''); }}>Hủy</button>
              <button
                className={`btn ${pendingStatus.to === 'retired' ? 'danger' : 'primary'}`}
                disabled={updatingStatus}
                onClick={confirmChangeStatus}
                id="confirm-change-eq-status"
              >
                {updatingStatus ? 'Đang lưu...' : 'Đồng ý đổi'}
              </button>
            </>
          }
        >
          {statusErr && <div className="small mb12" style={{ color: 'var(--red)' }}>{statusErr}</div>}
          <p className="mb12">
            Bạn có chắc chắn muốn đổi trạng thái thiết bị <b>{pendingStatus.name}</b>
            {pendingStatus.code ? ` (${pendingStatus.code})` : ''}?
          </p>
          <div className="row" style={{ gap: 8, alignItems: 'center' }}>
            <Badge color={getEqInfo(pendingStatus.from)[1]}>{getEqInfo(pendingStatus.from)[0]}</Badge>
            <span>→</span>
            <Badge color={getEqInfo(pendingStatus.to)[1]}>{getEqInfo(pendingStatus.to)[0]}</Badge>
          </div>
          {pendingStatus.to === 'retired' && (
            <p className="small mt12" style={{ color: 'var(--red)' }}>
              ⚠️ Lưu ý: Sau khi chuyển sang <b>Thanh lý</b>, thiết bị sẽ bị khóa vĩnh viễn và không thể đổi lại trạng thái khác
              {pendingStatus.openIssues > 0 ? ` (${pendingStatus.openIssues} phiếu sự cố đang mở sẽ tự động đóng).` : '.'}
            </p>
          )}
        </Modal>
      )}

      {upd && <UpdateReportModal report={upd} onClose={() => setUpd(null)} onSaved={loadData} />}
      {viewRep && (
        <Modal title="Nhật ký xử lý sự cố thiết bị" onClose={() => setViewRep(null)}>
          <div className="col" style={{ gap: 10 }}>
            <div className="card" style={{ background: 'var(--surface-2)', padding: 12 }}>
              <div className="kv"><span>Thiết bị</span><b>{allEqs.find((x) => x.id === viewRep.equipmentId)?.name ?? 'Thiết bị'}</b></div>
              <div className="kv"><span>Người báo</span><span>{viewRep.reporterName || 'Nhân viên'}</span></div>
              <div className="kv"><span>Thời gian báo</span><span>{fmtDateTime(viewRep.createdAt)}</span></div>
              <div className="kv"><span>Mô tả sự cố</span><span>{viewRep.description}</span></div>
            </div>
            <h3>Lịch sử xử lý ({viewRep.updates.length})</h3>
            {viewRep.updates.length === 0 ? (
              <div className="small muted">Chưa có cập nhật xử lý nào.</div>
            ) : (
              viewRep.updates.map((u, idx) => (
                <div className="list-item" key={idx}>
                  <div className="grow">
                    <b>{u.byName || 'Nhân viên'}</b> · <span className="small dim">{fmtDateTime(u.at)}</span>
                    <div className="small muted mt4">{u.note || '—'}</div>
                  </div>
                  <Badge color={getReportInfo(u.status)[1]}>{getReportInfo(u.status)[0]}</Badge>
                </div>
              ))
            )}
          </div>
        </Modal>
      )}
      {add && <AddEquipmentModal branches={branches} existingCount={(bid) => allEqs.filter((e) => e.branchId === bid).length} onClose={() => setAdd(false)} onSaved={loadData} />}
      {editEq && <EditEquipmentModal equipment={editEq} branches={branches} onClose={() => setEditEq(null)} onSaved={loadData} />}
      {delEq && (
        <Modal
          title="Xác nhận xóa / thanh lý thiết bị"
          onClose={() => !deletingEq && setDelEq(null)}
          footer={
            <>
              <button className="btn" disabled={deletingEq} onClick={() => setDelEq(null)}>Hủy</button>
              <button className="btn danger" disabled={deletingEq} onClick={confirmDeleteEquipment}>
                {deletingEq ? 'Đang xử lý...' : 'Xác nhận'}
              </button>
            </>
          }
        >
          <p>Bạn có chắc chắn muốn xóa hoặc thanh lý thiết bị <b>{delEq.name}</b> ({delEq.code})?</p>
          <p className="small muted mt8">Nếu thiết bị đã có lịch sử bảo trì/sự cố, hệ thống sẽ chuyển sang trạng thái Thanh lý thay vì xóa cứng.</p>
        </Modal>
      )}
      {rec && <RecordBrokenModal equipments={eqs.filter((e) => e.status === 'active')} onClose={() => setRec(false)} onSaved={loadData} />}
    </>
  );
}

function UpdateReportModal({ report, onClose, onSaved }: { report: EquipmentReport; onClose: () => void; onSaved: () => Promise<void> }) {
  const allowedStatuses: ReportStatus[] = report.status === 'pending' ? ['in_progress', 'resolved', 'rejected'] : ['resolved', 'rejected'];
  const [status, setStatus] = useState<ReportStatus>(report.status === 'pending' ? 'in_progress' : 'resolved');
  const [note, setNote] = useState('');
  const [saving, setSaving] = useState(false);
  const [err, setErr] = useState('');
  const noteRequired = status === 'resolved' || status === 'rejected';

  const save = async () => {
    if (noteRequired && !note.trim()) {
      setErr('Vui lòng nhập ghi chú kết quả xử lý');
      return;
    }
    setSaving(true);
    setErr('');
    try {
      await equipmentsApi.updateReportStatus(report.id, status, note.trim());
      await onSaved();
      emitAppDataChanged();
      onClose();
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Cập nhật thất bại');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title="Cập nhật xử lý sự cố"
      onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>Hủy</button>
        <button className="btn primary" disabled={saving || (noteRequired && !note.trim())} onClick={save} id="report-save">{saving ? 'Đang lưu...' : 'Lưu'}</button>
      </>}
    >
      {err && <div className="small mb12" style={{ color: 'var(--red)' }}>{err}</div>}
      <div className="field">
        <label>Trạng thái</label>
        <div className="chips">
          {allowedStatuses.map((s) => (
            <button key={s} className={`chip ${status === s ? 'on' : ''}`} onClick={() => setStatus(s)}>{getReportInfo(s)[0]}</button>
          ))}
        </div>
      </div>
      <div className="field mt16">
        <label>Ghi chú quá trình xử lý {noteRequired ? '*' : ''}</label>
        <textarea className="input" value={note} onChange={(e) => setNote(e.target.value)} placeholder={noteRequired ? 'Bắt buộc nhập kết quả xử lý...' : 'VD: Đã tiếp nhận kiểm tra...'} />
      </div>
    </Modal>
  );
}

function RecordBrokenModal({ equipments, onClose, onSaved }: { equipments: Equipment[]; onClose: () => void; onSaved: () => Promise<void> }) {
  const [eq, setEq] = useState('');
  const [desc, setDesc] = useState('');
  const [saving, setSaving] = useState(false);
  const [err, setErr] = useState('');

  const save = async () => {
    setSaving(true);
    setErr('');
    try {
      await equipmentsApi.createReport({ equipmentId: eq, description: desc.trim() });
      await onSaved();
      emitAppDataChanged();
      onClose();
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Ghi nhận thất bại');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title="Ghi nhận thiết bị hỏng"
      onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>Hủy</button>
        <button className="btn primary" disabled={!eq || !desc.trim() || saving} onClick={save}>{saving ? 'Đang lưu...' : 'Ghi nhận'}</button>
      </>}
    >
      {err && <div className="small mb12" style={{ color: 'var(--red)' }}>{err}</div>}
      <div className="field">
        <label>Thiết bị</label>
        <select className="input" value={eq} onChange={(e) => setEq(e.target.value)}>
          <option value="">— Chọn —</option>
          {equipments.map((e) => <option key={e.id} value={e.id}>{e.code ? `${e.code} · ` : ''}{e.name}</option>)}
        </select>
      </div>
      <div className="field mt16">
        <label>Tình trạng</label>
        <textarea className="input" value={desc} onChange={(e) => setDesc(e.target.value)} />
      </div>
    </Modal>
  );
}

function AddEquipmentModal({
  branches,
  existingCount,
  onClose,
  onSaved,
}: {
  branches: { id: string; name: string }[];
  existingCount: (branchId: string) => number;
  onClose: () => void;
  onSaved: () => Promise<void>;
}) {
  const [f, setF] = useState({ name: '', category: 'Cardio', branchId: branches[0]?.id ?? '', qty: 1 });
  const [saving, setSaving] = useState(false);
  const [err, setErr] = useState('');

  const save = async () => {
    if (!f.name.trim()) return setErr('Nhập tên thiết bị');
    if (!f.branchId) return setErr('Chọn chi nhánh');

    setSaving(true);
    setErr('');
    try {
      const base = existingCount(f.branchId);
      const prefix = f.branchId.slice(0, 6).toUpperCase();
      for (let i = 0; i < f.qty; i++) {
        await equipmentsApi.create({
          branchId: f.branchId,
          name: f.name.trim(),
          category: f.category,
          code: `${prefix}-${String(base + i + 1).padStart(3, '0')}`,
          status: 'active',
        });
      }
      await onSaved();
      onClose();
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Thêm thiết bị thất bại');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title="Thêm thiết bị mới"
      onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>Hủy</button>
        <button className="btn primary" disabled={saving} onClick={save} id="equipment-save">{saving ? 'Đang thêm...' : 'Thêm'}</button>
      </>}
    >
      {err && <div className="small mb12" style={{ color: 'var(--red)' }}>{err}</div>}
      <div className="form-grid">
        <div className="field full"><label>Tên thiết bị</label><input className="input" value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} id="equipment-name" /></div>
        <div className="field"><label>Loại</label><select className="input" value={f.category} onChange={(e) => setF({ ...f, category: e.target.value })}>{['Cardio', 'Sức mạnh', 'Tạ tự do', 'Phụ kiện'].map((c) => <option key={c}>{c}</option>)}</select></div>
        <div className="field"><label>Số lượng</label><input type="number" min={1} className="input" value={f.qty} onChange={(e) => setF({ ...f, qty: Math.max(1, +e.target.value) })} /></div>
        <div className="field full"><label>Chi nhánh</label><select className="input" value={f.branchId} onChange={(e) => setF({ ...f, branchId: e.target.value })}>{branches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}</select></div>
      </div>
    </Modal>
  );
}

function EditEquipmentModal({
  equipment,
  branches,
  onClose,
  onSaved,
}: {
  equipment: Equipment;
  branches: { id: string; name: string }[];
  onClose: () => void;
  onSaved: () => Promise<void>;
}) {
  const [f, setF] = useState({ name: equipment.name, category: equipment.category, branchId: equipment.branchId });
  const [saving, setSaving] = useState(false);
  const [err, setErr] = useState('');

  const save = async () => {
    if (!f.name.trim()) return setErr('Nhập tên thiết bị');
    setSaving(true);
    setErr('');
    try {
      await equipmentsApi.update(equipment.id, {
        name: f.name.trim(),
        category: f.category,
        branchId: f.branchId,
      });
      await onSaved();
      onClose();
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Cập nhật thất bại');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title={`Chỉnh sửa thiết bị (${equipment.code})`}
      onClose={onClose}
      footer={
        <>
          <button className="btn" onClick={onClose}>Hủy</button>
          <button className="btn primary" disabled={saving} onClick={save}>{saving ? 'Đang lưu...' : 'Lưu'}</button>
        </>
      }
    >
      {err && <div className="small mb12" style={{ color: 'var(--red)' }}>{err}</div>}
      <div className="form-grid">
        <div className="field full"><label>Tên thiết bị</label><input className="input" value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} /></div>
        <div className="field"><label>Loại</label><select className="input" value={f.category} onChange={(e) => setF({ ...f, category: e.target.value })}>{['Cardio', 'Sức mạnh', 'Tạ tự do', 'Phụ kiện'].map((c) => <option key={c}>{c}</option>)}</select></div>
        <div className="field"><label>Chi nhánh</label><select className="input" value={f.branchId} onChange={(e) => setF({ ...f, branchId: e.target.value })}>{branches.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}</select></div>
      </div>
    </Modal>
  );
}

/* ================= Tra cứu hội viên ================= */
export function StaffMembers() {
  const { db, toast } = useApp();
  const [q, setQ] = useState('');
  const [apiMode, setApiMode] = useState<boolean>(!!getAuthToken());
  const [apiMembers, setApiMembers] = useState<ApiMemberDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [detailData, setDetailData] = useState<ApiMemberDetailDto | null>(null);
  const [loadingDetail, setLoadingDetail] = useState<boolean>(false);
  const [createOpen, setCreateOpen] = useState<boolean>(false);
  const [editTarget, setEditTarget] = useState<ApiMemberDto | null>(null);

  const loadMembers = useCallback(async (searchTerm: string) => {
    if (!getAuthToken()) {
      setApiMode(false);
      return;
    }
    setLoading(true);
    try {
      const list = await checkinsApi.searchMembers(searchTerm.trim() || undefined);
      setApiMembers(list);
      setApiMode(true);
    } catch (err) {
      if (isApiNetworkError(err)) setApiMode(false);
      else toast((err as Error).message, 'error');
    } finally {
      setLoading(false);
    }
  }, [toast]);

  useEffect(() => {
    loadMembers(q);
  }, [loadMembers, q]);

  const openDetail = async (id: string) => {
    setLoadingDetail(true);
    try {
      const detail = await userService.getMemberDetail(id);
      setDetailData(detail);
    } catch (err) {
      toast((err as Error).message, 'error');
    } finally {
      setLoadingDetail(false);
    }
  };

  const term = q.trim().toLowerCase();
  const list = db.users.filter(
    (u) =>
      u.role === 'member' &&
      (!term ||
        u.fullName.toLowerCase().includes(term) ||
        u.email.toLowerCase().includes(term) ||
        u.phone.includes(term) ||
        u.cardCode?.toLowerCase().includes(term)),
  );

  return (
    <>
      <PageHead
        title="Tra cứu hội viên"
        actions={
          <div className="row" style={{ gap: 8 }}>
            {apiMode && (
              <button className="btn" onClick={() => setCreateOpen(true)} id="staff-create-member">
                <Plus size={16} /> Thêm hội viên
              </button>
            )}
            <Link to="/staff/member-cards" className="btn primary">Quản lý Cấp / Khóa Thẻ & QR</Link>
          </div>
        }
      />
      <div className="input-icon mb16" style={{ maxWidth: 420 }}>
        <Search size={17} />
        <input className="input" placeholder="Tìm theo tên, SĐT, email, mã thẻ..." value={q} onChange={(e) => setQ(e.target.value)} />
      </div>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Hội viên</th><th>Mã thẻ & Trạng thái</th><th>SĐT / Email</th><th>Gói hiện tại</th><th>Hiệu lực</th><th>Buổi PT</th><th>Trạng thái gói</th>{apiMode && <th>Thao tác</th>}</tr></thead>
          <tbody>
            {apiMode ? (
              apiMembers.map((u) => {
                const isLocked = u.userStatus === 'LOCKED';
                const cardSt = (u.cardStatus || (isLocked ? 'LOCKED' : 'ACTIVE')).toUpperCase();
                const cardColor = cardSt === 'ACTIVE' ? 'green' : cardSt === 'LOCKED' ? 'amber' : 'red';
                const msSt = u.membershipStatus?.toLowerCase();
                const msColor = msSt === 'active' ? 'green' : msSt === 'frozen' ? 'purple' : msSt === 'pending' ? 'amber' : 'gray';
                return (
                  <tr key={u.id}>
                    <td>
                      <div className="row">
                        <Avatar user={{ fullName: u.fullName, avatarColor: '#7c5cff' }} size="sm" />
                        <div><b>{u.fullName}</b> {isLocked && <Badge color="red">Khóa</Badge>}</div>
                      </div>
                    </td>
                    <td>
                      <div className="row" style={{ gap: 6 }}>
                        <span style={{ fontFamily: 'monospace', fontWeight: 700 }}>{u.cardCode || '—'}</span>
                        {u.cardCode && <Badge color={cardColor}>{cardSt}</Badge>}
                      </div>
                    </td>
                    <td className="small"><div>{u.phone || '—'}</div><div className="dim">{u.email}</div></td>
                    <td>{u.currentPlanName || '—'}</td>
                    <td className="small">{u.startDate && u.endDate ? `${fmtDate(u.startDate.slice(0, 10))} → ${fmtDate(u.endDate.slice(0, 10))}` : '—'}</td>
                    <td>{u.remainingSessions}</td>
                    <td>{u.membershipStatus ? <Badge color={msColor}>{u.membershipStatus}</Badge> : <Badge>Chưa mua</Badge>}</td>
                    <td>
                      <div className="row" style={{ gap: 6 }}>
                        <button className="btn ghost sm" onClick={() => openDetail(u.id)} disabled={loadingDetail} title="Chi tiết hội viên"><Eye size={14} /></button>
                        <button className="btn ghost sm" onClick={() => setEditTarget(u)} title="Cập nhật thông tin"><Pencil size={14} /></button>
                      </div>
                    </td>
                  </tr>
                );
              })
            ) : (
              list.map((u) => {
                const ms = L.membershipOn(db, u.id);
                const latest = L.latestPaidMembership(db, u.id);
                const st = ms ? L.membershipStatus(db, ms) : latest ? L.membershipStatus(db, latest) : null;
                const bal = L.ptBalance(db, u.id);
                const cardSt = L.activeCardOf(db, u.id)?.status ?? u.cardStatus ?? 'ACTIVE';
                return (
                  <tr key={u.id}>
                    <td><div className="row"><Avatar user={u} size="sm" /><div><b>{u.fullName}</b>{u.locked && <Badge color="red">Khóa</Badge>}</div></div></td>
                    <td><div className="row" style={{ gap: 6 }}><span style={{ fontFamily: 'monospace', fontWeight: 700 }}>{u.cardCode}</span><Badge color={cardSt === 'ACTIVE' ? 'green' : cardSt === 'LOCKED' ? 'amber' : 'red'}>{cardSt}</Badge></div></td>
                    <td className="small"><div>{u.phone}</div><div className="dim">{u.email}</div></td>
                    <td>{ms ? L.planById(db, ms.planId)?.name : '—'}</td>
                    <td className="small">{latest ? `${fmtDate(latest.startDate)} → ${fmtDate(latest.endDate)}` : '—'}</td>
                    <td>{bal.total}</td>
                    <td>{st ? <Badge color={mStatusLabel[st][1]}>{mStatusLabel[st][0]}</Badge> : <Badge>Chưa mua</Badge>}</td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
        {apiMode && !loading && apiMembers.length === 0 && <Empty text="Không tìm thấy hội viên" />}
      </div>

      {detailData && (
        <Modal wide title={`Hồ sơ hội viên · ${detailData.fullName}`} onClose={() => setDetailData(null)}>
          <div className="col" style={{ gap: 14 }}>
            <div className="card" style={{ background: 'var(--surface-2)', padding: 14 }}>
              <div className="kv"><span>Email</span><b>{detailData.email}</b></div>
              <div className="kv"><span>SĐT</span><span>{detailData.phone || '—'}</span></div>
              <div className="kv"><span>Địa chỉ</span><span>{detailData.address || '—'}</span></div>
              <div className="kv"><span>Mã thẻ</span><span style={{ fontFamily: 'monospace', fontWeight: 700 }}>{detailData.cardCode || 'Chưa cấp'} {detailData.cardStatus ? `(${detailData.cardStatus})` : ''}</span></div>
            </div>
            <div>
              <h3 className="mb8">Gói tập đã đăng ký ({detailData.memberships.length})</h3>
              {detailData.memberships.length === 0 ? <div className="small muted">Chưa có gói nào.</div> : (
                <div className="col" style={{ gap: 6 }}>
                  {detailData.memberships.map((m) => (
                    <div key={m.id} className="list-item">
                      <div className="grow">
                        <b>{m.planName}</b> <span className="small dim">· {m.branchName || 'Toàn hệ thống'}</span>
                        <div className="small muted">{fmtDate(m.startDate.slice(0, 10))} → {fmtDate(m.endDate.slice(0, 10))} · Còn {m.remainingSessions} buổi PT</div>
                      </div>
                      <Badge color={m.status.toLowerCase() === 'active' ? 'green' : m.status.toLowerCase() === 'frozen' ? 'purple' : 'gray'}>{m.status}</Badge>
                    </div>
                  ))}
                </div>
              )}
            </div>
            <div>
              <h3 className="mb8">Lịch sử check-in gần đây ({detailData.recentCheckins.length})</h3>
              {detailData.recentCheckins.length === 0 ? <div className="small muted">Chưa có lượt check-in nào.</div> : (
                <div className="col" style={{ gap: 6 }}>
                  {detailData.recentCheckins.slice(0, 8).map((c) => (
                    <div key={c.id} className="list-item small">
                      <div className="grow">
                        <b>{c.branchName}</b> · {c.method}
                        <div className="dim">{fmtDateTime(c.checkInAt)} → {c.checkOutAt ? fmtTime(c.checkOutAt) : 'Đang tập'}</div>
                      </div>
                      {c.note && <span className="dim">{c.note}</span>}
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </Modal>
      )}

      {createOpen && (
        <StaffMemberFormModal
          title="Thêm hội viên mới tại quầy"
          isCreate
          onClose={() => setCreateOpen(false)}
          onSubmit={async (form) => {
            await userService.createMemberByStaff({
              email: form.email,
              fullName: form.fullName,
              phone: form.phone || undefined,
              password: form.password || undefined,
              address: form.address || undefined,
            });
            toast('Đã tạo tài khoản hội viên và cấp thẻ mặc định', 'success');
            setCreateOpen(false);
            await loadMembers(q);
          }}
        />
      )}

      {editTarget && (
        <StaffMemberFormModal
          title={`Cập nhật hội viên · ${editTarget.fullName}`}
          initial={{ email: editTarget.email, fullName: editTarget.fullName, phone: editTarget.phone || '', address: editTarget.address || '', password: '' }}
          onClose={() => setEditTarget(null)}
          onSubmit={async (form) => {
            await userService.updateMemberByStaff(editTarget.id, {
              fullName: form.fullName,
              phone: form.phone || undefined,
              address: form.address || undefined,
            });
            toast('Đã cập nhật thông tin hội viên', 'success');
            setEditTarget(null);
            await loadMembers(q);
          }}
        />
      )}
    </>
  );
}

function StaffMemberFormModal({
  title,
  isCreate = false,
  initial,
  onClose,
  onSubmit,
}: {
  title: string;
  isCreate?: boolean;
  initial?: { email: string; fullName: string; phone: string; address: string; password: string };
  onClose: () => void;
  onSubmit: (form: { email: string; fullName: string; phone: string; address: string; password: string }) => Promise<void>;
}) {
  const [f, setF] = useState(initial ?? { email: '', fullName: '', phone: '', address: '', password: '' });
  const [saving, setSaving] = useState(false);
  const [err, setErr] = useState('');

  const handleSave = async () => {
    if (!f.fullName.trim()) return setErr('Vui lòng nhập họ tên');
    if (isCreate && !f.email.trim()) return setErr('Vui lòng nhập email');
    setSaving(true);
    setErr('');
    try {
      await onSubmit({
        email: f.email.trim(),
        fullName: f.fullName.trim(),
        phone: f.phone.trim(),
        address: f.address.trim(),
        password: f.password.trim(),
      });
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Thao tác thất bại');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title={title}
      onClose={onClose}
      footer={
        <>
          <button className="btn" onClick={onClose}>Hủy</button>
          <button className="btn primary" disabled={saving} onClick={handleSave}>{saving ? 'Đang lưu...' : 'Lưu'}</button>
        </>
      }
    >
      {err && <div className="small mb12" style={{ color: 'var(--red)' }}>{err}</div>}
      <div className="form-grid">
        {isCreate && (
          <div className="field full"><label>Email *</label><input type="email" className="input" value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} /></div>
        )}
        <div className="field full"><label>Họ tên *</label><input className="input" value={f.fullName} onChange={(e) => setF({ ...f, fullName: e.target.value })} /></div>
        <div className="field"><label>Số điện thoại</label><input className="input" value={f.phone} onChange={(e) => setF({ ...f, phone: e.target.value })} /></div>
        {isCreate && (
          <div className="field"><label>Mật khẩu (bỏ trống nếu tự sinh)</label><input type="password" className="input" value={f.password} onChange={(e) => setF({ ...f, password: e.target.value })} /></div>
        )}
        <div className="field full"><label>Địa chỉ</label><input className="input" value={f.address} onChange={(e) => setF({ ...f, address: e.target.value })} /></div>
      </div>
    </Modal>
  );
}
export { Building2 };
export { StaffMemberCardsScreen as StaffMemberCards } from './screens/StaffMemberCardsScreen';
