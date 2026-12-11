import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { CoachShellComponent } from './coach-shell.component';

describe('CoachShellComponent', () => {
  let fixture: ComponentFixture<CoachShellComponent>;
  let auth: { logout: ReturnType<typeof vi.fn> };
  let router: Router;

  beforeEach(async () => {
    auth = { logout: vi.fn().mockResolvedValue(undefined) };

    await TestBed.configureTestingModule({
      imports: [CoachShellComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: auth },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CoachShellComponent);
    router = TestBed.inject(Router);
  });

  it('signs out the coach and returns to login', async () => {
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    await fixture.componentInstance.logout();

    expect(auth.logout).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith('/login');
  });

  it('ignores duplicate logout attempts while sign-out is in progress', async () => {
    let finishLogout!: () => void;
    auth.logout.mockReturnValue(new Promise<void>(resolve => {
      finishLogout = resolve;
    }));
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    const firstLogout = fixture.componentInstance.logout();
    const duplicateLogout = fixture.componentInstance.logout();

    expect(auth.logout).toHaveBeenCalledTimes(1);
    expect(fixture.componentInstance.isLoggingOut()).toBe(true);

    finishLogout();
    await Promise.all([firstLogout, duplicateLogout]);
  });

  it('shows a logout error and leaves the action available to retry', async () => {
    auth.logout.mockRejectedValue(new Error('network failure'));

    await fixture.componentInstance.logout();
    fixture.detectChanges();

    expect(fixture.componentInstance.isLoggingOut()).toBe(false);
    expect(fixture.componentInstance.logoutError()).toBe('Unable to sign out. Please try again.');
    expect(fixture.nativeElement.querySelector('[role="alert"]')).not.toBeNull();
  });
});
