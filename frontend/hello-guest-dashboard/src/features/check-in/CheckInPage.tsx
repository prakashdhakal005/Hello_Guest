import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  Divider,
  Grid2 as Grid,
  MenuItem,
  Stack,
  TextField,
  Typography
} from '@mui/material';
import CameraAltIcon from '@mui/icons-material/CameraAlt';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import SearchIcon from '@mui/icons-material/Search';
import { Html5Qrcode } from 'html5-qrcode';
import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { guestsApi, qrApi, rewardsApi, visitsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { EligibleReward, GuestSummary } from '../../api/types';
import { PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { rewardTypeLabel } from '../../utils/formatters';
import { RedeemRewardDialog } from '../rewards/RedeemRewardDialog';

export function CheckInPage() {
  const navigate = useNavigate();
  const showToast = useUiStore((s) => s.showToast);
  const branches = useAuthStore((s) => s.user?.branches ?? []);
  const activeBranchId = useAuthStore((s) => s.activeBranchId ?? branches[0]?.id ?? '');

  const [branchId, setBranchId] = useState(activeBranchId);
  const [lookupInput, setLookupInput] = useState('');
  const [scanning, setScanning] = useState(false);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [foundGuest, setFoundGuest] = useState<GuestSummary | null>(null);
  const [eligibleRewards, setEligibleRewards] = useState<EligibleReward[]>([]);
  const [redeemTarget, setRedeemTarget] = useState<EligibleReward | null>(null);
  const [visitSource, setVisitSource] = useState<number>(2);
  const scannerRef = useRef<Html5Qrcode | null>(null);

  useEffect(() => {
    return () => {
      if (scannerRef.current) {
        scannerRef.current.stop().catch(() => {});
      }
    };
  }, []);

  const handleQrPayload = async (payload: string) => {
    setErrorMsg(null);
    try {
      const res = await qrApi.verify({ payload, branchId: branchId || undefined });
      setFoundGuest(res.guest);
      setEligibleRewards(res.eligibleRewards);
      setVisitSource(1);
    } catch (err) {
      setErrorMsg(getApiErrorMessage(err));
    }
  };

  const handleLookupSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrorMsg(null);
    const term = lookupInput.trim();
    if (!term) return;

    if (term.startsWith('HGQR1.')) {
      await handleQrPayload(term);
      return;
    }

    try {
      const guest = await guestsApi.lookup(term);
      setFoundGuest(guest);
      setVisitSource(term.toUpperCase().startsWith('HG-') ? 3 : 2);
      const rewards = await rewardsApi.eligibleForGuest(guest.id, branchId || undefined);
      setEligibleRewards(rewards);
    } catch (err) {
      setFoundGuest(null);
      setEligibleRewards([]);
      setErrorMsg(getApiErrorMessage(err));
    }
  };

  const toggleScanner = async () => {
    if (scanning && scannerRef.current) {
      await scannerRef.current.stop().catch(() => {});
      setScanning(false);
      return;
    }

    setErrorMsg(null);
    try {
      const qr = new Html5Qrcode('qr-reader-container');
      scannerRef.current = qr;
      setScanning(true);
      await qr.start(
        { facingMode: 'environment' },
        { fps: 10, qrbox: { width: 220, height: 220 } },
        async (decoded) => {
          await qr.stop().catch(() => {});
          setScanning(false);
          await handleQrPayload(decoded);
        },
        () => {}
      );
    } catch {
      setScanning(false);
      setErrorMsg('Camera access unavailable. Use manual Guest ID, Mobile Number, or QR payload lookup.');
    }
  };

  const handleCheckIn = async (override = false) => {
    if (!foundGuest || !branchId) return;
    setErrorMsg(null);
    try {
      await visitsApi.record({
        guestId: foundGuest.id,
        branchId,
        visitSource,
        confirmDuplicateOverride: override
      });
      showToast(`Checked in ${foundGuest.fullName}!`);
      const refreshed = await guestsApi.lookup(foundGuest.guestCode);
      setFoundGuest(refreshed);
    } catch (err) {
      setErrorMsg(getApiErrorMessage(err));
    }
  };

  return (
    <Box>
      <PageHeader
        title="Quick Check-In & QR Verification"
        subtitle="Scan a guest QR pass or look up by WhatsApp number / Guest ID"
      />

      <Grid container spacing={2.5}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card>
            <CardContent>
              <Stack spacing={2.5}>
                <TextField
                  select
                  label="Current Branch"
                  value={branchId}
                  onChange={(e) => setBranchId(e.target.value)}
                  fullWidth
                >
                  {branches.map((b) => (
                    <MenuItem key={b.id} value={b.id}>
                      {b.name} ({b.code})
                    </MenuItem>
                  ))}
                </TextField>

                <Box component="form" onSubmit={handleLookupSubmit}>
                  <Stack direction="row" spacing={1}>
                    <TextField
                      fullWidth
                      label="Phone, Guest ID (HG-...), or QR Code"
                      placeholder="+919820012345 or HG-XXXX-XXXX"
                      value={lookupInput}
                      onChange={(e) => setLookupInput(e.target.value)}
                    />
                    <Button type="submit" variant="contained" startIcon={<SearchIcon />}>
                      Find
                    </Button>
                  </Stack>
                </Box>

                <Divider>OR</Divider>

                <Button
                  variant={scanning ? 'outlined' : 'contained'}
                  color={scanning ? 'error' : 'secondary'}
                  startIcon={<CameraAltIcon />}
                  onClick={toggleScanner}
                >
                  {scanning ? 'Stop Camera Scanner' : 'Open Camera QR Scanner'}
                </Button>

                <Box
                  id="qr-reader-container"
                  sx={{
                    width: '100%',
                    minHeight: scanning ? 260 : 0,
                    borderRadius: 2,
                    overflow: 'hidden'
                  }}
                />
              </Stack>
            </CardContent>
          </Card>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          {errorMsg && (
            <Alert
              severity="warning"
              sx={{ mb: 2 }}
              action={
                errorMsg.toLowerCase().includes('within the last') ? (
                  <Button color="inherit" size="small" onClick={() => handleCheckIn(true)}>
                    Check In Anyway
                  </Button>
                ) : undefined
              }
            >
              {errorMsg}
            </Alert>
          )}

          {foundGuest ? (
            <Card>
              <CardContent>
                <Stack direction="row" justifyContent="space-between" alignItems="flex-start" sx={{ mb: 2 }}>
                  <Box>
                    <Typography variant="h6">{foundGuest.fullName}</Typography>
                    <Typography variant="body2" color="primary.main" fontWeight={700}>
                      {foundGuest.guestCode} • {foundGuest.phoneE164}
                    </Typography>
                  </Box>
                  <Chip label={`${foundGuest.totalVisits} Visits`} color="primary" variant="outlined" />
                </Stack>

                <Stack direction="row" spacing={1.5} sx={{ mb: 3 }}>
                  <Button
                    variant="contained"
                    color="success"
                    startIcon={<CheckCircleIcon />}
                    disabled={!branchId}
                    onClick={() => handleCheckIn(false)}
                  >
                    Record Visit
                  </Button>
                  <Button variant="outlined" onClick={() => navigate(`/guests/${foundGuest.id}`)}>
                    Full Profile
                  </Button>
                </Stack>

                <Typography variant="subtitle2" fontWeight={700} sx={{ mb: 1 }}>
                  Birthday Rewards
                </Typography>
                {eligibleRewards.length === 0 ? (
                  <Typography variant="body2" color="text.secondary">
                    No active birthday offers configured.
                  </Typography>
                ) : (
                  <Stack spacing={1}>
                    {eligibleRewards.map((r) => (
                      <Card key={r.rewardId} variant="outlined" sx={{ p: 1.5 }}>
                        <Stack direction="row" justifyContent="space-between" alignItems="center">
                          <Box>
                            <Typography variant="body2" fontWeight={700}>
                              {r.title} ({rewardTypeLabel(r.rewardType, r.discountValue)})
                            </Typography>
                            <Typography variant="caption" color={r.isEligibleNow ? 'success.main' : 'text.secondary'}>
                              {r.eligibilityReason}
                            </Typography>
                          </Box>
                          <Button
                            size="small"
                            variant="contained"
                            disabled={!r.isEligibleNow}
                            onClick={() => setRedeemTarget(r)}
                          >
                            Redeem
                          </Button>
                        </Stack>
                      </Card>
                    ))}
                  </Stack>
                )}
              </CardContent>
            </Card>
          ) : (
            <Card>
              <CardContent sx={{ py: 6, textAlign: 'center' }}>
                <Typography variant="subtitle1" fontWeight={700}>
                  Ready for Guest Verification
                </Typography>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                  Scan a QR pass or search by mobile number / Guest ID to check in and verify birthday rewards.
                </Typography>
              </CardContent>
            </Card>
          )}
        </Grid>
      </Grid>

      {foundGuest && (
        <RedeemRewardDialog
          open={!!redeemTarget}
          onClose={() => setRedeemTarget(null)}
          guestId={foundGuest.id}
          guestName={foundGuest.fullName}
          reward={redeemTarget}
        />
      )}
    </Box>
  );
}
