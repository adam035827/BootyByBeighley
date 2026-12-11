import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly email = signal('');
  readonly password = signal('');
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

  async submit(): Promise<void> {
    if (this.isLoading()) return;

    this.isLoading.set(true);
    this.error.set(null);

    try {
      const user = await this.auth.login({
        email: this.email().trim(),
        password: this.password(),
      });
      await this.router.navigateByUrl(this.auth.destinationFor(user));
    } catch (error) {
      this.error.set(this.auth.messageFor(error));
    } finally {
      this.isLoading.set(false);
    }
  }
}
