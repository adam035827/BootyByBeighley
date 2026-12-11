import { Routes } from '@angular/router';
import {
  coachGuard,
  guestGuard,
  homeGuard,
  studentGuard,
} from './core/guards/auth.guards';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/login/login.component').then(m => m.LoginComponent),
  },
  {
    path: 'register',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/register/register.component').then(m => m.RegisterComponent),
  },
  {
    path: 'coach',
    canActivate: [coachGuard],
    loadChildren: () =>
      import('./features/coach-dashboard/coach-dashboard.routes').then(m => m.coachDashboardRoutes),
  },
  {
    path: 'student',
    canActivate: [studentGuard],
    loadComponent: () =>
      import('./features/student-home/student-home.component').then(m => m.StudentHomeComponent),
  },
  {
    path: '',
    pathMatch: 'full',
    canActivate: [homeGuard],
    loadComponent: () =>
      import('./features/auth/login/login.component').then(m => m.LoginComponent),
  },
  { path: '**', redirectTo: '' },
];
