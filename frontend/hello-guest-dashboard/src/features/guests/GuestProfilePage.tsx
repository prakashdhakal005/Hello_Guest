import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Grid2 as Grid,
  Skeleton,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography
} from '@mui/material';
import CakeIcon from '@mui/icons-material/Cake';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import EditIcon from '@mui/icons-material/Edit';
import QrCode2Icon from '@mui/icons-material/QrCode2';
import RefreshIcon from '@mui/icons-material/Refresh';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useNavigate, useParams } from 'react-router-dom';
import { z } from 'zod';
import { guestsApi, qrApi, rewardsApi, visitsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { EligibleReward } from '../../api/types';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { ErrorState, PageHeader } from '../../components/PageFeedback';
import { QrCodeModal } from '../../components/QrCodeModal';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatBirthdayDisplay, formatDateTime, formatInr, rewardTypeLabel } from '../../utils/formatters';
import { phoneSchema } from '../../utils/validationSchemas';
import { RedeemRewardDialog } from '../rewards/RedeemRewardDialog';

const editGuestSchema = z.object({
  fullName: z.string().trim().min(2, 'Guest name must be at least 2 characters').max(150),
  phone: phoneSchema,
  preferences: z.string().max(500, 'Max 500 characters').optional(),
  notes: z.string().max(1000, 'Max 1,000 characters').optional()
});

type EditGuestForm = z.infer<typeof editGuestSchema>;

