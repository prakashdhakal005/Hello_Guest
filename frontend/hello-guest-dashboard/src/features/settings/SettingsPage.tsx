import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Avatar,
  Box,
  Button,
  Card,
  CardContent,
  Checkbox,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  Grid2 as Grid,
  MenuItem,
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
import UploadFileIcon from '@mui/icons-material/UploadFile';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { reportsApi, settingsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatDateTime } from '../../utils/formatters';
import { codeRegex, phoneSchema, strongPasswordSchema, validateLogoFile } from '../../utils/validationSchemas';

const profileSchema = z.object({
  name: z.string().trim().min(2, 'Restaurant name is required').max(160),
  email: z.string().trim().email('Enter a valid email address').max(256),
  phone: phoneSchema,
  timezone: z.string().trim().min(2, 'IANA timezone is required').max(64),
  visitCooldownMinutes: z.coerce.number().int().min(0, '0 to 1440 min').max(1440, '0 to 1440 min'),
  birthdayGreetingHourLocal: z.coerce.number().int().min(6, 'Hour must be 6-21').max(21, 'Hour must be 6-21'),
  requireDobOnRegistration: z.boolean()
});

const branchSchema = z.object({
  name: z.string().trim().min(2, 'Branch name is required').max(150),
  code: z
    .string()
    .trim()
    .min(2, 'Branch code is required')
    .max(32)
    .regex(codeRegex, 'Only letters, numbers, hyphens, and underscores allowed'),
  city: z.string().trim().max(80).optional()
});

const staffSchema = z.object({
  fullName: z.string().trim().min(2, 'Staff name is required').max(150),
  email: z.string().trim().email('Enter a valid work email').max(256),
  password: strongPasswordSchema,
  roleName: z.enum(['RestaurantAdmin', 'Manager', 'Staff'])
});

type ProfileForm = z.infer<typeof profileSchema>;
type BranchForm = z.infer<typeof branchSchema>;
type StaffForm = z.infer<typeof staffSchema>;

