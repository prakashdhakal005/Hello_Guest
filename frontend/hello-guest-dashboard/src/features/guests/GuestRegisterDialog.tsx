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
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { guestsApi } from '../../api/apis';
import { getApiErrorMessage } from '../../api/client';
import { useAuthStore } from '../../stores/authStore';
import { useUiStore } from '../../stores/uiStore';

const guestSchema = z.object({
  fullName: z.string().min(2, 'Guest name is required').max(150),
  phone: z.string().min(8, 'Enter valid mobile / WhatsApp number').max(20),
  dateOfBirth: z.string().optional(),
  birthMonth: z.string().optional(),
  birthDay: z.string().optional(),
  email: z.string().email('Invalid email').optional().or(z.literal('')),
  branchId: z.string().optional(),
  preferences: z.string().max(500).optional(),
  notes: z.string().max(1000).optional(),
  whatsAppOptIn: z.boolean(),
  marketingOptIn: z.boolean(),
  recordInitialVisit: z.boolean()
});

type GuestFormValues = z.infer<typeof guestSchema>;

export function GuestRegisterDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const showToast = useUiStore((s) => s.showToast);
  const branches = useAuthStore((s) => s.user?.branches ?? []);
  const activeBranchId = useAuthStore((s) => s.activeBranchId);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [dayMonthOnly, setDayMonthOnly] = useState(false);

  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors }
  } = useForm<GuestFormValues>({
    resolver: zodResolver(guestSchema),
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
      reset();
      onClose();
      navigate(`/guests/${detail.guest.id}`);
    },
    onError: (err) => setErrorMsg(getApiErrorMessage(err))
  });

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Register New Guest</DialogTitle>
      <form onSubmit={handleSubmit((v) => mutation.mutate(v))} noValidate>
        <DialogContent>
          <Stack spacing={2}>
            {errorMsg && <Alert severity="error">{errorMsg}</Alert>}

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
              />
            ) : (
              <Grid container spacing={2}>
                <Grid size={{ xs: 6 }}>
                  <TextField label="Birth Month (1-12)" type="number" fullWidth {...register('birthMonth')} />
                </Grid>
                <Grid size={{ xs: 6 }}>
                  <TextField label="Birth Day (1-31)" type="number" fullWidth {...register('birthDay')} />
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
            />
            <TextField label="Staff Notes" fullWidth multiline rows={2} {...register('notes')} />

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
