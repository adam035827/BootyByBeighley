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
import { catchError, forkJoin, of } from 'rxjs';
import {
  ScheduledWorkoutDto,
  StudentClient,
  StudentPlanDto,
  StudentScheduleDto,
} from '../../core/api/api';
import { AuthService } from '../../core/services/auth.service';
import { ErrorService } from '../../core/services/error.service';

@Component({
  selector: 'app-student-home',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './student-home.component.html',
  styleUrl: './student-home.component.scss',
})
export class StudentHomeComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly errorService = inject(ErrorService);
  private readonly router = inject(Router);
  private readonly studentClient = inject(StudentClient);

  readonly user = this.auth.currentUser;
  readonly firstName = computed(() => this.user()?.name.trim().split(/\s+/)[0] ?? '');
  readonly plans = signal<StudentPlanDto[]>([]);
  readonly schedule = signal<StudentScheduleDto | null>(null);
  readonly scheduledWorkouts = computed(() => this.schedule()?.workouts ?? []);
  readonly scheduleHeading = computed(() =>
    this.schedule()?.hasWorkoutToday ? 'Today' : 'Next workout',
  );
  readonly isLoading = signal(false);
  readonly error = signal<string | null>(null);
  readonly isLoggingOut = signal(false);
  readonly logoutError = signal<string | null>(null);

  ngOnInit(): void {
    this.loadPlans();
  }

  loadPlans(): void {
    this.isLoading.set(true);
    this.error.set(null);

    forkJoin({
      plans: this.studentClient.getMyPlans().pipe(catchError(() => of([]))),
      schedule: this.studentClient.getMySchedule(this.localDate()),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ plans, schedule }) => {
          this.plans.set(plans);
          this.schedule.set(schedule);
          this.isLoading.set(false);
        },
        error: error => {
          this.isLoading.set(false);
          const detail = this.errorService.extractMessage(error as HttpErrorResponse);
          this.error.set(`Unable to load your schedule. ${detail}`);
        },
      });
  }

  canResume(workout: ScheduledWorkoutDto): boolean {
    const routeKey = `${workout.planEnrollmentId}:${workout.workoutId}:${workout.scheduledDate}`;
    return (
      globalThis.sessionStorage.getItem(`workout-draft:${routeKey}`) !== null ||
      globalThis.sessionStorage.getItem(`workout-operation:${routeKey}`) !== null
    );
  }

  async startWorkout(workout: ScheduledWorkoutDto): Promise<void> {
    await this.router.navigate(
      ['/student/workouts', workout.planEnrollmentId, workout.workoutId],
      { queryParams: { scheduledDate: workout.scheduledDate } },
    );
  }

  async showHistory(): Promise<void> {
    await this.router.navigateByUrl('/student/history');
  }

  trainingDays(plan: StudentPlanDto): string {
    const labels = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
    return plan.trainingDays.map(day => labels[day]).join(' · ');
  }

  formatScheduleDate(value: string): string {
    const date = new Date(`${value}T12:00:00`);
    return new Intl.DateTimeFormat(undefined, {
      weekday: 'long',
      month: 'short',
      day: 'numeric',
    }).format(date);
  }

  async logout(): Promise<void> {
    if (this.isLoggingOut()) return;
    this.isLoggingOut.set(true);
    this.logoutError.set(null);

    try {
      await this.auth.logout();
      await this.router.navigateByUrl('/login');
    } catch {
      this.logoutError.set('Unable to sign out. Please try again.');
    } finally {
      this.isLoggingOut.set(false);
    }
  }

  private localDate(): string {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  }
}
