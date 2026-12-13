import { apiClient } from './client';
import type {
  AuthTokenResponse,
  AuthUser,
  BirthdayCalendarResponse,
  BirthdayReward,
  BranchItem,
  DashboardSummary,
  EligibleReward,
  GuestDetail,
  GuestImportResult,
  GuestSummary,
  PagedResult,
  PilotKpiReport,
  PlatformRestaurant,
  QrVerificationResult,
  RestaurantProfile,
  StaffFeedbackItem,
  StaffMember,
  SystemLogItem,
  VisitListItem
} from './types';

export const authApi = {
  login: (payload: { email: string; password: string }) =>
    apiClient.post<AuthTokenResponse>('/auth/login', payload).then((r) => r.data),
  logout: () => apiClient.post('/auth/logout'),
  me: () => apiClient.get<AuthUser>('/auth/me').then((r) => r.data),
  switchRestaurant: (restaurantId: string) =>
    apiClient.post<AuthTokenResponse>('/auth/switch-restaurant', { restaurantId }).then((r) => r.data),
  changePassword: (payload: { currentPassword: string; newPassword: string }) =>
    apiClient.post('/auth/change-password', payload)
};

export const dashboardApi = {
  getSummary: (params: { branchId?: string | null; days?: number }) =>
    apiClient
      .get<DashboardSummary>('/dashboard/summary', {
        params: { branchId: params.branchId || undefined, days: params.days ?? 30 }
      })
      .then((r) => r.data)
};

export const guestsApi = {
  search: (params: {
    search?: string;
    status?: string;
    branchId?: string | null;
    sortBy?: string;
    sortDesc?: boolean;
    page?: number;
    pageSize?: number;
  }) =>
    apiClient
      .get<PagedResult<GuestSummary>>('/guests', {
        params: { ...params, branchId: params.branchId || undefined }
      })
      .then((r) => r.data),
  getById: (id: string) => apiClient.get<GuestDetail>(`/guests/${id}`).then((r) => r.data),
  lookup: (term: string) => apiClient.get<GuestSummary>('/guests/lookup', { params: { term } }).then((r) => r.data),
  register: (payload: {
    fullName: string;
    phone: string;
    dateOfBirth?: string | null;
    birthMonth?: number | null;
    birthDay?: number | null;
    email?: string | null;
    branchId?: string | null;
    preferences?: string | null;
    notes?: string | null;
    whatsAppOptIn: boolean;
    marketingOptIn: boolean;
    recordInitialVisit: boolean;
  }) => apiClient.post<GuestDetail>('/guests', payload).then((r) => r.data),
  update: (
    id: string,
    payload: {
      fullName: string;
      phone: string;
      dateOfBirth?: string | null;
      birthMonth?: number | null;
      birthDay?: number | null;
      email?: string | null;
      preferences?: string | null;
      notes?: string | null;
      whatsAppOptIn: boolean;
      marketingOptIn: boolean;
      status: number;
    }
  ) => apiClient.put<GuestDetail>(`/guests/${id}`, payload).then((r) => r.data),
  exportCsv: () =>
    apiClient.get('/guests/export', { responseType: 'blob' }).then((r) => r.data as Blob),
  importCsv: (file: File, branchId?: string | null) => {
    const formData = new FormData();
    formData.append('file', file);
    return apiClient
      .post<GuestImportResult>('/guests/import', formData, {
        params: { branchId: branchId || undefined },
        headers: { 'Content-Type': 'multipart/form-data' }
      })
      .then((r) => r.data);
  }
};

export const qrApi = {
  verify: (payload: { payload: string; branchId?: string | null }) =>
    apiClient.post<QrVerificationResult>('/guest-qr/verify', payload).then((r) => r.data),
  rotate: (guestId: string) => apiClient.post(`/guest-qr/${guestId}/rotate`).then((r) => r.data),
  revoke: (guestId: string) => apiClient.post(`/guest-qr/${guestId}/revoke`),
  downloadPng: (guestId: string) =>
    apiClient.get(`/guest-qr/${guestId}/image.png`, { responseType: 'blob' }).then((r) => r.data as Blob)
};

export const visitsApi = {
  list: (params: { branchId?: string | null; guestId?: string; page?: number; pageSize?: number }) =>
    apiClient
      .get<PagedResult<VisitListItem>>('/guest-visits', {
        params: { ...params, branchId: params.branchId || undefined }
      })
      .then((r) => r.data),
  record: (payload: {
    guestId: string;
    branchId: string;
    visitSource: number;
    notes?: string;
    confirmDuplicateOverride?: boolean;
  }) => apiClient.post<VisitListItem>('/guest-visits', payload).then((r) => r.data)
};

export const birthdaysApi = {
  getCalendar: (range: 'today' | 'week' | 'month', month?: number) =>
    apiClient
      .get<BirthdayCalendarResponse>('/birthdays', { params: { range, month } })
      .then((r) => r.data)
};

