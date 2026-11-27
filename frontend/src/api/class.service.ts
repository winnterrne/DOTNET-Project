import { request } from './apiClient';

export interface ClassDto {
  id: string;
  branchId: string;
  branchName: string;
  trainerId: string;
  trainerName: string;
  name: string;
  room: string;
  capacity: number;
  dayOfWeek: number; // 0 = Chủ nhật, 1 = Thứ 2, ..., 6 = Thứ 7
  startTime: string; // "08:00:00"
  endTime: string;   // "09:30:00"
  totalSessionsCount?: number;
}

export interface CreateClassRequest {
  branchId: string;
  trainerId: string;
  name: string;
  room: string;
  capacity: number;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
}

export interface UpdateClassRequest {
  branchId?: string;
  trainerId?: string;
  name?: string;
  room?: string;
  capacity?: number;
  dayOfWeek?: number;
  startTime?: string;
  endTime?: string;
}

export interface SessionDto {
  id: string;
  classId: string;
  className: string;
  branchId: string;
  branchName: string;
  room: string;
  trainerId: string;
  trainerName: string;
  sessionDate: string;
  startAt: string;
  endAt: string;
  status: 'SCHEDULED' | 'CANCELLED' | 'COMPLETED' | string;
  capacity: number;
  bookedCount: number;
  waitlistCount: number;
}

export interface UpdateSessionRequest {
  startAt?: string;
  endAt?: string;
  trainerId?: string;
  cancel?: boolean;
  cancelReason?: string;
}

export interface GenerateSessionsResultDto {
  generatedCount: number;
  generatedUpTo: string;
  generatedSessions: SessionDto[];
  conflictsSkipped: string[];
}

export const classService = {
  /**
   * Lấy danh sách tất cả các lớp học định kỳ (có thể lọc theo chi nhánh)
   */
  async getAllClasses(branchId?: string): Promise<ClassDto[]> {
    const query = branchId ? `?branchId=${branchId}` : '';
    return request<ClassDto[]>(`/classes${query}`);
  },

  /**
   * Lấy chi tiết một lớp học
   */
  async getClassById(id: string): Promise<ClassDto> {
    return request<ClassDto>(`/classes/${id}`);
  },

  /**
   * Tạo mới lớp học định kỳ
   */
  async createClass(data: CreateClassRequest): Promise<ClassDto> {
    return request<ClassDto>('/classes', {
      method: 'POST',
      body: JSON.stringify(data),
    });
  },

  /**
   * Cập nhật thông tin lớp học (chỉ áp dụng các buổi học sinh sau này)
   */
  async updateClass(id: string, data: UpdateClassRequest): Promise<ClassDto> {
    return request<ClassDto>(`/classes/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    });
  },

  /**
   * Sinh các buổi học (ClassSessions) theo lịch lặp trước số tuần được cấu hình
   */
  async generateSessions(classId: string): Promise<GenerateSessionsResultDto> {
    return request<GenerateSessionsResultDto>(`/classes/${classId}/generate-sessions`, {
      method: 'POST',
    });
  },

  /**
   * Lấy danh sách các buổi học của một lớp học
   */
  async getClassSessions(classId: string, fromDate?: string, toDate?: string): Promise<SessionDto[]> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const qs = params.toString() ? `?${params.toString()}` : '';
    return request<SessionDto[]>(`/classes/${classId}/sessions${qs}`);
  },

  /**
   * Lấy tất cả các buổi học theo bộ lọc (phục vụ FullCalendar theo tuần/tháng)
   */
  async getAllSessions(filters?: {
    classId?: string;
    branchId?: string;
    trainerId?: string;
    fromDate?: string;
    toDate?: string;
  }): Promise<SessionDto[]> {
    const params = new URLSearchParams();
    if (filters?.classId) params.append('classId', filters.classId);
    if (filters?.branchId) params.append('branchId', filters.branchId);
    if (filters?.trainerId) params.append('trainerId', filters.trainerId);
    if (filters?.fromDate) params.append('fromDate', filters.fromDate);
    if (filters?.toDate) params.append('toDate', filters.toDate);
    const qs = params.toString() ? `?${params.toString()}` : '';
    return request<SessionDto[]>(`/class-sessions${qs}`);
  },

  /**
   * Cập nhật buổi học: đổi giờ / HLV dạy thay / hủy buổi
   */
  async updateSession(id: string, data: UpdateSessionRequest): Promise<SessionDto> {
    return request<SessionDto>(`/class-sessions/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    });
  },
};

