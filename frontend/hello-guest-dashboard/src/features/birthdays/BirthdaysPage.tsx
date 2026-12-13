import {
  Box,
  Button,
  Chip,
  MenuItem,
  Paper,
  Skeleton,
  Stack,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Tabs,
  TextField
} from '@mui/material';
import CakeIcon from '@mui/icons-material/Cake';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { birthdaysApi } from '../../api/apis';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';

const months = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'
];

export function BirthdaysPage() {
  const navigate = useNavigate();
  const [range, setRange] = useState<'today' | 'week' | 'month'>('week');
  const [month, setMonth] = useState<number>(new Date().getMonth() + 1);

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['birthdays', range, range === 'month' ? month : null],
    queryFn: () => birthdaysApi.getCalendar(range, range === 'month' ? month : undefined)
  });

  return (
    <Box>
      <PageHeader
        title="Birthday Calendar"
        subtitle={data ? `Restaurant local date: ${data.restaurantLocalDate} (${data.timezone})` : 'Track upcoming guest birthdays'}
      />

      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} sx={{ mb: 2.5 }} spacing={2}>
        <Tabs value={range} onChange={(_, v) => setRange(v)}>
          <Tab label="Today" value="today" />
          <Tab label="Next 7 Days" value="week" />
          <Tab label="By Month" value="month" />
        </Tabs>

        {range === 'month' && (
          <TextField
            select
            size="small"
            label="Month"
            value={month}
            onChange={(e) => setMonth(Number(e.target.value))}
            sx={{ minWidth: 180 }}
          >
            {months.map((m, idx) => (
              <MenuItem key={m} value={idx + 1}>
                {m}
              </MenuItem>
            ))}
          </TextField>
        )}
      </Stack>

      {isLoading ? (
        <Skeleton variant="rounded" height={320} />
      ) : isError || !data ? (
        <ErrorState error={error} title="Unable to Load Birthday Calendar" onRetry={() => refetch()} />
      ) : data.birthdays.length === 0 ? (
        <EmptyState
          icon={<CakeIcon fontSize="large" />}
          title="No Birthdays in This Window"
          description="Try switching to Next 7 Days or selecting another month."
        />
      ) : (
        <Paper sx={{ border: '1px solid #E2E8F0', borderRadius: 3, overflow: 'hidden' }}>
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Guest</TableCell>
                  <TableCell>Guest ID</TableCell>
                  <TableCell>WhatsApp</TableCell>
                  <TableCell>Birthday Date</TableCell>
                  <TableCell>Countdown</TableCell>
                  <TableCell>Reward Status</TableCell>
                  <TableCell align="right">Action</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {data.birthdays.map((b) => (
                  <TableRow key={b.guestId} hover>
                    <TableCell sx={{ fontWeight: 700 }}>{b.fullName}</TableCell>
                    <TableCell>{b.guestCode}</TableCell>
                    <TableCell>{b.phoneE164}</TableCell>
                    <TableCell>{b.upcomingBirthdayDate}</TableCell>
                    <TableCell>
                      {b.daysUntilBirthday === 0 ? (
                        <Chip label="Today!" color="primary" size="small" />
                      ) : b.daysUntilBirthday > 0 ? (
                        `In ${b.daysUntilBirthday} day(s)`
                      ) : (
                        `${Math.abs(b.daysUntilBirthday)} day(s) ago`
                      )}
                    </TableCell>
                    <TableCell>
                      <Chip
                        size="small"
                        label={b.hasRedeemedThisYear ? 'Redeemed' : 'Eligible / Pending'}
                        color={b.hasRedeemedThisYear ? 'success' : 'default'}
                        variant="outlined"
                      />
                    </TableCell>
                    <TableCell align="right">
                      <Button size="small" onClick={() => navigate(`/guests/${b.guestId}`)}>
                        Open Profile
                      </Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        </Paper>
      )}
    </Box>
  );
}
