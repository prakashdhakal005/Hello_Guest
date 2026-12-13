import { Box, Card, CardContent, Stack, Typography } from '@mui/material';
import type { ReactNode } from 'react';

export function KpiStatCard({
  label,
  value,
  subtitle,
  icon,
  accentColor = '#B45309'
}: {
  label: string;
  value: string | number;
  subtitle?: string;
  icon: ReactNode;
  accentColor?: string;
}) {
  return (
    <Card sx={{ height: '100%' }}>
      <CardContent>
        <Stack direction="row" justifyContent="space-between" alignItems="flex-start">
          <Box>
            <Typography variant="caption" color="text.secondary" fontWeight={700} sx={{ textTransform: 'uppercase' }}>
              {label}
            </Typography>
            <Typography variant="h4" sx={{ mt: 0.75, fontVariantNumeric: 'tabular-nums' }}>
              {value}
            </Typography>
            {subtitle && (
              <Typography variant="caption" color="text.secondary" sx={{ mt: 0.5, display: 'block' }}>
                {subtitle}
              </Typography>
            )}
          </Box>
          <Box
            sx={{
              p: 1.25,
              borderRadius: 2.5,
              bgcolor: `${accentColor}14`,
              color: accentColor,
              display: 'flex'
            }}
          >
            {icon}
          </Box>
        </Stack>
      </CardContent>
    </Card>
  );
}
