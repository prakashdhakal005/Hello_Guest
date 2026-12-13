import { Alert, AlertTitle, Box, Button, Stack, Typography } from '@mui/material';
import RefreshIcon from '@mui/icons-material/Refresh';
import type { ReactNode } from 'react';
import { getApiErrorMessage } from '../api/client';

export function PageHeader({
  title,
  subtitle,
  action
}: {
  title: string;
  subtitle?: string;
  action?: ReactNode;
}) {
  return (
    <Stack
      direction={{ xs: 'column', sm: 'row' }}
      justifyContent="space-between"
      alignItems={{ xs: 'flex-start', sm: 'center' }}
      spacing={2}
      sx={{ mb: 3 }}
    >
      <Box>
        <Typography
          variant="h5"
          sx={{
            background: 'linear-gradient(135deg, #1E1B4B 0%, #4F46E5 55%, #7C3AED 100%)',
            WebkitBackgroundClip: 'text',
            WebkitTextFillColor: 'transparent'
          }}
        >
          {title}
        </Typography>
        {subtitle && (
          <Typography variant="body2" color="text.secondary" sx={{ mt: 0.4 }}>
            {subtitle}
          </Typography>
        )}
      </Box>
      {action && <Box>{action}</Box>}
    </Stack>
  );
}

export function EmptyState({
  icon,
  title,
  description,
  actionLabel,
  onAction
}: {
  icon?: ReactNode;
  title: string;
  description: string;
  actionLabel?: string;
  onAction?: () => void;
}) {
  return (
    <Box
      className="hg-liquid-card"
      sx={{
        py: 6,
        px: 3,
        textAlign: 'center',
        border: '1px dashed rgba(99, 102, 241, 0.3)',
        borderRadius: 4,
        background: 'linear-gradient(145deg, rgba(255,255,255,0.78) 0%, rgba(238,242,255,0.55) 100%)',
        backdropFilter: 'blur(16px)'
      }}
    >
      {icon && <Box sx={{ color: 'primary.main', opacity: 0.85, mb: 1.5 }}>{icon}</Box>}
      <Typography variant="subtitle1" fontWeight={700}>
        {title}
      </Typography>
      <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5, maxWidth: 440, mx: 'auto' }}>
        {description}
      </Typography>
      {actionLabel && onAction && (
        <Button variant="contained" onClick={onAction} sx={{ mt: 2.5 }}>
          {actionLabel}
        </Button>
      )}
    </Box>
  );
}

export function ErrorState({
  error,
  title = 'Unable to Load Data',
  notFoundFallback,
  onRetry,
  actionLabel,
  onAction
}: {
  error: unknown;
  title?: string;
  notFoundFallback?: string;
  onRetry?: () => void;
  actionLabel?: string;
  onAction?: () => void;
}) {
  const message = getApiErrorMessage(error, notFoundFallback);
  return (
    <Alert
      severity="error"
      variant="outlined"
      sx={{
        borderRadius: 3,
        bgcolor: 'rgba(254, 242, 242, 0.85)',
        backdropFilter: 'blur(12px)',
        alignItems: 'center'
      }}
      action={
        <Stack direction="row" spacing={1}>
          {onRetry && (
            <Button size="small" color="error" startIcon={<RefreshIcon />} onClick={onRetry}>
              Retry
            </Button>
          )}
          {actionLabel && onAction && (
            <Button size="small" color="inherit" onClick={onAction}>
              {actionLabel}
            </Button>
          )}
        </Stack>
      }
    >
      <AlertTitle sx={{ fontWeight: 700 }}>{title}</AlertTitle>
      {message}
    </Alert>
  );
}
