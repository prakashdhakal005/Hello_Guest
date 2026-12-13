import { createTheme } from '@mui/material/styles';

export const appTheme = createTheme({
  palette: {
    mode: 'light',
    primary: {
      main: '#4F46E5',
      light: '#818CF8',
      dark: '#3730A3',
      contrastText: '#FFFFFF'
    },
    secondary: {
      main: '#7C3AED',
      light: '#A78BFA',
      dark: '#5B21B6',
      contrastText: '#FFFFFF'
    },
    info: {
      main: '#0EA5E9'
    },
    success: {
      main: '#10B981'
    },
    warning: {
      main: '#F59E0B'
    },
    error: {
      main: '#EF4444'
    },
    background: {
      default: '#EEF2FF',
      paper: 'rgba(255, 255, 255, 0.78)'
    },
    text: {
      primary: '#0F172A',
      secondary: '#475569'
    },
    divider: 'rgba(99, 102, 241, 0.14)'
  },
  typography: {
    fontFamily: '"Plus Jakarta Sans", -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif',
    h4: { fontWeight: 800, letterSpacing: '-0.025em' },
    h5: { fontWeight: 800, letterSpacing: '-0.02em' },
    h6: { fontWeight: 700, letterSpacing: '-0.015em' },
    button: { textTransform: 'none', fontWeight: 600 }
  },
  shape: {
    borderRadius: 14
  },
  components: {
    MuiCssBaseline: {
      styleOverrides: {
        body: {
          backgroundColor: 'transparent'
        }
      }
    },
    MuiCard: {
      defaultProps: { elevation: 0 },
      styleOverrides: {
        root: {
          background: 'linear-gradient(145deg, rgba(255,255,255,0.84) 0%, rgba(248,250,255,0.68) 100%)',
          backdropFilter: 'blur(18px) saturate(165%)',
          WebkitBackdropFilter: 'blur(18px) saturate(165%)',
          border: '1px solid rgba(255, 255, 255, 0.85)',
          boxShadow: '0 10px 32px rgba(79, 70, 229, 0.08), inset 0 1px 0 rgba(255, 255, 255, 0.95)',
          borderRadius: 18,
          transition: 'transform 180ms ease, box-shadow 180ms ease'
        }
      }
    },
    MuiPaper: {
      defaultProps: { elevation: 0 },
      styleOverrides: {
        root: {
          backgroundImage: 'none',
          backgroundColor: 'rgba(255, 255, 255, 0.78)',
          backdropFilter: 'blur(16px) saturate(160%)',
          WebkitBackdropFilter: 'blur(16px) saturate(160%)',
          borderColor: 'rgba(99, 102, 241, 0.15)'
        }
      }
    },
    MuiDialog: {
      styleOverrides: {
        paper: {
          background: 'linear-gradient(155deg, rgba(255,255,255,0.94) 0%, rgba(245,243,255,0.88) 100%)',
          backdropFilter: 'blur(22px) saturate(180%)',
          WebkitBackdropFilter: 'blur(22px) saturate(180%)',
          border: '1px solid rgba(255, 255, 255, 0.9)',
          boxShadow: '0 24px 60px rgba(79, 70, 229, 0.18), inset 0 1px 0 rgba(255, 255, 255, 1)',
          borderRadius: 20
        }
      }
    },
    MuiButton: {
      styleOverrides: {
        root: {
          borderRadius: 12,
          paddingInline: 18,
          transition: 'all 180ms ease'
        },
        containedPrimary: {
          background: 'linear-gradient(135deg, #4F46E5 0%, #7C3AED 100%)',
          boxShadow: '0 6px 18px rgba(79, 70, 229, 0.28), inset 0 1px 0 rgba(255, 255, 255, 0.35)',
          '&:hover': {
            background: 'linear-gradient(135deg, #4338CA 0%, #6D28D9 100%)',
            boxShadow: '0 10px 24px rgba(124, 58, 237, 0.34)',
            transform: 'translateY(-1px)'
          }
        },
        outlinedPrimary: {
          borderColor: 'rgba(79, 70, 229, 0.32)',
          backgroundColor: 'rgba(255, 255, 255, 0.55)',
          '&:hover': {
            borderColor: '#4F46E5',
            backgroundColor: 'rgba(238, 242, 255, 0.85)'
          }
        }
      }
    },
    MuiOutlinedInput: {
      styleOverrides: {
        root: {
          borderRadius: 12,
          backgroundColor: 'rgba(255, 255, 255, 0.72)',
          '& .MuiOutlinedInput-notchedOutline': {
            borderColor: 'rgba(99, 102, 241, 0.2)'
          },
          '&:hover .MuiOutlinedInput-notchedOutline': {
            borderColor: 'rgba(99, 102, 241, 0.45)'
          }
        }
      }
    },
    MuiChip: {
      styleOverrides: {
        root: {
          borderRadius: 10,
          fontWeight: 600
        }
      }
    },
    MuiTableCell: {
      styleOverrides: {
        head: {
          fontWeight: 700,
          fontSize: '0.73rem',
          textTransform: 'uppercase',
          letterSpacing: '0.05em',
          color: '#4338CA',
          backgroundColor: 'rgba(238, 242, 255, 0.78)'
        }
      }
    }
  }
});
