import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import {
  Coach_DashboardClient,
  CreateMovementCommand,
  CreateWorkoutPlanCommand,
  MatchingRuleDto,
  MovementItemDto,
  OnboardingReviewDto,
  MovementsClient,
  OnboardingClient,
  QuestionnaireDto,
  WorkoutPlanItemDto,
  WorkoutPlansClient,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';

type ContentTab = 'plans' | 'movements' | 'matching-rules';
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
  private readonly onboardingClient = inject(OnboardingClient);
  private readonly errorService = inject(ErrorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly formBuilder = inject(FormBuilder);

  readonly activeTab = signal<ContentTab>('plans');
  readonly plans = signal<WorkoutPlanItemDto[]>([]);
  readonly movements = signal<MovementItemDto[]>([]);
  readonly matchingRules = signal<MatchingRuleDto[]>([]);
  readonly onboardingReviews = signal<OnboardingReviewDto[]>([]);
  readonly questionnaire = signal<QuestionnaireDto[]>([]);
  readonly isPlansLoading = signal(false);
  readonly isMovementsLoading = signal(false);
  readonly isRulesLoading = signal(false);
  readonly plansError = signal<string | null>(null);
  readonly movementsError = signal<string | null>(null);
  readonly rulesError = signal<string | null>(null);
  readonly isPlanFormOpen = signal(false);
  readonly isMovementFormOpen = signal(false);
  readonly isRuleFormOpen = signal(false);
  readonly isSubmittingPlan = signal(false);
  readonly isSubmittingMovement = signal(false);
  readonly isSubmittingRule = signal(false);
  readonly editingRuleId = signal<string | null>(null);
  readonly ruleConditions = signal<Record<string, string>>({});
  readonly ruleTargetPlanId = signal('');
  readonly deactivatingRuleId = signal<string | null>(null);
  readonly assigningReviewId = signal<string | null>(null);
  readonly reviewPlanSelections = signal<Record<string, string>>({});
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

  readonly ruleForm = this.formBuilder.nonNullable.group({
    priority: [10, [Validators.required, Validators.min(0)]],
    targetWorkoutPlanId: ['', [Validators.required]],
  });

  private hasLoadedMovements = false;
  private hasLoadedRules = false;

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
    if (tab === 'matching-rules' && !this.hasLoadedRules) {
      this.loadMatchingRules();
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

  openRuleForm(rule?: MatchingRuleDto): void {
    this.isRuleFormOpen.set(true);
    this.editingRuleId.set(rule?.id ?? null);
    this.ruleConditions.set(rule ? { ...rule.conditions } : {});
    this.ruleTargetPlanId.set(rule?.targetWorkoutPlanId ?? '');
    this.ruleForm.reset({
      priority: rule?.priority ?? 10,
      targetWorkoutPlanId: rule?.targetWorkoutPlanId ?? '',
    });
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

  saveRule(): void {
    if (!this.canSaveRule()) {
      this.ruleForm.markAllAsTouched();
      return;
    }

    this.isSubmittingRule.set(true);
    this.clearActionFeedback();
    const request = {
      priority: this.ruleForm.controls.priority.value,
      targetWorkoutPlanId: this.ruleTargetPlanId(),
      conditions: Object.fromEntries(
        Object.entries(this.ruleConditions()).filter(([, value]) => value !== ''),
      ),
    };
    const ruleId = this.editingRuleId();
    const operation = ruleId
      ? this.onboardingClient.updateMatchingRule(ruleId, request)
      : this.onboardingClient.createMatchingRule(request);

    operation.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.isSubmittingRule.set(false);
        this.resetRuleForm();
        this.successMessage.set(ruleId ? 'Matching rule updated.' : 'Matching rule created.');
        this.loadMatchingRules();
      },
      error: error => {
        this.isSubmittingRule.set(false);
        this.actionError.set(this.extractActionError(error, 'Could not save matching rule.'));
      },
    });
  }

  deactivateRule(rule: MatchingRuleDto): void {
    if (!rule.isActive || this.deactivatingRuleId()) return;
    this.deactivatingRuleId.set(rule.id);
    this.clearActionFeedback();
    this.onboardingClient.deactivateMatchingRule(rule.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.deactivatingRuleId.set(null);
          this.successMessage.set('Matching rule deactivated.');
          this.loadMatchingRules();
        },
        error: error => {
          this.deactivatingRuleId.set(null);
          this.actionError.set(this.extractActionError(error, 'Could not deactivate matching rule.'));
        },
      });
  }

  setRuleCondition(key: string, event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.ruleConditions.update(conditions => {
      const next = { ...conditions };
      if (value) next[key] = value;
      else delete next[key];
      return next;
    });
    this.clearActionFeedback();
  }

  setRuleTarget(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.ruleTargetPlanId.set(value);
    this.clearActionFeedback();
  }

  setReviewPlan(submissionId: string, event: Event): void {
    const planId = (event.target as HTMLSelectElement).value;
    this.reviewPlanSelections.update(selections => ({ ...selections, [submissionId]: planId }));
    this.clearActionFeedback();
  }

  reviewPlanId(submission: OnboardingReviewDto): string {
    return this.reviewPlanSelections()[submission.id] ?? submission.recommendedPlanId ?? '';
  }

  reviewActionLabel(submission: OnboardingReviewDto): string {
    if (this.assigningReviewId() === submission.id) {
      return submission.status === 'PhaseCoachApproval' ? 'Approving...' : 'Assigning...';
    }
    return submission.status === 'PhaseCoachApproval' ? 'Approve recommendation' : 'Assign plan';
  }

  assignReview(submission: OnboardingReviewDto): void {
    const targetWorkoutPlanId = this.reviewPlanId(submission);
    if (!targetWorkoutPlanId || this.assigningReviewId()) return;

    this.assigningReviewId.set(submission.id);
    this.clearActionFeedback();
    this.onboardingClient.assignOnboardingReview(submission.id, {
      targetWorkoutPlanId,
      startDate: this.todayString(),
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.onboardingReviews.update(reviews => reviews.filter(review => review.id !== submission.id));
        this.assigningReviewId.set(null);
        this.successMessage.set(submission.status === 'PhaseCoachApproval'
          ? `${this.planName(targetWorkoutPlanId)} is waiting for ${submission.studentName}'s approval.`
          : `${this.planName(targetWorkoutPlanId)} assigned to ${submission.studentName}.`);
      },
      error: error => {
        this.assigningReviewId.set(null);
        this.actionError.set(this.extractActionError(error, 'Could not assign this review.'));
      },
    });
  }

  eligibleReviewPlans(review: OnboardingReviewDto): WorkoutPlanItemDto[] {
    return this.publishedPlans().filter(
      plan => plan.trainingFrequencyDaysPerWeek === review.selectedTrainingDays.length,
    );
  }

  reviewSummary(review: OnboardingReviewDto): string {
    return Object.entries(review.answers)
      .map(([key, value]) => `${key.replaceAll('_', ' ')}: ${value}`)
      .join(' · ');
  }

  canSaveRule(): boolean {
    return this.ruleForm.valid &&
      Object.keys(this.ruleConditions()).length > 0 &&
      this.ruleFrequencyError() === null &&
      !this.isSubmittingRule();
  }

  ruleFrequencyError(): string | null {
    const frequency = this.ruleConditions()['training_frequency'];
    const plan = this.publishedPlans().find(candidate => candidate.id === this.ruleTargetPlanId());
    if (!frequency || !plan) return null;
    if (plan.trainingFrequencyDaysPerWeek === Number(frequency)) return null;
    return `${plan.name} requires ${plan.trainingFrequencyDaysPerWeek} days, but the rule selects ${frequency} days.`;
  }

  publishedPlans(): WorkoutPlanItemDto[] {
    return this.plans().filter(plan => plan.isPublished);
  }

  planName(planId: string): string {
    return this.plans().find(plan => plan.id === planId)?.name ?? 'Unknown plan';
  }

  conditionSummary(rule: MatchingRuleDto): string {
    return this.questionnaire()
      .filter(question => rule.conditions[question.key])
      .map(question => `${question.questionNumber}: ${rule.conditions[question.key]}`)
      .join(' · ');
  }

  conditionCount(): number {
    return Object.keys(this.ruleConditions()).length;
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

  cancelRuleForm(): void {
    this.resetRuleForm();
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

  retryMatchingRules(): void {
    this.loadMatchingRules();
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

  private loadMatchingRules(): void {
    this.isRulesLoading.set(true);
    this.rulesError.set(null);
    let pendingRequests = 3;
    const finishLoading = (): void => {
      pendingRequests -= 1;
      if (pendingRequests === 0) this.isRulesLoading.set(false);
    };

    this.onboardingClient.getActiveQuestionnaire()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: questions => {
          this.questionnaire.set([...questions].sort(
            (left, right) => left.questionNumber - right.questionNumber,
          ));
          finishLoading();
        },
        error: error => {
          this.rulesError.set(`Could not load matching questions: ${this.extractMessage(error)}`);
          finishLoading();
        },
      });
    this.onboardingClient.getMatchingRules()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: rules => {
          this.matchingRules.set([...rules].sort((left, right) => left.priority - right.priority));
          this.hasLoadedRules = true;
          finishLoading();
        },
        error: error => {
          this.rulesError.set(`Could not load matching rules: ${this.extractMessage(error)}`);
          finishLoading();
        },
      });
    this.onboardingClient.getOnboardingReviews()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: reviews => {
          this.onboardingReviews.set(reviews);
          finishLoading();
        },
        error: error => {
          this.rulesError.set(`Could not load onboarding reviews: ${this.extractMessage(error)}`);
          finishLoading();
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

  private resetRuleForm(): void {
    this.ruleForm.reset({ priority: 10, targetWorkoutPlanId: '' });
    this.ruleConditions.set({});
    this.ruleTargetPlanId.set('');
    this.editingRuleId.set(null);
    this.isRuleFormOpen.set(false);
  }

  private closeForms(): void {
    this.isPlanFormOpen.set(false);
    this.isMovementFormOpen.set(false);
    this.isRuleFormOpen.set(false);
  }

  private clearActionFeedback(): void {
    this.actionError.set(null);
    this.successMessage.set(null);
  }

  private todayString(): string {
    const today = new Date();
    return `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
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
