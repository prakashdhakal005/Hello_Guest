import { Box, Card, CardContent, Stack, Typography } from '@mui/material';
import type { ReactNode } from 'react';

export function KpiStatCard({
  label,
  value,
  subtitle,
  icon,
  accentColor = '#4F46E5'
}: {
  label: string;
  value: string | number;
  subtitle?: string;
  icon: ReactNode;
  accentColor?: string;
}) {
  return (
    <Card
      className="hg-liquid-card"
      sx={{
        height: '100%',
        '&:hover': {
          transform: 'translateY(-2px)',
          boxShadow: '0 14px 36px rgba(79, 70, 229, 0.14), inset 0 1px 0 rgba(255, 255, 255, 1)'
        }
      }}
    >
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
              p: 1.35,
              borderRadius: 3,
              background: `linear-gradient(135deg, ${accentColor}22 0%, rgba(124, 58, 237, 0.14) 100%)`,
              border: '1px solid rgba(255,255,255,0.8)',
              boxShadow: 'inset 0 1px 0 rgba(255,255,255,0.9)',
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
