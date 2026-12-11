import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

export const guestGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.initialize();

  return user ? router.parseUrl(auth.destinationFor(user)) : true;
};

export const coachGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.initialize();

  if (!user) return router.parseUrl('/login');
  return user.role.toLocaleLowerCase() === 'coach'
    ? true
    : router.parseUrl(auth.destinationFor(user));
};

export const studentGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.initialize();

  if (!user) return router.parseUrl('/login');
  return user.role.toLocaleLowerCase() === 'student'
    ? true
    : router.parseUrl(auth.destinationFor(user));
};

export const homeGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.initialize();
  return router.parseUrl(auth.destinationFor(user));
};
