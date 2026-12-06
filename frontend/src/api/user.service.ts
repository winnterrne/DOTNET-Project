import { request } from './apiClient';
import type { ApiUserDto } from './auth.service';

export interface UpdateMemberProfilePayload {
  fullName: string;
  phone?: string;
  address?: string;
  dateOfBirth?: string;
  gender?: string;
  specialty?: string;
  experienceYears?: number;
  bio?: string;
  certifications?: string;
  avatarUrl?: string;
}

export interface CreateStaffPayload {
  email: string;
  userName?: string;
  fullName: string;
  password?: string;
  phone?: string;
  role: 'STAFF' | 'TRAINER' | 'ADMIN' | 'MEMBER';
  branchId?: string;
  position?: string;
  specialty?: string;
  experienceYears?: number;
  bio?: string;
  certifications?: string;
  avatarUrl?: string;
}

export interface UpdateUserStatusPayload {
  status?: 'ACTIVE' | 'LOCKED';
  locked?: boolean;
}

export interface ApiMemberDto {
  id: string;
  userId: string;
  fullName: string;
  email: string;
  phone?: string;
  cardId?: string;
  cardCode?: string;
  cardStatus?: 'ACTIVE' | 'LOCKED' | 'LOST' | string;
  address?: string;
  dateOfBirth?: string;
  gender?: string;
  userStatus: 'ACTIVE' | 'LOCKED';
  createdAt: string;
  currentPlanName?: string;
  membershipStatus?: string;
  startDate?: string;
  endDate?: string;
  remainingSessions: number;
}

export interface ApiMemberDetailDto extends ApiMemberDto {
  memberships: Array<{
    id: string;
    planName: string;
    planType: string;
    branchName?: string | null;
    startDate: string;
    endDate: string;
    remainingSessions: number;
    status: string;
  }>;
  recentCheckins: Array<{
    id: string;
    branchName: string;
    cardCode?: string | null;
    method: string;
    checkInAt: string;
    checkOutAt?: string | null;
    isAutoCheckout: boolean;
    note?: string | null;
    recordedByName?: string | null;
  }>;
}

export interface CreateMemberByStaffPayload {
  email: string;
  fullName: string;
  phone?: string;
  password?: string;
  address?: string;
  dateOfBirth?: string;
  gender?: string;
}

export interface CreateMemberPayload {
  fullName: string;
  email: string;
  phone?: string;
  password?: string;
  address?: string;
  dateOfBirth?: string;
  gender?: string;
}

export interface UpdateMemberByStaffPayload {
  fullName: string;
  phone?: string;
  address?: string;
  dateOfBirth?: string;
  gender?: string;
}

export interface UpdateMemberPayload {
  fullName: string;
  email?: string;
  phone?: string;
  address?: string;
  dateOfBirth?: string | null;
  gender?: string;
  userStatus?: 'ACTIVE' | 'LOCKED';
}

export const userService = {
  async getMe(): Promise<ApiUserDto> {
    return request<ApiUserDto>('/users/me');
  },

  async updateMe(payload: UpdateMemberProfilePayload): Promise<ApiUserDto> {
    return request<ApiUserDto>('/users/me', {
      method: 'PUT',
      body: JSON.stringify(payload),
    });
  },

  async getAllUsers(role?: string, search?: string): Promise<ApiUserDto[]> {
    const params = new URLSearchParams();
    if (role && role !== 'all') params.set('role', role);
    if (search) params.set('search', search);
    const qs = params.toString();
    return request<ApiUserDto[]>(`/users${qs ? `?${qs}` : ''}`);
  },

  async createStaff(payload: CreateStaffPayload): Promise<ApiUserDto> {
    return request<ApiUserDto>('/users/staff', {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  async updateUserStatus(id: string, payload: UpdateUserStatusPayload): Promise<ApiUserDto> {
    return request<ApiUserDto>(`/users/${id}/status`, {
      method: 'PATCH',
      body: JSON.stringify(payload),
    });
  },

  async updateUserByAdmin(id: string, payload: Partial<CreateStaffPayload>): Promise<ApiUserDto> {
    return request<ApiUserDto>(`/users/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    });
  },

  async resetUserPassword(id: string, newPassword?: string): Promise<ApiUserDto> {
    return request<ApiUserDto>(`/users/${id}/reset-password`, {
      method: 'POST',
      body: JSON.stringify({ newPassword }),
    });
  },

  async searchMembers(search?: string): Promise<ApiMemberDto[]> {
    const qs = search ? `?search=${encodeURIComponent(search)}` : '';
    return request<ApiMemberDto[]>(`/members${qs}`);
  },

  async getMemberDetail(id: string): Promise<ApiMemberDetailDto> {
    return request<ApiMemberDetailDto>(`/members/${id}`);
  },

  async createMemberByStaff(payload: CreateMemberByStaffPayload): Promise<ApiMemberDto> {
    return request<ApiMemberDto>('/members', {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  async getMemberById(id: string): Promise<ApiMemberDto> {
    return request<ApiMemberDto>(`/members/${id}`);
  },

  async createMember(payload: CreateMemberPayload): Promise<ApiMemberDto> {
    return request<ApiMemberDto>('/members', {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  async updateMemberByStaff(id: string, payload: UpdateMemberByStaffPayload): Promise<ApiMemberDto> {
    return request<ApiMemberDto>(`/members/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    });
  },

  async updateMember(id: string, payload: UpdateMemberPayload): Promise<ApiMemberDto> {
    return request<ApiMemberDto>(`/members/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    });
  },
};
