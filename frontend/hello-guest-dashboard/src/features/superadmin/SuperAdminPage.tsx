import {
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
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { adminApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { PageHeader } from '../../components/PageFeedback';
import { useUiStore } from '../../stores/uiStore';

export function SuperAdminPage() {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const [open, setOpen] = useState(false);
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

  const createMutation = useMutation({
    mutationFn: () => adminApi.createRestaurant(form),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin-restaurants'] });
      showToast('Restaurant tenant onboarded!');
      setOpen(false);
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

  return (
    <Box>
      <PageHeader
        title="Platform Administration"
        subtitle="Manage multi-tenant restaurants, plans, and tenant status"
        action={<Button variant="contained" onClick={() => setOpen(true)}>Onboard Restaurant</Button>}
      />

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
                <TableCell sx={{ fontWeight: 700 }}>{r.name} ({r.slug})</TableCell>
                <TableCell>{r.city}</TableCell>
                <TableCell>{r.planName}</TableCell>
                <TableCell align="right">{r.guestCount}</TableCell>
                <TableCell>
                  <Chip size="small" label={r.status} color={r.status === 'Active' ? 'success' : r.status === 'Suspended' ? 'error' : 'default'} />
                </TableCell>
                <TableCell align="right">
                  {r.status !== 'Suspended' ? (
                    <Button size="small" color="error" onClick={() => statusMutation.mutate({ id: r.id, status: 3 })}>
                      Suspend
                    </Button>
                  ) : (
                    <Button size="small" color="success" onClick={() => statusMutation.mutate({ id: r.id, status: 2 })}>
                      Activate
                    </Button>
                  )}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Paper>

      <Dialog open={open} onClose={() => setOpen(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Onboard Restaurant Tenant</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label="Restaurant Name" value={form.restaurantName} onChange={(e) => setForm({ ...form, restaurantName: e.target.value })} fullWidth />
            <TextField label="Slug (lowercase-hyphens)" value={form.slug} onChange={(e) => setForm({ ...form, slug: e.target.value })} fullWidth />
            <TextField label="Restaurant Email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} fullWidth />
            <TextField label="Phone" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} fullWidth />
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
