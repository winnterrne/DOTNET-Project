import { request } from './apiClient';

export type BackendMembershipStatus = 1 | 2 | 3 | 4 | 5; // 1: Active, 2: Expired, 3: Frozen, 4: Pending, 5: Cancelled

export interface BackendMembership {
  id: string;
  memberId: string;
  planId: string;
  planName: string;
  planType: 'MEMBERSHIP' | 'PT_PACKAGE';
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
