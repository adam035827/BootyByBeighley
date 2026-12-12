import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import {
  Coach_DashboardClient,
  MovementItemDto,
  WorkoutPlanDetailDto,
  WorkoutPlansClient,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';
import { PlanEditorComponent } from './plan-editor.component';

describe('PlanEditorComponent', () => {
  let fixture: ComponentFixture<PlanEditorComponent>;
  let plansClient: {
    getWorkoutPlan: ReturnType<typeof vi.fn>;
    addWorkoutToPlan: ReturnType<typeof vi.fn>;
    addMovementToWorkout: ReturnType<typeof vi.fn>;
    reorderWorkout: ReturnType<typeof vi.fn>;
    reorderWorkoutMovement: ReturnType<typeof vi.fn>;
  };
  let dashboardClient: { getMovements: ReturnType<typeof vi.fn> };

  const movement: MovementItemDto = {
    id: 'movement-1',
    name: 'Goblet Squat',
    description: 'Squat with control.',
    defaultSets: 3,
    defaultReps: 10,
    defaultRestSeconds: 60,
    videoUrl: null,
    videoCaption: null,
  };

  const plan: WorkoutPlanDetailDto = {
    id: 'plan-1',
    name: 'Lower Body Foundation',
    difficulty: 'Beginner',
    durationWeeks: 8,
    trainingFrequencyDaysPerWeek: 3,
    description: 'Build reliable strength.',
    isPublished: false,
    workouts: [
      {
        id: 'workout-1',
        name: 'Day 1',
        description: 'Squat focus.',
        estimatedDurationMinutes: 45,
        order: 1,
        movements: [
          {
            id: 'workout-movement-1',
            movementId: movement.id,
            movementName: movement.name,
            order: 1,
            prescribedSets: 3,
            prescribedReps: 10,
            prescribedRestSeconds: 60,
          },
        ],
      },
      {
        id: 'workout-2',
        name: 'Day 2',
        description: 'Posterior chain.',
        estimatedDurationMinutes: 50,
        order: 2,
        movements: [],
      },
    ],
  };

  beforeEach(async () => {
    plansClient = {
      getWorkoutPlan: vi.fn().mockReturnValue(of(plan)),
      addWorkoutToPlan: vi.fn().mockReturnValue(of({ id: 'workout-3', name: 'Day 3', description: null, estimatedDurationMinutes: 35, order: 3 })),
      addMovementToWorkout: vi.fn().mockReturnValue(of({
        id: 'workout-movement-2', movementId: movement.id, movementName: movement.name,
        order: 1, prescribedSets: 3, prescribedReps: 10, prescribedRestSeconds: 60,
      })),
      reorderWorkout: vi.fn().mockReturnValue(of(void 0)),
      reorderWorkoutMovement: vi.fn().mockReturnValue(of(void 0)),
    };
    dashboardClient = { getMovements: vi.fn().mockReturnValue(of([movement])) };

    await TestBed.configureTestingModule({
      imports: [PlanEditorComponent],
      providers: [
        provideRouter([]),
        { provide: WorkoutPlansClient, useValue: plansClient },
        { provide: Coach_DashboardClient, useValue: dashboardClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(PlanEditorComponent);
    fixture.componentRef.setInput('planId', 'plan-1');
    fixture.detectChanges();
  }

  it('loads the plan and movement library and renders ordered content', () => {
    createComponent();

    expect(plansClient.getWorkoutPlan).toHaveBeenCalledWith('plan-1');
    expect(dashboardClient.getMovements).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.textContent).toContain('Lower Body Foundation');
    expect(fixture.nativeElement.textContent).toContain('Draft');
    expect(fixture.nativeElement.querySelectorAll('.workout')).toHaveLength(2);
    expect(fixture.nativeElement.querySelectorAll('.movement-row')).toHaveLength(1);
  });

  it('shows loading, error, retry, and empty workout states', () => {
    const response = new Subject<WorkoutPlanDetailDto>();
    plansClient.getWorkoutPlan.mockReturnValue(response);
    createComponent();
    expect(fixture.nativeElement.textContent).toContain('Loading plan...');

    response.error(new Error('failed'));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Could not load plan: Server error');

    plansClient.getWorkoutPlan.mockReturnValue(of({ ...plan, workouts: [] }));
    (fixture.nativeElement.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('No workouts yet.');
  });

  it('disables authoring and reorder controls for published plans', () => {
    plansClient.getWorkoutPlan.mockReturnValue(of({ ...plan, isPublished: true }));
    createComponent();

    const addWorkout = fixture.nativeElement.querySelector('.plan-editor__section-heading button') as HTMLButtonElement;
    const orderButtons = fixture.nativeElement.querySelectorAll('.order-controls button') as NodeListOf<HTMLButtonElement>;
    expect(addWorkout.disabled).toBe(true);
    expect([...orderButtons].every(button => button.disabled)).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Published plans are read-only');
  });

  it('adds a workout through the generated client and updates the list', () => {
    createComponent();
    fixture.componentInstance.workoutForm.setValue({ name: 'Day 3', description: '', estimatedDurationMinutes: 35 });
    fixture.componentInstance.addWorkout();
    fixture.detectChanges();

    expect(plansClient.addWorkoutToPlan).toHaveBeenCalledWith('plan-1', {
      name: 'Day 3', description: '', estimatedDurationMinutes: 35,
    });
    expect(fixture.nativeElement.querySelectorAll('.workout')).toHaveLength(3);
    expect(fixture.nativeElement.querySelector('[role="status"]')?.textContent).toContain('Day 3 added');
  });

  it('uses movement defaults and calls add and reorder commands', () => {
    createComponent();
    fixture.componentInstance.toggleMovementForm('workout-2');
    fixture.componentInstance.movementForm.patchValue({ movementId: movement.id, prescribedSets: 7 });
    fixture.componentInstance.useMovementDefaults();
    expect(fixture.componentInstance.movementForm.getRawValue()).toEqual({
      movementId: movement.id, prescribedSets: 3, prescribedReps: 10, prescribedRestSeconds: 60,
    });

    fixture.componentInstance.addMovement('workout-2');
    expect(plansClient.addMovementToWorkout).toHaveBeenCalledWith('plan-1', 'workout-2', {
      movementId: movement.id, prescribedSets: 3, prescribedReps: 10, prescribedRestSeconds: 60,
    });

    fixture.componentInstance.moveWorkout('workout-2', -1);
    fixture.componentInstance.moveMovement('workout-1', 'workout-movement-1', 1);
    expect(plansClient.reorderWorkout).toHaveBeenCalledWith('plan-1', 'workout-2', { direction: -1 });
    expect(plansClient.reorderWorkoutMovement).toHaveBeenCalledWith('plan-1', 'workout-1', 'workout-movement-1', { direction: 1 });
  });

  it('shows generated-client action errors', () => {
    plansClient.addWorkoutToPlan.mockReturnValue(throwError(() => ({ result: { detail: 'Plan is locked.' } })));
    createComponent();
    fixture.componentInstance.workoutForm.patchValue({ name: 'Day 3' });
    fixture.componentInstance.addWorkout();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Plan is locked.');
  });
});
