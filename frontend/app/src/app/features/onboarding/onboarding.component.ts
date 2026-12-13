import { HttpErrorResponse } from '@angular/common/http';
import {
  booleanAttribute,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  OnInit,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import {
  OnboardingClient,
  OnboardingSubmissionDto,
  QuestionnaireDto,
} from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';

@Component({
  selector: 'app-onboarding',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './onboarding.component.html',
})
export class OnboardingComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly errorService = inject(ErrorService);
  private readonly onboardingClient = inject(OnboardingClient);
  private readonly router = inject(Router);

  readonly retake = input(false, { transform: booleanAttribute });
  readonly questions = signal<QuestionnaireDto[]>([]);
  readonly answers = signal<Record<string, string>>({});
  readonly selectedTrainingDays = signal<number[]>([]);
  readonly currentStep = signal(0);
  readonly isLoading = signal(true);
  readonly isSubmitting = signal(false);
  readonly error = signal<string | null>(null);
  readonly submission = signal<OnboardingSubmissionDto | null>(null);
  private readonly operationId = this.operationIdForAttempt();
  readonly weekdays = [
    { value: 1, short: 'Mon', name: 'Monday' },
    { value: 2, short: 'Tue', name: 'Tuesday' },
    { value: 3, short: 'Wed', name: 'Wednesday' },
    { value: 4, short: 'Thu', name: 'Thursday' },
    { value: 5, short: 'Fri', name: 'Friday' },
    { value: 6, short: 'Sat', name: 'Saturday' },
    { value: 0, short: 'Sun', name: 'Sunday' },
  ];
  readonly currentQuestion = computed(() => this.questions()[this.currentStep()] ?? null);
  readonly isTrainingDayStep = computed(() => this.currentStep() >= this.questions().length);
  readonly trainingFrequency = computed(() => {
    const value = this.answers()['training_frequency'];
    const frequency = Number(value);
    return Number.isInteger(frequency) ? frequency : 0;
  });
  readonly canContinue = computed(() => {
    if (this.isSubmitting()) return false;
    if (this.isTrainingDayStep()) {
      return this.selectedTrainingDays().length === this.trainingFrequency();
    }
    const question = this.currentQuestion();
    return question !== null && Boolean(this.answers()[question.key]);
  });
  readonly progressText = computed(() =>
    this.isTrainingDayStep()
      ? 'Final step'
      : `Question ${this.currentStep() + 1} of ${this.questions().length}`,
  );
  readonly answersCount = computed(() => Object.keys(this.answers()).length);

  ngOnInit(): void {
    this.loadStatus();
  }

  loadStatus(): void {
    this.isLoading.set(true);
    this.error.set(null);
    this.onboardingClient.getOnboardingStatus()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: status => {
          if (status.isComplete && !this.retake()) {
            void this.router.navigateByUrl('/student');
            return;
          }
          const questions = [...status.questions].sort(
            (left, right) => left.questionNumber - right.questionNumber,
          );
          if (questions.length === 0) {
            this.isLoading.set(false);
            this.error.set('The onboarding questionnaire is not configured. Please try again later.');
            return;
          }
          this.questions.set(questions);
          this.currentStep.set(0);
          this.isLoading.set(false);
        },
        error: error => {
          this.isLoading.set(false);
          this.error.set(`Unable to load your questionnaire. ${this.messageFor(error)}`);
        },
      });
  }

  selectAnswer(question: QuestionnaireDto, value: string): void {
    if (this.isSubmitting()) return;
    this.answers.update(answers => ({ ...answers, [question.key]: value }));
    this.error.set(null);
    if (question.key === 'training_frequency') {
      this.selectedTrainingDays.set([]);
    }
  }

  toggleTrainingDay(day: number, event: Event): void {
    const isSelected = (event.target as HTMLInputElement).checked;
    const selectedDays = this.selectedTrainingDays();
    if (isSelected && selectedDays.length >= this.trainingFrequency()) return;

    this.selectedTrainingDays.set(
      isSelected
        ? [...new Set([...selectedDays, day])]
        : selectedDays.filter(value => value !== day),
    );
    this.error.set(null);
  }

  continue(): void {
    if (!this.canContinue()) return;
    this.currentStep.update(step => step + 1);
  }

  goBack(): void {
    if (this.isSubmitting() || this.currentStep() === 0) return;
    this.currentStep.update(step => step - 1);
    this.error.set(null);
  }

  submit(): void {
    if (!this.canContinue() || !this.isTrainingDayStep()) return;

    this.isSubmitting.set(true);
    this.error.set(null);
    this.onboardingClient.submitOnboarding({
      operationId: this.operationId,
      answers: { ...this.answers() },
      selectedTrainingDays: [...this.selectedTrainingDays()],
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => {
        this.submission.set(result);
        this.isSubmitting.set(false);
        globalThis.sessionStorage.removeItem(this.operationStorageKey());
      },
      error: error => {
        this.isSubmitting.set(false);
        this.error.set(`Unable to match your plan. ${this.messageFor(error)}`);
      },
    });
  }

  async goHome(): Promise<void> {
    await this.router.navigateByUrl('/student');
  }

  isSelected(questionKey: string, option: string): boolean {
    return this.answers()[questionKey] === option;
  }

  private operationStorageKey(): string {
    return `onboarding-operation:${this.retake() ? 'retake' : 'initial'}`;
  }

  private operationIdForAttempt(): string {
    const storageKey = this.operationStorageKey();
    const existing = globalThis.sessionStorage.getItem(storageKey);
    if (existing) return existing;
    const operationId = globalThis.crypto.randomUUID();
    globalThis.sessionStorage.setItem(storageKey, operationId);
    return operationId;
  }

  private messageFor(error: unknown): string {
    if (this.hasProblemDetail(error)) return error.result.detail ?? error.result.title ?? 'Please try again.';
    return this.errorService.extractMessage(error as HttpErrorResponse);
  }

  private hasProblemDetail(
    error: unknown,
  ): error is { result: { detail?: string; title?: string } } {
    return typeof error === 'object' && error !== null && 'result' in error &&
      typeof error.result === 'object' && error.result !== null;
  }
}
