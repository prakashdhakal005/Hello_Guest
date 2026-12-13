import {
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
import { adminApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { PageHeader } from '../../components/PageFeedback';
import { useUiStore } from '../../stores/uiStore';
import { formatDateTime } from '../../utils/formatters';

export function SuperAdminPage() {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const [tab, setTab] = useState(0);
  const [open, setOpen] = useState(false);
  const [logoFile, setLogoFile] = useState<File | null>(null);
  const [logLevel, setLogLevel] = useState('');
  const [logSearch, setLogSearch] = useState('');

  const [form, setForm] = useState({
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
  });

  const { data } = useQuery({ queryKey: ['admin-restaurants'], queryFn: adminApi.listRestaurants });
  const { data: logsData } = useQuery({
    queryKey: ['admin-logs', logLevel, logSearch],
    queryFn: () => adminApi.getLogs({ level: logLevel || undefined, search: logSearch || undefined, pageSize: 50 }),
    enabled: tab === 1
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const created = await adminApi.createRestaurant(form);
      if (logoFile) {
        await adminApi.uploadLogo(created.id, logoFile);
      }
      return created;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      showToast('Restaurant tenant onboarded!');
      setLogoFile(null);
      setOpen(false);
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const uploadRowLogoMutation = useMutation({
    mutationFn: ({ id, file }: { id: string; file: File }) => adminApi.uploadLogo(id, file),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      showToast('Restaurant logo updated');
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const statusMutation = useMutation({
    mutationFn: ({ id, status }: { id: string; status: number }) => adminApi.setStatus(id, status),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      showToast('Restaurant status updated');
    }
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
            <Button variant="contained" onClick={() => setOpen(true)}>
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
        <Paper sx={{ border: '1px solid #E2E8F0', borderRadius: 3, overflow: 'hidden' }}>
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
              {data?.map((r) => (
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
                      <Button size="small" component="label">
                        Logo
                        <input
                          type="file"
                          accept=".png,.jpg,.jpeg,.webp,image/png,image/jpeg,image/webp"
                          hidden
                          onChange={(e) => {
                            const f = e.target.files?.[0];
                            if (f) uploadRowLogoMutation.mutate({ id: r.id, file: f });
                            e.target.value = '';
                          }}
                        />
                      </Button>
                      {r.status !== 'Suspended' ? (
                        <Button size="small" color="error" onClick={() => statusMutation.mutate({ id: r.id, status: 3 })}>
                          Suspend
                        </Button>
                      ) : (
                        <Button size="small" color="success" onClick={() => statusMutation.mutate({ id: r.id, status: 2 })}>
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
      )}

      {tab === 1 && (
        <Paper sx={{ border: '1px solid #E2E8F0', borderRadius: 3, p: 2 }}>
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
              {logsData?.items.map((l) => (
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
        </Paper>
      )}

      <Dialog open={open} onClose={() => setOpen(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Onboard Restaurant Tenant</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label="Restaurant Name" value={form.restaurantName} onChange={(e) => setForm({ ...form, restaurantName: e.target.value })} fullWidth />
            <TextField label="Slug (lowercase-hyphens)" value={form.slug} onChange={(e) => setForm({ ...form, slug: e.target.value })} fullWidth />
            <TextField label="Restaurant Email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} fullWidth />
            <TextField label="Phone" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} fullWidth />
            <Button variant="outlined" component="label" startIcon={<UploadFileIcon />}>
              {logoFile ? `Logo: ${logoFile.name}` : 'Upload Restaurant Logo (Optional PNG/JPG/WebP)'}
              <input
                type="file"
                accept=".png,.jpg,.jpeg,.webp,image/png,image/jpeg,image/webp"
                hidden
                onChange={(e) => setLogoFile(e.target.files?.[0] ?? null)}
              />
            </Button>
            <TextField label="Owner Full Name" value={form.ownerFullName} onChange={(e) => setForm({ ...form, ownerFullName: e.target.value })} fullWidth />
            <TextField label="Owner Email" value={form.ownerEmail} onChange={(e) => setForm({ ...form, ownerEmail: e.target.value })} fullWidth />
            <TextField label="Owner Password" type="password" value={form.ownerPassword} onChange={(e) => setForm({ ...form, ownerPassword: e.target.value })} fullWidth />
            <TextField select label="Plan" value={form.planCode} onChange={(e) => setForm({ ...form, planCode: e.target.value })} fullWidth>
              <MenuItem value="starter">Starter (INR 499/mo)</MenuItem>
              <MenuItem value="professional">Professional (INR 999/mo)</MenuItem>
              <MenuItem value="premium">Premium (INR 1,999/mo)</MenuItem>
            </TextField>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createMutation.mutate()} disabled={createMutation.isPending}>
            Create Tenant
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
