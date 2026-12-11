import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { CurrentUserDto } from '../../core/api/api';
import { AuthService } from '../../core/services/auth.service';
import { StudentHomeComponent } from './student-home.component';

const student: CurrentUserDto = {
  id: 'student-1',
  email: 'student@example.com',
  name: 'Jamie Student',
  role: 'Student',
};

describe('StudentHomeComponent', () => {
  let fixture: ComponentFixture<StudentHomeComponent>;
  let router: Router;
  const auth = {
    currentUser: signal<CurrentUserDto | null>(student),
    logout: vi.fn(),
  };

  beforeEach(async () => {
    vi.clearAllMocks();
    auth.currentUser.set(student);
    auth.logout.mockResolvedValue(undefined);

    await TestBed.configureTestingModule({
      imports: [StudentHomeComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    }).compileComponents();

    fixture = TestBed.createComponent(StudentHomeComponent);
    router = TestBed.inject(Router);
  });

  it('signs out and returns to login', async () => {
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    await fixture.componentInstance.logout();

    expect(auth.logout).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith('/login');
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
