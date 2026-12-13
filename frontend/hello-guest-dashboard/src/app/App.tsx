import { Alert, Box, CircularProgress, CssBaseline, Snackbar, ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useEffect } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { silentRefresh } from '../api/client';
import { BirthdaysPage } from '../features/birthdays/BirthdaysPage';
import { CheckInPage } from '../features/check-in/CheckInPage';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { GuestProfilePage } from '../features/guests/GuestProfilePage';
import { GuestsPage } from '../features/guests/GuestsPage';
import { LoginPage } from '../features/auth/LoginPage';
import { ReportsPage } from '../features/reports/ReportsPage';
import { RewardsPage } from '../features/rewards/RewardsPage';
import { SettingsPage } from '../features/settings/SettingsPage';
import { SuperAdminPage } from '../features/superadmin/SuperAdminPage';
import { DashboardLayout } from '../layouts/DashboardLayout';
import { useAuthStore } from '../stores/authStore';
import { useUiStore } from '../stores/uiStore';
import { appTheme } from './theme';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      staleTime: 30_000
    }
  }
});

function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { user, initialized } = useAuthStore();
  if (!initialized) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', minHeight: '100vh' }}>
        <CircularProgress />
      </Box>
    );
  }
  if (!user) {
    return <Navigate to="/login" replace />;
  }
  return <>{children}</>;
}

export function App() {
  const { toast, clearToast } = useUiStore();

  useEffect(() => {
    silentRefresh();
  }, []);

  return (
    <QueryClientProvider client={queryClient}>
      <ThemeProvider theme={appTheme}>
        <CssBaseline />
        <BrowserRouter>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route
              path="/"
              element={
                <ProtectedRoute>
                  <DashboardLayout />
                </ProtectedRoute>
              }
            >
              <Route index element={<DashboardPage />} />
              <Route path="check-in" element={<CheckInPage />} />
              <Route path="guests" element={<GuestsPage />} />
              <Route path="guests/:guestId" element={<GuestProfilePage />} />
              <Route path="birthdays" element={<BirthdaysPage />} />
              <Route path="rewards" element={<RewardsPage />} />
              <Route path="reports" element={<ReportsPage />} />
              <Route path="settings" element={<SettingsPage />} />
              <Route path="admin" element={<SuperAdminPage />} />
            </Route>
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>

        <Snackbar
          open={!!toast}
          autoHideDuration={4000}
          onClose={clearToast}
          anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        >
          {toast ? (
            <Alert severity={toast.severity} onClose={clearToast} variant="filled">
              {toast.message}
            </Alert>
          ) : undefined}
        </Snackbar>
      </ThemeProvider>
    </QueryClientProvider>
  );
}
