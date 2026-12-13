import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Button,
  Checkbox,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  Grid2 as Grid,
  MenuItem,
  Stack,
  TextField
} from '@mui/material';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import axios from 'axios';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { guestsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';
import { isValidDayMonth, optionalEmailSchema, phoneSchema } from '../../utils/validationSchemas';

const createGuestSchema = (dayMonthOnly: boolean) =>
  z
    .object({
      fullName: z.string().trim().min(2, 'Guest name must be at least 2 characters').max(150),
      phone: phoneSchema,
      dateOfBirth: z.string().optional(),
      birthMonth: z.string().optional(),
      birthDay: z.string().optional(),
      email: optionalEmailSchema,
      branchId: z.string().optional(),
      preferences: z.string().max(500, 'Max 500 characters').optional(),
      notes: z.string().max(1000, 'Max 1,000 characters').optional(),
      whatsAppOptIn: z.boolean(),
      marketingOptIn: z.boolean(),
      recordInitialVisit: z.boolean()
    })
    .superRefine((val, ctx) => {
      if (!dayMonthOnly && val.dateOfBirth) {
        const today = new Date().toISOString().slice(0, 10);
        if (val.dateOfBirth > today) {
          ctx.addIssue({ code: 'custom', path: ['dateOfBirth'], message: 'Date of birth cannot be in the future' });
        }
      }
      if (dayMonthOnly) {
        const hasM = !!val.birthMonth?.trim();
        const hasD = !!val.birthDay?.trim();
        if (hasM !== hasD) {
          ctx.addIssue({
            code: 'custom',
            path: [hasM ? 'birthDay' : 'birthMonth'],
            message: 'Both birth month and day are required'
          });
        } else if (hasM && hasD) {
          const m = Number(val.birthMonth);
          const d = Number(val.birthDay);
          if (!Number.isInteger(m) || !Number.isInteger(d) || !isValidDayMonth(m, d)) {
            ctx.addIssue({ code: 'custom', path: ['birthDay'], message: 'Enter a valid calendar month & day' });
          }
        }
      }
    });

type GuestFormValues = z.infer<ReturnType<typeof createGuestSchema>>;

export function GuestRegisterDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const branches = useAuthStore((s) => s.user?.branches ?? []);
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [existingGuestId, setExistingGuestId] = useState<string | null>(null);
  const [dayMonthOnly, setDayMonthOnly] = useState(false);

  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors }
  } = useForm<GuestFormValues>({
    resolver: zodResolver(createGuestSchema(dayMonthOnly)),
    defaultValues: {
      fullName: '',
      phone: '+91',
      dateOfBirth: '',
      birthMonth: '',
      birthDay: '',
      email: '',
      branchId: activeBranchId ?? branches[0]?.id ?? '',
      preferences: '',
      notes: '',
      whatsAppOptIn: true,
      marketingOptIn: false,
      recordInitialVisit: true
    }
  });

  const mutation = useMutation({
    mutationFn: (v: GuestFormValues) =>
      guestsApi.register({
        fullName: v.fullName,
        phone: v.phone,
        dateOfBirth: !dayMonthOnly && v.dateOfBirth ? v.dateOfBirth : null,
        birthMonth: dayMonthOnly && v.birthMonth ? Number(v.birthMonth) : null,
        birthDay: dayMonthOnly && v.birthDay ? Number(v.birthDay) : null,
        email: v.email || null,
        branchId: v.branchId || null,
        preferences: v.preferences || null,
        notes: v.notes || null,
        whatsAppOptIn: v.whatsAppOptIn,
        marketingOptIn: v.marketingOptIn,
        recordInitialVisit: v.recordInitialVisit
      }),
    onSuccess: (detail) => {
      queryClient.invalidateQueries({ queryKey: ['guests'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-summary'] });
      showToast(`Registered ${detail.guest.fullName} (${detail.guest.guestCode})`);
      setErrorMsg(null);
      setExistingGuestId(null);
      reset();
      onClose();
      navigate(`/guests/${detail.guest.id}`);
    },
    onError: (err) => {
      setErrorMsg(getApiErrorMessage(err));
      if (axios.isAxiosError(err) && err.response?.status === 409) {
        const details = (err.response.data as { details?: { id?: string } })?.details;
        setExistingGuestId(details?.id ?? null);
      } else {
        setExistingGuestId(null);
      }
    }
  });

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Register New Guest</DialogTitle>
      <form onSubmit={handleSubmit((v) => mutation.mutate(v))} noValidate>
        <DialogContent>
          <Stack spacing={2}>
            {errorMsg && (
              <Alert
                severity="error"
                action={
                  existingGuestId ? (
                    <Button
                      color="inherit"
                      size="small"
                      onClick={() => {
                        onClose();
                        navigate(`/guests/${existingGuestId}`);
                      }}
                    >
                      Open Profile
                    </Button>
                  ) : undefined
                }
              >
                {errorMsg}
              </Alert>
            )}

            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField
                  label="Guest Full Name"
                  fullWidth
                  required
                  {...register('fullName')}
                  error={!!errors.fullName}
                  helperText={errors.fullName?.message}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField
                  label="WhatsApp / Mobile Number"
                  fullWidth
                  required
                  placeholder="+919820012345"
                  {...register('phone')}
                  error={!!errors.phone}
                  helperText={errors.phone?.message ?? 'Defaults to +91 (India)'}
                />
              </Grid>
            </Grid>

            <FormControlLabel
              control={<Checkbox checked={dayMonthOnly} onChange={(e) => setDayMonthOnly(e.target.checked)} />}
              label="Guest prefers sharing only Day & Month (hide birth year)"
            />

            {!dayMonthOnly ? (
              <TextField
                label="Date of Birth (Optional)"
                type="date"
                InputLabelProps={{ shrink: true }}
                fullWidth
                {...register('dateOfBirth')}
                error={!!errors.dateOfBirth}
                helperText={errors.dateOfBirth?.message}
              />
            ) : (
              <Grid container spacing={2}>
                <Grid size={{ xs: 6 }}>
                  <TextField
                    label="Birth Month (1-12)"
                    type="number"
                    fullWidth
                    {...register('birthMonth')}
                    error={!!errors.birthMonth}
                    helperText={errors.birthMonth?.message}
                  />
                </Grid>
                <Grid size={{ xs: 6 }}>
                  <TextField
                    label="Birth Day (1-31)"
                    type="number"
                    fullWidth
                    {...register('birthDay')}
                    error={!!errors.birthDay}
                    helperText={errors.birthDay?.message}
                  />
                </Grid>
              </Grid>
            )}

            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 6 }}>
                <TextField
                  label="Email (Optional)"
                  type="email"
                  fullWidth
                  {...register('email')}
                  error={!!errors.email}
                  helperText={errors.email?.message}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <Controller
                  name="branchId"
                  control={control}
                  render={({ field }) => (
                    <TextField select label="Registration Branch" fullWidth {...field}>
                      {branches.map((b) => (
                        <MenuItem key={b.id} value={b.id}>
                          {b.name}
                        </MenuItem>
                      ))}
                    </TextField>
                  )}
                />
              </Grid>
            </Grid>

            <TextField
              label="Dining Preferences (e.g., Jain, Window table, Allergies)"
              fullWidth
              {...register('preferences')}
              error={!!errors.preferences}
              helperText={errors.preferences?.message}
            />
            <TextField
              label="Staff Notes"
              fullWidth
              multiline
              rows={2}
              {...register('notes')}
              error={!!errors.notes}
              helperText={errors.notes?.message}
            />

            <Stack>
              <Controller
                name="whatsAppOptIn"
                control={control}
                render={({ field }) => (
                  <FormControlLabel
                    control={<Checkbox checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                    label="Guest consented to WhatsApp greeting & visit updates"
                  />
                )}
              />
              <Controller
                name="marketingOptIn"
                control={control}
                render={({ field }) => (
                  <FormControlLabel
                    control={<Checkbox checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                    label="Guest opted in for restaurant events & promotional offers"
                  />
                )}
              />
              <Controller
                name="recordInitialVisit"
                control={control}
                render={({ field }) => (
                  <FormControlLabel
                    control={<Checkbox checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                    label="Record first visit / check-in now"
                  />
                )}
              />
            </Stack>
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={onClose}>Cancel</Button>
          <Button type="submit" variant="contained" disabled={mutation.isPending}>
            {mutation.isPending ? 'Saving...' : 'Register & Generate QR'}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
