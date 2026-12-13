import {
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  FormControl,
  Grid2 as Grid,
  List,
  ListItem,
  ListItemText,
  MenuItem,
  Select,
  Skeleton,
  Stack,
  Typography
} from '@mui/material';
import CakeIcon from '@mui/icons-material/Cake';
import CardGiftcardIcon from '@mui/icons-material/CardGiftcard';
import HowToRegIcon from '@mui/icons-material/HowToReg';
import PeopleIcon from '@mui/icons-material/People';
import QrCodeScannerIcon from '@mui/icons-material/QrCodeScanner';
import RepeatIcon from '@mui/icons-material/Repeat';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { dashboardApi } from '../../api/apis';
import { KpiStatCard } from '../../components/KpiStatCard';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { formatDateTime } from '../../utils/formatters';

export function DashboardPage() {
  const [days, setDays] = useState(30);
  const navigate = useNavigate();
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const timezone = useAuthStore((s) => s.user?.timezone ?? 'Asia/Kolkata');

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['dashboard-summary', activeBranchId, days],
    queryFn: () => dashboardApi.getSummary({ branchId: activeBranchId, days })
  });

  if (isLoading) {
    return (
      <Stack spacing={3}>
        <Skeleton variant="rounded" height={56} />
        <Grid container spacing={2.5}>
          {[1, 2, 3, 4].map((i) => (
            <Grid key={i} size={{ xs: 12, sm: 6, lg: 3 }}>
              <Skeleton variant="rounded" height={124} />
            </Grid>
          ))}
        </Grid>
        <Skeleton variant="rounded" height={280} />
      </Stack>
    );
  }

  if (isError || !data) {
    return <ErrorState error={error} title="Unable to Load Hospitality Overview" onRetry={() => refetch()} />;
  }

  const maxVisit = Math.max(1, ...data.dailyVisits.map((d) => d.count));

  return (
    <Box>
      <PageHeader
        title="Hospitality Overview"
        subtitle="Real-time guest registrations, repeat visits, and birthday celebrations"
        action={
          <Stack direction="row" spacing={1.5}>
            <FormControl size="small">
              <Select value={days} onChange={(e) => setDays(Number(e.target.value))}>
                <MenuItem value={7}>Last 7 days</MenuItem>
                <MenuItem value={30}>Last 30 days</MenuItem>
                <MenuItem value={90}>Last 90 days</MenuItem>
              </Select>
            </FormControl>
            <Button variant="contained" startIcon={<QrCodeScannerIcon />} onClick={() => navigate('/check-in')}>
              Quick Check-In
            </Button>
          </Stack>
        }
      />

      <Grid container spacing={2.5} sx={{ mb: 3 }}>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <KpiStatCard
            label="Total Registered Guests"
            value={data.totalGuests}
            subtitle={`+${data.newGuestsInPeriod} in last ${days}d`}
            icon={<PeopleIcon />}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <KpiStatCard
            label={`Visits (${days}d)`}
            value={data.totalVisitsInPeriod}
            subtitle="Verified check-ins"
            icon={<HowToRegIcon />}
            accentColor="#0284C7"
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <KpiStatCard
            label="Repeat Guest Rate"
            value={`${data.repeatGuestRatePercent}%`}
            subtitle={`${data.repeatGuestsCount} guests with 2+ visits`}
            icon={<RepeatIcon />}
            accentColor="#059669"
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <KpiStatCard
            label="Birthday Redemptions"
            value={data.redemptionsInPeriod}
            subtitle={`${data.todaysBirthdaysCount} birthdays today • ${data.upcomingBirthdays7DaysCount} this week`}
            icon={<CardGiftcardIcon />}
            accentColor="#7C3AED"
          />
        </Grid>
      </Grid>

      <Grid container spacing={2.5}>
        <Grid size={{ xs: 12, lg: 7 }}>
          <Card sx={{ height: '100%' }}>
            <CardContent>
              <Typography variant="h6" sx={{ mb: 2 }}>
                Daily Guest Check-Ins (Last 14 Days)
              </Typography>
              <Box sx={{ display: 'flex', alignItems: 'flex-end', gap: 1, height: 210, pt: 2 }}>
                {data.dailyVisits.map((pt) => {
                  const pct = Math.round((pt.count / maxVisit) * 100);
                  return (
                    <Box
                      key={pt.date}
                      sx={{
                        flex: 1,
                        display: 'flex',
                        flexDirection: 'column',
                        alignItems: 'center',
                        height: '100%',
                        justifyContent: 'flex-end'
                      }}
                    >
                      <Typography variant="caption" fontWeight={700} color="text.secondary" sx={{ mb: 0.5 }}>
                        {pt.count > 0 ? pt.count : ''}
                      </Typography>
                      <Box
                        sx={{
                          width: '100%',
                          maxWidth: 28,
                          height: `${Math.max(pct, pt.count > 0 ? 8 : 3)}%`,
                          background: pt.count > 0
                            ? 'linear-gradient(180deg, #7C3AED 0%, #4F46E5 100%)'
                            : 'rgba(148, 163, 184, 0.28)',
                          boxShadow: pt.count > 0 ? '0 4px 12px rgba(99, 102, 241, 0.25)' : 'none',
                          borderRadius: '8px 8px 3px 3px',
                          transition: 'height 0.25s ease'
                        }}
                      />
                      <Typography variant="caption" color="text.secondary" sx={{ mt: 0.75, fontSize: 10 }}>
                        {pt.date.slice(5)}
                      </Typography>
                    </Box>
                  );
                })}
              </Box>
            </CardContent>
          </Card>
        </Grid>

        <Grid size={{ xs: 12, lg: 5 }}>
          <Card sx={{ height: '100%' }}>
            <CardContent>
              <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1.5 }}>
                <Typography variant="h6">Today&apos;s Birthdays</Typography>
                <Button size="small" onClick={() => navigate('/birthdays')}>
                  View Calendar
                </Button>
              </Stack>
              {data.todaysBirthdays.length === 0 ? (
                <EmptyState
                  icon={<CakeIcon fontSize="large" />}
                  title="No Birthdays Today"
                  description={`${data.upcomingBirthdays7DaysCount} upcoming birthday(s) in the next 7 days.`}
                />
              ) : (
                <List dense disablePadding>
                  {data.todaysBirthdays.slice(0, 6).map((b) => (
                    <ListItem
                      key={b.guestId}
                      divider
                      secondaryAction={
                        <Button size="small" onClick={() => navigate(`/guests/${b.guestId}`)}>
                          Open
                        </Button>
                      }
                    >
                      <ListItemText
                        primary={b.fullName}
                        secondary={`${b.guestCode} • ${b.phoneE164}`}
                        primaryTypographyProps={{ fontWeight: 600 }}
                      />
                      {b.hasRedeemedThisYear && <Chip label="Redeemed" size="small" color="success" sx={{ mr: 1 }} />}
                    </ListItem>
                  ))}
                </List>
              )}
            </CardContent>
          </Card>
        </Grid>

        <Grid size={{ xs: 12 }}>
          <Card>
            <CardContent>
              <Typography variant="h6" sx={{ mb: 1.5 }}>
                Recent Check-Ins
              </Typography>
              {data.recentVisits.length === 0 ? (
                <Typography variant="body2" color="text.secondary">
                  No visits recorded yet. Use Quick Check-In to scan a guest QR or register a walk-in guest.
                </Typography>
              ) : (
                <List dense disablePadding>
                  {data.recentVisits.map((v) => (
                    <ListItem
                      key={v.id}
                      divider
                      secondaryAction={
                        <Typography variant="caption" color="text.secondary">
                          {formatDateTime(v.visitedAtUtc, timezone)}
                        </Typography>
                      }
                    >
                      <ListItemText
                        primary={`${v.guestName} (${v.guestCode})`}
                        secondary={`${v.branchName} • ${v.visitSource}`}
                        primaryTypographyProps={{ fontWeight: 600, sx: { cursor: 'pointer' }, onClick: () => navigate(`/guests/${v.guestId}`) }}
                      />
                    </ListItem>
                  ))}
                </List>
              )}
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </Box>
  );
}
