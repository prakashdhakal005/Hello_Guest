import {
  Box,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Stack,
  Typography
} from '@mui/material';
import DownloadIcon from '@mui/icons-material/Download';
import PrintIcon from '@mui/icons-material/Print';
import { QRCodeSVG } from 'qrcode.react';
import { useState } from 'react';
import { qrApi } from '../api/apis';
import { getApiErrorMessage } from '../api/client';
import { useUiStore } from '../stores/uiStore';

export function QrCodeModal({
  open,
  onClose,
  guestId,
  guestName,
  guestCode,
  qrPayload,
  restaurantName
}: {
  open: boolean;
  onClose: () => void;
  guestId: string;
  guestName: string;
  guestCode: string;
  qrPayload: string;
  restaurantName: string;
}) {
  const showToast = useUiStore((s) => s.showToast);
  const [downloading, setDownloading] = useState(false);

  const handleDownload = async () => {
    if (downloading) return;
    setDownloading(true);
    try {
      const blob = await qrApi.downloadPng(guestId);
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `${guestCode}-qr.png`;
      a.click();
      URL.revokeObjectURL(url);
      showToast('Guest QR pass downloaded');
    } catch (err) {
      showToast(getApiErrorMessage(err), 'error');
    } finally {
      setDownloading(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="xs" fullWidth>
      <DialogTitle>Guest QR Pass</DialogTitle>
      <DialogContent>
        <Stack alignItems="center" spacing={2} sx={{ py: 2, textAlign: 'center' }}>
          <Typography variant="caption" color="text.secondary" fontWeight={700}>
            {restaurantName}
          </Typography>
          <Box sx={{ p: 2.5, bgcolor: '#FFFFFF', border: '1px solid #E2E8F0', borderRadius: 3 }}>
            <QRCodeSVG value={qrPayload} size={200} level="M" />
          </Box>
          <Box>
            <Typography variant="h6">{guestName}</Typography>
            <Typography variant="body2" fontWeight={700} color="primary.main" sx={{ letterSpacing: 1 }}>
              {guestCode}
            </Typography>
          </Box>
          <Typography variant="caption" color="text.secondary">
            Present this QR code at the host desk for instant check-in & birthday rewards.
          </Typography>
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2.5, justifyContent: 'space-between' }}>
        <Button onClick={onClose}>Close</Button>
        <Stack direction="row" spacing={1}>
          <Button startIcon={<PrintIcon />} onClick={() => window.print()}>
            Print
          </Button>
          <Button variant="contained" startIcon={<DownloadIcon />} disabled={downloading} onClick={handleDownload}>
            {downloading ? 'Downloading...' : 'Download PNG'}
          </Button>
        </Stack>
      </DialogActions>
    </Dialog>
  );
}
