import type { APIRequestContext } from '@playwright/test';

export const API_URL = process.env.E2E_API_URL ?? 'http://localhost:5111';

export interface AuthUserSummary {
  readonly id: string;
  readonly email: string;
  readonly fullName: string;
  readonly role: string;
  readonly branchId?: string | null;
}

export interface AuthResponseBody {
  readonly token: string;
  readonly expiresAt: string;
  readonly user: AuthUserSummary;
}

export interface BranchItem {
  readonly id: string;
  readonly name: string;
}

export interface MembershipPlanItem {
  readonly id: string;
  readonly name: string;
  readonly planType: string;
  readonly price: number;
  readonly durationDays: number;
  readonly ptSessions: number;
  readonly isAllBranches: boolean;
  readonly branchIds?: readonly string[];
  readonly isActive: boolean;
}

export interface MembershipItem {
  readonly id: string;
  readonly memberId: string;
  readonly planId: string;
  readonly planName: string;
  readonly planType: string;
  readonly branchId?: string | null;
  readonly status: string;
  readonly startDate: string;
  readonly endDate: string;
  readonly remainingSessions: number;
}

export interface MemberCardItem {
  readonly id: string;
  readonly memberId: string;
  readonly cardCode: string;
  readonly status: 'ACTIVE' | 'LOCKED' | 'LOST';
}

export interface EquipmentItem {
  readonly id: string;
  readonly branchId: string;
  readonly name: string;
  readonly code: string;
  readonly status: string;
}

export interface ClassSessionItem {
  readonly id: string;
  readonly classId: string;
  readonly className: string;
  readonly branchId: string;
  readonly startAt: string;
  readonly endAt: string;
  readonly status: string;
  readonly availableSlots: number;
}

export interface TrainerItem {
  readonly id: string;
  readonly userId: string;
  readonly branchId: string;
  readonly fullName: string;
}

export interface TrainerAvailabilityItem {
  readonly id: string;
  readonly trainerId: string;
  readonly startAt: string;
  readonly endAt: string;
  readonly isBooked: boolean;
}

function authHeaders(token: string): Record<string, string> {
  return {
    Authorization: `Bearer ${token}`,
    'Content-Type': 'application/json',
  };
}

export async function apiLogin(
  request: APIRequestContext,
  email: string,
  password: string,
): Promise<AuthResponseBody> {
  const res = await request.post(`${API_URL}/api/auth/login`, {
    data: { email, password },
  });
  if (!res.ok()) {
    throw new Error(`Login failed (${res.status()}): ${await res.text()}`);
  }
  return (await res.json()) as AuthResponseBody;
}

export async function apiRegisterMember(
  request: APIRequestContext,
  payload: {
    readonly email: string;
    readonly fullName: string;
    readonly password: string;
    readonly phone?: string;
  },
): Promise<AuthResponseBody> {
  const res = await request.post(`${API_URL}/api/auth/register`, {
    data: payload,
  });
  if (!res.ok()) {
    throw new Error(`Register failed (${res.status()}): ${await res.text()}`);
  }
  return (await res.json()) as AuthResponseBody;
}

export async function apiGetBranches(request: APIRequestContext): Promise<readonly BranchItem[]> {
  const res = await request.get(`${API_URL}/api/branches`);
  if (!res.ok()) {
    throw new Error(`Get branches failed (${res.status()})`);
  }
  return (await res.json()) as BranchItem[];
}

export async function apiGetPlans(request: APIRequestContext): Promise<readonly MembershipPlanItem[]> {
  const res = await request.get(`${API_URL}/api/membership-plans`);
  if (!res.ok()) {
    throw new Error(`Get plans failed (${res.status()})`);
  }
  return (await res.json()) as MembershipPlanItem[];
}

export async function apiGetMyMemberships(
  request: APIRequestContext,
  token: string,
): Promise<readonly MembershipItem[]> {
  const res = await request.get(`${API_URL}/api/memberships/me`, {
    headers: authHeaders(token),
  });
  if (!res.ok()) {
    throw new Error(`Get memberships failed (${res.status()})`);
  }
  return (await res.json()) as MembershipItem[];
}

