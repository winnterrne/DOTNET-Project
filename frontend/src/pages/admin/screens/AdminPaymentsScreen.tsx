import { useCallback, useEffect, useMemo, useState } from 'react';
import { Receipt, Search, RefreshCw, Download, CheckCircle2, Clock, XCircle, DollarSign } from 'lucide-react';
import { useApp } from '../../../store/AppContext';
import { Badge, Empty, Modal, PageHead, StatCard, Tabs } from '../../../components/ui';
import { formatPaymentMethod } from '../../../components/labels';
import { fmtDateTime, fmtMoney, fmtMoneyShort } from '../../../utils';
import { membershipPlansApi, type ApiPaymentDto } from '../../../api/membershipPlansApi';
import { branchesApi, type BranchApiDto } from '../../../api/branchesApi';

export function AdminPaymentsScreen() {
  const { toast } = useApp();
  const [payments, setPayments] = useState<ApiPaymentDto[]>([]);
  const [branches, setBranches] = useState<BranchApiDto[]>([]);
  const [branchId, setBranchId] = useState('all');
  const [statusTab, setStatusTab] = useState<'all' | 'Completed' | 'Pending' | 'Failed' | 'Refunded'>('all');
  const [search, setSearch] = useState('');
  const [loading, setLoading] = useState(true);
  const [invoiceTarget, setInvoiceTarget] = useState<ApiPaymentDto | null>(null);

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [payList, branchList] = await Promise.all([
        membershipPlansApi.getAllPayments(branchId, statusTab === 'all' ? undefined : statusTab),
        branchesApi.getAll().catch(() => [] as BranchApiDto[]),
      ]);
      setPayments(payList);
      setBranches(branchList);
    } catch (e) {
      toast((e as Error).message || 'Không thể tải danh sách giao dịch', 'error');
    } finally {
      setLoading(false);
    }
  }, [branchId, statusTab, toast]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return payments;
    return payments.filter((p) =>
      p.memberName.toLowerCase().includes(q) ||
      p.planName.toLowerCase().includes(q) ||
      p.description.toLowerCase().includes(q) ||
      (p.gatewayTxnCode?.toLowerCase().includes(q) ?? false) ||
      p.method.toLowerCase().includes(q) ||
      p.id.toLowerCase().includes(q),
    );
  }, [payments, search]);

  const completedTotal = useMemo(
    () => filtered.filter((p) => p.status.toLowerCase() === 'completed').reduce((s, p) => s + p.amount, 0),
    [filtered],
  );
  const pendingCount = filtered.filter((p) => p.status.toLowerCase() === 'pending').length;
  const failedCount = filtered.filter((p) => p.status.toLowerCase() === 'failed').length;
  const completedCount = filtered.filter((p) => p.status.toLowerCase() === 'completed').length;

  const exportCsv = () => {
    const headers = ['MaGD', 'HoiVien', 'NoiDung', 'ChiNhanh', 'PhuongThuc', 'SoTien', 'TrangThai', 'ThoiGian'];
    const rows = filtered.map((p) => [
      p.gatewayTxnCode || p.id,
      `"${p.memberName.replace(/"/g, '""')}"`,
      `"${p.description.replace(/"/g, '""')}"`,
      `"${(p.branchName || 'Toan he thong').replace(/"/g, '""')}"`,
      p.method,
      p.amount,
      p.status,
      fmtDateTime(p.paidAt || p.createdAt),
    ]);
    const csv = '\uFEFF' + [headers.join(','), ...rows.map((r) => r.join(','))].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `dfgym-payments-${new Date().toISOString().slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <>
      <PageHead
        title="Quản lý & Đối soát Giao dịch Thanh toán"
        desc="Tra cứu toàn bộ hóa đơn thanh toán gói hội viên & PT trên toàn hệ thống"
        actions={
          <div className="row wrap" style={{ gap: 8 }}>
            <select
              className="input"
              style={{ width: 220 }}
              value={branchId}
              onChange={(e) => setBranchId(e.target.value)}
              id="admin-payments-branch"
            >
              <option value="all">Toàn hệ thống</option>
              {branches.map((b) => (
                <option key={b.id} value={b.id}>{b.name}</option>
              ))}
            </select>
            <button className="btn sm" onClick={exportCsv} disabled={filtered.length === 0}>
              <Download size={14} /> Xuất CSV
            </button>
            <button className="btn sm" onClick={loadData} disabled={loading}>
              <RefreshCw size={14} className={loading ? 'spin' : ''} /> Làm mới
            </button>
          </div>
        }
      />

      <div className="grid g4 mb16">
        <StatCard
          icon={<DollarSign size={22} />}
          label="Tổng thu thành công"
          value={fmtMoneyShort(completedTotal)}
          color="#7c5cff"
          sub={fmtMoney(completedTotal)}
        />
        <StatCard
          icon={<CheckCircle2 size={22} />}
          label="Giao dịch thành công"
          value={completedCount}
          color="#2ed47a"
        />
        <StatCard
          icon={<Clock size={22} />}
          label="Đang chờ xác nhận"
          value={pendingCount}
          color="#ffb020"
        />
        <StatCard
          icon={<XCircle size={22} />}
          label="Giao dịch thất bại"
          value={failedCount}
          color="#ff4d6d"
        />
      </div>

      <div className="row between wrap mb16" style={{ gap: 12 }}>
        <Tabs
          value={statusTab}
          onChange={setStatusTab}
          tabs={[
            { id: 'all', label: 'Tất cả' },
            { id: 'Completed', label: 'Thành công' },
            { id: 'Pending', label: 'Chờ xác nhận' },
            { id: 'Failed', label: 'Thất bại' },
            { id: 'Refunded', label: 'Đã hoàn tiền' },
          ]}
        />
        <div className="input-icon" style={{ minWidth: 280, maxWidth: 400, flex: 1 }}>
          <Search size={16} />
          <input
            className="input"
            placeholder="Tìm hội viên, gói, mã GD VNPay/ZaloPay..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            id="admin-payments-search"
          />
        </div>
      </div>

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Mã GD / Gateway</th>
              <th>Hội viên</th>
              <th>Nội dung dịch vụ</th>
              <th>Chi nhánh</th>
              <th>Phương thức</th>
              <th>Số tiền</th>
              <th>Thời gian</th>
              <th>Trạng thái</th>
              <th style={{ textAlign: 'right' }}>Hóa đơn</th>
            </tr>
          </thead>
          <tbody>
            {filtered.map((p) => {
              const st = p.status.toLowerCase();
              const color = st === 'completed' ? 'green' : st === 'pending' ? 'amber' : st === 'refunded' ? 'purple' : 'red';
              const label = st === 'completed' ? 'Thành công' : st === 'pending' ? 'Chờ xác nhận' : st === 'refunded' ? 'Đã hoàn tiền' : 'Thất bại';
              return (
                <tr key={p.id}>
                  <td className="small dim" style={{ fontFamily: 'monospace' }}>
                    {(p.gatewayTxnCode || p.id).toUpperCase().slice(0, 22)}
                  </td>
                  <td><b>{p.memberName || 'Hội viên'}</b></td>
                  <td>{p.description}</td>
                  <td className="small">{p.branchName || 'Toàn hệ thống'}</td>
                  <td className="small">{formatPaymentMethod(p.method)}</td>
                  <td className="bold">{fmtMoney(p.amount)}</td>
                  <td className="small">{fmtDateTime(p.paidAt || p.createdAt)}</td>
                  <td><Badge color={color}>{label}</Badge></td>
                  <td style={{ textAlign: 'right' }}>
                    <button className="btn sm ghost" onClick={() => setInvoiceTarget(p)}>
                      <Receipt size={14} /> Chi tiết
                    </button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
        {!loading && filtered.length === 0 && (
          <Empty text="Không tìm thấy giao dịch phù hợp" icon={<Receipt size={40} />} />
        )}
      </div>

      {invoiceTarget && (
        <Modal
          title="Chi tiết Hóa đơn Thanh toán"
          onClose={() => setInvoiceTarget(null)}
          footer={
            <>
              <button className="btn" onClick={() => setInvoiceTarget(null)}>Đóng</button>
              <button className="btn primary" onClick={() => window.print()}>
                <Receipt size={15} /> In hóa đơn
              </button>
            </>
          }
        >
          <div className="card" style={{ background: 'rgba(124,92,255,.06)', padding: 16 }}>
            <div className="kv"><span>Mã hóa đơn</span><span style={{ fontFamily: 'monospace' }}>{invoiceTarget.id}</span></div>
            {invoiceTarget.gatewayTxnCode && (
              <div className="kv"><span>Mã cổng thanh toán</span><span style={{ fontFamily: 'monospace' }}>{invoiceTarget.gatewayTxnCode}</span></div>
            )}
            <div className="kv"><span>Hội viên</span><b>{invoiceTarget.memberName}</b></div>
            <div className="kv"><span>Chi nhánh</span><span>{invoiceTarget.branchName || 'Toàn hệ thống'}</span></div>
            <div className="kv"><span>Dịch vụ</span><b>{invoiceTarget.description}</b></div>
            <div className="kv"><span>Phương thức</span><span>{formatPaymentMethod(invoiceTarget.method)}</span></div>
            <div className="kv"><span>Thời gian tạo</span><span>{fmtDateTime(invoiceTarget.createdAt)}</span></div>
            {invoiceTarget.paidAt && (
              <div className="kv"><span>Thời gian xác nhận</span><span>{fmtDateTime(invoiceTarget.paidAt)}</span></div>
            )}
            <div className="divider" />
            <div className="row between">
              <span className="muted bold">Số tiền</span>
              <span className="grad-text" style={{ fontSize: 22, fontWeight: 800 }}>
                {fmtMoney(invoiceTarget.amount)}
              </span>
            </div>
          </div>
        </Modal>
      )}
    </>
  );
}

export default AdminPaymentsScreen;
