import {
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
import { reportsApi, settingsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatDateTime } from '../../utils/formatters';

export function SettingsPage() {
  const [tab, setTab] = useState(0);
  const [logLevel, setLogLevel] = useState('');
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const user = useAuthStore((s) => s.user);
  const accessToken = useAuthStore((s) => s.accessToken);
  const setSession = useAuthStore((s) => s.setSession);
  const timezone = user?.timezone ?? 'Asia/Kolkata';
  const perms = new Set(user?.permissions ?? []);

  const { data: restaurant } = useQuery({ queryKey: ['restaurant-current'], queryFn: settingsApi.getRestaurant });
  const { data: branches } = useQuery({ queryKey: ['branches'], queryFn: settingsApi.listBranches });
  const { data: staff } = useQuery({
    queryKey: ['staff'],
    queryFn: settingsApi.listStaff,
    enabled: perms.has('staff.manage')
  });
  const { data: tenantLogs } = useQuery({
    queryKey: ['tenant-logs', logLevel],
    queryFn: () => reportsApi.getTenantLogs({ level: logLevel || undefined, pageSize: 30 }),
    enabled: perms.has('reports.read') && tab === 3
  });

  const [profileForm, setProfileForm] = useState({
    name: '',
    email: '',
    phone: '',
    addressLine: '',
    city: '',
    state: '',
    timezone: 'Asia/Kolkata',
    visitCooldownMinutes: 30,
    birthdayGreetingHourLocal: 9,
    requireDobOnRegistration: false
  });

  useEffect(() => {
    if (restaurant) {
      setProfileForm({
        name: restaurant.name,
        email: restaurant.email,
        phone: restaurant.phoneE164,
        addressLine: restaurant.addressLine ?? '',
        city: restaurant.city ?? '',
        state: restaurant.state ?? '',
        timezone: restaurant.timezone,
        visitCooldownMinutes: restaurant.visitCooldownMinutes,
        birthdayGreetingHourLocal: restaurant.birthdayGreetingHourLocal,
        requireDobOnRegistration: restaurant.requireDobOnRegistration
      });
    }
  }, [restaurant]);

  const updateProfileMutation = useMutation({
    mutationFn: () => settingsApi.updateRestaurant(profileForm),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['restaurant-current'] });
      showToast('Restaurant settings saved');
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const uploadLogoMutation = useMutation({
    mutationFn: (file: File) => settingsApi.uploadLogo(file),
    onSuccess: (updated) => {
      queryClient.invalidateQueries({ queryKey: ['restaurant-current'] });
      if (user && accessToken) {
        setSession(accessToken, { ...user, activeRestaurantLogoUrl: updated.logoUrl });
      }
      showToast('Restaurant logo updated');
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const [branchDialog, setBranchDialog] = useState(false);
  const [branchForm, setBranchForm] = useState({ name: '', code: '', city: 'Mumbai', addressLine: '', isDefault: false });
  const createBranchMutation = useMutation({
    mutationFn: () => settingsApi.createBranch({ ...branchForm, isActive: true }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['branches'] });
      showToast('Branch created');
      setBranchDialog(false);
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const [staffDialog, setStaffDialog] = useState(false);
  const [staffForm, setStaffForm] = useState({ fullName: '', email: '', phone: '', password: '', roleName: 'Staff' });
  const createStaffMutation = useMutation({
    mutationFn: () => settingsApi.createStaff(staffForm),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['staff'] });
      showToast('Staff account added');
      setStaffDialog(false);
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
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
        <Card>
          <CardContent>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2.5} alignItems={{ sm: 'center' }} sx={{ mb: 3 }}>
              <Avatar
                src={restaurant?.logoUrl ?? undefined}
                alt={restaurant?.name ?? 'Logo'}
                sx={{ width: 72, height: 72, bgcolor: 'primary.main', fontSize: 26, fontWeight: 700 }}
              >
                {restaurant?.name?.slice(0, 1).toUpperCase() ?? 'R'}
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
                        if (file) uploadLogoMutation.mutate(file);
                        e.target.value = '';
                      }}
                    />
                  </Button>
                )}
              </Box>
            </Stack>

            <Grid container spacing={2} maxWidth={720}>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField label="Restaurant Name" fullWidth value={profileForm.name} onChange={(e) => setProfileForm({ ...profileForm, name: e.target.value })} />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField label="Contact Email" fullWidth value={profileForm.email} onChange={(e) => setProfileForm({ ...profileForm, email: e.target.value })} />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField label="Phone" fullWidth value={profileForm.phone} onChange={(e) => setProfileForm({ ...profileForm, phone: e.target.value })} />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField label="Timezone (IANA)" fullWidth value={profileForm.timezone} onChange={(e) => setProfileForm({ ...profileForm, timezone: e.target.value })} />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField label="Duplicate Check-In Cooldown (Minutes)" type="number" fullWidth value={profileForm.visitCooldownMinutes} onChange={(e) => setProfileForm({ ...profileForm, visitCooldownMinutes: Number(e.target.value) })} />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField label="Birthday Greeting Hour (Local 6-21)" type="number" fullWidth value={profileForm.birthdayGreetingHourLocal} onChange={(e) => setProfileForm({ ...profileForm, birthdayGreetingHourLocal: Number(e.target.value) })} />
              </Grid>
              <Grid size={{ xs: 12 }}>
                <FormControlLabel
                  control={<Checkbox checked={profileForm.requireDobOnRegistration} onChange={(e) => setProfileForm({ ...profileForm, requireDobOnRegistration: e.target.checked })} />}
                  label="Require Date of Birth during guest registration"
                />
              </Grid>
              {perms.has('restaurant.manage') && (
                <Grid size={{ xs: 12 }}>
                  <Button variant="contained" onClick={() => updateProfileMutation.mutate()} disabled={updateProfileMutation.isPending}>
                    Save Settings
                  </Button>
                </Grid>
              )}
            </Grid>
          </CardContent>
        </Card>
      )}

      {tab === 1 && (
        <Card>
          <CardContent>
            <Stack direction="row" justifyContent="space-between" sx={{ mb: 2 }}>
              <Typography variant="h6">Branches</Typography>
              {perms.has('branches.manage') && (
                <Button variant="contained" onClick={() => setBranchDialog(true)}>Add Branch</Button>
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
                {branches?.map((b) => (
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
      )}

      {tab === 2 && perms.has('staff.manage') && (
        <Card>
          <CardContent>
            <Stack direction="row" justifyContent="space-between" sx={{ mb: 2 }}>
              <Typography variant="h6">Staff Members</Typography>
              <Button variant="contained" onClick={() => setStaffDialog(true)}>Add Staff Member</Button>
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
                {staff?.map((s) => (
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
      )}

      {tab === 3 && perms.has('reports.read') && (
        <Card>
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
                {tenantLogs?.items.map((l) => (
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
          </CardContent>
        </Card>
      )}

      <Dialog open={branchDialog} onClose={() => setBranchDialog(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Add Branch</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label="Branch Name" value={branchForm.name} onChange={(e) => setBranchForm({ ...branchForm, name: e.target.value })} fullWidth />
            <TextField label="Branch Code" placeholder="e.g. JHU-03" value={branchForm.code} onChange={(e) => setBranchForm({ ...branchForm, code: e.target.value })} fullWidth />
            <TextField label="City" value={branchForm.city} onChange={(e) => setBranchForm({ ...branchForm, city: e.target.value })} fullWidth />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setBranchDialog(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createBranchMutation.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={staffDialog} onClose={() => setStaffDialog(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Add Staff Member</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label="Full Name" value={staffForm.fullName} onChange={(e) => setStaffForm({ ...staffForm, fullName: e.target.value })} fullWidth />
            <TextField label="Email" type="email" value={staffForm.email} onChange={(e) => setStaffForm({ ...staffForm, email: e.target.value })} fullWidth />
            <TextField label="Temporary Password" type="password" value={staffForm.password} onChange={(e) => setStaffForm({ ...staffForm, password: e.target.value })} fullWidth />
            <TextField select label="Role" value={staffForm.roleName} onChange={(e) => setStaffForm({ ...staffForm, roleName: e.target.value })} fullWidth>
              <MenuItem value="RestaurantAdmin">RestaurantAdmin</MenuItem>
              <MenuItem value="Manager">Manager</MenuItem>
              <MenuItem value="Staff">Staff</MenuItem>
            </TextField>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setStaffDialog(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createStaffMutation.mutate()}>Add Staff</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
