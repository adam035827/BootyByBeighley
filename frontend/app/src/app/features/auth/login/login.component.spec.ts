import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { CurrentUserDto } from '../../../core/api/api';
import { AuthService } from '../../../core/services/auth.service';
import { LoginComponent } from './login.component';

const student: CurrentUserDto = {
  id: 'student-1',
  email: 'student@example.com',
  name: 'Jamie Student',
  role: 'Student',
};

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  const auth = {
    login: vi.fn(),
    destinationFor: vi.fn(() => '/student'),
    messageFor: vi.fn(() => 'Email or password is incorrect.'),
  };
  let router: Router;

  beforeEach(async () => {
    vi.clearAllMocks();
    await TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    }).compileComponents();

    fixture = TestBed.createComponent(LoginComponent);
    router = TestBed.inject(Router);
  });

  it('submits credentials and navigates to the signed-in role destination', async () => {
    auth.login.mockResolvedValue(student);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture.componentInstance.email.set(' student@example.com ');
    fixture.componentInstance.password.set('secret');

    await fixture.componentInstance.submit();

    expect(auth.login).toHaveBeenCalledWith({
      email: 'student@example.com',
      password: 'secret',
    });
    expect(auth.destinationFor).toHaveBeenCalledWith(student);
    expect(navigate).toHaveBeenCalledWith('/student');
  });

  it('toggles password visibility without submitting the form', () => {
    fixture.detectChanges();

    fixture.componentInstance.togglePasswordVisibility();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('#login-password') as HTMLInputElement;
    const toggle = fixture.nativeElement.querySelector('.auth-page__password-toggle') as HTMLButtonElement;
    expect(input.type).toBe('text');
    expect(toggle.textContent?.trim()).toBe('Hide');
    expect(auth.login).not.toHaveBeenCalled();
  });

  it('shows a recoverable login error without navigating', async () => {
    auth.login.mockRejectedValue(new Error('unauthorized'));
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    await fixture.componentInstance.submit();
    fixture.detectChanges();

    expect(navigate).not.toHaveBeenCalled();
    expect(fixture.componentInstance.error()).toBe('Email or password is incorrect.');
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain(
      'Email or password is incorrect.',
    );
  });
});
