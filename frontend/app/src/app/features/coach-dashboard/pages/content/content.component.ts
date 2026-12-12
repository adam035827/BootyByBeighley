import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import {
  Coach_DashboardClient,
  CreateMovementCommand,
  CreateWorkoutPlanCommand,
  MovementItemDto,
  MovementsClient,
  WorkoutPlanItemDto,
  WorkoutPlansClient,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';

type ContentTab = 'plans' | 'movements';
type DifficultyOption = { label: string; value: number };

@Component({
  selector: 'app-content',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './content.component.html',
  styleUrl: './content.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContentComponent implements OnInit {
  private readonly dashboardClient = inject(Coach_DashboardClient);
  private readonly workoutPlansClient = inject(WorkoutPlansClient);
  private readonly movementsClient = inject(MovementsClient);
  private readonly errorService = inject(ErrorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly formBuilder = inject(FormBuilder);

  readonly activeTab = signal<ContentTab>('plans');
  readonly plans = signal<WorkoutPlanItemDto[]>([]);
  readonly movements = signal<MovementItemDto[]>([]);
  readonly isPlansLoading = signal(false);
  readonly isMovementsLoading = signal(false);
  readonly plansError = signal<string | null>(null);
  readonly movementsError = signal<string | null>(null);
  readonly isPlanFormOpen = signal(false);
  readonly isMovementFormOpen = signal(false);
  readonly isSubmittingPlan = signal(false);
  readonly isSubmittingMovement = signal(false);
  readonly publishingPlanId = signal<string | null>(null);
  readonly actionError = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  readonly difficulties: DifficultyOption[] = [
    { label: 'Beginner', value: 1 },
    { label: 'Intermediate', value: 2 },
    { label: 'Advanced', value: 3 },
  ];

  readonly planForm = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required]],
    difficulty: [1, [Validators.required]],
    description: ['', [Validators.required]],
    durationWeeks: [4, [Validators.required, Validators.min(1), Validators.max(52)]],
    trainingFrequencyDaysPerWeek: [3, [Validators.required, Validators.min(2), Validators.max(5)]],
  });

  readonly movementForm = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required]],
    description: ['', [Validators.required]],
    defaultSets: [3, [Validators.required, Validators.min(1), Validators.max(20)]],
    defaultReps: [10, [Validators.required, Validators.min(1), Validators.max(100)]],
    defaultRestSeconds: [60, [Validators.required, Validators.min(0), Validators.max(300)]],
  });

  private hasLoadedMovements = false;

  ngOnInit(): void {
    this.loadPlans();
  }

  selectTab(tab: ContentTab): void {
    this.activeTab.set(tab);
    this.closeForms();
    this.clearActionFeedback();

    if (tab === 'movements' && !this.hasLoadedMovements) {
      this.loadMovements();
    }
  }

  togglePlanForm(): void {
    this.isPlanFormOpen.update(isOpen => !isOpen);
    this.isMovementFormOpen.set(false);
    this.clearActionFeedback();
  }

  toggleMovementForm(): void {
    this.isMovementFormOpen.update(isOpen => !isOpen);
    this.isPlanFormOpen.set(false);
    this.clearActionFeedback();
  }

  createPlan(): void {
    if (this.planForm.invalid || this.isSubmittingPlan()) {
      this.planForm.markAllAsTouched();
      return;
    }

    this.isSubmittingPlan.set(true);
    this.clearActionFeedback();
    const command: CreateWorkoutPlanCommand = this.planForm.getRawValue();

    this.workoutPlansClient.createWorkoutPlan(command)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isSubmittingPlan.set(false);
          this.resetPlanForm();
          this.successMessage.set('Plan created as a draft.');
          this.loadPlans();
        },
        error: error => {
          this.isSubmittingPlan.set(false);
          this.actionError.set(this.extractActionError(error, 'Could not create plan.'));
        },
      });
  }

  createMovement(): void {
    if (this.movementForm.invalid || this.isSubmittingMovement()) {
      this.movementForm.markAllAsTouched();
      return;
    }

    this.isSubmittingMovement.set(true);
    this.clearActionFeedback();
    const command: CreateMovementCommand = this.movementForm.getRawValue();

    this.movementsClient.createMovement(command)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isSubmittingMovement.set(false);
          this.resetMovementForm();
          this.successMessage.set('Movement added to your library.');
          this.loadMovements();
        },
        error: error => {
          this.isSubmittingMovement.set(false);
          this.actionError.set(this.extractActionError(error, 'Could not create movement.'));
        },
      });
  }

  publishPlan(plan: WorkoutPlanItemDto): void {
    if (plan.isPublished || plan.workoutCount === 0 || this.publishingPlanId()) return;

    this.publishingPlanId.set(plan.id);
    this.clearActionFeedback();

    this.workoutPlansClient.publishWorkoutPlan(plan.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.publishingPlanId.set(null);
          this.successMessage.set(`${plan.name} published.`);
          this.loadPlans();
        },
        error: error => {
          this.publishingPlanId.set(null);
          this.actionError.set(this.extractActionError(error, `Could not publish ${plan.name}.`));
        },
      });
  }

  cancelPlanForm(): void {
    this.resetPlanForm();
    this.clearActionFeedback();
  }

  cancelMovementForm(): void {
    this.resetMovementForm();
    this.clearActionFeedback();
  }

  movementMediaLabel(movement: MovementItemDto): string {
    if (movement.videoUrl && movement.videoCaption) return 'Video + captions';
    if (movement.videoUrl) return 'Video';
    if (movement.videoCaption) return 'Captions';
    return 'No media';
  }

  retryPlans(): void {
    this.loadPlans();
  }

  retryMovements(): void {
    this.loadMovements();
  }

  private loadPlans(): void {
    this.isPlansLoading.set(true);
    this.plansError.set(null);

    this.dashboardClient.getCoachWorkoutPlans()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: plans => {
          this.plans.set(plans);
          this.isPlansLoading.set(false);
        },
        error: error => {
          this.plansError.set(`Could not load plans: ${this.extractMessage(error)}`);
          this.isPlansLoading.set(false);
        },
      });
  }

  private loadMovements(): void {
    this.isMovementsLoading.set(true);
    this.movementsError.set(null);

    this.dashboardClient.getMovements()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: movements => {
          this.movements.set(movements);
          this.hasLoadedMovements = true;
          this.isMovementsLoading.set(false);
        },
        error: error => {
          this.movementsError.set(`Could not load movements: ${this.extractMessage(error)}`);
          this.isMovementsLoading.set(false);
        },
      });
  }

  private resetPlanForm(): void {
    this.planForm.reset({
      name: '',
      difficulty: 1,
      description: '',
      durationWeeks: 4,
      trainingFrequencyDaysPerWeek: 3,
    });
    this.isPlanFormOpen.set(false);
  }

  private resetMovementForm(): void {
    this.movementForm.reset({
      name: '',
      description: '',
      defaultSets: 3,
      defaultReps: 10,
      defaultRestSeconds: 60,
    });
    this.isMovementFormOpen.set(false);
  }

  private closeForms(): void {
    this.isPlanFormOpen.set(false);
    this.isMovementFormOpen.set(false);
  }

  private clearActionFeedback(): void {
    this.actionError.set(null);
    this.successMessage.set(null);
  }

  private extractActionError(error: unknown, fallback: string): string {
    return `${fallback} ${this.extractMessage(error)}`;
  }

  private extractMessage(error: unknown): string {
    if (this.isProblemResult(error)) {
      if (typeof error.result.detail === 'string') return error.result.detail;
      if (typeof error.result.title === 'string') return error.result.title;
    }

    return this.errorService.extractMessage(error as HttpErrorResponse);
  }

  private isProblemResult(error: unknown): error is { result: { detail?: unknown; title?: unknown } } {
    if (typeof error !== 'object' || error === null || !('result' in error)) return false;
    return typeof error.result === 'object' && error.result !== null;
  }
}
