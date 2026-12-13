import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationStart, Router } from '@angular/router';
import { filter, firstValueFrom, Subscription } from 'rxjs';
import {
  CompleteWorkoutRequest,
  MarkWorkoutMissedRequest,
  StudentClient,
  WorkoutExecutionDto,
  WorkoutExecutionMovementDto,
  WorkoutLogEntryDto,
} from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';

type EditableSet = {
  workoutMovementId: string;
  setNumber: number;
  repsCompleted: number;
  weightUsed: number | null;
  durationSeconds: number | null;
};

type SaveOutcome = 'completed' | 'missed';
type SetMetric = 'repsCompleted' | 'weightUsed' | 'durationSeconds';
type WorkoutDraft = { sets: EditableSet[]; notes: string };

@Component({
  selector: 'app-workout-execution',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './workout-execution.component.html',
  styleUrl: './workout-execution.component.scss',
})
export class WorkoutExecutionComponent {
  private readonly destroyRef = inject(DestroyRef);
  private readonly errorService = inject(ErrorService);
  private readonly router = inject(Router);
  private readonly studentClient = inject(StudentClient);
  private loadSubscription: Subscription | null = null;

  readonly planEnrollmentId = input<string | undefined>(undefined);
  readonly workoutId = input<string | undefined>(undefined);
  readonly scheduledDate = input<string | undefined>(undefined);
  readonly workout = signal<WorkoutExecutionDto | null>(null);
  readonly sets = signal<EditableSet[]>([]);
  readonly notes = signal('');
  readonly isLoading = signal(false);
  readonly loadError = signal<string | null>(null);
  readonly isSaving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly savedLog = signal<WorkoutLogEntryDto | null>(null);
  readonly outcome = signal<SaveOutcome | null>(null);
  readonly isMissedOpen = signal(false);
  readonly missedReason = signal('');
  readonly missedNotes = signal('');
  readonly isFeedbackOpen = signal(false);
  readonly feedbackRating = signal<number>(0);
  readonly feedbackComment = signal('');
  readonly isFeedbackSaving = signal(false);
  readonly feedbackError = signal<string | null>(null);
  readonly feedbackSubmitted = signal(false);
  readonly orderedMovements = computed(() =>
    [...(this.workout()?.movements ?? [])].sort((left, right) => left.order - right.order),
  );
  readonly setValidationError = computed(() => this.firstSetValidationError());
  readonly canComplete = computed(
    () =>
      this.orderedMovements().length > 0 &&
      this.orderedMovements().every(movement => {
        const count = this.setsFor(movement).length;
        return count >= 1 && count <= 20;
      }) &&
      this.setValidationError() === null,
  );
  readonly newPersonalRecords = computed(() =>
    (this.savedLog()?.newPRs ?? []).map(record => ({
      ...record,
      movementName:
        this.workout()?.movements.find(movement => movement.movementId === record.movementId)
          ?.name ?? 'Movement',
    })),
  );