export async function apiPurchaseMembershipAsAdmin(
  request: APIRequestContext,
  memberToken: string,
  adminToken: string,
  planId: string,
  branchId: string,
): Promise<MembershipItem> {
  const purchaseRes = await request.post(`${API_URL}/api/memberships/purchase`, {
    headers: authHeaders(memberToken),
    data: { planId, branchId, paymentMethod: 'VNPay', deferPayment: true },
  });
  if (!purchaseRes.ok()) {
    throw new Error(`Purchase failed (${purchaseRes.status()}): ${await purchaseRes.text()}`);
  }
  const purchaseBody = (await purchaseRes.json()) as { readonly membership: MembershipItem };

  const payRes = await request.post(`${API_URL}/api/payments/process`, {
    headers: authHeaders(adminToken),
    data: {
      membershipId: purchaseBody.membership.id,
      method: 'VNPay',
      idempotencyKey: `E2E-ACTIVATE-${Date.now()}-${Math.random()}`,
      mockSuccess: true,
      useSandbox: false,
    },
  });
  if (!payRes.ok()) {
    throw new Error(`Activate payment failed (${payRes.status()}): ${await payRes.text()}`);
  }
  return purchaseBody.membership;
}

export async function apiGetMyCard(
  request: APIRequestContext,
  token: string,
): Promise<MemberCardItem> {
  const res = await request.get(`${API_URL}/api/member-cards/me`, {
    headers: authHeaders(token),
  });
  if (!res.ok()) {
    throw new Error(`Get my card failed (${res.status()})`);
  }
  return (await res.json()) as MemberCardItem;
}

export async function apiIssueCard(
  request: APIRequestContext,
  staffToken: string,
  memberId: string,
): Promise<MemberCardItem> {
  const res = await request.post(`${API_URL}/api/member-cards/issue`, {
    headers: authHeaders(staffToken),
    data: { memberId },
  });
  if (!res.ok()) {
    throw new Error(`Issue card failed (${res.status()}): ${await res.text()}`);
  }
  return (await res.json()) as MemberCardItem;
}

export async function apiGetTrainers(request: APIRequestContext): Promise<readonly TrainerItem[]> {
  const res = await request.get(`${API_URL}/api/trainers`);
  if (!res.ok()) {
    throw new Error(`Get trainers failed (${res.status()})`);
  }
  return (await res.json()) as TrainerItem[];
}

export async function apiGetTrainerAvailabilities(
  request: APIRequestContext,
  trainerId: string,
): Promise<readonly TrainerAvailabilityItem[]> {
  const res = await request.get(`${API_URL}/api/trainers/${trainerId}/availability`);
  if (!res.ok()) {
    throw new Error(`Get trainer availabilities failed (${res.status()})`);
  }
  return (await res.json()) as TrainerAvailabilityItem[];
}

export async function apiCreateTrainerAvailability(
  request: APIRequestContext,
  trainerToken: string,
  startAtIso: string,
  endAtIso: string,
): Promise<TrainerAvailabilityItem> {
  const res = await request.post(`${API_URL}/api/trainers/availability`, {
    headers: authHeaders(trainerToken),
    data: { startAt: startAtIso, endAt: endAtIso },
  });
  if (!res.ok()) {
    throw new Error(`Create availability failed (${res.status()}): ${await res.text()}`);
  }
  return (await res.json()) as TrainerAvailabilityItem;
}

export async function apiGetUpcomingSessions(
  request: APIRequestContext,
): Promise<readonly ClassSessionItem[]> {
  const res = await request.get(`${API_URL}/api/classes/sessions`);
  if (!res.ok()) {
    throw new Error(`Get sessions failed (${res.status()})`);
  }
  return (await res.json()) as ClassSessionItem[];
}

export async function apiGetEquipments(
  request: APIRequestContext,
  token: string,
): Promise<readonly EquipmentItem[]> {
  const res = await request.get(`${API_URL}/api/equipments`, {
    headers: authHeaders(token),
  });
  if (!res.ok()) {
    throw new Error(`Get equipments failed (${res.status()})`);
  }
  return (await res.json()) as EquipmentItem[];
}
