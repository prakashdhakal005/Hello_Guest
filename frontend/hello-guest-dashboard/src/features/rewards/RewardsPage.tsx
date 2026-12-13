import { zodResolver } from '@hookform/resolvers/zod';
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
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { rewardsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { BirthdayReward } from '../../api/types';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatInr, rewardTypeLabel } from '../../utils/formatters';

const rewardSchema = z
  .object({
    title: z.string().trim().min(2, 'Offer title is required (min 2 chars)').max(160),
    description: z.string().max(500, 'Max 500 characters').optional(),
    rewardType: z.coerce.number().int().min(1).max(4),
    discountValue: z.coerce.number().min(0, 'Discount value cannot be negative'),
    minBillAmount: z.string().optional(),
    validDaysBefore: z.coerce.number().int().min(0, '0 to 30 days').max(30, '0 to 30 days'),
    validDaysAfter: z.coerce.number().int().min(0, '0 to 60 days').max(60, '0 to 60 days'),
    eligibleBranchId: z.string().optional(),
    isActive: z.boolean()
  })
  .superRefine((val, ctx) => {
    if (val.rewardType === 1 && val.discountValue > 100) {
      ctx.addIssue({ code: 'custom', path: ['discountValue'], message: 'Percentage discount cannot exceed 100%' });
    }
    if (val.minBillAmount?.trim()) {
      const amt = Number(val.minBillAmount);
      if (Number.isNaN(amt) || amt < 0) {
        ctx.addIssue({ code: 'custom', path: ['minBillAmount'], message: 'Minimum bill must be 0 or greater' });
      }
    }
  });

type RewardFormValues = z.infer<typeof rewardSchema>;

export function RewardsPage() {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const branches = useAuthStore((s) => s.user?.branches ?? []);
  const perms = new Set(useAuthStore((s) => s.user?.permissions ?? []));
  const canConfigure = perms.has('rewards.configure');

  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<BirthdayReward | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['rewards'],
    queryFn: () => rewardsApi.list()
  });

  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors }
  } = useForm<RewardFormValues>({
    resolver: zodResolver(rewardSchema)
  });

  const saveMutation = useMutation({
    mutationFn: (v: RewardFormValues) => {
      const payload = {
        eligibleBranchId: v.eligibleBranchId || null,
        title: v.title,
        description: v.description?.trim() || null,
        rewardType: v.rewardType,
        discountValue: v.discountValue,
        minBillAmount: v.minBillAmount?.trim() ? Number(v.minBillAmount) : null,
        validDaysBefore: v.validDaysBefore,
        validDaysAfter: v.validDaysAfter,
        maxRedemptionsPerCycle: 1,
        isActive: v.isActive
      };
      return editing ? rewardsApi.update(editing.id, payload) : rewardsApi.create(payload);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['rewards'] });
      showToast(editing ? 'Birthday reward updated' : 'Birthday reward created');
      setFormError(null);
      setDialogOpen(false);
    },
    onError: (err) => setFormError(getApiErrorMessage(err))
  });

  const openCreate = () => {
    setEditing(null);
    setFormError(null);
    reset({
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
    setFormError(null);
    reset({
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
        <ErrorState error={error} title="Unable to Load Birthday Rewards" onRetry={() => refetch()} />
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
              <Card className="hg-liquid-card">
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
        <form onSubmit={handleSubmit((v) => saveMutation.mutate(v))} noValidate>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 0.5 }}>
              {formError && <Alert severity="error">{formError}</Alert>}
              <TextField
                label="Offer Title"
                fullWidth
                required
                {...register('title')}
                error={!!errors.title}
                helperText={errors.title?.message}
              />
              <TextField
                label="Description"
                fullWidth
                multiline
                rows={2}
                {...register('description')}
                error={!!errors.description}
                helperText={errors.description?.message}
              />
              <Grid container spacing={2}>
                <Grid size={{ xs: 6 }}>
                  <Controller
                    name="rewardType"
                    control={control}
                    render={({ field }) => (
                      <TextField select label="Reward Type" fullWidth {...field}>
                        <MenuItem value={1}>Percentage Discount (%)</MenuItem>
                        <MenuItem value={2}>Fixed Amount Discount (INR)</MenuItem>
                        <MenuItem value={3}>Free Dessert / Item</MenuItem>
                        <MenuItem value={4}>Custom Offer</MenuItem>
                      </TextField>
                    )}
                  />
                </Grid>
                <Grid size={{ xs: 6 }}>
                  <TextField
                    label="Discount Value"
                    type="number"
                    fullWidth
                    {...register('discountValue')}
                    error={!!errors.discountValue}
                    helperText={errors.discountValue?.message}
                  />
                </Grid>
              </Grid>
              <Grid container spacing={2}>
                <Grid size={{ xs: 4 }}>
                  <TextField
                    label="Min Bill (INR)"
                    type="number"
                    fullWidth
                    {...register('minBillAmount')}
                    error={!!errors.minBillAmount}
                    helperText={errors.minBillAmount?.message}
                  />
                </Grid>
                <Grid size={{ xs: 4 }}>
                  <TextField
                    label="Days Before"
                    type="number"
                    fullWidth
                    {...register('validDaysBefore')}
                    error={!!errors.validDaysBefore}
                    helperText={errors.validDaysBefore?.message}
                  />
                </Grid>
                <Grid size={{ xs: 4 }}>
                  <TextField
                    label="Days After"
                    type="number"
                    fullWidth
                    {...register('validDaysAfter')}
                    error={!!errors.validDaysAfter}
                    helperText={errors.validDaysAfter?.message}
                  />
                </Grid>
              </Grid>
              <Controller
                name="eligibleBranchId"
                control={control}
                render={({ field }) => (
                  <TextField select label="Eligible Branch" fullWidth {...field}>
                    <MenuItem value="">All Branches</MenuItem>
                    {branches.map((b) => (
                      <MenuItem key={b.id} value={b.id}>
                        {b.name}
                      </MenuItem>
                    ))}
                  </TextField>
                )}
              />
              <Controller
                name="isActive"
                control={control}
                render={({ field }) => (
                  <FormControlLabel
                    control={<Checkbox checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                    label="Offer is Active"
                  />
                )}
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setDialogOpen(false)}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={saveMutation.isPending}>
              {saveMutation.isPending ? 'Saving...' : 'Save Offer'}
            </Button>
          </DialogActions>
        </form>
      </Dialog>
    </Box>
  );
}
