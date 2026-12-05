import { request } from './apiClient';
import type { BackendMembershipStatus } from './membershipsApi';

export type BackendPaymentStatus = 1 | 2 | 3 | 4; // 1: Pending, 2: Completed, 3: Failed, 4: Refunded

export interface BackendPayment {
  id: string;
  membershipId: string;
  planName: string;
  branchName?: string | null;
  amount: number;
  method: string;
  status: BackendPaymentStatus;
  gatewayTxnCode?: string | null;
  createdAt: string;
  paidAt?: string | null;
}

export interface CreatePaymentPayload {
  membershipId: string;
  method: 'VNPAY' | 'MOMO' | 'CASH';
}

export interface CreatePaymentResult {
  payment: BackendPayment;
  paymentUrl: string;
}

export interface PaymentCallbackResult {
  success: boolean;
  message: string;
  paymentId: string;
  membershipId: string;
  paymentStatus: BackendPaymentStatus;
  membershipStatus: BackendMembershipStatus;
  alreadyProcessed: boolean;
}

export const paymentsApi = {
  createPayment: (data: CreatePaymentPayload) =>
    request<CreatePaymentResult>('/payments/create', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  verifyCallback: (queryString: string) =>
    request<PaymentCallbackResult>(`/payments/callback${queryString.startsWith('?') ? queryString : `?${queryString}`}`),

  retryPayment: (paymentId: string) =>
    request<CreatePaymentResult>(`/payments/${paymentId}/retry`, {
      method: 'POST',
    }),

  getMyPayments: () => request<BackendPayment[]>('/payments/me'),

  getAllPayments: (params?: { branchId?: string; status?: BackendPaymentStatus }) => {
    const search = new URLSearchParams();
    if (params?.branchId) search.set('branchId', params.branchId);
    if (params?.status !== undefined) search.set('status', String(params.status));
    const qs = search.toString();
    return request<BackendPayment[]>(`/payments${qs ? `?${qs}` : ''}`);
  },
};
