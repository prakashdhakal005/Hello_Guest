import {
  AppBar,
  Avatar,
  Box,
  Chip,
  Divider,
  Drawer,
  FormControl,
  IconButton,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
  MenuItem,
  Select,
  Stack,
  Toolbar,
  Tooltip,
  Typography
} from '@mui/material';
import CakeIcon from '@mui/icons-material/Cake';
import CardGiftcardIcon from '@mui/icons-material/CardGiftcard';
import DashboardIcon from '@mui/icons-material/Dashboard';
import LogoutIcon from '@mui/icons-material/Logout';
import MenuIcon from '@mui/icons-material/Menu';
import PeopleIcon from '@mui/icons-material/People';
import QrCodeScannerIcon from '@mui/icons-material/QrCodeScanner';
import AssessmentIcon from '@mui/icons-material/Assessment';
import SettingsIcon from '@mui/icons-material/Settings';
import AdminPanelSettingsIcon from '@mui/icons-material/AdminPanelSettings';
import { useState } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { authApi } from '../api/apis';
import { useAuthStore } from '../stores/authStore';

const drawerWidth = 260;

export function DashboardLayout() {
  const [mobileOpen, setMobileOpen] = useState(false);
  const navigate = useNavigate();
  const location = useLocation();
  const { user, activeBranchId, setActiveBranchId, clearSession } = useAuthStore();

  const permissions = new Set(user?.permissions ?? []);
  const navItems = [
    ...(user?.activeRestaurantId
      ? [
          { label: 'Dashboard', path: '/', icon: <DashboardIcon />, visible: permissions.has('dashboard.read') },
          { label: 'Quick Check-In', path: '/check-in', icon: <QrCodeScannerIcon />, visible: permissions.has('qr.scan') || permissions.has('visits.record') },
          { label: 'Guests', path: '/guests', icon: <PeopleIcon />, visible: permissions.has('guests.read') },
          { label: 'Birthdays', path: '/birthdays', icon: <CakeIcon />, visible: permissions.has('birthdays.read') },
          { label: 'Birthday Rewards', path: '/rewards', icon: <CardGiftcardIcon />, visible: permissions.has('guests.read') },
          { label: 'Pilot KPIs', path: '/reports', icon: <AssessmentIcon />, visible: permissions.has('dashboard.read') },
          { label: 'Settings', path: '/settings', icon: <SettingsIcon />, visible: permissions.has('restaurant.manage') || permissions.has('branches.manage') || permissions.has('staff.manage') }
        ]
      : []),
    ...(user?.isSuperAdmin
      ? [{ label: 'Platform Admin', path: '/admin', icon: <AdminPanelSettingsIcon />, visible: true }]
      : [])
  ].filter((i) => i.visible);

  const handleLogout = async () => {
    try {
      await authApi.logout();
    } finally {
      clearSession();
      navigate('/login');
    }
  };

  const drawerContent = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Box sx={{ px: 2.5, py: 2.5 }}>
        <Typography variant="h6" fontWeight={800} color="primary.main">
          Hello Guest
        </Typography>
        <Typography variant="caption" color="text.secondary">
          Every Guest Matters
        </Typography>
      </Box>
      <Divider />
      <List sx={{ px: 1.5, py: 1.5, flexGrow: 1 }}>
        {navItems.map((item) => {
          const active = item.path === '/' ? location.pathname === '/' : location.pathname.startsWith(item.path);
          return (
            <ListItemButton
              key={item.path}
              selected={active}
              onClick={() => {
                navigate(item.path);
                setMobileOpen(false);
              }}
              sx={{
                borderRadius: 2.5,
                mb: 0.5,
                '&.Mui-selected': {
                  bgcolor: 'rgba(180, 83, 9, 0.1)',
                  color: 'primary.main',
                  '& .MuiListItemIcon-root': { color: 'primary.main' }
                }
              }}
            >
              <ListItemIcon sx={{ minWidth: 38 }}>{item.icon}</ListItemIcon>
              <ListItemText primary={item.label} primaryTypographyProps={{ fontWeight: active ? 700 : 500, fontSize: 14 }} />
            </ListItemButton>
          );
        })}
      </List>
      <Divider />
      <Box sx={{ p: 2 }}>
        <Stack direction="row" spacing={1.5} alignItems="center">
          <Avatar sx={{ bgcolor: 'primary.main', width: 36, height: 36, fontSize: 14 }}>
            {user?.fullName?.slice(0, 1).toUpperCase() ?? 'U'}
          </Avatar>
          <Box sx={{ minWidth: 0, flexGrow: 1 }}>
            <Typography variant="body2" fontWeight={700} noWrap>
              {user?.fullName}
            </Typography>
            <Typography variant="caption" color="text.secondary" noWrap display="block">
              {user?.roleName}
            </Typography>
          </Box>
          <Tooltip title="Log out">
            <IconButton size="small" onClick={handleLogout}>
              <LogoutIcon fontSize="small" />
            </IconButton>
          </Tooltip>
        </Stack>
      </Box>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar
        position="fixed"
        color="inherit"
        sx={{
          width: { md: `calc(100% - ${drawerWidth}px)` },
          ml: { md: `${drawerWidth}px` },
          bgcolor: '#FFFFFF',
          borderBottom: '1px solid #E2E8F0'
        }}
      >
        <Toolbar sx={{ justifyContent: 'space-between', gap: 2 }}>
          <Stack direction="row" alignItems="center" spacing={1.5}>
            <IconButton edge="start" onClick={() => setMobileOpen(!mobileOpen)} sx={{ display: { md: 'none' } }}>
              <MenuIcon />
            </IconButton>
            {user?.activeRestaurantLogoUrl && (
              <Avatar
                src={user.activeRestaurantLogoUrl}
                alt={user.activeRestaurantName ?? 'Restaurant'}
                sx={{ width: 32, height: 32 }}
              />
            )}
            <Box>
              <Typography variant="subtitle1" fontWeight={700} noWrap>
                {user?.activeRestaurantName ?? 'Hello Guest Platform'}
              </Typography>
            </Box>
            {user?.timezone && (
              <Chip label={user.timezone} size="small" variant="outlined" sx={{ display: { xs: 'none', sm: 'inline-flex' } }} />
            )}
          </Stack>

          {user && user.branches.length > 0 && (
            <FormControl size="small" sx={{ minWidth: 200 }}>
              <Select
                value={activeBranchId ?? ''}
                displayEmpty
                onChange={(e) => setActiveBranchId(e.target.value || null)}
              >
                <MenuItem value="">All Accessible Branches</MenuItem>
                {user.branches.map((b) => (
                  <MenuItem key={b.id} value={b.id}>
                    {b.name} ({b.code})
                  </MenuItem>
                ))}
              </Select>
            </FormControl>
          )}
        </Toolbar>
      </AppBar>

      <Box component="nav" sx={{ width: { md: drawerWidth }, flexShrink: { md: 0 } }}>
        <Drawer
          variant="temporary"
          open={mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{
            display: { xs: 'block', md: 'none' },
            '& .MuiDrawer-paper': { width: drawerWidth, boxSizing: 'border-box' }
          }}
        >
          {drawerContent}
        </Drawer>
        <Drawer
          variant="permanent"
          sx={{
            display: { xs: 'none', md: 'block' },
            '& .MuiDrawer-paper': { width: drawerWidth, boxSizing: 'border-box', borderRight: '1px solid #E2E8F0' }
          }}
          open
        >
          {drawerContent}
        </Drawer>
      </Box>

      <Box
        component="main"
        sx={{
          flexGrow: 1,
          p: { xs: 2, sm: 3 },
          width: { md: `calc(100% - ${drawerWidth}px)` },
          mt: 8
        }}
      >
        <Outlet />
      </Box>
    </Box>
  );
}
