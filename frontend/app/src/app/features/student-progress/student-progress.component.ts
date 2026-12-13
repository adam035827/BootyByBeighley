import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import {
  MovementProgressDto,
  ProgressClient,
  StudentProgressDto,
} from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';

@Component({
  selector: 'app-student-progress',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './student-progress.component.html',
})
export class StudentProgressComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly errorService = inject(ErrorService);
  private readonly progressClient = inject(ProgressClient);
  private readonly router = inject(Router);

  readonly progress = signal<StudentProgressDto | null>(null);
  readonly selectedMovementId = signal('');
  readonly isLoading = signal(false);
  readonly error = signal<string | null>(null);
  readonly selectedMovement = computed(() =>
    this.progress()?.movements.find(item => item.movementId === this.selectedMovementId()) ?? null,
  );
  readonly maxChartWeight = computed(() => Math.max(
    ...(this.selectedMovement()?.history.map(item => item.maxWeightKg) ?? [1]),
  ));

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.isLoading.set(true);
    this.error.set(null);
    this.progressClient.getMyProgress()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: progress => {
          this.progress.set(progress);
          this.selectedMovementId.set(progress.movements[0]?.movementId ?? '');
          this.isLoading.set(false);
        },
        error: error => {
          this.isLoading.set(false);
          this.error.set(this.errorService.extractMessage(error as HttpErrorResponse));
        },
      });
  }

  selectMovement(event: Event): void {
    this.selectedMovementId.set((event.target as HTMLSelectElement).value);
  }

  chartHeight(weight: number): number {
    return Math.max(12, (weight / this.maxChartWeight()) * 100);
  }

  formatDate(date: string): string {
    return new Intl.DateTimeFormat(undefined, {
      month: 'short',
      day: 'numeric',
    }).format(new Date(`${date}T12:00:00`));
  }

  formatAchievedAt(value: string): string {
    return new Intl.DateTimeFormat(undefined, {
      month: 'short',
      day: 'numeric',
      year: 'numeric',
    }).format(new Date(value));
  }

  sortMovements(movements: MovementProgressDto[]): MovementProgressDto[] {
    return [...movements].sort((left, right) =>
      left.movementName.localeCompare(right.movementName),
    );
  }

  async backHome(): Promise<void> {
    await this.router.navigateByUrl('/student');
  }
}
