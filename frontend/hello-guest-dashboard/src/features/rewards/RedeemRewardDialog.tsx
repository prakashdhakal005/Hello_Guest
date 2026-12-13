import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  MenuItem,
  Stack,
  TextField,
  Typography
} from '@mui/material';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { rewardsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { EligibleReward } from '../../api/types';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatInr, rewardTypeLabel } from '../../utils/formatters';

function buildRedeemSchema(reward: EligibleReward | null) {
  const requiresBill = !!reward && (reward.minBillAmount !== null || reward.rewardType === 1);
  return z.object({
    branchId: z.string().min(1, 'Please select a branch'),
    billReference: z.string().max(80, 'Max 80 characters').optional(),
    billAmount: z.string().optional(),
    notes: z.string().max(500, 'Max 500 characters').optional()
  }).superRefine((val, ctx) => {
    const raw = val.billAmount?.trim() ?? '';
    if (requiresBill && !raw) {
      ctx.addIssue({ code: 'custom', path: ['billAmount'], message: 'Total bill amount is required for this offer' });
      return;
    }
    if (raw) {
      const num = Number(raw);
      if (Number.isNaN(num) || num <= 0) {
        ctx.addIssue({ code: 'custom', path: ['billAmount'], message: 'Enter a valid positive bill amount' });
        return;
      }
      if (reward?.minBillAmount !== null && reward?.minBillAmount !== undefined && num < reward.minBillAmount) {
        ctx.addIssue({
          code: 'custom',
          path: ['billAmount'],
          message: `Minimum bill of ${formatInr(reward.minBillAmount)} is required`
        });
      }
    }
  });
}

type RedeemForm = z.infer<ReturnType<typeof buildRedeemSchema>>;

export function RedeemRewardDialog({
  open,
  onClose,
  guestId,
  guestName,
  reward
}: {
  open: boolean;
  onClose: () => void;
  guestId: string;
  guestName: string;
  reward: EligibleReward | null;
}) {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const branches = useAuthStore((s) => s.user?.branches ?? []);
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors }
  } = useForm<RedeemForm>({
    resolver: zodResolver(buildRedeemSchema(reward)),
    defaultValues: {
      branchId: activeBranchId ?? branches[0]?.id ?? '',
      billReference: '',
      billAmount: '',
      notes: ''
    }
  });

  useEffect(() => {
    if (open) {
      setErrorMsg(null);
      reset({
        branchId: activeBranchId ?? branches[0]?.id ?? '',
        billReference: '',
        billAmount: '',
        notes: ''
      });
    }
  }, [open, activeBranchId, branches, reset]);

  const mutation = useMutation({
    mutationFn: (v: RedeemForm) =>
      rewardsApi.redeem({
        guestId,
        rewardId: reward!.rewardId,
        branchId: v.branchId,
        billReference: v.billReference?.trim() || undefined,
        billAmount: v.billAmount?.trim() ? Number(v.billAmount) : null,
        notes: v.notes?.trim() || undefined
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['guest', guestId] });
      queryClient.invalidateQueries({ queryKey: ['eligible-rewards', guestId] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-summary'] });
      showToast('Birthday reward verified and redeemed!');
      onClose();
    },
    onError: (err) => setErrorMsg(getApiErrorMessage(err))
  });

  if (!reward) return null;

  return (
    <Dialog open={open} onClose={onClose} maxWidth="xs" fullWidth>
      <DialogTitle>Verify &amp; Redeem Birthday Offer</DialogTitle>
      <form onSubmit={handleSubmit((v) => mutation.mutate(v))} noValidate>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 0.5 }}>
            {errorMsg && <Alert severity="error">{errorMsg}</Alert>}

            <Typography variant="body2">
              Guest: <strong>{guestName}</strong>
            </Typography>
            <Typography variant="body2">
              Offer: <strong>{reward.title}</strong> ({rewardTypeLabel(reward.rewardType, reward.discountValue)})
            </Typography>
            {reward.minBillAmount !== null && (
              <Alert severity="info">Minimum bill required: {formatInr(reward.minBillAmount)}</Alert>
            )}

            <Controller
              name="branchId"
              control={control}
              render={({ field }) => (
                <TextField
                  select
                  label="Redemption Branch"
                  fullWidth
                  required
                  {...field}
                  error={!!errors.branchId}
                  helperText={errors.branchId?.message}
                >
                  {branches.map((b) => (
                    <MenuItem key={b.id} value={b.id}>
                      {b.name}
                    </MenuItem>
                  ))}
                </TextField>
              )}
            />

            <TextField
              label="Bill / POS Reference"
              placeholder="e.g., INV-4821"
              fullWidth
              {...register('billReference')}
              error={!!errors.billReference}
              helperText={errors.billReference?.message}
            />

            <TextField
              label="Total Bill Amount (INR)"
              type="number"
              fullWidth
              required={reward.minBillAmount !== null || reward.rewardType === 1}
              {...register('billAmount')}
              error={!!errors.billAmount}
              helperText={errors.billAmount?.message}
            />

            <TextField
              label="Notes (Optional)"
              fullWidth
              {...register('notes')}
              error={!!errors.notes}
              helperText={errors.notes?.message}
            />
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={onClose}>Cancel</Button>
          <Button type="submit" variant="contained" color="success" disabled={mutation.isPending}>
            {mutation.isPending ? 'Redeeming...' : 'Confirm Redemption'}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
