import axios, { type AxiosError, type InternalAxiosRequestConfig } from 'axios';
import { useAuthStore } from '../stores/authStore';
import type { AuthTokenResponse } from './types';

const baseURL = import.meta.env.VITE_API_BASE_URL || '/api';

export const apiClient = axios.create({
  baseURL,
  withCredentials: true
});

let refreshPromise: Promise<string | null> | null = null;

export async function silentRefresh(): Promise<string | null> {
  if (!refreshPromise) {
    refreshPromise = axios
      .post<AuthTokenResponse>(
        `${baseURL}/auth/refresh`,
        {},
        {
          withCredentials: true,
          headers: { 'X-Requested-With': 'XMLHttpRequest' }
        }
      )
      .then((res) => {
        useAuthStore.getState().setSession(res.data.accessToken, res.data.user);
        return res.data.accessToken;
      })
      .catch(() => {
        useAuthStore.getState().clearSession();
        return null;
      })
      .finally(() => {
        refreshPromise = null;
      });
  }
  return refreshPromise;
}

apiClient.interceptors.request.use((config: InternalAxiosRequestConfig) => {
  const token = useAuthStore.getState().accessToken;
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

apiClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined;
    if (
      error.response?.status === 401 &&
      original &&
      !original._retry &&
      !original.url?.includes('/auth/login') &&
      !original.url?.includes('/auth/refresh')
    ) {
      original._retry = true;
      const newToken = await silentRefresh();
      if (newToken) {
        original.headers.Authorization = `Bearer ${newToken}`;
        return apiClient(original);
      }
    }
    return Promise.reject(error);
  }
);

interface ApiErrorPayload {
  code?: string;
  message?: string;
  details?: Record<string, string[] | unknown>;
}

export function isNotFoundError(err: unknown): boolean {
  return axios.isAxiosError(err) && err.response?.status === 404;
}

export function getApiFieldErrors(err: unknown): Record<string, string> {
  if (!axios.isAxiosError(err)) return {};
  const data = err.response?.data as ApiErrorPayload | undefined;
  if (!data?.details || typeof data.details !== 'object') return {};

  const result: Record<string, string> = {};
  for (const [key, val] of Object.entries(data.details)) {
    if (Array.isArray(val) && val.length > 0) {
      result[key] = val.join(' ');
    }
  }
  return result;
}

export function getApiErrorMessage(err: unknown, notFoundFallback = 'Entry not found.'): string {
  if (!axios.isAxiosError(err)) {
    return err instanceof Error ? err.message : 'Something went wrong. Please try again.';
  }

  if (!err.response) {
    return 'Unable to reach the server. Please check your connection and try again.';
  }

  const status = err.response.status;
  const data = err.response.data as ApiErrorPayload | undefined;

  if (data?.details && typeof data.details === 'object' && !Array.isArray(data.details)) {
    const fieldMessages = Object.entries(data.details)
      .filter(([, v]) => Array.isArray(v) && v.length > 0)
      .map(([field, msgs]) => `${field}: ${(msgs as string[]).join(', ')}`);
    if (fieldMessages.length > 0) {
      return fieldMessages.join(' • ');
    }
  }

  if (data?.message) {
    return data.message;
  }

  switch (status) {
    case 400:
      return 'Invalid request. Please review the entered details.';
    case 401:
      return 'Your session has expired. Please sign in again.';
    case 403:
      return 'You do not have permission to perform this action.';
    case 404:
      return notFoundFallback;
    case 409:
      return 'This action conflicts with an existing record.';
    case 410:
      return 'This item or QR token is no longer valid.';
    case 413:
      return 'Uploaded file exceeds the maximum allowed size.';
    case 429:
      return 'Too many requests. Please wait a moment and try again.';
    default:
      return status >= 500
        ? 'A server error occurred. Please try again shortly.'
        : 'Request failed. Please try again.';
  }
}
