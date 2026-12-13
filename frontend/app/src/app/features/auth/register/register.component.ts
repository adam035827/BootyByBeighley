import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register.component.html',
  styleUrl: './register.component.scss',
})
export class RegisterComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly email = signal('');
  readonly password = signal('');
  readonly firstName = signal('');
  readonly lastName = signal('');
  readonly isLoading = signal(false);
  readonly showPassword = signal(false);
  readonly error = signal<string | null>(null);

  togglePasswordVisibility(): void {
    this.showPassword.update(isVisible => !isVisible);
  }

  updateEmail(event: Event): void {
    this.email.set((event.target as HTMLInputElement).value);
  }

  updatePassword(event: Event): void {
    this.password.set((event.target as HTMLInputElement).value);
  }

  updateFirstName(event: Event): void {
    this.firstName.set((event.target as HTMLInputElement).value);
  }

  updateLastName(event: Event): void {
    this.lastName.set((event.target as HTMLInputElement).value);
  }

  async submit(): Promise<void> {
    if (this.isLoading()) return;

    this.isLoading.set(true);
    this.error.set(null);

    try {
      const credentials = {
        email: this.email().trim(),
        password: this.password(),
      };
      await this.auth.register({
        ...credentials,
        firstName: this.firstName().trim(),
        lastName: this.lastName().trim(),
      });
      await this.auth.login(credentials);
      await this.router.navigateByUrl('/student');
    } catch (error) {
      this.error.set(this.auth.messageFor(error, 'Unable to create account. Please try again.'));
    } finally {
      this.isLoading.set(false);
    }
  }
}
