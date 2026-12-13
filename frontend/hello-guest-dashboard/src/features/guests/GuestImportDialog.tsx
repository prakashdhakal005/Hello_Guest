import {
  Alert,
  Box,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  List,
  ListItem,
  ListItemText,
  Stack,
  Typography
} from '@mui/material';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { guestsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import type { GuestImportResult } from '../../api/types';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';

export function GuestImportDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const [file, setFile] = useState<File | null>(null);
  const [result, setResult] = useState<GuestImportResult | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () => guestsApi.importCsv(file!, activeBranchId),
    onSuccess: (res) => {
      setResult(res);
      setErrorMsg(null);
      queryClient.invalidateQueries({ queryKey: ['guests'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-summary'] });
      showToast(`Imported ${res.importedCount} guest(s)`);
    },
    onError: (err) => setErrorMsg(getApiErrorMessage(err))
  });

  const downloadTemplate = () => {
    const csv = [
      'FullName,Phone,DateOfBirth,Email,Preferences,WhatsAppOptIn,MarketingOptIn',
      '"Rohan Kulkarni","+919820011223","1994-08-19","rohan@example.com","Window seat",true,false'
    ].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'hello-guest-import-template.csv';
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Import Guests from CSV</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 0.5 }}>
          <Typography variant="body2" color="text.secondary">
            Upload a CSV spreadsheet (up to 1,000 rows). Duplicate phone numbers within your restaurant are skipped automatically, and each imported guest gets a unique Guest ID and QR code.
          </Typography>

          <Box>
            <Button size="small" onClick={downloadTemplate}>
              Download Sample CSV Template
            </Button>
          </Box>

          <Button variant="outlined" component="label" startIcon={<UploadFileIcon />}>
            {file ? file.name : 'Choose .csv File'}
            <input
              type="file"
              accept=".csv,text/csv"
              hidden
              onChange={(e) => {
                setFile(e.target.files?.[0] ?? null);
                setResult(null);
                setErrorMsg(null);
              }}
            />
          </Button>

          {errorMsg && <Alert severity="error">{errorMsg}</Alert>}

          {result && (
            <Alert severity={result.errorCount > 0 ? 'warning' : 'success'}>
              Processed {result.totalRows} row(s): <strong>{result.importedCount} imported</strong>,{' '}
              {result.skippedDuplicateCount} skipped (duplicate), {result.errorCount} invalid.
            </Alert>
          )}

          {result && result.errors.length > 0 && (
            <List dense sx={{ maxHeight: 160, overflow: 'auto', border: '1px solid #E2E8F0', borderRadius: 2 }}>
              {result.errors.slice(0, 20).map((e) => (
                <ListItem key={`${e.rowNumber}-${e.rawPhone}`}>
                  <ListItemText primary={`Row ${e.rowNumber} (${e.rawPhone || 'empty'})`} secondary={e.reason} />
                </ListItem>
              ))}
            </List>
          )}
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2.5 }}>
        <Button onClick={onClose}>Close</Button>
        <Button variant="contained" disabled={!file || mutation.isPending} onClick={() => mutation.mutate()}>
          {mutation.isPending ? 'Importing...' : 'Start Import'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
