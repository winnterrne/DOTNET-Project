import { request } from './apiClient';

export interface BackendPlanBranchItem {
  branchId: string;
  branchName: string;
}

export interface BackendMembershipPlan {
  id: string;
  name: string;
  durationDays: number;
  price: number;
  priorityLevel: number;
  maxBookingsPerMonth: number;
  maxFreezeTimes: number;
  maxFreezeDays: number;
  isAllBranches: boolean;
  planType: 'MEMBERSHIP' | 'PT_PACKAGE';
  ptSessions: number;
  allowedBranches: BackendPlanBranchItem[];
}

export interface UpsertPlanPayload {
  name: string;
  durationDays: number;
  price: number;
  priorityLevel: number;
  maxBookingsPerMonth: number;
  maxFreezeTimes: number;
  maxFreezeDays: number;
  isAllBranches: boolean;
  planType: 'MEMBERSHIP' | 'PT_PACKAGE';
  ptSessions: number;
  branchIds: string[];
}

export const membershipPlansApi = {
  getAllPlans: () => request<BackendMembershipPlan[]>('/plans'),
  createPlan: (data: UpsertPlanPayload) =>
    request<BackendMembershipPlan>('/plans', {
      method: 'POST',
      body: JSON.stringify(data),
    }),
  updatePlan: (id: string, data: UpsertPlanPayload) =>
    request<BackendMembershipPlan>(`/plans/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    }),
};