export function SettingsPage() {
  const [tab, setTab] = useState(0);
  const [logLevel, setLogLevel] = useState('');
  const [profileError, setProfileError] = useState<string | null>(null);
  const [branchError, setBranchError] = useState<string | null>(null);
  const [staffError, setStaffError] = useState<string | null>(null);

  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const user = useAuthStore((s) => s.user);
  const accessToken = useAuthStore((s) => s.accessToken);
  const setSession = useAuthStore((s) => s.setSession);
  const timezone = user?.timezone ?? 'Asia/Kolkata';
  const perms = new Set(user?.permissions ?? []);

  const restaurantQuery = useQuery({ queryKey: ['restaurant-current'], queryFn: settingsApi.getRestaurant });
  const branchesQuery = useQuery({ queryKey: ['branches'], queryFn: settingsApi.listBranches });
  const staffQuery = useQuery({
    queryKey: ['staff'],
    queryFn: settingsApi.listStaff,
    enabled: perms.has('staff.manage')
  });
  const logsQuery = useQuery({
    queryKey: ['tenant-logs', logLevel],
    queryFn: () => reportsApi.getTenantLogs({ level: logLevel || undefined, pageSize: 30 }),
    enabled: perms.has('reports.read') && tab === 3
  });

  const profileForm = useForm<ProfileForm>({
    resolver: zodResolver(profileSchema),
    defaultValues: {
      name: '',
      email: '',
      phone: '',
      timezone: 'Asia/Kolkata',
      visitCooldownMinutes: 30,
      birthdayGreetingHourLocal: 9,
      requireDobOnRegistration: false
    }
  });

  useEffect(() => {
    if (restaurantQuery.data) {
      const r = restaurantQuery.data;
      profileForm.reset({
        name: r.name,
        email: r.email,
        phone: r.phoneE164,
        timezone: r.timezone,
        visitCooldownMinutes: r.visitCooldownMinutes,
        birthdayGreetingHourLocal: r.birthdayGreetingHourLocal,
        requireDobOnRegistration: r.requireDobOnRegistration
      });
    }
  }, [restaurantQuery.data, profileForm]);

  const updateProfileMutation = useMutation({
    mutationFn: (v: ProfileForm) =>
      settingsApi.updateRestaurant({
        ...v,
        addressLine: restaurantQuery.data?.addressLine ?? null,
        city: restaurantQuery.data?.city ?? null,
        state: restaurantQuery.data?.state ?? null
      }),
    onSuccess: async (updated) => {
      queryClient.setQueryData(['restaurant-current'], updated);
      if (user && accessToken) {
        setSession(accessToken, {
          ...user,
          activeRestaurantName: updated.name,
          timezone: updated.timezone
        });
      }
      await queryClient.invalidateQueries({ queryKey: ['restaurant-current'] });
      setProfileError(null);
      showToast('Restaurant settings saved');
    },
    onError: (err) => setProfileError(getApiErrorMessage(err))
  });

  const uploadLogoMutation = useMutation({
    mutationFn: (file: File) => settingsApi.uploadLogo(file),
    onSuccess: async (updated) => {
      queryClient.setQueryData(['restaurant-current'], updated);
      if (user && accessToken) {
        setSession(accessToken, { ...user, activeRestaurantLogoUrl: updated.logoUrl });
      }
      await queryClient.invalidateQueries({ queryKey: ['restaurant-current'] });
      showToast('Restaurant logo updated');
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const [branchDialog, setBranchDialog] = useState(false);
  const branchForm = useForm<BranchForm>({
    resolver: zodResolver(branchSchema),
    defaultValues: { name: '', code: '', city: 'Mumbai' }
  });
  const createBranchMutation = useMutation({
    mutationFn: (v: BranchForm) =>
      settingsApi.createBranch({ name: v.name, code: v.code, city: v.city || null, addressLine: null, isDefault: false, isActive: true }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['branches'] });
      setBranchError(null);
      branchForm.reset({ name: '', code: '', city: 'Mumbai' });
      setBranchDialog(false);
      showToast('Branch created');
    },
    onError: (err) => setBranchError(getApiErrorMessage(err))
  });

  const [staffDialog, setStaffDialog] = useState(false);
  const staffForm = useForm<StaffForm>({
    resolver: zodResolver(staffSchema),
    defaultValues: { fullName: '', email: '', password: '', roleName: 'Staff' }
  });
  const createStaffMutation = useMutation({
    mutationFn: (v: StaffForm) => settingsApi.createStaff(v),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['staff'] });
      setStaffError(null);
      staffForm.reset({ fullName: '', email: '', password: '', roleName: 'Staff' });
      setStaffDialog(false);
      showToast('Staff account added');
    },
    onError: (err) => setStaffError(getApiErrorMessage(err))
  });

  return (
    <Box>
      <PageHeader title="Restaurant Settings" subtitle="Manage profile, branding logo, branches, team access, and event logs" />

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 3 }}>
        <Tab label="Profile & Rules" value={0} />
        <Tab label="Branches" value={1} />
        {perms.has('staff.manage') && <Tab label="Staff & Roles" value={2} />}
        {perms.has('reports.read') && <Tab label="Event & Error Logs" value={3} />}
      </Tabs>

      {tab === 0 && (
        restaurantQuery.isLoading ? (
          <Skeleton variant="rounded" height={360} />
        ) : restaurantQuery.isError ? (
          <ErrorState error={restaurantQuery.error} title="Failed to Load Restaurant Profile" onRetry={() => restaurantQuery.refetch()} />
        ) : (
          <Card className="hg-liquid-card">
            <CardContent>
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2.5} alignItems={{ sm: 'center' }} sx={{ mb: 3 }}>
                <Avatar
                  src={restaurantQuery.data?.logoUrl ?? undefined}
                  alt={restaurantQuery.data?.name ?? 'Logo'}
                  sx={{ width: 72, height: 72, bgcolor: 'primary.main', fontSize: 26, fontWeight: 700 }}
                >
                  {restaurantQuery.data?.name?.slice(0, 1).toUpperCase() ?? 'R'}
                </Avatar>
                <Box>
                  <Typography variant="subtitle1" fontWeight={700}>
                    Restaurant Logo
                  </Typography>
                  <Typography variant="caption" color="text.secondary" display="block" sx={{ mb: 1 }}>
                    PNG, JPG, or WebP up to 2 MB. Displayed in the dashboard and branding.
                  </Typography>
                  {perms.has('restaurant.manage') && (
                    <Button
                      variant="outlined"
                      size="small"
                      component="label"
                      startIcon={<UploadFileIcon />}
                      disabled={uploadLogoMutation.isPending}
                    >
                      {uploadLogoMutation.isPending ? 'Uploading...' : 'Upload Logo'}
                      <input
                        type="file"
                        accept=".png,.jpg,.jpeg,.webp,image/png,image/jpeg,image/webp"
                        hidden
                        onChange={(e) => {
                          const file = e.target.files?.[0];
                          e.target.value = '';
                          if (!file) return;
                          const validationError = validateLogoFile(file);
                          if (validationError) {
                            showToast(validationError, 'error');
                            return;
                          }
                          uploadLogoMutation.mutate(file);
                        }}
                      />
                    </Button>
                  )}
                </Box>
              </Stack>

              {profileError && (
                <Alert severity="error" sx={{ mb: 2, maxWidth: 720 }}>
                  {profileError}
                </Alert>
              )}

              <Box component="form" onSubmit={profileForm.handleSubmit((v) => updateProfileMutation.mutate(v))} noValidate>
                <Grid container spacing={2} maxWidth={720}>
                  <Grid size={{ xs: 12, sm: 6 }}>
                    <TextField
                      label="Restaurant Name"
                      fullWidth
                      {...profileForm.register('name')}
                      error={!!profileForm.formState.errors.name}
                      helperText={profileForm.formState.errors.name?.message}
                    />
                  </Grid>
                  <Grid size={{ xs: 12, sm: 6 }}>
                    <TextField
                      label="Contact Email"
                      fullWidth
                      {...profileForm.register('email')}
                      error={!!profileForm.formState.errors.email}
                      helperText={profileForm.formState.errors.email?.message}
                    />
                  </Grid>
                  <Grid size={{ xs: 12, sm: 6 }}>
                    <TextField
                      label="Phone"
                      fullWidth
                      {...profileForm.register('phone')}
                      error={!!profileForm.formState.errors.phone}
                      helperText={profileForm.formState.errors.phone?.message}
                    />
                  </Grid>
                  <Grid size={{ xs: 12, sm: 6 }}>
                    <TextField
                      label="Timezone (IANA)"
                      fullWidth
                      {...profileForm.register('timezone')}
                      error={!!profileForm.formState.errors.timezone}
                      helperText={profileForm.formState.errors.timezone?.message}
                    />
                  </Grid>
                  <Grid size={{ xs: 12, sm: 6 }}>
                    <TextField
                      label="Duplicate Check-In Cooldown (Minutes)"
                      type="number"
                      fullWidth
                      {...profileForm.register('visitCooldownMinutes')}
                      error={!!profileForm.formState.errors.visitCooldownMinutes}
                      helperText={profileForm.formState.errors.visitCooldownMinutes?.message}
                    />
                  </Grid>
                  <Grid size={{ xs: 12, sm: 6 }}>
                    <TextField
                      label="Birthday Greeting Hour (Local 6-21)"
                      type="number"
                      fullWidth
                      {...profileForm.register('birthdayGreetingHourLocal')}
                      error={!!profileForm.formState.errors.birthdayGreetingHourLocal}
                      helperText={profileForm.formState.errors.birthdayGreetingHourLocal?.message}
                    />
                  </Grid>
                  <Grid size={{ xs: 12 }}>
                    <Controller
                      name="requireDobOnRegistration"
                      control={profileForm.control}
                      render={({ field }) => (
                        <FormControlLabel
                          control={<Checkbox checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                          label="Require Date of Birth during guest registration"
                        />
                      )}
                    />
                  </Grid>
                  {perms.has('restaurant.manage') && (
                    <Grid size={{ xs: 12 }}>
                      <Button type="submit" variant="contained" disabled={updateProfileMutation.isPending}>
                        {updateProfileMutation.isPending ? 'Saving...' : 'Save Settings'}
                      </Button>
                    </Grid>
                  )}
                </Grid>
              </Box>
            </CardContent>
          </Card>
        )
      )}

      {tab === 1 && (
        branchesQuery.isLoading ? (
          <Skeleton variant="rounded" height={240} />
        ) : branchesQuery.isError ? (
          <ErrorState error={branchesQuery.error} title="Failed to Load Branches" onRetry={() => branchesQuery.refetch()} />
        ) : (
          <Card className="hg-liquid-card">
            <CardContent>
              <Stack direction="row" justifyContent="space-between" sx={{ mb: 2 }}>
                <Typography variant="h6">Branches</Typography>
                {perms.has('branches.manage') && (
                  <Button variant="contained" onClick={() => { setBranchError(null); setBranchDialog(true); }}>
                    Add Branch
                  </Button>
                )}
              </Stack>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Name</TableCell>
                    <TableCell>Code</TableCell>
                    <TableCell>City</TableCell>
                    <TableCell>Status</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {branchesQuery.data?.map((b) => (
                    <TableRow key={b.id}>
                      <TableCell sx={{ fontWeight: 600 }}>{b.name} {b.isDefault && <Chip size="small" label="Default" sx={{ ml: 1 }} />}</TableCell>
                      <TableCell>{b.code}</TableCell>
                      <TableCell>{b.city ?? '—'}</TableCell>
                      <TableCell><Chip size="small" label={b.isActive ? 'Active' : 'Inactive'} color={b.isActive ? 'success' : 'default'} /></TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        )
      )}

      {tab === 2 && perms.has('staff.manage') && (
        staffQuery.isLoading ? (
          <Skeleton variant="rounded" height={240} />
        ) : staffQuery.isError ? (
          <ErrorState error={staffQuery.error} title="Failed to Load Staff" onRetry={() => staffQuery.refetch()} />
        ) : (
          <Card className="hg-liquid-card">
            <CardContent>
              <Stack direction="row" justifyContent="space-between" sx={{ mb: 2 }}>
                <Typography variant="h6">Staff Members</Typography>
                <Button variant="contained" onClick={() => { setStaffError(null); setStaffDialog(true); }}>
                  Add Staff Member
                </Button>
              </Stack>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Name</TableCell>
                    <TableCell>Email</TableCell>
                    <TableCell>Role</TableCell>
                    <TableCell>Status</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {staffQuery.data?.map((s) => (
                    <TableRow key={s.restaurantUserId}>
                      <TableCell sx={{ fontWeight: 600 }}>{s.fullName}</TableCell>
                      <TableCell>{s.email}</TableCell>
                      <TableCell><Chip size="small" label={s.roleName} variant="outlined" /></TableCell>
                      <TableCell><Chip size="small" label={s.isActive ? 'Active' : 'Disabled'} color={s.isActive ? 'success' : 'default'} /></TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        )
      )}

      {tab === 3 && perms.has('reports.read') && (
        logsQuery.isLoading ? (
          <Skeleton variant="rounded" height={280} />
        ) : logsQuery.isError ? (
          <ErrorState error={logsQuery.error} title="Failed to Load Event Logs" onRetry={() => logsQuery.refetch()} />
        ) : (
          <Card className="hg-liquid-card">
            <CardContent>
              <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 2 }}>
                <Typography variant="h6">Restaurant Event &amp; Error Logs</Typography>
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
                <EmptyState title="No Log Entries Found" description="No recorded events or errors match the selected filter." />
              ) : (
                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Time</TableCell>
                      <TableCell>Level</TableCell>
                      <TableCell>Event</TableCell>
                      <TableCell>Message</TableCell>
                      <TableCell>Path</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {logsQuery.data?.items.map((l) => (
                      <TableRow key={l.id}>
                        <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(l.timestampUtc, timezone)}</TableCell>
                        <TableCell>
                          <Chip
                            size="small"
                            label={l.level}
                            color={l.level === 'Error' ? 'error' : l.level === 'Warning' ? 'warning' : 'default'}
                          />
                        </TableCell>
                        <TableCell>{l.eventName ?? '—'}</TableCell>
                        <TableCell>{l.message}</TableCell>
                        <TableCell>{l.requestPath ?? '—'}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>
        )
      )}

      <Dialog open={branchDialog} onClose={() => setBranchDialog(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Add Branch</DialogTitle>
        <form onSubmit={branchForm.handleSubmit((v) => createBranchMutation.mutate(v))} noValidate>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 0.5 }}>
              {branchError && <Alert severity="error">{branchError}</Alert>}
              <TextField
                label="Branch Name"
                fullWidth
                required
                {...branchForm.register('name')}
                error={!!branchForm.formState.errors.name}
                helperText={branchForm.formState.errors.name?.message}
              />
              <TextField
                label="Branch Code"
                placeholder="e.g. JHU-03"
                fullWidth
                required
                {...branchForm.register('code')}
                error={!!branchForm.formState.errors.code}
                helperText={branchForm.formState.errors.code?.message}
              />
              <TextField
                label="City"
                fullWidth
                {...branchForm.register('city')}
                error={!!branchForm.formState.errors.city}
                helperText={branchForm.formState.errors.city?.message}
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setBranchDialog(false)}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={createBranchMutation.isPending}>
              {createBranchMutation.isPending ? 'Creating...' : 'Create'}
            </Button>
          </DialogActions>
        </form>
      </Dialog>

      <Dialog open={staffDialog} onClose={() => setStaffDialog(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Add Staff Member</DialogTitle>
        <form onSubmit={staffForm.handleSubmit((v) => createStaffMutation.mutate(v))} noValidate>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 0.5 }}>
              {staffError && <Alert severity="error">{staffError}</Alert>}
              <TextField
                label="Full Name"
                fullWidth
                required
                {...staffForm.register('fullName')}
                error={!!staffForm.formState.errors.fullName}
                helperText={staffForm.formState.errors.fullName?.message}
              />
              <TextField
                label="Email"
                type="email"
                fullWidth
                required
                {...staffForm.register('email')}
                error={!!staffForm.formState.errors.email}
                helperText={staffForm.formState.errors.email?.message}
              />
              <TextField
                label="Temporary Password"
                type="password"
                fullWidth
                required
                {...staffForm.register('password')}
                error={!!staffForm.formState.errors.password}
                helperText={staffForm.formState.errors.password?.message ?? 'Min 8 chars, upper, lower & digit'}
              />
              <Controller
                name="roleName"
                control={staffForm.control}
                render={({ field }) => (
                  <TextField select label="Role" fullWidth {...field}>
                    <MenuItem value="RestaurantAdmin">RestaurantAdmin</MenuItem>
                    <MenuItem value="Manager">Manager</MenuItem>
                    <MenuItem value="Staff">Staff</MenuItem>
                  </TextField>
                )}
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setStaffDialog(false)}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={createStaffMutation.isPending}>
              {createStaffMutation.isPending ? 'Adding...' : 'Add Staff'}
            </Button>
          </DialogActions>
        </form>
      </Dialog>
    </Box>
  );
}
