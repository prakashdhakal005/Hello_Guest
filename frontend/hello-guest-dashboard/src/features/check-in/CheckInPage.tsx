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
import { getApiErrorMessage, isNotFoundError } from '../../api/client';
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
  const [lookupValidationError, setLookupValidationError] = useState<string | null>(null);
  const [isLookingUp, setIsLookingUp] = useState(false);
  const [isCheckingIn, setIsCheckingIn] = useState(false);
  const [scanning, setScanning] = useState(false);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [notFoundTerm, setNotFoundTerm] = useState<string | null>(null);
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
    setNotFoundTerm(null);
    setIsLookingUp(true);
    try {
      const res = await qrApi.verify({ payload, branchId: branchId || undefined });
      setFoundGuest(res.guest);
      setEligibleRewards(res.eligibleRewards);
      setVisitSource(1);
    } catch (err) {
      setFoundGuest(null);
      setEligibleRewards([]);
      setErrorMsg(
        getApiErrorMessage(err, 'No guest QR pass found for this restaurant. Verify the QR code belongs to this venue.')
      );
    } finally {
      setIsLookingUp(false);
    }
  };

  const handleLookupSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrorMsg(null);
    setNotFoundTerm(null);
    const term = lookupInput.trim();
    if (!term) {
      setLookupValidationError('Enter a mobile number, Guest ID (HG-...), or QR payload.');
      return;
    }
    setLookupValidationError(null);

    if (term.startsWith('HGQR1.')) {
      await handleQrPayload(term);
      return;
    }

    setIsLookingUp(true);
    try {
      const guest = await guestsApi.lookup(term);
      const rewards = await rewardsApi.eligibleForGuest(guest.id, branchId || undefined);
      setFoundGuest(guest);
      setVisitSource(term.toUpperCase().startsWith('HG-') ? 3 : 2);
      setEligibleRewards(rewards);
    } catch (err) {
      setFoundGuest(null);
      setEligibleRewards([]);
      if (isNotFoundError(err)) {
        setNotFoundTerm(term);
      }
      setErrorMsg(
        getApiErrorMessage(err, `No guest entry found matching "${term}". Check the number/Guest ID or register a new guest.`)
      );
    } finally {
      setIsLookingUp(false);
    }
  };

  const toggleScanner = async () => {
    if (scanning && scannerRef.current) {
      await scannerRef.current.stop().catch(() => {});
      setScanning(false);
      return;
    }

    setErrorMsg(null);
    setNotFoundTerm(null);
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
    if (!foundGuest || !branchId || isCheckingIn) return;
    setErrorMsg(null);
    setIsCheckingIn(true);
    try {
      await visitsApi.record({
        guestId: foundGuest.id,
        branchId,
        visitSource,
        confirmDuplicateOverride: override
      });
      const guestName = foundGuest.fullName;
      try {
        const refreshed = await guestsApi.lookup(foundGuest.guestCode);
        setFoundGuest(refreshed);
      } catch {
        // Visit was recorded; skip refresh failure so user gets accurate check-in confirmation.
      }
      showToast(`Checked in ${guestName}!`);
    } catch (err) {
      setErrorMsg(getApiErrorMessage(err));
    } finally {
      setIsCheckingIn(false);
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
          <Card className="hg-liquid-card">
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

                <Box component="form" onSubmit={handleLookupSubmit} noValidate>
                  <Stack direction="row" spacing={1} alignItems="flex-start">
                    <TextField
                      fullWidth
                      label="Phone, Guest ID (HG-...), or QR Code"
                      placeholder="+919820012345 or HG-XXXX-XXXX"
                      value={lookupInput}
                      onChange={(e) => {
                        setLookupInput(e.target.value);
                        if (lookupValidationError) setLookupValidationError(null);
                      }}
                      error={!!lookupValidationError}
                      helperText={lookupValidationError}
                    />
                    <Button type="submit" variant="contained" startIcon={<SearchIcon />} disabled={isLookingUp} sx={{ height: 56 }}>
                      {isLookingUp ? 'Finding...' : 'Find'}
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
              severity={notFoundTerm ? 'info' : 'warning'}
              sx={{ mb: 2, borderRadius: 3 }}
              action={
                errorMsg.toLowerCase().includes('within the last') ? (
                  <Button color="inherit" size="small" disabled={isCheckingIn} onClick={() => handleCheckIn(true)}>
                    {isCheckingIn ? 'Recording...' : 'Check In Anyway'}
                  </Button>
                ) : notFoundTerm ? (
                  <Button color="inherit" size="small" onClick={() => navigate('/guests')}>
                    Register Guest
                  </Button>
                ) : undefined
              }
            >
              {errorMsg}
            </Alert>
          )}

          {foundGuest ? (
            <Card className="hg-liquid-card">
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
                    disabled={!branchId || isCheckingIn}
                    onClick={() => handleCheckIn(false)}
                  >
                    {isCheckingIn ? 'Recording...' : 'Record Visit'}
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
            <Card className="hg-liquid-card">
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
