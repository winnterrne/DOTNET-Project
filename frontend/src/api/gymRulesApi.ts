import { request } from './apiClient';

export interface BackendGymRule {
  id: string;
  branchId?: string | null;
  branchName?: string | null;
  title: string;
  content: string;
  category: string;
  isActive: boolean;
  createdAt: string;
  updatedAt?: string | null;
}

export interface UpsertGymRulePayload {
  branchId?: string | null;
  title: string;
  content: string;
  category?: string;
  isActive?: boolean;
}

export const gymRulesApi = {
  getRules: (params?: { branchId?: string; includeInactive?: boolean }) => {
    const search = new URLSearchParams();
    if (params?.branchId) search.set('branchId', params.branchId);
    if (params?.includeInactive) search.set('includeInactive', 'true');
    const qs = search.toString();
    return request<BackendGymRule[]>(`/gym-rules${qs ? `?${qs}` : ''}`);
  },

  createRule: (data: UpsertGymRulePayload) =>
    request<BackendGymRule>('/gym-rules', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  updateRule: (id: string, data: UpsertGymRulePayload) =>
    request<BackendGymRule>(`/gym-rules/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    }),

  deleteRule: (id: string) =>
    request<void>(`/gym-rules/${id}`, {
      method: 'DELETE',
    }),
};
