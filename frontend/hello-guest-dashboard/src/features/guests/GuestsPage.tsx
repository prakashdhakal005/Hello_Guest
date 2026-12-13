import {
  Box,
  Button,
  Card,
  Chip,
  InputAdornment,
  Paper,
  Skeleton,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  TextField,
  Typography
} from '@mui/material';
import DownloadIcon from '@mui/icons-material/Download';
import PersonAddIcon from '@mui/icons-material/PersonAdd';
import SearchIcon from '@mui/icons-material/Search';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { guestsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatBirthdayDisplay, formatDateTime } from '../../utils/formatters';
import { GuestImportDialog } from './GuestImportDialog';
import { GuestRegisterDialog } from './GuestRegisterDialog';

export function GuestsPage() {
  const navigate = useNavigate();
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const timezone = useAuthStore((s) => s.user?.timezone ?? 'Asia/Kolkata');
  const perms = new Set(useAuthStore((s) => s.user?.permissions ?? []));
  const showToast = useUiStore((s) => s.showToast);

  const [search, setSearch] = useState('');
  const [page, setPage] = useState(0);
  const [pageSize, setPageSize] = useState(20);
  const [registerOpen, setRegisterOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [exporting, setExporting] = useState(false);

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['guests', search, activeBranchId, page, pageSize],
    queryFn: () =>
      guestsApi.search({
        search: search || undefined,
        branchId: activeBranchId,
        page: page + 1,
        pageSize
      })
  });

  const handleExport = async () => {
    if (exporting) return;
    setExporting(true);
    try {
      const blob = await guestsApi.exportCsv();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'hello-guest-directory.csv';
      a.click();
      URL.revokeObjectURL(url);
      showToast('Guest directory exported to CSV');
    } catch (err) {
      showToast(getApiErrorMessage(err), 'error');
    } finally {
      setExporting(false);
    }
  };

  return (
    <Box>
      <PageHeader
        title="Guest Directory"
        subtitle="Search by Guest Name, WhatsApp Number, or Unique Guest ID (HG-XXXX-XXXX)"
        action={
          <Stack direction="row" spacing={1.5}>
            {perms.has('reports.read') && (
              <Button variant="outlined" startIcon={<DownloadIcon />} disabled={exporting} onClick={handleExport}>
                {exporting ? 'Exporting...' : 'Export CSV'}
              </Button>
            )}
            {perms.has('guests.write') && (
              <Button variant="outlined" startIcon={<UploadFileIcon />} onClick={() => setImportOpen(true)}>
                Import CSV
              </Button>
            )}
            {perms.has('guests.write') && (
              <Button variant="contained" startIcon={<PersonAddIcon />} onClick={() => setRegisterOpen(true)}>
                Register Guest
              </Button>
            )}
          </Stack>
        }
      />

      <Card sx={{ mb: 2.5, p: 2 }}>
        <TextField
          fullWidth
          size="small"
          placeholder="Search by mobile (+91...), Guest ID (HG-...), or full name..."
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPage(0);
          }}
          InputProps={{
            startAdornment: (
              <InputAdornment position="start">
                <SearchIcon fontSize="small" />
              </InputAdornment>
            )
          }}
        />
      </Card>

      {isLoading ? (
        <Skeleton variant="rounded" height={360} />
      ) : isError ? (
        <ErrorState error={error} title="Unable to Load Guest Directory" onRetry={() => refetch()} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState
          title="No Guests Found"
          description="Register your first walk-in guest or adjust your search query."
          actionLabel={perms.has('guests.write') ? 'Register Guest' : undefined}
          onAction={() => setRegisterOpen(true)}
        />
      ) : (
        <Paper sx={{ border: '1px solid #E2E8F0', borderRadius: 3, overflow: 'hidden' }}>
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Guest ID</TableCell>
                  <TableCell>Name</TableCell>
                  <TableCell>WhatsApp Number</TableCell>
                  <TableCell>Birthday</TableCell>
                  <TableCell align="right">Visits</TableCell>
                  <TableCell>Last Visit</TableCell>
                  <TableCell>WhatsApp</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {data.items.map((g) => (
                  <TableRow
                    key={g.id}
                    hover
                    sx={{ cursor: 'pointer' }}
                    onClick={() => navigate(`/guests/${g.id}`)}
                  >
                    <TableCell>
                      <Typography variant="body2" fontWeight={700} color="primary.main">
                        {g.guestCode}
                      </Typography>
                    </TableCell>
                    <TableCell>
                      <Typography variant="body2" fontWeight={600}>
                        {g.fullName}
                      </Typography>
                    </TableCell>
                    <TableCell>{g.phoneE164}</TableCell>
                    <TableCell>
                      {formatBirthdayDisplay(g.dateOfBirth, g.birthMonth, g.birthDay, g.dobYearKnown)}
                    </TableCell>
                    <TableCell align="right" sx={{ fontWeight: 700 }}>
                      {g.totalVisits}
                    </TableCell>
                    <TableCell>{formatDateTime(g.lastVisitAtUtc, timezone)}</TableCell>
                    <TableCell>
                      <Chip
                        size="small"
                        label={g.whatsAppOptIn ? 'Opted In' : 'No'}
                        color={g.whatsAppOptIn ? 'success' : 'default'}
                        variant="outlined"
                      />
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
          <TablePagination
            component="div"
            count={data.totalCount}
            page={page}
            rowsPerPage={pageSize}
            onPageChange={(_, p) => setPage(p)}
            onRowsPerPageChange={(e) => {
              setPageSize(Number(e.target.value));
              setPage(0);
            }}
          />
        </Paper>
      )}

      <GuestRegisterDialog open={registerOpen} onClose={() => setRegisterOpen(false)} />
      <GuestImportDialog open={importOpen} onClose={() => setImportOpen(false)} />
    </Box>
  );
}
