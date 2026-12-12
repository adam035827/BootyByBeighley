import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { StudentClient, WorkoutHistoryEntryDto } from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';

@Component({
  selector: 'app-workout-history',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './workout-history.component.html',
  styleUrl: './workout-history.component.scss',
})
export class WorkoutHistoryComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly errorService = inject(ErrorService);
  private readonly router = inject(Router);
  private readonly studentClient = inject(StudentClient);

  readonly entries = signal<WorkoutHistoryEntryDto[]>([]);
  readonly isLoading = signal(false);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.loadHistory();
  }

  loadHistory(): void {
    this.isLoading.set(true);
    this.error.set(null);
    this.studentClient
      .getMyWorkoutHistory()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: entries => {
          this.entries.set(entries);
          this.isLoading.set(false);
        },
        error: error => {
          this.isLoading.set(false);
          const detail = this.errorService.extractMessage(error as HttpErrorResponse);
          this.error.set(`Unable to load your workout history. ${detail}`);
        },
      });
  }

  async backHome(): Promise<void> {
    await this.router.navigateByUrl('/student');
  }

  formatDate(value: string): string {
    return new Intl.DateTimeFormat(undefined, {
      weekday: 'short',
      month: 'short',
      day: 'numeric',
      year: 'numeric',
    }).format(new Date(`${value}T12:00:00`));
  }

  actualDuration(entry: WorkoutHistoryEntryDto): string {
    const seconds = entry.movements.reduce((total, set) => total + (set.durationSeconds ?? 0), 0);
    return seconds > 0
      ? `${Math.max(1, Math.round(seconds / 60))} min logged`
      : `${entry.estimatedDurationMinutes} min planned`;
  }
}
