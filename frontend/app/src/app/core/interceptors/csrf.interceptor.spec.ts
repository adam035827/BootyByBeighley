import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { AuthClient, CurrentUserDto } from '../api/api';
import { AuthService } from '../services/auth.service';
import { csrfInterceptor } from './csrf.interceptor';

const currentUser: CurrentUserDto = {
  id: 'user-1',
  email: 'student@example.com',
  name: 'Jamie Student',
  role: 'Student',
};

describe('csrfInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  const authClient = {
    getCsrfToken: vi.fn(() =>
      of({ headerName: 'X-CSRF-TOKEN', requestToken: 'request-token' }),
    ),
  };
  const auth = {
    clearSession: vi.fn(),
    refresh: vi.fn(),
    destinationFor: vi.fn(),
  };
  const router = {
    url: '/coach',
    navigateByUrl: vi.fn(),
  };

  beforeEach(() => {
    vi.clearAllMocks();
    router.url = '/coach';
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthClient, useValue: authClient },
        { provide: AuthService, useValue: auth },
        { provide: Router, useValue: router },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
  });

  afterEach(() => http.verify());

  it('fetches and attaches a CSRF token for mutating API requests', () => {
    client.post('/api/v1/auth/login', { email: 'student@example.com' }).subscribe();

    const request = http.expectOne('/api/v1/auth/login');
    expect(authClient.getCsrfToken).toHaveBeenCalledTimes(1);
    expect(request.request.withCredentials).toBe(true);
    expect(request.request.headers.get('X-CSRF-TOKEN')).toBe('request-token');
    request.flush({});
  });

  it('does not fetch a CSRF token for reads', () => {
    client.get('/api/v1/auth/me').subscribe();

    const request = http.expectOne('/api/v1/auth/me');
    expect(authClient.getCsrfToken).not.toHaveBeenCalled();
    expect(request.request.withCredentials).toBe(true);
    request.flush({});
  });

  it('clears a stale session and reroutes to login after a 401', () => {
    client.get('/api/v1/auth/me').subscribe({ error: () => undefined });

    http.expectOne('/api/v1/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(auth.clearSession).toHaveBeenCalledTimes(1);
    expect(router.navigateByUrl).toHaveBeenCalledWith('/login');
  });

  it('refreshes the session and reroutes when the current route is no longer eligible', async () => {
    auth.refresh.mockResolvedValue(currentUser);
    auth.destinationFor.mockReturnValue('/student');
    client.get('/api/v1/coach/plans').subscribe({ error: () => undefined });

    http.expectOne('/api/v1/coach/plans').flush({}, { status: 403, statusText: 'Forbidden' });
    await vi.waitFor(() => expect(router.navigateByUrl).toHaveBeenCalledWith('/student'));

    expect(auth.refresh).toHaveBeenCalledTimes(1);
  });

  it('keeps an eligible route and propagates an ordinary 403', async () => {
    let receivedError: { status?: number } | undefined;
    auth.refresh.mockResolvedValue({ ...currentUser, role: 'Coach' });
    auth.destinationFor.mockReturnValue('/coach');
    client.get('/api/v1/coach/plans').subscribe({
      error: error => {
        receivedError = error;
      },
    });

    http.expectOne('/api/v1/coach/plans').flush({}, { status: 403, statusText: 'Forbidden' });
    await vi.waitFor(() => expect(auth.refresh).toHaveBeenCalledTimes(1));

    expect(router.navigateByUrl).not.toHaveBeenCalled();
    expect(receivedError?.status).toBe(403);
  });

  it('keeps registration eligible after an unauthenticated refresh', async () => {
    router.url = '/register';
    auth.refresh.mockResolvedValue(null);
    auth.destinationFor.mockReturnValue('/login');
    client.post('/api/v1/auth/register', {}).subscribe({ error: () => undefined });

    http.expectOne('/api/v1/auth/register').flush({}, { status: 403, statusText: 'Forbidden' });
    await vi.waitFor(() => expect(auth.refresh).toHaveBeenCalledTimes(1));

    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });
});
