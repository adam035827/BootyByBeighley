import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { CurrentUserDto } from '../api/api';
import { AuthService } from '../services/auth.service';
import { coachGuard, guestGuard, homeGuard, studentGuard } from './auth.guards';

const coach: CurrentUserDto = {
  id: 'coach-1',
  email: 'coach@example.com',
  name: 'Coach Beighley',
  role: 'Coach',
};

const student: CurrentUserDto = {
  id: 'student-1',
  email: 'student@example.com',
  name: 'Jamie Student',
  role: 'Student',
};

const route = {} as ActivatedRouteSnapshot;
const state = {} as RouterStateSnapshot;

describe('auth guards', () => {
  const auth = {
    initialize: vi.fn(),
    destinationFor: vi.fn((user: CurrentUserDto | null) =>
      user?.role === 'Coach' ? '/coach' : user?.role === 'Student' ? '/student' : '/login',
    ),
  };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });
  });

  it('sends an unauthenticated protected-route visit to login', async () => {
    auth.initialize.mockResolvedValue(null);

    const result = await TestBed.runInInjectionContext(() => coachGuard(route, state));

    expect((result as UrlTree).toString()).toBe('/login');
  });

  it('sends a coach away from the login page to the coach destination', async () => {
    auth.initialize.mockResolvedValue(coach);

    const result = await TestBed.runInInjectionContext(() => guestGuard(route, state));

    expect((result as UrlTree).toString()).toBe('/coach');
  });

  it('redirects a student away from a coach-only route', async () => {
    auth.initialize.mockResolvedValue(student);

    const result = await TestBed.runInInjectionContext(() => coachGuard(route, state));

    expect((result as UrlTree).toString()).toBe('/student');
  });

  it('allows a student route and routes the root by role', async () => {
    auth.initialize.mockResolvedValue(student);

    const protectedResult = await TestBed.runInInjectionContext(() => studentGuard(route, state));
    const rootResult = await TestBed.runInInjectionContext(() => homeGuard(route, state));

    expect(protectedResult).toBe(true);
    expect((rootResult as UrlTree).toString()).toBe('/student');
  });
});
