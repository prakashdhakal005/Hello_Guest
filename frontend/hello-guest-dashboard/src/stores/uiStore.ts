import { create } from 'zustand';

export interface ToastMessage {
  id: number;
  severity: 'success' | 'error' | 'warning' | 'info';
  message: string;
}

interface UiState {
  toast: ToastMessage | null;
  showToast: (message: string, severity?: ToastMessage['severity']) => void;
  clearToast: () => void;
}

export const useUiStore = create<UiState>((set) => ({
  toast: null,
  showToast: (message, severity = 'success') =>
    set({ toast: { id: Date.now(), message, severity } }),
  clearToast: () => set({ toast: null })
}));
