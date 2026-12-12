import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, OnInit, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import {
  AddMovementRequest,
  AddWorkoutRequest,
  Coach_DashboardClient,
  MovementItemDto,
  WorkoutMovementSummaryDto,
  WorkoutPlanDetailDto,
  WorkoutPlansClient,
  WorkoutSummaryDto,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';

@Component({
  selector: 'app-plan-editor',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './plan-editor.component.html',
  styleUrl: './plan-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanEditorComponent implements OnInit {
  private readonly plansClient = inject(WorkoutPlansClient);
  private readonly dashboardClient = inject(Coach_DashboardClient);
  private readonly errorService = inject(ErrorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly formBuilder = inject(FormBuilder);

  readonly planId = input.required<string>();
  readonly plan = signal<WorkoutPlanDetailDto | null>(null);
  readonly movements = signal<MovementItemDto[]>([]);
  readonly isLoading = signal(false);
  readonly loadError = signal<string | null>(null);
  readonly actionError = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);
  readonly isWorkoutFormOpen = signal(false);
  readonly activeMovementWorkoutId = signal<string | null>(null);
  readonly pendingAction = signal<string | null>(null);
  readonly isReadOnly = computed(() => this.plan()?.isPublished ?? true);
  readonly isBusy = computed(() => this.pendingAction() !== null);

  readonly workoutForm = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required]],
    description: [''],
    estimatedDurationMinutes: [45, [Validators.required, Validators.min(1), Validators.max(600)]],
  });

  readonly movementForm = this.formBuilder.group({
    movementId: ['', [Validators.required]],
    prescribedSets: [3, [Validators.required, Validators.min(1), Validators.max(20)]],
    prescribedReps: [10, [Validators.required, Validators.min(1), Validators.max(100)]],
    prescribedRestSeconds: [60, [Validators.required, Validators.min(0), Validators.max(300)]],
  });

  ngOnInit(): void {
    this.loadEditor();
  }

  retry(): void {
    this.loadEditor();
  }

  toggleWorkoutForm(): void {
    this.isWorkoutFormOpen.update(isOpen => !isOpen);
    this.activeMovementWorkoutId.set(null);
    this.clearFeedback();
  }

  cancelWorkoutForm(): void {
    this.workoutForm.reset({ name: '', description: '', estimatedDurationMinutes: 45 });
    this.isWorkoutFormOpen.set(false);
  }

  addWorkout(): void {
    if (this.isReadOnly() || this.isBusy() || this.workoutForm.invalid) {
      this.workoutForm.markAllAsTouched();
      return;
    }

    const command: AddWorkoutRequest = this.workoutForm.getRawValue();
    this.runAction('add-workout', this.plansClient.addWorkoutToPlan(this.planId(), command), workout => {
      this.plan.update(current => current ? {
        ...current,
        workouts: [...current.workouts, this.toWorkoutSummary(workout)],
      } : current);
      this.cancelWorkoutForm();
      this.successMessage.set(`${workout.name} added to the plan.`);
    }, 'Could not add workout.');
  }

  toggleMovementForm(workoutId: string): void {
    this.activeMovementWorkoutId.set(this.activeMovementWorkoutId() === workoutId ? null : workoutId);
    this.isWorkoutFormOpen.set(false);
    this.resetMovementForm();
    this.clearFeedback();
  }

  useMovementDefaults(): void {
    const movement = this.movements().find(item => item.id === this.movementForm.controls.movementId.value);
    if (!movement) return;

    this.movementForm.patchValue({
      prescribedSets: movement.defaultSets,
      prescribedReps: movement.defaultReps,
      prescribedRestSeconds: movement.defaultRestSeconds,
    });
  }

  addMovement(workoutId: string): void {
    if (this.isReadOnly() || this.isBusy() || this.movementForm.invalid) {
      this.movementForm.markAllAsTouched();
      return;
    }

    const value = this.movementForm.getRawValue();
    const command: AddMovementRequest = {
      movementId: value.movementId ?? '',
      prescribedSets: value.prescribedSets ?? 3,
      prescribedReps: value.prescribedReps ?? 10,
      prescribedRestSeconds: value.prescribedRestSeconds,
    };

    this.runAction(`add-movement-${workoutId}`, this.plansClient.addMovementToWorkout(this.planId(), workoutId, command), movement => {
      this.plan.update(current => this.updateWorkout(current, workoutId, workout => ({
        ...workout,
        movements: [...workout.movements, this.toMovementSummary(movement)],
      })));
      this.activeMovementWorkoutId.set(null);
      this.resetMovementForm();
      this.successMessage.set(`${movement.movementName} added to the workout.`);
    }, 'Could not add movement.');
  }

  moveWorkout(workoutId: string, direction: -1 | 1): void {
    if (this.isReadOnly() || this.isBusy()) return;

    this.runAction(`reorder-workout-${workoutId}`, this.plansClient.reorderWorkout(this.planId(), workoutId, { direction }), () => {
      this.plan.update(current => current ? { ...current, workouts: this.moveItem(current.workouts, workoutId, direction) } : current);
      this.successMessage.set('Workout order updated.');
    }, 'Could not reorder workout.');
  }

  moveMovement(workoutId: string, movementId: string, direction: -1 | 1): void {
    if (this.isReadOnly() || this.isBusy()) return;

    this.runAction(`reorder-movement-${movementId}`, this.plansClient.reorderWorkoutMovement(this.planId(), workoutId, movementId, { direction }), () => {
      this.plan.update(current => this.updateWorkout(current, workoutId, workout => ({
        ...workout,
        movements: this.moveItem(workout.movements, movementId, direction),
      })));
      this.successMessage.set('Movement order updated.');
    }, 'Could not reorder movement.');
  }

  private loadEditor(): void {
    this.isLoading.set(true);
    this.loadError.set(null);
    this.clearFeedback();

    forkJoin({
      plan: this.plansClient.getWorkoutPlan(this.planId()),
      movements: this.dashboardClient.getMovements(),
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => {
        const workouts = [...result.plan.workouts]
          .sort((a, b) => a.order - b.order)
          .map(workout => ({
            ...workout,
            movements: [...workout.movements].sort((a, b) => a.order - b.order),
          }));
        this.plan.set({ ...result.plan, workouts });
        this.movements.set(result.movements);
        this.isLoading.set(false);
      },
      error: error => {
        this.loadError.set(`Could not load plan: ${this.extractMessage(error)}`);
        this.isLoading.set(false);
      },
    });
  }

  private runAction<T>(action: string, request: import('rxjs').Observable<T>, onSuccess: (result: T) => void, fallback: string): void {
    this.pendingAction.set(action);
    this.clearFeedback();
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => {
        this.pendingAction.set(null);
        onSuccess(result);
      },
      error: error => {
        this.pendingAction.set(null);
        this.actionError.set(`${fallback} ${this.extractMessage(error)}`);
      },
    });
  }

  private updateWorkout(current: WorkoutPlanDetailDto | null, workoutId: string, update: (workout: WorkoutSummaryDto) => WorkoutSummaryDto): WorkoutPlanDetailDto | null {
    if (!current) return current;
    return { ...current, workouts: current.workouts.map(workout => workout.id === workoutId ? update(workout) : workout) };
  }

  private moveItem<T extends { id: string; order: number }>(items: T[], id: string, direction: -1 | 1): T[] {
    const ordered = [...items].sort((a, b) => a.order - b.order);
    const index = ordered.findIndex(item => item.id === id);
    const target = index + direction;
    if (index < 0 || target < 0 || target >= ordered.length) return ordered;

    [ordered[index], ordered[target]] = [ordered[target], ordered[index]];
    return ordered.map((item, itemIndex) => ({ ...item, order: itemIndex }));
  }

  private toWorkoutSummary(workout: { id: string; name: string; description: string | null; estimatedDurationMinutes: number; order: number }): WorkoutSummaryDto {
    return { ...workout, movements: [] };
  }

  private toMovementSummary(movement: WorkoutMovementSummaryDto): WorkoutMovementSummaryDto {
    return { ...movement };
  }

  private resetMovementForm(): void {
    this.movementForm.reset({
      movementId: '',
      prescribedSets: 3,
      prescribedReps: 10,
      prescribedRestSeconds: 60,
    });
  }

  private clearFeedback(): void {
    this.actionError.set(null);
    this.successMessage.set(null);
  }

  private extractMessage(error: unknown): string {
    if (typeof error === 'object' && error !== null && 'result' in error) {
      const result = (error as { result?: { detail?: unknown; title?: unknown } }).result;
      if (typeof result?.detail === 'string') return result.detail;
      if (typeof result?.title === 'string') return result.title;
    }
    return this.errorService.extractMessage(error as HttpErrorResponse);
  }
}
