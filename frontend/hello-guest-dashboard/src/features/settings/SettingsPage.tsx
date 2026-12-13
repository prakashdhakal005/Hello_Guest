import {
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
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { settingsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';

export function SettingsPage() {
  const [tab, setTab] = useState(0);
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const perms = new Set(useAuthStore((s) => s.user?.permissions ?? []));

  const { data: restaurant } = useQuery({ queryKey: ['restaurant-current'], queryFn: settingsApi.getRestaurant });
  const { data: branches } = useQuery({ queryKey: ['branches'], queryFn: settingsApi.listBranches });
  const { data: staff } = useQuery({
    queryKey: ['staff'],
    queryFn: settingsApi.listStaff,
    enabled: perms.has('staff.manage')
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
      <PageHeader title="Restaurant Settings" subtitle="Manage profile, branches, and team access" />

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 3 }}>
        <Tab label="Profile & Rules" />
        <Tab label="Branches" />
        {perms.has('staff.manage') && <Tab label="Staff & Roles" />}
      </Tabs>

      {tab === 0 && (
        <Card>
          <CardContent>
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
