import { request } from './apiClient';

export interface ClassBookingRequest {
  classSessionId: string;
  memberId?: string;
  membershipId?: string;
}

export interface BookingResultDto {
  bookingId?: string;
  waitlistEntryId?: string;
  isWaitlist: boolean;
  status: 'CONFIRMED' | 'WAITING' | string;
  message: string;
  waitlistPosition?: number;
  booking?: BookingDto;
}

export interface CancelBookingResultDto {
  bookingId: string;
  isRefunded: boolean;
  message: string;
  promotedWaitlist: boolean;
  promotedMemberName?: string;
}

export interface BookingDto {
  id: string;
  memberId: string;
  memberName: string;
  membershipId: string;
  membershipPlanName: string;
  bookingType: 'Class' | 'PersonalTrainer' | string;
  classSessionId?: string;
  className?: string;
  branchId?: string;
  branchName?: string;
  room?: string;
  trainerName?: string;
  startAt?: string;
  endAt?: string;
  status: string;
  createdAt: string;
  cancelledAt?: string;
}

export interface MyScheduleItemDto {
  id: string;
  bookingId?: string;
  waitlistEntryId?: string;
  type: 'Class' | 'PersonalTrainer' | 'Waitlist' | string;
  title: string;
  startAt: string;
  endAt: string;
  branchName: string;
  room: string;
  trainerName: string;
  status: string;
  canCancel: boolean;
  isRefundable: boolean;
  waitlistPriority?: number;
  waitlistPosition?: number;
}

export const bookingService = {
  /**
   * Đặt chỗ lớp học (Nếu lớp đầy tự động vào danh sách chờ)
   */
  async bookClass(data: ClassBookingRequest): Promise<BookingResultDto> {
    return request<BookingResultDto>('/bookings/class', {
      method: 'POST',
      body: JSON.stringify(data),
    });
  },

  /**
   * Cổng hủy đặt chỗ duy nhất (cho cả Lớp học và PT)
   */
  async cancelBooking(bookingId: string, reason?: string): Promise<CancelBookingResultDto> {
    const query = reason ? `?reason=${encodeURIComponent(reason)}` : '';
    return request<CancelBookingResultDto>(`/bookings/${bookingId}${query}`, {
      method: 'DELETE',
    });
  },

  /**
   * Lấy lịch tập tổng hợp của hội viên (Lớp học, PT, Waitlist)
   */
  async getMySchedules(fromDate?: string, toDate?: string): Promise<MyScheduleItemDto[]> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const qs = params.toString() ? `?${params.toString()}` : '';
    return request<MyScheduleItemDto[]>(`/bookings/my-schedules${qs}`);
  },
};
