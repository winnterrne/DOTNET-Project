import { request } from './apiClient';

export interface ApiNutritionMealItemDto {
  timeSlot: string;
  mealName: string;
  dishes: string;
  calories: number;
  macros: string;
}

export interface ApiNutritionPlanDto {
  id: string;
  memberId: string;
  measurementId?: string;
  measuredAt?: string;
  goal: string;
  activityLevel: string;
  dietStyle: string;
  dietaryNotes?: string;
  bmr: number;
  tdee: number;
  dailyCalories: number;
  proteinG: number;
  carbG: number;
  fatG: number;
  waterLiters: number;
  advice: string;
  usedAi: boolean;
  disclaimer: string;
  meals: ApiNutritionMealItemDto[];
  createdAt: string;
}

export interface ApiNutritionContextDto {
  hasMeasurement: boolean;
  latestMeasurementId?: string;
  measuredAt?: string;
  weightKg?: number;
  heightCm?: number;
  bodyFatPercent?: number;
  muscleMassKg?: number;
  bmi?: number;
  gender?: string;
  age: number;
}

export interface ApiGenerateNutritionPayload {
  goal: string;
  activityLevel: string;
  dietStyle: string;
  dietaryNotes?: string;
}

export const nutritionApi = {
  getContext: () => request<ApiNutritionContextDto>('/nutrition-plans/context'),
  getMyPlans: () => request<ApiNutritionPlanDto[]>('/nutrition-plans/me'),
  generate: (payload: ApiGenerateNutritionPayload) =>
    request<ApiNutritionPlanDto>('/nutrition-plans/generate', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
};
