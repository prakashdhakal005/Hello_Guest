import {
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  Grid2 as Grid,
  LinearProgress,
  MenuItem,
  Rating,
  Select,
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
import RateReviewIcon from '@mui/icons-material/RateReview';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { reportsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { EmptyState, ErrorState, PageHeader } from '../../components/PageFeedback';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { formatDateTime } from '../../utils/formatters';

export function ReportsPage() {
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const timezone = useAuthStore((s) => s.user?.timezone ?? 'Asia/Kolkata');

  const [windowDays, setWindowDays] = useState(30);
  const [feedbackOpen, setFeedbackOpen] = useState(false);
  const [overallRating, setOverallRating] = useState<number | null>(5);
  const [easeOfUseRating, setEaseOfUseRating] = useState<number | null>(5);
  const [comment, setComment] = useState('');

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['pilot-kpis', activeBranchId, windowDays],
    queryFn: () => reportsApi.getPilotKpis({ branchId: activeBranchId, windowDays })
  });

  const submitFeedbackMutation = useMutation({
    mutationFn: () =>
      reportsApi.submitStaffFeedback({
        branchId: activeBranchId,
        overallRating: overallRating ?? 5,
        easeOfUseRating,
        comment: comment || null
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['pilot-kpis'] });
      showToast('Thank you! Staff usability feedback recorded.');
      setComment('');
      setFeedbackOpen(false);
    },
    onError: (err) => showToast(getApiErrorMessage(err), 'error')
  });

  return (
    <Box>
      <PageHeader
        title="Pilot KPI Validation & Feedback"
        subtitle="Verified pilot metrics with explicit denominators (no simulated telemetry)"
        action={
          <Stack direction="row" spacing={1.5}>
            <FormControl size="small">
              <Select value={windowDays} onChange={(e) => setWindowDays(Number(e.target.value))}>
                <MenuItem value={7}>7-day window</MenuItem>
                <MenuItem value={30}>30-day window</MenuItem>
                <MenuItem value={90}>90-day window</MenuItem>
              </Select>
            </FormControl>
            <Button variant="contained" startIcon={<RateReviewIcon />} onClick={() => setFeedbackOpen(true)}>
              Rate Staff Experience
            </Button>
          </Stack>
        }
      />

      {isLoading ? (
        <Skeleton variant="rounded" height={340} />
      ) : isError || !data ? (
        <ErrorState error={error} title="Unable to Load Pilot KPIs" onRetry={() => refetch()} />
      ) : (
        <>
          <Grid container spacing={2.5} sx={{ mb: 3 }}>
            {data.kpis.map((kpi) => {
              const pct =
                kpi.isTelemetryAvailable && kpi.actualValue !== null && kpi.targetValue > 0
                  ? Math.min(100, Math.round((kpi.actualValue / kpi.targetValue) * 100))
                  : 0;
              const targetMet =
                kpi.isTelemetryAvailable && kpi.actualValue !== null && kpi.actualValue >= kpi.targetValue;

              return (
                <Grid key={kpi.key} size={{ xs: 12, sm: 6, lg: 4 }}>
                  <Card sx={{ height: '100%' }}>
                    <CardContent>
                      <Stack direction="row" justifyContent="space-between" alignItems="flex-start" sx={{ mb: 1 }}>
                        <Typography variant="subtitle2" fontWeight={700}>
                          {kpi.label}
                        </Typography>
                        <Chip
                          size="small"
                          label={
                            !kpi.isTelemetryAvailable
                              ? 'Pending Telemetry'
                              : targetMet
                                ? 'Target Met'
                                : 'In Progress'
                          }
                          color={!kpi.isTelemetryAvailable ? 'default' : targetMet ? 'success' : 'warning'}
                          variant="outlined"
                        />
                      </Stack>

                      <Typography variant="h4" sx={{ my: 1, fontVariantNumeric: 'tabular-nums' }}>
                        {kpi.actualValue !== null ? `${kpi.actualValue} ${kpi.unit}` : 'N/A'}
                      </Typography>

                      <Typography variant="caption" color="text.secondary" display="block" sx={{ mb: 1 }}>
                        Target: {kpi.targetValue} {kpi.unit}
                        {kpi.numerator !== null && kpi.denominator !== null
                          ? ` • Ratio: ${kpi.numerator}/${kpi.denominator}`
                          : ''}
                      </Typography>

                      {kpi.isTelemetryAvailable && (
                        <LinearProgress
                          variant="determinate"
                          value={pct}
                          color={targetMet ? 'success' : 'primary'}
                          sx={{ height: 6, borderRadius: 3, mb: 1.5 }}
                        />
                      )}

                      <Typography variant="caption" color="text.secondary" display="block">
                        {kpi.availabilityNote ?? kpi.definition}
                      </Typography>
                    </CardContent>
                  </Card>
                </Grid>
              );
            })}
          </Grid>

          <Card>
            <CardContent>
              <Typography variant="h6" sx={{ mb: 2 }}>
                Staff Usability Feedback
              </Typography>
              {data.recentFeedback.length === 0 ? (
                <EmptyState
                  title="No Staff Ratings Yet"
                  description="Collect real front-desk and manager usability scores (target 4.5/5) during your restaurant pilot."
                  actionLabel="Submit First Rating"
                  onAction={() => setFeedbackOpen(true)}
                />
              ) : (
                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Overall</TableCell>
                      <TableCell>Ease of Use</TableCell>
                      <TableCell>Branch</TableCell>
                      <TableCell>Comment</TableCell>
                      <TableCell>Submitted</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {data.recentFeedback.map((f) => (
                      <TableRow key={f.id}>
                        <TableCell sx={{ fontWeight: 700 }}>{f.overallRating}/5</TableCell>
                        <TableCell>{f.easeOfUseRating ? `${f.easeOfUseRating}/5` : '—'}</TableCell>
                        <TableCell>{f.branchName ?? 'All Branches'}</TableCell>
                        <TableCell>{f.comment ?? '—'}</TableCell>
                        <TableCell>{formatDateTime(f.submittedAtUtc, timezone)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>
        </>
      )}

      <Dialog open={feedbackOpen} onClose={() => setFeedbackOpen(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Staff Satisfaction Survey</DialogTitle>
        <DialogContent>
          <Stack spacing={2.5} sx={{ mt: 1 }}>
            <Box>
              <Typography variant="body2" fontWeight={600} gutterBottom>
                Overall Satisfaction
              </Typography>
              <Rating value={overallRating} onChange={(_, v) => setOverallRating(v)} size="large" />
            </Box>
            <Box>
              <Typography variant="body2" fontWeight={600} gutterBottom>
                Ease of Use at Host Desk
              </Typography>
              <Rating value={easeOfUseRating} onChange={(_, v) => setEaseOfUseRating(v)} size="large" />
            </Box>
            <TextField
              label="Operational Feedback / Friction Points"
              multiline
              rows={3}
              value={comment}
              onChange={(e) => setComment(e.target.value)}
              fullWidth
            />
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={() => setFeedbackOpen(false)}>Cancel</Button>
          <Button
            variant="contained"
            disabled={!overallRating || submitFeedbackMutation.isPending}
            onClick={() => submitFeedbackMutation.mutate()}
          >
            Submit Rating
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
