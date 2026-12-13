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
import { useState } from 'react';
import { rewardsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { EligibleReward } from '../../api/types';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatInr, rewardTypeLabel } from '../../utils/formatters';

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

  const [branchId, setBranchId] = useState(activeBranchId ?? branches[0]?.id ?? '');
  const [billReference, setBillReference] = useState('');
  const [billAmount, setBillAmount] = useState('');
  const [notes, setNotes] = useState('');
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () =>
      rewardsApi.redeem({
        guestId,
        rewardId: reward!.rewardId,
        branchId,
        billReference: billReference || undefined,
        billAmount: billAmount ? Number(billAmount) : null,
        notes: notes || undefined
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

          <TextField
            select
            label="Redemption Branch"
            value={branchId}
            onChange={(e) => setBranchId(e.target.value)}
            fullWidth
            required
          >
            {branches.map((b) => (
              <MenuItem key={b.id} value={b.id}>
                {b.name}
              </MenuItem>
            ))}
          </TextField>

          <TextField
            label="Bill / POS Reference"
            placeholder="e.g., INV-4821"
            value={billReference}
            onChange={(e) => setBillReference(e.target.value)}
            fullWidth
          />

          <TextField
            label="Total Bill Amount (INR)"
            type="number"
            value={billAmount}
            onChange={(e) => setBillAmount(e.target.value)}
            required={reward.minBillAmount !== null || reward.rewardType === 1}
            fullWidth
          />

          <TextField
            label="Notes (Optional)"
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            fullWidth
          />
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2.5 }}>
        <Button onClick={onClose}>Cancel</Button>
        <Button
          variant="contained"
          color="success"
          disabled={!branchId || mutation.isPending}
          onClick={() => mutation.mutate()}
        >
          {mutation.isPending ? 'Redeeming...' : 'Confirm Redemption'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
