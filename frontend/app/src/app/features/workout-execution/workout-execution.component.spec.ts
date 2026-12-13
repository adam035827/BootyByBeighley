import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { StudentClient, WorkoutExecutionDto, WorkoutLogEntryDto } from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';
import { WorkoutExecutionComponent } from './workout-execution.component';

const workout: WorkoutExecutionDto = {
  workoutId: 'workout-1',
  planEnrollmentId: 'enrollment-1',
  name: 'Lower Body Strength',
  description: 'Controlled reps, steady pace.',
  estimatedDurationMinutes: 35,
  previouslyCompletedAt: '2026-12-01T12:00:00Z',
  movements: [
    {
      workoutMovementId: 'wm-1',
      movementId: 'movement-1',
      name: 'Goblet Squat',
      description: 'Keep your chest tall.',
      videoUrl: null,
      videoCaption: null,
      order: 2,
      prescribedSets: 2,
      prescribedReps: 10,
      prescribedRestSeconds: 60,
      previousSets: [
        { setNumber: 1, repsCompleted: 9, weightUsed: 25, durationSeconds: null },
      ],
    },
    {
      workoutMovementId: 'wm-2',
      movementId: 'movement-2',
      name: 'Romanian Deadlift',
      description: 'Hinge from the hips.',
      videoUrl: null,
      videoCaption: null,
      order: 1,
      prescribedSets: 1,
      prescribedReps: 8,
      prescribedRestSeconds: 75,
      previousSets: [],
    },
  ],
};

const completedLog: WorkoutLogEntryDto = {
  id: 'log-1',
  completedAt: '2026-12-11T12:00:00Z',
  status: 'Completed',
  newPRs: [],
};

