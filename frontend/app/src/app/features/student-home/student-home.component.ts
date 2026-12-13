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
import { forkJoin } from 'rxjs';
import {
  OnboardingClient,
  OnboardingStatusDto,
  PlanProgressionDto,
  ScheduledWorkoutDto,
  StudentClient,
  StudentPlanDto,
  StudentScheduleDto,
  StudentWeekScheduleDto,
} from '../../core/api/api';
import { AuthService } from '../../core/services/auth.service';
import { ErrorService } from '../../core/services/error.service';

@Component({
  selector: 'app-student-home',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './student-home.component.html',
})
export class StudentHomeComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly errorService = inject(ErrorService);
  private readonly onboardingClient = inject(OnboardingClient);
  private readonly router = inject(Router);
  private readonly studentClient = inject(StudentClient);
  private readonly completedProgressions = new Set<string>();
  private weekRequestVersion = 0;

  readonly user = this.auth.currentUser;
  readonly firstName = computed(() => this.user()?.name.trim().split(/\s+/)[0] ?? '');
  readonly plans = signal<StudentPlanDto[]>([]);
  readonly onboardingStatus = signal<OnboardingStatusDto | null>(null);
  readonly progression = signal<PlanProgressionDto | null>(null);
  readonly progressionError = signal<string | null>(null);
  readonly progressingEnrollmentId = signal<string | null>(null);
  readonly schedule = signal<StudentScheduleDto | null>(null);
  readonly weekSchedule = signal<StudentWeekScheduleDto | null>(null);
  readonly weekStart = signal(this.mondayOf(new Date()));
  readonly calendarDays = computed(() =>
    Array.from({ length: 7 }, (_, index) => {
      const date = this.formatLocalDate(this.addDays(this.weekStart(), index));
      return this.weekSchedule()?.days.find(day => day.date === date) ?? { date, workouts: [] };
    }),
  );
  readonly scheduledWorkouts = computed(() => this.schedule()?.workouts ?? []);
  readonly scheduleHeading = computed(() =>
    this.schedule()?.hasWorkoutToday ? 'Today' : 'Next workout',
  );
  readonly weekRange = computed(() => {
    const start = this.formatCalendarDate(this.formatLocalDate(this.weekStart()), false);
    const end = this.formatCalendarDate(this.formatLocalDate(this.addDays(this.weekStart(), 6)), true);
    return `${start} - ${end}`;
  });
  readonly isLoading = signal(false);
  readonly error = signal<string | null>(null);
  readonly isWeekLoading = signal(false);
  readonly weekError = signal<string | null>(null);
  readonly isLoggingOut = signal(false);
  readonly logoutError = signal<string | null>(null);
  readonly editingEnrollmentId = signal<string | null>(null);
  readonly editedTrainingDays = signal<number[]>([]);
  readonly requiredTrainingDayCount = signal(0);
  readonly isSavingTrainingDays = signal(false);
  readonly acceptingRecommendation = signal(false);
  readonly recommendationError = signal<string | null>(null);
  readonly trainingDaysError = signal<string | null>(null);
  readonly trainingDaysSaved = signal(false);
  readonly weekdays = [
    { value: 1, short: 'Mon', name: 'Monday' },
    { value: 2, short: 'Tue', name: 'Tuesday' },
    { value: 3, short: 'Wed', name: 'Wednesday' },
    { value: 4, short: 'Thu', name: 'Thursday' },
    { value: 5, short: 'Fri', name: 'Friday' },
    { value: 6, short: 'Sat', name: 'Saturday' },
    { value: 0, short: 'Sun', name: 'Sunday' },
  ];
  readonly canSaveTrainingDays = computed(() =>
    this.editingEnrollmentId() !== null &&
    this.editedTrainingDays().length === this.requiredTrainingDayCount() &&
    new Set(this.editedTrainingDays()).size === this.requiredTrainingDayCount() &&
    !this.isSavingTrainingDays(),
  );

  ngOnInit(): void {
    this.loadPlans();
  }

  loadPlans(): void {
    this.isLoading.set(true);
    this.error.set(null);

    this.onboardingClient.getOnboardingStatus()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: onboarding => {
          this.onboardingStatus.set(onboarding);
          if (onboarding.requiresOnboarding) {
            this.isLoading.set(false);
            void this.router.navigateByUrl('/student/onboarding');
            return;
          }
          this.loadSchedule();
        },
        error: error => {
          this.isLoading.set(false);
          const detail = this.errorService.extractMessage(error as HttpErrorResponse);
          this.error.set(`Unable to check onboarding. ${detail}`);
        },
      });
  }

  loadWeek(): void {
    this.isWeekLoading.set(true);
    this.weekError.set(null);
    const requestVersion = ++this.weekRequestVersion;
    this.studentClient.getMyWeekSchedule(
      this.formatLocalDate(this.weekStart()),
      this.formatLocalDate(this.addDays(this.weekStart(), 6)),
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: schedule => {
          if (requestVersion !== this.weekRequestVersion) return;
          this.weekSchedule.set(schedule);
          this.isWeekLoading.set(false);
        },
        error: error => {
          if (requestVersion !== this.weekRequestVersion) return;
          this.weekSchedule.set(null);
          this.isWeekLoading.set(false);
          const detail = this.errorService.extractMessage(error as HttpErrorResponse);
          this.weekError.set(`Unable to load this week. ${detail}`);
        },
      });
  }

  previousWeek(): void {
    this.weekStart.update(date => this.addDays(date, -7));
    this.loadWeek();
  }

  showToday(): void {
    this.weekStart.set(this.mondayOf(new Date()));
    this.loadWeek();
  }

  nextWeek(): void {
    this.weekStart.update(date => this.addDays(date, 7));
    this.loadWeek();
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

  async openCalendarWorkout(workout: ScheduledWorkoutDto): Promise<void> {
    if (workout.status) {
      await this.router.navigate(['/student/history'], {
        queryParams: { scheduledDate: workout.scheduledDate },
      });
      return;
    }
    await this.startWorkout(workout);
  }

  async showHistory(): Promise<void> {
    await this.router.navigateByUrl('/student/history');
  }

  async showProgress(): Promise<void> {
    await this.router.navigateByUrl('/student/progress');
  }

  async retakeQuestionnaire(): Promise<void> {
    await this.router.navigateByUrl('/student/onboarding?retake=true');
  }

  acceptPhaseRecommendation(): void {
    const submissionId = this.onboardingStatus()?.latestSubmission?.id;
    if (!submissionId || this.acceptingRecommendation()) return;
    this.acceptingRecommendation.set(true);
    this.recommendationError.set(null);
    this.onboardingClient.acceptPhaseRecommendation(submissionId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.acceptingRecommendation.set(false);
          this.loadPlans();
        },
        error: error => {
          this.acceptingRecommendation.set(false);
          this.recommendationError.set(
            this.errorService.extractMessage(error as HttpErrorResponse),
          );
        },
      });
  }

  canAdvanceProgression(): boolean {
    const progression = this.progression();
    return progression?.action === 'Advance' &&
      progression.selectedTrainingDays.length === progression.requiredTrainingDays;
  }

  advanceProgression(): void {
    const progression = this.progression();
    if (!progression || !this.canAdvanceProgression() || this.progressingEnrollmentId()) return;
    this.progressPlan(progression, 2);
  }

  retryProgression(): void {
    const progression = this.progression();
    if (progression?.isExpired && progression.action === 'Renew') {
      this.progressPlan(progression, 1);
    }
  }

  workoutStatus(status: string | null): string {
    return status ?? 'Upcoming';
  }

  isToday(date: string): boolean {
    return date === this.localDate();
  }

  trainingDays(plan: StudentPlanDto): string {
    const labels = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
    return plan.trainingDays.map(day => labels[day]).join(' · ');
  }

  beginTrainingDayEdit(plan: StudentPlanDto): void {
    this.editingEnrollmentId.set(plan.enrollmentId);
    this.editedTrainingDays.set([...plan.trainingDays]);
    this.requiredTrainingDayCount.set(plan.trainingDays.length);
    this.trainingDaysError.set(null);
    this.trainingDaysSaved.set(false);
  }

  cancelTrainingDayEdit(): void {
    if (this.isSavingTrainingDays()) return;
    this.editingEnrollmentId.set(null);
    this.trainingDaysError.set(null);
  }

  toggleTrainingDay(day: number, event: Event): void {
    const isSelected = (event.target as HTMLInputElement).checked;
    this.editedTrainingDays.update(days =>
      isSelected
        ? [...new Set([...days, day])]
        : days.filter(selectedDay => selectedDay !== day),
    );
    this.trainingDaysError.set(null);
    this.trainingDaysSaved.set(false);
  }

  saveTrainingDays(plan: StudentPlanDto): void {
    if (!this.canSaveTrainingDays()) return;

    this.isSavingTrainingDays.set(true);
    this.trainingDaysError.set(null);
    this.studentClient.updateMyTrainingDays(plan.enrollmentId, {
      selectedTrainingDays: [...this.editedTrainingDays()],
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.isSavingTrainingDays.set(false);
        this.editingEnrollmentId.set(null);
        this.trainingDaysSaved.set(true);
        this.loadPlans();
      },
      error: error => {
        this.isSavingTrainingDays.set(false);
        this.trainingDaysError.set(
          this.errorService.extractMessage(error as HttpErrorResponse),
        );
      },
    });
  }

  formatScheduleDate(value: string): string {
    const date = new Date(`${value}T12:00:00`);
    return new Intl.DateTimeFormat(undefined, {
      weekday: 'long',
      month: 'short',
      day: 'numeric',
    }).format(date);
  }

  formatDayName(value: string): string {
    return new Intl.DateTimeFormat(undefined, { weekday: 'short' }).format(
      new Date(`${value}T12:00:00`),
    );
  }

  formatDayNumber(value: string): string {
    return new Intl.DateTimeFormat(undefined, { day: 'numeric' }).format(
      new Date(`${value}T12:00:00`),
    );
  }

  formatCalendarDate(value: string, includeYear: boolean): string {
    return new Intl.DateTimeFormat(undefined, {
      month: 'short',
      day: 'numeric',
      ...(includeYear ? { year: 'numeric' } : {}),
    }).format(new Date(`${value}T12:00:00`));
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

  private loadSchedule(): void {
    forkJoin({
      plans: this.studentClient.getMyPlans(),
      schedule: this.studentClient.getMySchedule(this.localDate()),
      progression: this.studentClient.getMyPlanProgression(this.localDate()),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ plans, schedule, progression }) => {
          this.plans.set(plans);
          this.schedule.set(schedule);
          this.progression.set(progression[0] ?? null);
          this.isLoading.set(false);
          this.loadWeek();
          const expiredRenewal = progression.find(item =>
            item.isExpired &&
            item.action === 'Renew' &&
            !this.completedProgressions.has(`${item.enrollmentId}:1`),
          );
          if (expiredRenewal) this.progressPlan(expiredRenewal, 1);
        },
        error: error => {
          this.isLoading.set(false);
          const detail = this.errorService.extractMessage(error as HttpErrorResponse);
          this.error.set(`Unable to load your schedule. ${detail}`);
        },
      });
  }

  private progressPlan(progression: PlanProgressionDto, choice: number): void {
    this.progressingEnrollmentId.set(progression.enrollmentId);
    this.progressionError.set(null);
    const operationKey = `plan-progression:${progression.enrollmentId}:${choice}`;
    const operationId = globalThis.sessionStorage.getItem(operationKey) ?? globalThis.crypto.randomUUID();
    globalThis.sessionStorage.setItem(operationKey, operationId);

    this.studentClient.progressMyPlanEnrollment(progression.enrollmentId, {
      operationId,
      choice,
      selectedTrainingDays: [...progression.selectedTrainingDays],
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.completedProgressions.add(`${progression.enrollmentId}:${choice}`);
        globalThis.sessionStorage.removeItem(operationKey);
        this.progressingEnrollmentId.set(null);
        this.progression.set(null);
        this.loadPlans();
      },
      error: error => {
        this.progressingEnrollmentId.set(null);
        this.progressionError.set(
          this.errorService.extractMessage(error as HttpErrorResponse),
        );
      },
    });
  }

  private localDate(): string {
    return this.formatLocalDate(new Date());
  }

  private mondayOf(date: Date): Date {
    const monday = new Date(date.getFullYear(), date.getMonth(), date.getDate(), 12);
    const daysFromMonday = (monday.getDay() + 6) % 7;
    monday.setDate(monday.getDate() - daysFromMonday);
    return monday;
  }

  private addDays(date: Date, days: number): Date {
    const result = new Date(date);
    result.setDate(result.getDate() + days);
    return result;
  }

  private formatLocalDate(date: Date): string {
    return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
  }
}
