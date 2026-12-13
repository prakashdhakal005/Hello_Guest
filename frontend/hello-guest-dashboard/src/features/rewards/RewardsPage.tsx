import {
  Alert,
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
  TextField,
  Typography
} from '@mui/material';
import AddIcon from '@mui/icons-material/Add';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { rewardsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { BirthdayReward } from '../../api/types';
import { EmptyState, PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatInr, rewardTypeLabel } from '../../utils/formatters';

export function RewardsPage() {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const branches = useAuthStore((s) => s.user?.branches ?? []);
  const perms = new Set(useAuthStore((s) => s.user?.permissions ?? []));
  const canConfigure = perms.has('rewards.configure');

  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<BirthdayReward | null>(null);
  const [form, setForm] = useState({
    title: '',
    description: '',
    rewardType: 1,
    discountValue: 15,
    minBillAmount: '',
    validDaysBefore: 3,
    validDaysAfter: 7,
    eligibleBranchId: '',
    isActive: true
  });

  const { data, isLoading, isError } = useQuery({
    queryKey: ['rewards'],
    queryFn: () => rewardsApi.list()
  });

  const saveMutation = useMutation({
    mutationFn: () => {
      const payload = {
        eligibleBranchId: form.eligibleBranchId || null,
        title: form.title,
        description: form.description || null,
        rewardType: form.rewardType,
        discountValue: Number(form.discountValue),
        minBillAmount: form.minBillAmount ? Number(form.minBillAmount) : null,
        validDaysBefore: Number(form.validDaysBefore),
        validDaysAfter: Number(form.validDaysAfter),
        maxRedemptionsPerCycle: 1,
        isActive: form.isActive
      };
      return editing ? rewardsApi.update(editing.id, payload) : rewardsApi.create(payload);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['rewards'] });
      showToast(editing ? 'Birthday reward updated' : 'Birthday reward created');
      setDialogOpen(false);
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const openCreate = () => {
    setEditing(null);
    setForm({
      title: '',
      description: '',
      rewardType: 1,
      discountValue: 15,
      minBillAmount: '',
      validDaysBefore: 3,
      validDaysAfter: 7,
      eligibleBranchId: '',
      isActive: true
    });
    setDialogOpen(true);
  };

  const openEdit = (r: BirthdayReward) => {
    setEditing(r);
    setForm({
      title: r.title,
      description: r.description ?? '',
      rewardType: r.rewardType,
      discountValue: r.discountValue,
      minBillAmount: r.minBillAmount !== null ? String(r.minBillAmount) : '',
      validDaysBefore: r.validDaysBefore,
      validDaysAfter: r.validDaysAfter,
      eligibleBranchId: r.eligibleBranchId ?? '',
      isActive: r.isActive
    });
    setDialogOpen(true);
  };

  return (
    <Box>
      <PageHeader
        title="Birthday Rewards & Offers"
        subtitle="Configure single-use birthday discounts and complimentary treats"
        action={
          canConfigure && (
            <Button variant="contained" startIcon={<AddIcon />} onClick={openCreate}>
              New Birthday Offer
            </Button>
          )
        }
      />

      {isLoading ? (
        <Skeleton variant="rounded" height={240} />
      ) : isError || !data ? (
        <Alert severity="error">Failed to load birthday rewards.</Alert>
      ) : data.length === 0 ? (
        <EmptyState
          title="No Birthday Offers Configured"
          description="Create your first birthday discount or complimentary dessert offer."
          actionLabel={canConfigure ? 'Create Offer' : undefined}
          onAction={openCreate}
        />
      ) : (
        <Grid container spacing={2.5}>
          {data.map((r) => (
            <Grid key={r.id} size={{ xs: 12, md: 6 }}>
              <Card>
                <CardContent>
                  <Stack direction="row" justifyContent="space-between" alignItems="flex-start" sx={{ mb: 1 }}>
                    <Typography variant="h6">{r.title}</Typography>
                    <Chip
                      size="small"
                      label={r.isActive ? 'Active' : 'Inactive'}
                      color={r.isActive ? 'success' : 'default'}
                    />
                  </Stack>
                  <Typography variant="subtitle2" color="primary.main" sx={{ mb: 1 }}>
                    {rewardTypeLabel(r.rewardType, r.discountValue)}
                    {r.minBillAmount ? ` • Min bill ${formatInr(r.minBillAmount)}` : ''}
                  </Typography>
                  {r.description && (
                    <Typography variant="body2" color="text.secondary" sx={{ mb: 1.5 }}>
                      {r.description}
                    </Typography>
                  )}
                  <Typography variant="caption" color="text.secondary" display="block">
                    Valid: {r.validDaysBefore}d before to {r.validDaysAfter}d after birthday •{' '}
                    {r.eligibleBranchName ?? 'All branches'} • {r.maxRedemptionsPerCycle}x/year
                  </Typography>
                  {canConfigure && (
                    <Button size="small" sx={{ mt: 1.5 }} onClick={() => openEdit(r)}>
                      Edit Offer
                    </Button>
                  )}
                </CardContent>
              </Card>
            </Grid>
          ))}
        </Grid>
      )}

      <Dialog open={dialogOpen} onClose={() => setDialogOpen(false)} maxWidth="sm" fullWidth>
        <DialogTitle>{editing ? 'Edit Birthday Offer' : 'Create Birthday Offer'}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField
              label="Offer Title"
              value={form.title}
              onChange={(e) => setForm({ ...form, title: e.target.value })}
              fullWidth
              required
            />
            <TextField
              label="Description"
              value={form.description}
              onChange={(e) => setForm({ ...form, description: e.target.value })}
              fullWidth
              multiline
              rows={2}
            />
            <Grid container spacing={2}>
              <Grid size={{ xs: 6 }}>
                <TextField
                  select
                  label="Reward Type"
                  value={form.rewardType}
                  onChange={(e) => setForm({ ...form, rewardType: Number(e.target.value) })}
                  fullWidth
                >
                  <MenuItem value={1}>Percentage Discount (%)</MenuItem>
                  <MenuItem value={2}>Fixed Amount Discount (INR)</MenuItem>
                  <MenuItem value={3}>Free Dessert / Item</MenuItem>
                  <MenuItem value={4}>Custom Offer</MenuItem>
                </TextField>
              </Grid>
              <Grid size={{ xs: 6 }}>
                <TextField
                  label="Discount Value"
                  type="number"
                  value={form.discountValue}
                  onChange={(e) => setForm({ ...form, discountValue: Number(e.target.value) })}
                  fullWidth
                />
              </Grid>
            </Grid>
            <Grid container spacing={2}>
              <Grid size={{ xs: 4 }}>
                <TextField
                  label="Min Bill (INR)"
                  type="number"
                  value={form.minBillAmount}
                  onChange={(e) => setForm({ ...form, minBillAmount: e.target.value })}
                  fullWidth
                />
              </Grid>
              <Grid size={{ xs: 4 }}>
                <TextField
                  label="Days Before"
                  type="number"
                  value={form.validDaysBefore}
                  onChange={(e) => setForm({ ...form, validDaysBefore: Number(e.target.value) })}
                  fullWidth
                />
              </Grid>
              <Grid size={{ xs: 4 }}>
                <TextField
                  label="Days After"
                  type="number"
                  value={form.validDaysAfter}
                  onChange={(e) => setForm({ ...form, validDaysAfter: Number(e.target.value) })}
                  fullWidth
                />
              </Grid>
            </Grid>
            <TextField
              select
              label="Eligible Branch"
              value={form.eligibleBranchId}
              onChange={(e) => setForm({ ...form, eligibleBranchId: e.target.value })}
              fullWidth
            >
              <MenuItem value="">All Branches</MenuItem>
              {branches.map((b) => (
                <MenuItem key={b.id} value={b.id}>
                  {b.name}
                </MenuItem>
              ))}
            </TextField>
            <FormControlLabel
              control={<Checkbox checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.target.checked })} />}
              label="Offer is Active"
            />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDialogOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => saveMutation.mutate()} disabled={!form.title || saveMutation.isPending}>
            Save Offer
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