describe('WorkoutExecutionComponent', () => {
  let fixture: ComponentFixture<WorkoutExecutionComponent>;
  let router: Router;
  let studentClient: {
    getWorkoutExecution: ReturnType<typeof vi.fn>;
    completeWorkout: ReturnType<typeof vi.fn>;
    markWorkoutMissed: ReturnType<typeof vi.fn>;
    submitWorkoutFeedback: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    globalThis.sessionStorage.clear();
    studentClient = {
      getWorkoutExecution: vi.fn().mockReturnValue(of(workout)),
      completeWorkout: vi.fn().mockReturnValue(of(completedLog)),
      markWorkoutMissed: vi.fn().mockReturnValue(of({ ...completedLog, status: 'Missed' })),
      submitWorkoutFeedback: vi.fn().mockReturnValue(of({ id: 'feedback-1', difficultyRating: 3 })),
    };

    await TestBed.configureTestingModule({
      imports: [WorkoutExecutionComponent],
      providers: [
        provideRouter([]),
        { provide: StudentClient, useValue: studentClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
    router = TestBed.inject(Router);
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(WorkoutExecutionComponent);
    fixture.componentRef.setInput('planEnrollmentId', 'enrollment-1');
    fixture.componentRef.setInput('workoutId', 'workout-1');
    fixture.componentRef.setInput('scheduledDate', '2026-12-12');
    fixture.detectChanges();
  }

  it('renders movements in order with previous performance and prescription inputs', () => {
    createComponent();

    const titles = [...fixture.nativeElement.querySelectorAll('.workout-execution__movement h2')]
      .map((element: Element) => element.textContent?.trim());
    expect(titles).toEqual(['Romanian Deadlift', 'Goblet Squat']);
    expect(
      fixture.nativeElement
        .querySelector('.workout-execution__previous')
        ?.textContent?.replace(/\s+/g, ' '),
    ).toContain('9 reps · 25 kg');
    expect(fixture.nativeElement.textContent).toContain('Weight (kg)');
    expect(fixture.nativeElement.textContent).not.toContain('Weight (lb)');
    expect(fixture.nativeElement.querySelectorAll('.workout-execution__set')).toHaveLength(3);
    expect(fixture.nativeElement.querySelectorAll('.workout-execution__reps-input')).toHaveLength(3);
    expect(fixture.nativeElement.querySelectorAll('.workout-execution__weight-input')).toHaveLength(3);
    expect(fixture.nativeElement.querySelectorAll('.workout-execution__duration-input')).toHaveLength(3);
  });

  it('retains entered set values and notes when completion fails', async () => {
    studentClient.completeWorkout.mockReturnValue(throwError(() => new Error('network failure')));
    createComponent();
    fixture.componentInstance.updateSet('wm-2', 1, 'repsCompleted', inputEvent('12'));
    fixture.componentInstance.updateSet('wm-2', 1, 'weightUsed', inputEvent('40'));
    fixture.componentInstance.updateNotes(textEvent('Felt strong'));

    await fixture.componentInstance.completeWorkout();
    fixture.detectChanges();

    expect(fixture.componentInstance.sets()[0].repsCompleted).toBe(12);
    expect(fixture.componentInstance.sets()[0].weightUsed).toBe(40);
    expect(fixture.componentInstance.notes()).toBe('Felt strong');
    expect(fixture.nativeElement.querySelector('.workout-execution__inline-error')).not.toBeNull();
  });

  it('saves completion with one stable operation id across a retry', async () => {
    studentClient.completeWorkout
      .mockReturnValueOnce(throwError(() => new Error('network failure')))
      .mockReturnValueOnce(of(completedLog));
    createComponent();

    await fixture.componentInstance.completeWorkout();
    await fixture.componentInstance.completeWorkout();

    const firstRequest = studentClient.completeWorkout.mock.calls[0][2];
    const secondRequest = studentClient.completeWorkout.mock.calls[1][2];
    expect(firstRequest.operationId).toBe(secondRequest.operationId);
    expect(firstRequest.scheduledDate).toBe('2026-12-12');
    expect(firstRequest.loggedSets).toHaveLength(3);
    expect(fixture.componentInstance.outcome()).toBe('completed');
  });

  it('saves complete and missed requests with the same route-scoped operation id', async () => {
    createComponent();
    studentClient.completeWorkout.mockReturnValue(throwError(() => new Error('network failure')));
    await fixture.componentInstance.completeWorkout();

    fixture.componentInstance.showMissedForm();
    fixture.componentInstance.updateMissedReason(textEvent('Unwell'));
    fixture.componentInstance.updateMissedNotes(textEvent('Will resume next session'));
    await fixture.componentInstance.markWorkoutMissed();

    const completeRequest = studentClient.completeWorkout.mock.calls[0][2];
    const missedRequest = studentClient.markWorkoutMissed.mock.calls[0][2];
    expect(missedRequest).toMatchObject({
      reason: 'Unwell',
      notes: 'Will resume next session',
      operationId: completeRequest.operationId,
      scheduledDate: '2026-12-12',
    });
    expect(fixture.componentInstance.outcome()).toBe('missed');
  });

  it('restores the persisted operation id after component destruction', async () => {
    studentClient.completeWorkout.mockReturnValue(throwError(() => new Error('network failure')));
    createComponent();
    await fixture.componentInstance.completeWorkout();
    const operationId = studentClient.completeWorkout.mock.calls[0][2].operationId;
    fixture.destroy();

    createComponent();
    await fixture.componentInstance.completeWorkout();

    expect(studentClient.completeWorkout.mock.calls[1][2].operationId).toBe(operationId);
  });

  it('clears the operation id only when leaving a confirmed saved screen', async () => {
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    createComponent();
    const storageKey = 'workout-operation:enrollment-1:workout-1:2026-12-12';
    fixture.componentInstance.updateNotes(textEvent('Keep this retry'));
    studentClient.completeWorkout.mockReturnValue(throwError(() => new Error('network failure')));
    await fixture.componentInstance.completeWorkout();
    const operationId = globalThis.sessionStorage.getItem(storageKey);

    await fixture.componentInstance.returnHome();
    expect(globalThis.sessionStorage.getItem(storageKey)).toBe(operationId);

    studentClient.completeWorkout.mockReturnValue(of(completedLog));
    await fixture.componentInstance.completeWorkout();
    await fixture.componentInstance.returnHome();
    expect(globalThis.sessionStorage.getItem(storageKey)).toBeNull();
  });

  it('restores set and note drafts for the same scheduled occurrence', () => {
    globalThis.sessionStorage.setItem(
      'workout-draft:enrollment-1:workout-1:2026-12-12',
      JSON.stringify({
        sets: [
          {
            workoutMovementId: 'wm-2',
            setNumber: 1,
            repsCompleted: 6,
            weightUsed: 30,
            durationSeconds: 40,
          },
        ],
        notes: 'Resume from my phone',
      }),
    );

    createComponent();

    expect(fixture.componentInstance.sets()).toHaveLength(1);
    expect(fixture.componentInstance.sets()[0].repsCompleted).toBe(6);
    expect(fixture.componentInstance.notes()).toBe('Resume from my phone');
  });

  it('adds and removes actual sets within the 1 to 20 limit and renumbers them', () => {
    createComponent();
    const movement = fixture.componentInstance.workout()!.movements.find(item => item.workoutMovementId === 'wm-2')!;

    for (let index = 0; index < 25; index += 1) {
      fixture.componentInstance.addSet(movement);
    }
    expect(fixture.componentInstance.setsFor(movement)).toHaveLength(20);

    fixture.componentInstance.removeSet(movement, 7);
    expect(fixture.componentInstance.setsFor(movement).map(set => set.setNumber)).toEqual(
      Array.from({ length: 19 }, (_, index) => index + 1),
    );

    for (let index = 19; index > 1; index -= 1) {
      fixture.componentInstance.removeSet(movement, index);
    }
    fixture.componentInstance.removeSet(movement, 1);
    expect(fixture.componentInstance.setsFor(movement)).toHaveLength(1);
  });

  it('normalizes prescribed sets to between one and twenty per movement', () => {
    studentClient.getWorkoutExecution.mockReturnValue(
      of({
        ...workout,
        movements: [
          { ...workout.movements[0], prescribedSets: 21 },
          { ...workout.movements[1], prescribedSets: 0 },
        ],
      }),
    );
    createComponent();

    expect(fixture.componentInstance.setsFor(workout.movements[0])).toHaveLength(20);
    expect(fixture.componentInstance.setsFor(workout.movements[1])).toHaveLength(1);
  });

  it('rejects invalid reps, weight, duration, and NaN before completing', async () => {
    createComponent();

    for (const [metric, value] of [
      ['repsCompleted', ''],
      ['repsCompleted', '1.5'],
      ['weightUsed', '501'],
      ['weightUsed', 'not-a-number'],
      ['durationSeconds', '1.5'],
      ['durationSeconds', 'Infinity'],
    ] as const) {
      fixture.componentInstance.updateSet('wm-2', 1, metric, inputEvent(value));
      expect(fixture.componentInstance.canComplete()).toBe(false);
      await fixture.componentInstance.completeWorkout();
    }

    expect(studentClient.completeWorkout).not.toHaveBeenCalled();
  });

  it('resets and reloads when bound route inputs change', () => {
    const secondWorkout: WorkoutExecutionDto = {
      ...workout,
      workoutId: 'workout-2',
      name: 'Upper Body Strength',
      movements: [{ ...workout.movements[1], workoutMovementId: 'wm-3', name: 'Press' }],
    };
    studentClient.getWorkoutExecution.mockImplementation((_enrollmentId, workoutId: string) =>
      of(workoutId === 'workout-2' ? secondWorkout : workout),
    );
    createComponent();
    fixture.componentInstance.updateNotes(textEvent('Old route'));
    fixture.componentInstance.outcome.set('completed');
    fixture.componentInstance.savedLog.set(completedLog);

    fixture.componentRef.setInput('planEnrollmentId', 'enrollment-2');
    fixture.componentRef.setInput('workoutId', 'workout-2');
    fixture.detectChanges();

    expect(studentClient.getWorkoutExecution).toHaveBeenLastCalledWith('enrollment-2', 'workout-2');
    expect(fixture.componentInstance.notes()).toBe('');
    expect(fixture.componentInstance.outcome()).toBeNull();
    expect(fixture.componentInstance.workout()?.name).toBe('Upper Body Strength');
    expect(fixture.componentInstance.sets()).toHaveLength(1);
  });

  it('ignores a save response from the previous bound route', async () => {
    const saveResponse = new Subject<WorkoutLogEntryDto>();
    studentClient.completeWorkout.mockReturnValue(saveResponse);
    createComponent();
    const savePromise = fixture.componentInstance.completeWorkout();

    fixture.componentRef.setInput('workoutId', 'workout-2');
    fixture.detectChanges();
    saveResponse.next(completedLog);
    saveResponse.complete();
    await savePromise;

    expect(fixture.componentInstance.outcome()).toBeNull();
    expect(fixture.componentInstance.savedLog()).toBeNull();
    expect(fixture.componentInstance.isSaving()).toBe(false);
  });

  it('shows response PRs and keeps Back available when feedback retry fails', async () => {
    studentClient.completeWorkout.mockReturnValue(
      of({
        ...completedLog,
        newPRs: [{ movementId: 'movement-1', weight: 42.5 }],
      }),
    );
    studentClient.submitWorkoutFeedback.mockReturnValue(
      throwError(() => new Error('feedback failure')),
    );
    createComponent();
    fixture.componentInstance.updateFeedbackRating(inputEvent('4'));

    await fixture.componentInstance.completeWorkout();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('New personal records');
    expect(fixture.nativeElement.textContent).toContain('Goblet Squat: 42.5 kg');
    expect(fixture.nativeElement.querySelector('button')?.textContent).toContain('Retry feedback');
    expect(
      [...fixture.nativeElement.querySelectorAll('button')].some(
        (button: HTMLButtonElement) => button.textContent?.includes('Back to workouts'),
      ),
    ).toBe(true);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    await fixture.componentInstance.showProgress();
    expect(navigate).toHaveBeenCalledWith('/student/progress');
  });

  it('announces feedback saving separately and exposes disclosure semantics', () => {
    createComponent();
    const disclosure = fixture.nativeElement.querySelector('.workout-execution__disclosure');
    expect(disclosure.getAttribute('aria-expanded')).toBe('false');
    expect(disclosure.getAttribute('aria-controls')).toBe('workout-feedback-form');

    fixture.componentInstance.savedLog.set(completedLog);
    fixture.componentInstance.outcome.set('completed');
    fixture.componentInstance.isFeedbackSaving.set(true);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="status"]')?.textContent).toContain(
      'Saving your feedback...',
    );
  });
});

function inputEvent(value: string): Event {
  return { target: { value } } as unknown as Event;
}

function textEvent(value: string): Event {
  return inputEvent(value);
}