export const rewardsApi = {
  list: () => apiClient.get<BirthdayReward[]>('/rewards').then((r) => r.data),
  create: (payload: Omit<BirthdayReward, 'id' | 'eligibleBranchName'>) =>
    apiClient.post<BirthdayReward>('/rewards', payload).then((r) => r.data),
  update: (id: string, payload: Omit<BirthdayReward, 'id' | 'eligibleBranchName'>) =>
    apiClient.put<BirthdayReward>(`/rewards/${id}`, payload).then((r) => r.data),
  eligibleForGuest: (guestId: string, branchId?: string | null) =>
    apiClient
      .get<EligibleReward[]>(`/rewards/eligible/${guestId}`, {
        params: { branchId: branchId || undefined }
      })
      .then((r) => r.data),
  redeem: (payload: {
    guestId: string;
    rewardId: string;
    branchId: string;
    billReference?: string;
    billAmount?: number | null;
    notes?: string;
  }) => apiClient.post('/redemptions', payload).then((r) => r.data)
};

export const settingsApi = {
  getRestaurant: () => apiClient.get<RestaurantProfile>('/restaurants/current').then((r) => r.data),
  updateRestaurant: (payload: {
    name: string;
    email: string;
    phone: string;
    addressLine?: string | null;
    city?: string | null;
    state?: string | null;
    timezone: string;
    visitCooldownMinutes: number;
    birthdayGreetingHourLocal: number;
    requireDobOnRegistration: boolean;
  }) => apiClient.put<RestaurantProfile>('/restaurants/current', payload).then((r) => r.data),
  uploadLogo: (file: File) => {
    const formData = new FormData();
    formData.append('file', file);
    return apiClient
      .post<RestaurantProfile>('/restaurants/current/logo', formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      })
      .then((r) => r.data);
  },
  listBranches: () => apiClient.get<BranchItem[]>('/branches').then((r) => r.data),
  createBranch: (payload: Omit<BranchItem, 'id' | 'phoneE164'> & { phone?: string | null }) =>
    apiClient.post<BranchItem>('/branches', payload).then((r) => r.data),
  updateBranch: (id: string, payload: Omit<BranchItem, 'id' | 'phoneE164'> & { phone?: string | null }) =>
    apiClient.put<BranchItem>(`/branches/${id}`, payload).then((r) => r.data),
  listStaff: () => apiClient.get<StaffMember[]>('/users').then((r) => r.data),
  createStaff: (payload: {
    fullName: string;
    email: string;
    phone?: string | null;
    password: string;
    roleName: string;
    assignedBranchIds?: string[];
  }) => apiClient.post<StaffMember>('/users', payload).then((r) => r.data),
  updateStaff: (
    id: string,
    payload: { roleName: string; assignedBranchIds?: string[]; isActive: boolean }
  ) => apiClient.put<StaffMember>(`/users/${id}`, payload).then((r) => r.data)
};

export const adminApi = {
  listRestaurants: () => apiClient.get<PlatformRestaurant[]>('/admin/restaurants').then((r) => r.data),
  createRestaurant: (payload: {
    restaurantName: string;
    slug: string;
    email: string;
    phone: string;
    city: string;
    timezone: string;
    defaultBranchName: string;
    defaultBranchCode: string;
    ownerFullName: string;
    ownerEmail: string;
    ownerPassword: string;
    planCode: string;
  }) => apiClient.post<PlatformRestaurant>('/admin/restaurants', payload).then((r) => r.data),
  uploadLogo: (restaurantId: string, file: File) => {
    const formData = new FormData();
    formData.append('file', file);
    return apiClient
      .post<{ logoUrl: string }>(`/admin/restaurants/${restaurantId}/logo`, formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      })
      .then((r) => r.data);
  },
  setStatus: (id: string, status: number) =>
    apiClient.patch(`/admin/restaurants/${id}/status`, { status }),
  getLogs: (params: { level?: string; search?: string; page?: number; pageSize?: number }) =>
    apiClient.get<PagedResult<SystemLogItem>>('/admin/logs', { params }).then((r) => r.data),
  createHangfireSession: () =>
    apiClient.post<{ dashboardUrl: string; expiresAtUtc: string }>('/admin/hangfire-session').then((r) => r.data)
};

export const reportsApi = {
  getPilotKpis: (params: { branchId?: string | null; windowDays?: number }) =>
    apiClient
      .get<PilotKpiReport>('/reports/pilot-kpis', {
        params: { branchId: params.branchId || undefined, windowDays: params.windowDays ?? 30 }
      })
      .then((r) => r.data),
  submitStaffFeedback: (payload: {
    branchId?: string | null;
    overallRating: number;
    easeOfUseRating?: number | null;
    comment?: string | null;
  }) => apiClient.post<StaffFeedbackItem>('/reports/staff-feedback', payload).then((r) => r.data),
  getTenantLogs: (params: { level?: string; search?: string; page?: number; pageSize?: number }) =>
    apiClient.get<PagedResult<SystemLogItem>>('/reports/logs', { params }).then((r) => r.data)
};
