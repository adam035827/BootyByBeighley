import { HttpInterceptorFn } from '@angular/common/http';
import { inject, Injector } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthClient } from '../api/api';
import { AuthService } from '../services/auth.service';

const MUTATING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

function isEligibleForDestination(url: string, destination: '/coach' | '/student' | '/login'): boolean {
  const path = url.split(/[?#]/, 1)[0].replace(/\/$/, '') || '/';
  if (destination === '/login') {
    return path === '/login' || path.startsWith('/login/') || path === '/register';
  }

  return path === destination || path.startsWith(`${destination}/`);
}

export const csrfInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.includes('/api/')) {
    return next(request);
  }

  const injector = inject(Injector);
  const router = inject(Router);
  const cookieRequest = request.clone({ withCredentials: true });
  const response = !MUTATING_METHODS.has(request.method.toUpperCase()) || request.url.endsWith('/auth/csrf')
    ? next(cookieRequest)
    : inject(AuthClient).getCsrfToken().pipe(
        switchMap(token =>
          next(
            cookieRequest.clone({
              setHeaders: { [token.headerName]: token.requestToken },
            }),
          ),
        ),
      );

  return response.pipe(
    catchError(error => {
      if (error?.status === 401) {
        const auth = injector.get(AuthService);
        auth.clearSession();
        void router.navigateByUrl('/login');
      } else if (error?.status === 403) {
        const auth = injector.get(AuthService);
        void auth.refresh().then(user => {
          const destination = auth.destinationFor(user);
          if (!isEligibleForDestination(router.url, destination)) {
            return router.navigateByUrl(destination);
          }

          return false;
        });
      }

      return throwError(() => error);
    }),
  );
};
