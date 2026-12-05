import { request } from './apiClient';

export interface ApiBodyMeasurementDto {
  id: string;
  memberId: string;
  measuredAt: string;
  isInitial: boolean;
  note?: string;
  weight: number;
  height: number;
  bmi: number;
  bodyFat: number;
  muscleMass: number;
  waist: number;
  chest: number;
  hips: number;
  metrics: Record<string, number>;
}

export interface ApiCreateBodyMeasurementPayload {
  weight: number;
  height?: number;
  bmi?: number;
  bodyFat?: number;
  muscleMass?: number;
  waist?: number;
  chest?: number;
  hips?: number;
  note?: string;
  measuredAt?: string;
}

export interface ApiMetricTypeDto {
  id: string;
  code: string;
  name: string;
  unit: string;
  isActive: boolean;
}

export interface UpsertMetricTypePayload {
  code: string;
  name: string;
  unit: string;
  isActive?: boolean;
}

export interface ApiBodyRecompositionDto {
  totalMeasurements: number;
  hasEnoughData: boolean;
  status: string;
  headline: string;
  summary: string;
  recommendation: string;
  initialMeasuredAt?: string | null;
  previousMeasuredAt?: string | null;
  latestMeasuredAt?: string | null;
  weightDeltaFromInitial?: number | null;
  bodyFatDeltaFromInitial?: number | null;
  muscleMassDeltaFromInitial?: number | null;
  weightDeltaFromPrevious?: number | null;
  bodyFatDeltaFromPrevious?: number | null;
  muscleMassDeltaFromPrevious?: number | null;
}

export const bodyMeasurementsApi = {
  getMyMeasurements: () => request<ApiBodyMeasurementDto[]>('/body-measurements/me'),

  getRecomposition: () => request<ApiBodyRecompositionDto>('/body-measurements/recomposition'),

  createMeasurement: (payload: ApiCreateBodyMeasurementPayload) =>
    request<ApiBodyMeasurementDto>('/body-measurements', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  deleteMeasurement: (id: string) =>
    request<void>(`/body-measurements/${id}`, {
      method: 'DELETE',
    }),

  getMetricTypes: (includeInactive = false) =>
    request<ApiMetricTypeDto[]>(`/body-measurements/metric-types${includeInactive ? '?includeInactive=true' : ''}`),

  createMetricType: (payload: UpsertMetricTypePayload) =>
    request<ApiMetricTypeDto>('/body-measurements/metric-types', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  updateMetricType: (id: string, payload: UpsertMetricTypePayload) =>
    request<ApiMetricTypeDto>(`/body-measurements/metric-types/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    }),
};
