import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { OnboardingClient, QuestionnaireDto } from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';
import { OnboardingComponent } from './onboarding.component';

const questions: QuestionnaireDto[] = [
  { id: 'q-2', questionNumber: 2, key: 'goal', question: 'What is your goal?', options: ['Tone', 'Strength'] },
  { id: 'q-1', questionNumber: 1, key: 'experience', question: 'What is your experience?', options: ['Beginner', 'Intermediate'] },
  { id: 'q-3', questionNumber: 3, key: 'training_frequency', question: 'How many days can you train?', options: ['2', '3', '4'] },
];

describe('OnboardingComponent', () => {
  let fixture: ComponentFixture<OnboardingComponent>;
  let router: Router;
  let client: {
    getOnboardingStatus: ReturnType<typeof vi.fn>;
    submitOnboarding: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    client = {
      getOnboardingStatus: vi.fn().mockReturnValue(of({
        isComplete: false,
        hasSubmission: false,
        requiresOnboarding: true,
        requiresCoachReview: false,
        lastSubmittedAt: null,
        latestSubmission: null,
        questions,
      })),
      submitOnboarding: vi.fn(),
    };
    await TestBed.configureTestingModule({
      imports: [OnboardingComponent],
      providers: [
        provideRouter([]),
        { provide: OnboardingClient, useValue: client },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
    router = TestBed.inject(Router);
  });

  function createComponent(retake = false): void {
    fixture = TestBed.createComponent(OnboardingComponent);
    fixture.componentRef.setInput('retake', retake);
    fixture.detectChanges();
  }

  it('orders questions and advances to exact-frequency training days', () => {
    createComponent();

    expect(fixture.componentInstance.currentQuestion()?.key).toBe('experience');
    fixture.componentInstance.selectAnswer(questions[1], 'Beginner');
    fixture.componentInstance.continue();
    fixture.componentInstance.selectAnswer(questions[0], 'Strength');
    fixture.componentInstance.continue();
    fixture.componentInstance.selectAnswer(questions[2], '2');
    fixture.componentInstance.continue();
    fixture.detectChanges();

    expect(fixture.componentInstance.isTrainingDayStep()).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Which 2 days work for you?');
    fixture.componentInstance.toggleTrainingDay(1, { target: { checked: true } } as unknown as Event);
    fixture.componentInstance.toggleTrainingDay(3, { target: { checked: true } } as unknown as Event);
    expect(fixture.componentInstance.canContinue()).toBe(true);
    fixture.componentInstance.toggleTrainingDay(5, { target: { checked: true } } as unknown as Event);
    expect(fixture.componentInstance.selectedTrainingDays()).toEqual([1, 3]);
  });

  it('submits all answers with selected training days and shows matched plan', () => {
    client.submitOnboarding.mockReturnValue(of({
      submissionId: 'submission-1',
      answeredAt: '2026-12-12T00:00:00Z',
      responseIds: ['r-1'],
      requiresCoachReview: false,
      matchedPlan: { id: 'plan-1', name: 'Strength Starter', trainingFrequencyDaysPerWeek: 2 },
      enrollment: null,
    }));
    createComponent();
    fixture.componentInstance.answers.set({ experience: 'Beginner', goal: 'Strength', training_frequency: '2' });
    fixture.componentInstance.selectedTrainingDays.set([1, 3]);
    fixture.componentInstance.currentStep.set(questions.length);

    fixture.componentInstance.submit();
    fixture.detectChanges();

    expect(client.submitOnboarding).toHaveBeenCalledWith({
      operationId: expect.any(String),
      answers: { experience: 'Beginner', goal: 'Strength', training_frequency: '2' },
      selectedTrainingDays: [1, 3],
    });
    expect(fixture.nativeElement.textContent).toContain('You matched with Strength Starter.');
  });

  it('shows coach review when no rule matches', () => {
    client.submitOnboarding.mockReturnValue(of({
      submissionId: 'submission-1',
      answeredAt: '2026-12-12T00:00:00Z',
      responseIds: ['r-1'],
      requiresCoachReview: true,
      matchedPlan: null,
      enrollment: null,
    }));
    createComponent();
    fixture.componentInstance.answers.set({ experience: 'Beginner', goal: 'Strength', training_frequency: '2' });
    fixture.componentInstance.selectedTrainingDays.set([1, 3]);
    fixture.componentInstance.currentStep.set(questions.length);

    fixture.componentInstance.submit();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Your coach will find your best fit.');
  });

  it('redirects completed onboarding unless this is an explicit retake', () => {
    client.getOnboardingStatus.mockReturnValue(of({
      isComplete: true,
      lastSubmittedAt: '2026-12-12T00:00:00Z',
      questions,
    }));
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    createComponent();
    expect(navigate).toHaveBeenCalledWith('/student');

    navigate.mockClear();
    createComponent(true);
    expect(navigate).not.toHaveBeenCalled();
    expect(fixture.componentInstance.questions()).toHaveLength(3);
  });

  it('shows retryable load and submit errors', () => {
    client.getOnboardingStatus.mockReturnValueOnce(throwError(() => new Error('load')));
    createComponent();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Unable to load your questionnaire');

    client.submitOnboarding.mockReturnValue(throwError(() => ({ result: { detail: 'Choose valid training days.' } })));
    fixture.componentInstance.questions.set(questions);
    fixture.componentInstance.answers.set({ training_frequency: '2' });
    fixture.componentInstance.selectedTrainingDays.set([1, 3]);
    fixture.componentInstance.currentStep.set(3);
    fixture.componentInstance.submit();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Choose valid training days.');
  });
});
