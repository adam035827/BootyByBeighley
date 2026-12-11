import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AuthClient,
  CurrentUserDto,
  LoginCommand,
  RegisterStudentCommand,
  SwaggerException,
  UserDto,
} from '../api/api';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly authClient = inject(AuthClient);
  private readonly currentUserState = signal<CurrentUserDto | null>(null);
  private readonly initializedState = signal(false);
  private readonly initializingState = signal(false);
  private initializationPromise: Promise<CurrentUserDto | null> | null = null;

  readonly currentUser = this.currentUserState.asReadonly();
  readonly initialized = this.initializedState.asReadonly();
  readonly initializing = this.initializingState.asReadonly();
  readonly isAuthenticated = computed(() => this.currentUserState() !== null);
  readonly role = computed(() => this.currentUserState()?.role ?? null);

  initialize(): Promise<CurrentUserDto | null> {
    if (this.initializedState()) {
      return Promise.resolve(this.currentUserState());
    }

    if (this.initializationPromise) {
      return this.initializationPromise;
    }

    this.initializingState.set(true);
    this.initializationPromise = firstValueFrom(this.authClient.getCurrentUser())
      .then(user => {
        this.currentUserState.set(user);
        return user;
      })
      .catch(() => {
        this.currentUserState.set(null);
        return null;
      })
      .finally(() => {
        this.initializedState.set(true);
        this.initializingState.set(false);
      });

    return this.initializationPromise;
  }

  async login(command: LoginCommand): Promise<CurrentUserDto> {
    const user = await firstValueFrom(this.authClient.login(command));
    const currentUser = this.toCurrentUser(user);
    this.currentUserState.set(currentUser);
    this.initializedState.set(true);
    return currentUser;
  }

  async register(command: RegisterStudentCommand): Promise<void> {
    await firstValueFrom(this.authClient.registerStudent(command));
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.authClient.logout());
    this.clearSession();
  }

  async refresh(): Promise<CurrentUserDto | null> {
    this.initializedState.set(false);
    this.initializationPromise = null;
    return this.initialize();
  }

  clearSession(): void {
    this.currentUserState.set(null);
    this.initializedState.set(true);
    this.initializationPromise = null;
  }

  destinationFor(user: CurrentUserDto | null = this.currentUserState()): '/coach' | '/student' | '/login' {
    if (user?.role.toLocaleLowerCase() === 'coach') return '/coach';
    if (user?.role.toLocaleLowerCase() === 'student') return '/student';
    return '/login';
  }

  messageFor(
    error: unknown,
    fallback = 'Unable to sign in. Please try again.',
  ): string {
    if (SwaggerException.isSwaggerException(error)) {
      return error.status === 401 ? 'Email or password is incorrect.' : fallback;
    }

    if (typeof error === 'object' && error !== null) {
      const problem = error as { detail?: string; title?: string };
      if (problem.detail) return problem.detail;
      if (problem.title) return problem.title;
    }

    return fallback;
  }

  private toCurrentUser(user: UserDto): CurrentUserDto {
    return {
      id: user.id,
      email: user.email,
      name: `${user.firstName} ${user.lastName}`.trim(),
      role: user.role,
    };
  }
}
