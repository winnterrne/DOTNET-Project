import { request } from './apiClient';

export type BackendMembershipStatus = 'Active' | 'Expired' | 'Frozen' | 'Pending' | 'Cancelled' | string;

export interface BackendMembership {
  id: string;
  memberId: string;
  planId: string;
  planName: string;
  planType: 'MEMBERSHIP' | 'PT' | 'PT_PACKAGE' | string;
  branchId?: string | null;
  branchName?: string | null;
  renewedFromId?: string | null;
  startDate: string;
  endDate: string;
  remainingSessions: number;
  status: BackendMembershipStatus;
}

export interface BuyMembershipPayload {
  planId: string;
  branchId: string;
}

export interface RenewMembershipPayload {
  renewedFromId: string;
  branchId: string;
  planId?: string;
}

export const membershipsApi = {
  getMyMemberships: () => request<BackendMembership[]>('/memberships/me'),
  buyMembership: (data: BuyMembershipPayload) =>
    request<BackendMembership>('/memberships', {
      method: 'POST',
      body: JSON.stringify(data),
    }),
  renewMembership: (data: RenewMembershipPayload) =>
    request<BackendMembership>('/memberships/renew', {
      method: 'POST',
      body: JSON.stringify(data),
    }),
};
