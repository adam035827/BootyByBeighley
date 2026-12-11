import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AuthClient, CurrentUserDto, UserDto } from '../api/api';
import { AuthService } from './auth.service';

const currentUser: CurrentUserDto = {
  id: 'user-1',
  email: 'student@example.com',
  name: 'Jamie Student',
  role: 'Student',
};

const loginUser: UserDto = {
  id: currentUser.id,
  email: currentUser.email,
  firstName: 'Jamie',
  lastName: 'Student',
  role: 'Student',
  subscriptionStatus: 'Active',
};

describe('AuthService', () => {
  const authClient = {
    getCurrentUser: vi.fn(),
    login: vi.fn(),
    registerStudent: vi.fn(),
    logout: vi.fn(),
  };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [{ provide: AuthClient, useValue: authClient }],
    });
  });

  it('initializes the cookie session once and exposes it through signals', async () => {
    authClient.getCurrentUser.mockReturnValue(of(currentUser));
    const service = TestBed.inject(AuthService);

    const first = await service.initialize();
    const second = await service.initialize();

    expect(first).toEqual(currentUser);
    expect(second).toEqual(currentUser);
    expect(authClient.getCurrentUser).toHaveBeenCalledTimes(1);
    expect(service.currentUser()).toEqual(currentUser);
    expect(service.isAuthenticated()).toBe(true);
  });

  it('normalizes a successful login response and selects the role destination', async () => {
    authClient.login.mockReturnValue(of(loginUser));
    const service = TestBed.inject(AuthService);

    const result = await service.login({ email: loginUser.email, password: 'secret' });

    expect(result).toEqual(currentUser);
    expect(service.currentUser()).toEqual(currentUser);
    expect(service.destinationFor()).toBe('/student');
  });

  it('registers a student without establishing a session', async () => {
    authClient.registerStudent.mockReturnValue(of(loginUser));
    const service = TestBed.inject(AuthService);
    const command = {
      email: loginUser.email,
      password: 'secret',
      firstName: loginUser.firstName,
      lastName: loginUser.lastName,
    };

    await service.register(command);

    expect(authClient.registerStudent).toHaveBeenCalledWith(command);
    expect(service.currentUser()).toBeNull();
    expect(service.initialized()).toBe(false);
  });

  it('clears the current user after logout', async () => {
    authClient.getCurrentUser.mockReturnValue(of(currentUser));
    authClient.logout.mockReturnValue(of(undefined));
    const service = TestBed.inject(AuthService);
    await service.initialize();

    await service.logout();

    expect(service.currentUser()).toBeNull();
    expect(service.isAuthenticated()).toBe(false);
  });
});