export function GuestProfilePage() {
  const { guestId = '' } = useParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const user = useAuthStore((s) => s.user);
  const activeBranchId = useAuthStore((s) => s.activeBranchId ?? user?.branches[0]?.id ?? '');
  const timezone = user?.timezone ?? 'Asia/Kolkata';
  const perms = new Set(user?.permissions ?? []);

  const [qrModalOpen, setQrModalOpen] = useState(false);
  const [rotateConfirmOpen, setRotateConfirmOpen] = useState(false);
  const [cooldownConfirmOpen, setCooldownConfirmOpen] = useState(false);
  const [redeemTarget, setRedeemTarget] = useState<EligibleReward | null>(null);
  const [editOpen, setEditOpen] = useState(false);
  const [editError, setEditError] = useState<string | null>(null);

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['guest', guestId],
    queryFn: () => guestsApi.getById(guestId),
    enabled: !!guestId
  });

  const { data: eligibleRewards } = useQuery({
    queryKey: ['eligible-rewards', guestId, activeBranchId],
    queryFn: () => rewardsApi.eligibleForGuest(guestId, activeBranchId || undefined),
    enabled: !!guestId && !!data && perms.has('rewards.redeem')
  });

  const checkInMutation = useMutation({
    mutationFn: (override: boolean) =>
      visitsApi.record({
        guestId,
        branchId: activeBranchId,
        visitSource: 4,
        confirmDuplicateOverride: override
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['guest', guestId] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-summary'] });
      showToast('Guest visit recorded!');
      setCooldownConfirmOpen(false);
    },
    onError: (err: unknown) => {
      const msg = getApiErrorMessage(err);
      if (msg.toLowerCase().includes('within the last')) {
        setCooldownConfirmOpen(true);
      } else {
        showToast(msg, 'error');
      }
    }
  });

  const rotateQrMutation = useMutation({
    mutationFn: () => qrApi.rotate(guestId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['guest', guestId] });
      showToast('New QR code generated; previous QR revoked.');
      setRotateConfirmOpen(false);
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  const editForm = useForm<EditGuestForm>({
    resolver: zodResolver(editGuestSchema)
  });

  const updateMutation = useMutation({
    mutationFn: (values: EditGuestForm) =>
      guestsApi.update(guestId, {
        fullName: values.fullName,
        phone: values.phone,
        dateOfBirth: data!.guest.dateOfBirth,
        birthMonth: data!.guest.birthMonth,
        birthDay: data!.guest.birthDay,
        email: data!.guest.email,
        preferences: values.preferences || null,
        notes: values.notes || null,
        whatsAppOptIn: data!.guest.whatsAppOptIn,
        marketingOptIn: data!.guest.marketingOptIn,
        status: 1
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['guest', guestId] });
      showToast('Guest profile updated');
      setEditError(null);
      setEditOpen(false);
    },
    onError: (err) => setEditError(getApiErrorMessage(err))
  });

  if (isLoading) return <Skeleton variant="rounded" height={420} />;
  if (isError || !data) {
    return (
      <ErrorState
        error={error}
        title="Guest Profile Not Found"
        notFoundFallback="This guest profile was not found for your restaurant."
        onRetry={() => refetch()}
        actionLabel="Back to Directory"
        onAction={() => navigate('/guests')}
      />
    );
  }

  const g = data.guest;

  return (
    <Box>
      <PageHeader
        title={g.fullName}
        subtitle={`${g.guestCode} • ${g.phoneE164} • ${g.totalVisits} total visit(s)`}
        action={
          <Stack direction="row" spacing={1} flexWrap="wrap">
            <Button variant="outlined" onClick={() => navigate('/guests')}>
              Back
            </Button>
            {perms.has('guests.write') && (
              <Button
                variant="outlined"
                startIcon={<EditIcon />}
                onClick={() => {
                  setEditError(null);
                  editForm.reset({
                    fullName: g.fullName,
                    phone: g.phoneE164,
                    preferences: data.preferences ?? '',
                    notes: data.notes ?? ''
                  });
                  setEditOpen(true);
                }}
              >
                Edit
              </Button>
            )}
            {data.activeQrPayload && (
              <Button variant="outlined" startIcon={<QrCode2Icon />} onClick={() => setQrModalOpen(true)}>
                QR Pass
              </Button>
            )}
            {perms.has('visits.record') && activeBranchId && (
              <Button
                variant="contained"
                startIcon={<CheckCircleIcon />}
                disabled={checkInMutation.isPending}
                onClick={() => checkInMutation.mutate(false)}
              >
                Record Visit
              </Button>
            )}
          </Stack>
        }
      />

      <Grid container spacing={2.5}>
        <Grid size={{ xs: 12, md: 5 }}>
          <Card className="hg-liquid-card">
            <CardContent>
              <Typography variant="h6" sx={{ mb: 2 }}>
                Guest Profile
              </Typography>
              <Stack spacing={1.25}>
                <Stack direction="row" justifyContent="space-between">
                  <Typography variant="body2" color="text.secondary">Unique Guest ID</Typography>
                  <Typography variant="body2" fontWeight={700}>{g.guestCode}</Typography>
                </Stack>
                <Stack direction="row" justifyContent="space-between">
                  <Typography variant="body2" color="text.secondary">WhatsApp / Mobile</Typography>
                  <Typography variant="body2" fontWeight={600}>{g.phoneE164}</Typography>
                </Stack>
                <Stack direction="row" justifyContent="space-between">
                  <Typography variant="body2" color="text.secondary">Birthday</Typography>
                  <Typography variant="body2" fontWeight={600}>
                    {formatBirthdayDisplay(g.dateOfBirth, g.birthMonth, g.birthDay, g.dobYearKnown)}
                  </Typography>
                </Stack>
                <Stack direction="row" justifyContent="space-between">
                  <Typography variant="body2" color="text.secondary">Last Visit</Typography>
                  <Typography variant="body2">{formatDateTime(g.lastVisitAtUtc, timezone)}</Typography>
                </Stack>
                <Stack direction="row" justifyContent="space-between">
                  <Typography variant="body2" color="text.secondary">Consent</Typography>
                  <Stack direction="row" spacing={0.75}>
                    <Chip size="small" label={g.whatsAppOptIn ? 'WhatsApp OK' : 'No WhatsApp'} color={g.whatsAppOptIn ? 'success' : 'default'} />
                    <Chip size="small" label={g.marketingOptIn ? 'Marketing OK' : 'Transactional'} variant="outlined" />
                  </Stack>
                </Stack>
                {data.preferences && (
                  <Alert severity="info" sx={{ mt: 1 }}>
                    <strong>Preferences:</strong> {data.preferences}
                  </Alert>
                )}
                {data.notes && (
                  <Typography variant="body2" color="text.secondary">
                    <strong>Notes:</strong> {data.notes}
                  </Typography>
                )}
              </Stack>

              {perms.has('qr.manage') && (
                <Button
                  size="small"
                  startIcon={<RefreshIcon />}
                  sx={{ mt: 2 }}
                  onClick={() => setRotateConfirmOpen(true)}
                >
                  Rotate / Reissue QR Code
                </Button>
              )}
            </CardContent>
          </Card>
        </Grid>

        <Grid size={{ xs: 12, md: 7 }}>
          <Card className="hg-liquid-card" sx={{ mb: 2.5 }}>
            <CardContent>
              <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 2 }}>
                <CakeIcon color="primary" />
                <Typography variant="h6">Birthday Reward Eligibility</Typography>
              </Stack>
              {!eligibleRewards || eligibleRewards.length === 0 ? (
                <Typography variant="body2" color="text.secondary">
                  No active birthday rewards configured for this restaurant.
                </Typography>
              ) : (
                <Stack spacing={1.5}>
                  {eligibleRewards.map((r) => (
                    <Card key={r.rewardId} variant="outlined" sx={{ p: 1.5 }}>
                      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={1}>
                        <Box>
                          <Typography variant="subtitle2" fontWeight={700}>
                            {r.title} ({rewardTypeLabel(r.rewardType, r.discountValue)})
                          </Typography>
                          <Typography variant="caption" color={r.isEligibleNow ? 'success.main' : 'text.secondary'}>
                            {r.eligibilityReason}
                          </Typography>
                        </Box>
                        <Button
                          variant="contained"
                          color="success"
                          size="small"
                          disabled={!r.isEligibleNow}
                          onClick={() => setRedeemTarget(r)}
                        >
                          Verify &amp; Redeem
                        </Button>
                      </Stack>
                    </Card>
                  ))}
                </Stack>
              )}
            </CardContent>
          </Card>

          <Card className="hg-liquid-card" sx={{ mb: 2.5 }}>
            <CardContent>
              <Typography variant="h6" sx={{ mb: 1.5 }}>Recent Visits</Typography>
              {data.recentVisits.length === 0 ? (
                <Typography variant="body2" color="text.secondary">No visits recorded yet.</Typography>
              ) : (
                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Branch</TableCell>
                      <TableCell>Source</TableCell>
                      <TableCell>Time</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {data.recentVisits.map((v) => (
                      <TableRow key={v.id}>
                        <TableCell>{v.branchName}</TableCell>
                        <TableCell>{v.visitSource}</TableCell>
                        <TableCell>{formatDateTime(v.visitedAtUtc, timezone)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>

          <Card className="hg-liquid-card">
            <CardContent>
              <Typography variant="h6" sx={{ mb: 1.5 }}>Reward Redemptions</Typography>
              {data.redemptions.length === 0 ? (
                <Typography variant="body2" color="text.secondary">No reward redemptions yet.</Typography>
              ) : (
                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Offer</TableCell>
                      <TableCell>Branch</TableCell>
                      <TableCell>Bill Ref</TableCell>
                      <TableCell align="right">Discount</TableCell>
                      <TableCell>Year</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {data.redemptions.map((r) => (
                      <TableRow key={r.id}>
                        <TableCell>{r.rewardTitle}</TableCell>
                        <TableCell>{r.branchName}</TableCell>
                        <TableCell>{r.billReference ?? '—'}</TableCell>
                        <TableCell align="right">{formatInr(r.discountApplied)}</TableCell>
                        <TableCell>{r.redemptionYear}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>
        </Grid>
      </Grid>

      {data.activeQrPayload && (
        <QrCodeModal
          open={qrModalOpen}
          onClose={() => setQrModalOpen(false)}
          guestId={g.id}
          guestName={g.fullName}
          guestCode={g.guestCode}
          qrPayload={data.activeQrPayload}
          restaurantName={user?.activeRestaurantName ?? 'Hello Guest'}
        />
      )}

      <ConfirmDialog
        open={rotateConfirmOpen}
        title="Rotate Guest QR Code?"
        message="This will immediately revoke the guest's current QR pass and issue a new one."
        confirmLabel="Rotate QR"
        confirmColor="warning"
        loading={rotateQrMutation.isPending}
        onConfirm={() => rotateQrMutation.mutate()}
        onClose={() => setRotateConfirmOpen(false)}
      />

      <ConfirmDialog
        open={cooldownConfirmOpen}
        title="Recent Check-In Detected"
        message="This guest was already checked in recently at this branch. Record another visit anyway?"
        confirmLabel="Record Visit Anyway"
        loading={checkInMutation.isPending}
        onConfirm={() => checkInMutation.mutate(true)}
        onClose={() => setCooldownConfirmOpen(false)}
      />

      <RedeemRewardDialog
        open={!!redeemTarget}
        onClose={() => setRedeemTarget(null)}
        guestId={g.id}
        guestName={g.fullName}
        reward={redeemTarget}
      />

      <Dialog open={editOpen} onClose={() => setEditOpen(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Edit Guest Profile</DialogTitle>
        <form onSubmit={editForm.handleSubmit((v) => updateMutation.mutate(v))} noValidate>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 0.5 }}>
              {editError && <Alert severity="error">{editError}</Alert>}
              <TextField
                label="Full Name"
                fullWidth
                {...editForm.register('fullName')}
                error={!!editForm.formState.errors.fullName}
                helperText={editForm.formState.errors.fullName?.message}
              />
              <TextField
                label="Mobile"
                fullWidth
                {...editForm.register('phone')}
                error={!!editForm.formState.errors.phone}
                helperText={editForm.formState.errors.phone?.message}
              />
              <TextField
                label="Preferences"
                fullWidth
                {...editForm.register('preferences')}
                error={!!editForm.formState.errors.preferences}
                helperText={editForm.formState.errors.preferences?.message}
              />
              <TextField
                label="Notes"
                fullWidth
                multiline
                rows={2}
                {...editForm.register('notes')}
                error={!!editForm.formState.errors.notes}
                helperText={editForm.formState.errors.notes?.message}
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setEditOpen(false)}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={updateMutation.isPending}>
              {updateMutation.isPending ? 'Saving...' : 'Save'}
            </Button>
          </DialogActions>
        </form>
      </Dialog>
    </Box>
  );
}