  constructor() {
    effect(() => {
      this.planEnrollmentId();
      this.workoutId();
      this.scheduledDate();
      untracked(() => {
        this.resetRouteState();
        this.loadWorkout();
      });
    });

    this.router.events
      .pipe(
        filter((event): event is NavigationStart => event instanceof NavigationStart),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        if (this.savedLog() && this.outcome()) this.clearOperationIdForRoute();
      });
  }

  loadWorkout(): void {
    const planEnrollmentId = this.planEnrollmentId();
    const workoutId = this.workoutId();
    if (!planEnrollmentId || !workoutId) {
      this.loadError.set('This workout link is incomplete.');
      return;
    }

    this.loadSubscription?.unsubscribe();
    this.isLoading.set(true);
    this.loadError.set(null);
    this.loadSubscription = this.studentClient
      .getWorkoutExecution(planEnrollmentId, workoutId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: workout => {
          if (
            this.planEnrollmentId() !== planEnrollmentId ||
            this.workoutId() !== workoutId
          ) {
            return;
          }
          this.workout.set(workout);
          const initialSets = this.buildInitialSets(workout);
          const draft = this.readDraft();
          this.sets.set(draft?.sets ?? initialSets);
          this.notes.set(draft?.notes ?? '');
          this.persistDraft();
          this.isLoading.set(false);
        },
        error: error => {
          if (
            this.planEnrollmentId() !== planEnrollmentId ||
            this.workoutId() !== workoutId
          ) {
            return;
          }
          this.isLoading.set(false);
          this.loadError.set(`Unable to load this workout. ${this.messageFor(error)}`);
        },
      });
  }

  setsFor(movement: WorkoutExecutionMovementDto): EditableSet[] {
    return this.sets()
      .filter(set => set.workoutMovementId === movement.workoutMovementId)
      .sort((left, right) => left.setNumber - right.setNumber);
  }

  addSet(movement: WorkoutExecutionMovementDto): void {
    const movementSets = this.setsFor(movement);
    if (this.isSaving() || movementSets.length >= 20) return;

    const setNumber = movementSets.length + 1;
    const previous = movement.previousSets.find(set => set.setNumber === setNumber);
    this.sets.update(sets => [
      ...sets,
      {
        workoutMovementId: movement.workoutMovementId,
        setNumber,
        repsCompleted: previous?.repsCompleted ?? movement.prescribedReps,
        weightUsed: previous?.weightUsed ?? null,
        durationSeconds: previous?.durationSeconds ?? null,
      },
    ]);
    this.persistDraft();
  }

  removeSet(movement: WorkoutExecutionMovementDto, setNumber: number): void {
    if (this.isSaving() || this.setsFor(movement).length <= 1) return;

    let nextSetNumber = 1;
    this.sets.update(sets =>
      sets.flatMap(set => {
        if (set.workoutMovementId !== movement.workoutMovementId) return [set];
        if (set.setNumber === setNumber) return [];
        return [{ ...set, setNumber: nextSetNumber++ }];
      }),
    );
    this.persistDraft();
  }

  canAddSet(movement: WorkoutExecutionMovementDto): boolean {
    return this.setsFor(movement).length < 20;
  }

  canRemoveSet(movement: WorkoutExecutionMovementDto): boolean {
    return this.setsFor(movement).length > 1;
  }

  updateSet(
    workoutMovementId: string,
    setNumber: number,
    metric: SetMetric,
    event: Event,
  ): void {
    const rawValue = (event.target as HTMLInputElement).value;
    const value = rawValue === '' ? null : Number(rawValue);

    this.sets.update(sets =>
      sets.map(set => {
        if (set.workoutMovementId !== workoutMovementId || set.setNumber !== setNumber) return set;
        return {
          ...set,
          [metric]: metric === 'repsCompleted' ? (value ?? Number.NaN) : value,
        };
      }),
    );
    this.persistDraft();
  }

  updateNotes(event: Event): void {
    this.notes.set((event.target as HTMLTextAreaElement).value);
    this.persistDraft();
  }

  updateMissedReason(event: Event): void {
    this.missedReason.set((event.target as HTMLTextAreaElement).value);
  }

  updateMissedNotes(event: Event): void {
    this.missedNotes.set((event.target as HTMLTextAreaElement).value);
  }

  updateFeedbackRating(event: Event): void {
    this.feedbackRating.set(Number((event.target as HTMLSelectElement).value));
  }

  updateFeedbackComment(event: Event): void {
    this.feedbackComment.set((event.target as HTMLTextAreaElement).value);
  }

  showMissedForm(): void {
    this.saveError.set(null);
    this.isMissedOpen.set(true);
  }

  hideMissedForm(): void {
    this.saveError.set(null);
    this.isMissedOpen.set(false);
  }

  toggleFeedback(): void {
    this.isFeedbackOpen.update(isOpen => !isOpen);
  }

  async completeWorkout(): Promise<void> {
    if (this.isSaving() || !this.canComplete()) return;
    const planEnrollmentId = this.planEnrollmentId();
    const workoutId = this.workoutId();
    if (!planEnrollmentId || !workoutId) return;

    const routeKey = this.routeKey(planEnrollmentId, workoutId);
    this.isSaving.set(true);
    this.saveError.set(null);
    const request: CompleteWorkoutRequest = {
      loggedSets: this.sets(),
      notes: this.notes().trim() || null,
      completedAt: new Date().toISOString(),
      operationId: this.operationIdForRoute(),
      scheduledDate: this.resolvedScheduledDate(),
    };
    let savedCurrentRoute = false;

    try {
      const log = await firstValueFrom(
        this.studentClient.completeWorkout(planEnrollmentId, workoutId, request),
      );
      if (this.currentRouteKey() !== routeKey) return;
      this.savedLog.set(log);
      this.outcome.set('completed');
      this.clearDraftForRoute();
      savedCurrentRoute = true;
    } catch (error) {
      if (this.currentRouteKey() === routeKey) {
        this.saveError.set(`Your workout was not saved. ${this.messageFor(error)}`);
      }
    } finally {
      if (this.currentRouteKey() === routeKey) this.isSaving.set(false);
    }

    if (savedCurrentRoute && this.feedbackRating() > 0) await this.submitFeedback();
  }

  async submitFeedback(): Promise<void> {
    const log = this.savedLog();
    const rating = this.feedbackRating();
    const routeKey = this.currentRouteKey();
    if (!log || !routeKey || rating < 1 || this.isFeedbackSaving() || this.feedbackSubmitted()) {
      return;
    }

    this.isFeedbackSaving.set(true);
    this.feedbackError.set(null);
    try {
      await firstValueFrom(
        this.studentClient.submitWorkoutFeedback(log.id, {
          difficultyRating: rating,
          comment: this.feedbackComment().trim() || null,
        }),
      );
      if (this.currentRouteKey() === routeKey && this.savedLog()?.id === log.id) {
        this.feedbackSubmitted.set(true);
      }
    } catch (error) {
      if (this.currentRouteKey() === routeKey && this.savedLog()?.id === log.id) {
        this.feedbackError.set(`Workout saved, but feedback was not. ${this.messageFor(error)}`);
      }
    } finally {
      if (this.currentRouteKey() === routeKey) this.isFeedbackSaving.set(false);
    }
  }

  async markWorkoutMissed(): Promise<void> {
    if (this.isSaving()) return;
    const planEnrollmentId = this.planEnrollmentId();
    const workoutId = this.workoutId();
    if (!planEnrollmentId || !workoutId) return;

    const routeKey = this.routeKey(planEnrollmentId, workoutId);
    this.isSaving.set(true);
    this.saveError.set(null);
    const request: MarkWorkoutMissedRequest = {
      reason: this.missedReason().trim() || null,
      notes: this.missedNotes().trim() || null,
      operationId: this.operationIdForRoute(),
      scheduledDate: this.resolvedScheduledDate(),
    };

    try {
      const log = await firstValueFrom(
        this.studentClient.markWorkoutMissed(planEnrollmentId, workoutId, request),
      );
      if (this.currentRouteKey() !== routeKey) return;
      this.savedLog.set(log);
      this.outcome.set('missed');
      this.isMissedOpen.set(false);
      this.clearDraftForRoute();
    } catch (error) {
      if (this.currentRouteKey() === routeKey) {
        this.saveError.set(`The missed workout was not saved. ${this.messageFor(error)}`);
      }
    } finally {
      if (this.currentRouteKey() === routeKey) this.isSaving.set(false);
    }
  }

  async returnHome(): Promise<void> {
    if (this.savedLog() && this.outcome()) this.clearOperationIdForRoute();
    await this.router.navigateByUrl('/student');
  }

  async showProgress(): Promise<void> {
    if (this.savedLog() && this.outcome()) this.clearOperationIdForRoute();
    await this.router.navigateByUrl('/student/progress');
  }

  private currentRouteKey(): string | null {
    const planEnrollmentId = this.planEnrollmentId();
    const workoutId = this.workoutId();
    return planEnrollmentId && workoutId
      ? this.routeKey(planEnrollmentId, workoutId)
      : null;
  }

  private routeKey(planEnrollmentId: string, workoutId: string): string {
    return `${planEnrollmentId}:${workoutId}:${this.resolvedScheduledDate()}`;
  }

  private resolvedScheduledDate(): string {
    if (this.scheduledDate()) return this.scheduledDate()!;
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  }

  private operationIdForRoute(): string {
    const planEnrollmentId = this.planEnrollmentId();
    const workoutId = this.workoutId();
    if (!planEnrollmentId || !workoutId) return globalThis.crypto.randomUUID();

    const storageKey = `workout-operation:${this.routeKey(planEnrollmentId, workoutId)}`;
    const existingOperationId = globalThis.sessionStorage.getItem(storageKey);
    if (existingOperationId) return existingOperationId;

    const operationId = globalThis.crypto.randomUUID();
    globalThis.sessionStorage.setItem(storageKey, operationId);
    return operationId;
  }

  private clearOperationIdForRoute(): void {
    const planEnrollmentId = this.planEnrollmentId();
    const workoutId = this.workoutId();
    if (!planEnrollmentId || !workoutId) return;
    globalThis.sessionStorage.removeItem(
      `workout-operation:${this.routeKey(planEnrollmentId, workoutId)}`,
    );
  }

  private persistDraft(): void {
    const key = this.draftStorageKey();
    if (!key || !this.workout()) return;
    const draft: WorkoutDraft = { sets: this.sets(), notes: this.notes() };
    globalThis.sessionStorage.setItem(key, JSON.stringify(draft));
  }

  private readDraft(): WorkoutDraft | null {
    const key = this.draftStorageKey();
    if (!key) return null;
    const raw = globalThis.sessionStorage.getItem(key);
    if (!raw) return null;

    try {
      const draft = JSON.parse(raw) as WorkoutDraft;
      return Array.isArray(draft.sets) && typeof draft.notes === 'string' ? draft : null;
    } catch {
      return null;
    }
  }

  private draftStorageKey(): string | null {
    const routeKey = this.currentRouteKey();
    return routeKey ? `workout-draft:${routeKey}` : null;
  }

  private clearDraftForRoute(): void {
    const key = this.draftStorageKey();
    if (key) globalThis.sessionStorage.removeItem(key);
  }

  private resetRouteState(): void {
    this.loadSubscription?.unsubscribe();
    this.loadSubscription = null;
    this.workout.set(null);
    this.sets.set([]);
    this.notes.set('');
    this.isLoading.set(false);
    this.loadError.set(null);
    this.isSaving.set(false);
    this.saveError.set(null);
    this.savedLog.set(null);
    this.outcome.set(null);
    this.isMissedOpen.set(false);
    this.missedReason.set('');
    this.missedNotes.set('');
    this.isFeedbackOpen.set(false);
    this.feedbackRating.set(0);
    this.feedbackComment.set('');
    this.isFeedbackSaving.set(false);
    this.feedbackError.set(null);
    this.feedbackSubmitted.set(false);
  }

  private firstSetValidationError(): string | null {
    for (const set of this.sets()) {
      if (
        !Number.isFinite(set.repsCompleted) ||
        !Number.isInteger(set.repsCompleted) ||
        set.repsCompleted < 0 ||
        set.repsCompleted > 1000
      ) {
        return 'Enter whole-number reps from 0 to 1,000 for every set.';
      }
      if (
        set.weightUsed !== null &&
        (!Number.isFinite(set.weightUsed) || set.weightUsed < 0 || set.weightUsed > 500)
      ) {
        return 'Enter a weight from 0 to 500 kg for every set, or leave it blank.';
      }
      if (
        set.durationSeconds !== null &&
        (!Number.isFinite(set.durationSeconds) ||
          !Number.isInteger(set.durationSeconds) ||
          set.durationSeconds < 0 ||
          set.durationSeconds > 3600)
      ) {
        return 'Enter whole-number seconds from 0 to 3,600 for every set, or leave it blank.';
      }
    }
    return null;
  }

  private buildInitialSets(workout: WorkoutExecutionDto): EditableSet[] {
    return [...workout.movements]
      .sort((left, right) => left.order - right.order)
      .flatMap(movement =>
        Array.from(
          { length: Math.min(20, Math.max(1, movement.prescribedSets)) },
          (_, index) => {
            const setNumber = index + 1;
          const previous = movement.previousSets.find(set => set.setNumber === setNumber);
          return {
            workoutMovementId: movement.workoutMovementId,
            setNumber,
            repsCompleted: previous?.repsCompleted ?? movement.prescribedReps,
            weightUsed: previous?.weightUsed ?? null,
              durationSeconds: previous?.durationSeconds ?? null,
            };
          },
        ),
      );
  }

  private messageFor(error: unknown): string {
    return this.errorService.extractMessage(error as HttpErrorResponse);
  }
}
