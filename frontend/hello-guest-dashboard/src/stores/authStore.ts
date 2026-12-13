import { create } from 'zustand';
import type { AuthUser } from '../api/types';

interface AuthState {
  accessToken: string | null;
  user: AuthUser | null;
  activeBranchId: string | null;
  initialized: boolean;
  setSession: (accessToken: string, user: AuthUser) => void;
  setActiveBranchId: (branchId: string | null) => void;
  clearSession: () => void;
  markInitialized: () => void;
}

export const useAuthStore = create<AuthState>((set, get) => ({
  accessToken: null,
  user: null,
  activeBranchId: null,
  initialized: false,

  setSession: (accessToken, user) => {
    const currentBranch = get().activeBranchId;
    const validExisting = currentBranch && user.branches.some((b) => b.id === currentBranch);
    const defaultBranch = user.branches.find((b) => b.isDefault)?.id ?? user.branches[0]?.id ?? null;

    set({
      accessToken,
      user,
      activeBranchId: validExisting ? currentBranch : defaultBranch,
      initialized: true
    });
  },

  setActiveBranchId: (branchId) => set({ activeBranchId: branchId }),

  clearSession: () =>
    set({
      accessToken: null,
      user: null,
      activeBranchId: null,
      initialized: true
    }),

  markInitialized: () => set({ initialized: true })
}));
