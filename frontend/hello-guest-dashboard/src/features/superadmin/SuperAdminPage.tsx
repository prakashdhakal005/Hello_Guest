import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Avatar,
  Box,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  MenuItem,
  Paper,
  Skeleton,
  Stack,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  Tabs,
  TextField,
  Typography
} from '@mui/material';
import OpenInNewIcon from '@mui/icons-material/OpenInNew';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { adminApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';
import { useUiStore } from '../../stores/uiStore';
import { formatDateTime } from '../../utils/formatters';
import { codeRegex, phoneSchema, slugRegex, strongPasswordSchema, validateLogoFile } from '../../utils/validationSchemas';

const onboardSchema = z.object({
  restaurantName: z.string().trim().min(2, 'Restaurant name is required').max(160),
  slug: z
    .string()
    .trim()
    .min(2, 'Slug is required')
    .max(120)
    .regex(slugRegex, 'Slug must use lowercase letters, numbers, and hyphens only'),
  email: z.string().trim().email('Enter a valid restaurant email').max(256),
  phone: phoneSchema,
  city: z.string().trim().min(2, 'City is required').max(80),
  timezone: z.string().trim().min(2).max(64),
  defaultBranchName: z.string().trim().min(2, 'Branch name is required').max(150),
  defaultBranchCode: z
    .string()
    .trim()
    .min(2, 'Branch code is required')
    .max(32)
    .regex(codeRegex, 'Alphanumeric, hyphens, or underscores only'),
  ownerFullName: z.string().trim().min(2, 'Owner full name is required').max(150),
  ownerEmail: z.string().trim().email('Enter a valid owner email').max(256),
  ownerPassword: strongPasswordSchema,
  planCode: z.enum(['starter', 'professional', 'premium'])
});

type OnboardForm = z.infer<typeof onboardSchema>;

export function SuperAdminPage() {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const [tab, setTab] = useState(0);
  const [open, setOpen] = useState(false);
  const [logoFile, setLogoFile] = useState<File | null>(null);
  const [logoError, setLogoError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [logLevel, setLogLevel] = useState('');
  const [logSearch, setLogSearch] = useState('');

  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors }
  } = useForm<OnboardForm>({
    resolver: zodResolver(onboardSchema),
    defaultValues: {
      restaurantName: '',
      slug: '',
      email: '',
      phone: '+91',
      city: 'Mumbai',
      timezone: 'Asia/Kolkata',
      defaultBranchName: 'Main Branch',
      defaultBranchCode: 'MAIN-01',
      ownerFullName: '',
      ownerEmail: '',
      ownerPassword: '',
      planCode: 'starter'
    }
  });

  const restaurantsQuery = useQuery({ queryKey: ['admin-restaurants'], queryFn: adminApi.listRestaurants });
  const logsQuery = useQuery({
    queryKey: ['admin-logs', logLevel, logSearch],
    queryFn: () => adminApi.getLogs({ level: logLevel || undefined, search: logSearch || undefined, pageSize: 50 }),
    enabled: tab === 1
  });

  const createMutation = useMutation({
    mutationFn: async (v: OnboardForm) => {
      const created = await adminApi.createRestaurant(v);
      let logoUploadError: string | null = null;
      if (logoFile) {
        try {
          await adminApi.uploadLogo(created.id, logoFile);
        } catch (err) {
          logoUploadError = getApiErrorMessage(err);
        }
      }
      return { created, logoUploadError };
    },
    onSuccess: async ({ logoUploadError }) => {
      await queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      setLogoFile(null);
      setLogoError(null);
      setFormError(null);
      reset();
      setOpen(false);
      if (logoUploadError) {
        showToast(`Restaurant onboarded, but logo upload failed: ${logoUploadError}`, 'warning');
      } else {
        showToast('Restaurant tenant onboarded!');
      }
    },
    onError: (err) => setFormError(getApiErrorMessage(err))
  });

  const uploadRowLogoMutation = useMutation({
    mutationFn: ({ id, file }: { id: string; file: File }) => adminApi.uploadLogo(id, file),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      showToast('Restaurant logo updated');
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const statusMutation = useMutation({
    mutationFn: ({ id, status }: { id: string; status: number }) => adminApi.setStatus(id, status),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      showToast('Restaurant status updated');
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const openHangfireDashboard = async () => {
    try {
      const res = await adminApi.createHangfireSession();
      window.open(res.dashboardUrl, '_blank', 'noopener,noreferrer');
    } catch (err) {
      showToast(getApiErrorMessage(err), 'error');
    }
  };

  return (
    <Box>
      <PageHeader
        title="Platform Administration"
        subtitle="Manage multi-tenant restaurants, Hangfire background jobs, and Serilog event/error logs"
        action={
          <Stack direction="row" spacing={1.5}>
            <Button variant="outlined" startIcon={<OpenInNewIcon />} onClick={openHangfireDashboard}>
              Hangfire Job Monitor
            </Button>
            <Button
              variant="contained"
              onClick={() => {
                setFormError(null);
                setLogoError(null);
                setOpen(true);
              }}
            >
              Onboard Restaurant
            </Button>
          </Stack>
        }
      />

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 2.5 }}>
        <Tab label="Restaurants" value={0} />
        <Tab label="System & Error Logs" value={1} />
      </Tabs>

      {tab === 0 && (
        restaurantsQuery.isLoading ? (
          <Skeleton variant="rounded" height={260} />
        ) : restaurantsQuery.isError ? (
          <ErrorState error={restaurantsQuery.error} title="Unable to Load Platform Restaurants" onRetry={() => restaurantsQuery.refetch()} />
        ) : restaurantsQuery.data && restaurantsQuery.data.length === 0 ? (
          <EmptyState title="No Restaurants Onboarded" description="Create your first restaurant tenant to begin." />
        ) : (
          <Paper sx={{ borderRadius: 4, overflow: 'hidden' }}>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Restaurant</TableCell>
                  <TableCell>City</TableCell>
                  <TableCell>Plan</TableCell>
                  <TableCell align="right">Guests</TableCell>
                  <TableCell>Status</TableCell>
                  <TableCell align="right">Actions</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {restaurantsQuery.data?.map((r) => (
                  <TableRow key={r.id}>
                    <TableCell>
                      <Stack direction="row" spacing={1.5} alignItems="center">
                        <Avatar src={r.logoUrl ?? undefined} sx={{ width: 30, height: 30, fontSize: 13 }}>
                          {r.name.slice(0, 1).toUpperCase()}
                        </Avatar>
                        <Typography variant="body2" fontWeight={700}>
                          {r.name} ({r.slug})
                        </Typography>
                      </Stack>
                    </TableCell>
                    <TableCell>{r.city}</TableCell>
                    <TableCell>{r.planName}</TableCell>
                    <TableCell align="right">{r.guestCount}</TableCell>
                    <TableCell>
                      <Chip size="small" label={r.status} color={r.status === 'Active' ? 'success' : r.status === 'Suspended' ? 'error' : 'default'} />
                    </TableCell>
                    <TableCell align="right">
                      <Stack direction="row" spacing={1} justifyContent="flex-end">
                        <Button size="small" component="label" disabled={uploadRowLogoMutation.isPending}>
                          Logo
                          <input
                            type="file"
                            accept=".png,.jpg,.jpeg,.webp,image/png,image/jpeg,image/webp"
                            hidden
                            onChange={(e) => {
                              const f = e.target.files?.[0];
                              e.target.value = '';
                              if (!f) return;
                              const err = validateLogoFile(f);
                              if (err) {
                                showToast(err, 'error');
                                return;
                              }
                              uploadRowLogoMutation.mutate({ id: r.id, file: f });
                            }}
                          />
                        </Button>
                        {r.status !== 'Suspended' ? (
                          <Button size="small" color="error" disabled={statusMutation.isPending} onClick={() => statusMutation.mutate({ id: r.id, status: 3 })}>
                            Suspend
                          </Button>
                        ) : (
                          <Button size="small" color="success" disabled={statusMutation.isPending} onClick={() => statusMutation.mutate({ id: r.id, status: 2 })}>
                            Activate
                          </Button>
                        )}
                      </Stack>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>
        )
      )}

      {tab === 1 && (
        logsQuery.isLoading ? (
          <Skeleton variant="rounded" height={280} />
        ) : logsQuery.isError ? (
          <ErrorState error={logsQuery.error} title="Unable to Load System Logs" onRetry={() => logsQuery.refetch()} />
        ) : (
          <Paper sx={{ borderRadius: 4, p: 2 }}>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2 }}>
              <TextField
                size="small"
                label="Search message, event, or path"
                value={logSearch}
                onChange={(e) => setLogSearch(e.target.value)}
                sx={{ flexGrow: 1 }}
              />
              <TextField
                select
                size="small"
                label="Level"
                value={logLevel}
                onChange={(e) => setLogLevel(e.target.value)}
                sx={{ minWidth: 160 }}
              >
                <MenuItem value="">All Levels</MenuItem>
                <MenuItem value="Information">Information</MenuItem>
                <MenuItem value="Warning">Warning</MenuItem>
                <MenuItem value="Error">Error</MenuItem>
              </TextField>
            </Stack>
            {logsQuery.data && logsQuery.data.items.length === 0 ? (
              <EmptyState title="No Matching Logs" description="No platform events or errors match the current filter." />
            ) : (
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Timestamp</TableCell>
                    <TableCell>Level</TableCell>
                    <TableCell>Event</TableCell>
                    <TableCell>Message</TableCell>
                    <TableCell>Path / Status</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {logsQuery.data?.items.map((l) => (
                    <TableRow key={l.id}>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(l.timestampUtc)}</TableCell>
                      <TableCell>
                        <Chip
                          size="small"
                          label={l.level}
                          color={l.level === 'Error' ? 'error' : l.level === 'Warning' ? 'warning' : 'default'}
                        />
                      </TableCell>
                      <TableCell>{l.eventName ?? '—'}</TableCell>
                      <TableCell>
                        <Typography variant="body2">{l.message}</Typography>
                        {l.exception && (
                          <Typography variant="caption" color="error" sx={{ display: 'block', whiteSpace: 'pre-wrap' }}>
                            {l.exception.slice(0, 220)}
                          </Typography>
                        )}
                      </TableCell>
                      <TableCell>{l.requestPath ? `${l.requestPath} ${l.statusCode ?? ''}` : '—'}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Paper>
        )
      )}

      <Dialog open={open} onClose={() => setOpen(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Onboard Restaurant Tenant</DialogTitle>
        <form onSubmit={handleSubmit((v) => createMutation.mutate(v))} noValidate>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 0.5 }}>
              {formError && <Alert severity="error">{formError}</Alert>}
              <TextField
                label="Restaurant Name"
                fullWidth
                required
                {...register('restaurantName')}
                error={!!errors.restaurantName}
                helperText={errors.restaurantName?.message}
              />
              <TextField
                label="Slug (lowercase-hyphens)"
                fullWidth
                required
                {...register('slug')}
                error={!!errors.slug}
                helperText={errors.slug?.message}
              />
              <TextField
                label="Restaurant Email"
                fullWidth
                required
                {...register('email')}
                error={!!errors.email}
                helperText={errors.email?.message}
              />
              <TextField
                label="Phone"
                fullWidth
                required
                {...register('phone')}
                error={!!errors.phone}
                helperText={errors.phone?.message}
              />
              <Box>
                <Button variant="outlined" component="label" startIcon={<UploadFileIcon />} fullWidth>
                  {logoFile ? `Logo: ${logoFile.name}` : 'Upload Restaurant Logo (Optional PNG/JPG/WebP)'}
                  <input
                    type="file"
                    accept=".png,.jpg,.jpeg,.webp,image/png,image/jpeg,image/webp"
                    hidden
                    onChange={(e) => {
                      const f = e.target.files?.[0] ?? null;
                      if (!f) {
                        setLogoFile(null);
                        setLogoError(null);
                        return;
                      }
                      const err = validateLogoFile(f);
                      if (err) {
                        setLogoFile(null);
                        setLogoError(err);
                      } else {
                        setLogoFile(f);
                        setLogoError(null);
                      }
                    }}
                  />
                </Button>
                {logoError && (
                  <Typography variant="caption" color="error" sx={{ mt: 0.5, display: 'block' }}>
                    {logoError}
                  </Typography>
                )}
              </Box>
              <TextField
                label="Default Branch Name"
                fullWidth
                required
                {...register('defaultBranchName')}
                error={!!errors.defaultBranchName}
                helperText={errors.defaultBranchName?.message}
              />
              <TextField
                label="Default Branch Code"
                fullWidth
                required
                {...register('defaultBranchCode')}
                error={!!errors.defaultBranchCode}
                helperText={errors.defaultBranchCode?.message}
              />
              <TextField
                label="Owner Full Name"
                fullWidth
                required
                {...register('ownerFullName')}
                error={!!errors.ownerFullName}
                helperText={errors.ownerFullName?.message}
              />
              <TextField
                label="Owner Email"
                fullWidth
                required
                {...register('ownerEmail')}
                error={!!errors.ownerEmail}
                helperText={errors.ownerEmail?.message}
              />
              <TextField
                label="Owner Password"
                type="password"
                fullWidth
                required
                {...register('ownerPassword')}
                error={!!errors.ownerPassword}
                helperText={errors.ownerPassword?.message ?? 'Min 8 chars, upper, lower & digit'}
              />
              <Controller
                name="planCode"
                control={control}
                render={({ field }) => (
                  <TextField select label="Plan" fullWidth {...field}>
                    <MenuItem value="starter">Starter (INR 499/mo)</MenuItem>
                    <MenuItem value="professional">Professional (INR 999/mo)</MenuItem>
                    <MenuItem value="premium">Premium (INR 1,999/mo)</MenuItem>
                  </TextField>
                )}
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setOpen(false)}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={createMutation.isPending}>
              {createMutation.isPending ? 'Creating...' : 'Create Tenant'}
            </Button>
          </DialogActions>
        </form>
      </Dialog>
    </Box>
  );
}
