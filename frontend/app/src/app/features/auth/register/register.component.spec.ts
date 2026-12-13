import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { RegisterComponent } from './register.component';

describe('RegisterComponent', () => {
  let fixture: ComponentFixture<RegisterComponent>;
  let router: Router;
  const auth = {
    register: vi.fn(),
    login: vi.fn(),
    messageFor: vi.fn(() => 'Unable to create account. Please try again.'),
  };

  beforeEach(async () => {
    vi.clearAllMocks();
    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    }).compileComponents();

    fixture = TestBed.createComponent(RegisterComponent);
    router = TestBed.inject(Router);
  });

  it('registers, signs in, and routes the new student into onboarding handoff', async () => {
    auth.register.mockResolvedValue(undefined);
    auth.login.mockResolvedValue(undefined);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture.componentInstance.email.set(' student@example.com ');
    fixture.componentInstance.password.set('secret');
    fixture.componentInstance.firstName.set(' Jamie ');
    fixture.componentInstance.lastName.set(' Student ');

    await fixture.componentInstance.submit();

    expect(auth.register).toHaveBeenCalledWith({
      email: 'student@example.com',
      password: 'secret',
      firstName: 'Jamie',
      lastName: 'Student',
    });
    expect(auth.login).toHaveBeenCalledWith({
      email: 'student@example.com',
      password: 'secret',
    });
    expect(navigate).toHaveBeenCalledWith('/student');
  });

  it('toggles password visibility without submitting registration', () => {
    fixture.detectChanges();

    fixture.componentInstance.togglePasswordVisibility();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('#register-password') as HTMLInputElement;
    expect(input.type).toBe('text');
    expect(auth.register).not.toHaveBeenCalled();
  });

  it('shows a recoverable error and stops loading', async () => {
    auth.register.mockRejectedValue(new Error('registration failed'));
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    await fixture.componentInstance.submit();
    fixture.detectChanges();

    expect(fixture.componentInstance.isLoading()).toBe(false);
    expect(fixture.componentInstance.error()).toBe('Unable to create account. Please try again.');
    expect(navigate).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('[role="alert"]')).not.toBeNull();
  });
});
