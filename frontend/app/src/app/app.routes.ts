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
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./features/student-home/student-home.component').then(m => m.StudentHomeComponent),
      },
      {
        path: 'onboarding',
        loadComponent: () =>
          import('./features/onboarding/onboarding.component').then(m => m.OnboardingComponent),
      },
      {
        path: 'workouts/:planEnrollmentId/:workoutId',
        loadComponent: () =>
          import('./features/workout-execution/workout-execution.component').then(
            m => m.WorkoutExecutionComponent,
          ),
      },
      {
        path: 'history',
        loadComponent: () =>
          import('./features/workout-history/workout-history.component').then(
            m => m.WorkoutHistoryComponent,
          ),
      },
      {
        path: 'progress',
        loadComponent: () =>
          import('./features/student-progress/student-progress.component').then(
            m => m.StudentProgressComponent,
          ),
      },
    ],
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
