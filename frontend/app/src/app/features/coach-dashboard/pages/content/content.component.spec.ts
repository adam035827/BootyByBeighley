import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import {
  Coach_DashboardClient,
  MovementItemDto,
  MovementsClient,
  WorkoutPlanItemDto,
  WorkoutPlansClient,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';
import { ContentComponent } from './content.component';

describe('ContentComponent', () => {
  let fixture: ComponentFixture<ContentComponent>;
  let dashboardClient: {
    getCoachWorkoutPlans: ReturnType<typeof vi.fn>;
    getMovements: ReturnType<typeof vi.fn>;
  };
  let workoutPlansClient: {
    createWorkoutPlan: ReturnType<typeof vi.fn>;
    publishWorkoutPlan: ReturnType<typeof vi.fn>;
  };
  let movementsClient: { createMovement: ReturnType<typeof vi.fn> };

  const plan: WorkoutPlanItemDto = {
    id: 'plan-1',
    name: 'Lower Body Foundation',
    difficulty: 'Beginner',
    durationWeeks: 8,
    trainingFrequencyDaysPerWeek: 3,
    description: 'Build reliable lower-body strength.',
    enrolledStudentsCount: 6,
    workoutCount: 1,
    isPublished: false,
  };

  const movement: MovementItemDto = {
    id: 'movement-1',
    name: 'Goblet Squat',
    description: 'Controlled squat with a dumbbell.',
    defaultSets: 3,
    defaultReps: 10,
    defaultRestSeconds: 60,
    videoUrl: 'https://example.test/video',
    videoCaption: 'Brace, sit, and stand tall.',
  };

  beforeEach(async () => {
    dashboardClient = {
      getCoachWorkoutPlans: vi.fn().mockReturnValue(of([])),
      getMovements: vi.fn().mockReturnValue(of([])),
    };
    workoutPlansClient = {
      createWorkoutPlan: vi.fn().mockReturnValue(of({ id: 'new-plan', name: 'New Plan', difficulty: 'Beginner', isPublished: false })),
      publishWorkoutPlan: vi.fn().mockReturnValue(of(void 0)),
    };
    movementsClient = {
      createMovement: vi.fn().mockReturnValue(of({ id: 'new-movement', name: 'New Movement', defaultSets: 3, defaultReps: 10, videoUrl: null })),
    };

    await TestBed.configureTestingModule({
      imports: [ContentComponent],
      providers: [
        provideRouter([]),
        { provide: Coach_DashboardClient, useValue: dashboardClient },
        { provide: WorkoutPlansClient, useValue: workoutPlansClient },
        { provide: MovementsClient, useValue: movementsClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(ContentComponent);
    fixture.detectChanges();
  }

  it('loads plans first and renders plan details with publish only for drafts', () => {
    dashboardClient.getCoachWorkoutPlans.mockReturnValue(of([plan, { ...plan, id: 'plan-2', isPublished: true }]));
    createComponent();

    const items = fixture.nativeElement.querySelectorAll('.content-item');
    expect(items).toHaveLength(2);
    expect(items[0].textContent).toContain('Lower Body Foundation');
    expect(items[0].textContent).toContain('Beginner');
    expect(items[0].textContent).toContain('8 weeks');
    expect(items[0].textContent).toContain('3 days/week');
    expect(items[0].textContent).toContain('Draft');
    expect(items[0].querySelector('.button--compact')).not.toBeNull();
    expect(items[1].textContent).toContain('Published');
    expect(items[1].querySelector('.button--compact')).toBeNull();
    expect(dashboardClient.getMovements).not.toHaveBeenCalled();
  });

  it('keeps the list loading until the active tab response arrives', () => {
    const response = new Subject<WorkoutPlanItemDto[]>();
    dashboardClient.getCoachWorkoutPlans.mockReturnValue(response);
    createComponent();

    expect(fixture.componentInstance.isPlansLoading()).toBe(true);
    expect(fixture.nativeElement.querySelector('.content__state')?.textContent).toContain('Loading plans...');

    response.next([]);
    response.complete();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.content__state')?.textContent).toContain('No plans yet.');
  });

  it('shows plan and movement errors without discarding their state', () => {
    dashboardClient.getCoachWorkoutPlans.mockReturnValue(throwError(() => new Error('plans failed')));
    createComponent();

    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Could not load plans: Server error');

    dashboardClient.getMovements.mockReturnValue(throwError(() => new Error('movements failed')));
    fixture.componentInstance.selectTab('movements');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Could not load movements: Server error');
  });

  it('loads movements when selected and renders prescription and media indicators', () => {
    dashboardClient.getMovements.mockReturnValue(of([movement, { ...movement, id: 'movement-2', videoUrl: null, videoCaption: null }]));
    createComponent();

    fixture.componentInstance.selectTab('movements');
    fixture.detectChanges();

    expect(dashboardClient.getMovements).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.querySelector('.button--primary')?.textContent).toContain('New movement');
    expect(fixture.nativeElement.querySelectorAll('.content-item')).toHaveLength(2);
    expect(fixture.nativeElement.querySelectorAll('.content-item')[0].textContent).toContain('3 x 10');
    expect(fixture.nativeElement.querySelectorAll('.content-item')[0].textContent).toContain('60 sec');
    expect(fixture.nativeElement.querySelectorAll('.media-indicator')[0].textContent).toContain('Video + captions');
    expect(fixture.nativeElement.querySelectorAll('.media-indicator')[1].textContent).toContain('No media');
  });

  it('shows movement loading and empty states', () => {
    const response = new Subject<MovementItemDto[]>();
    dashboardClient.getMovements.mockReturnValue(response);
    createComponent();

    fixture.componentInstance.selectTab('movements');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.content__state')?.textContent).toContain('Loading movements...');

    response.next([]);
    response.complete();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.content__state')?.textContent).toContain('No movements yet.');
  });

  it('creates a plan with numeric difficulty, closes the form, and refreshes the list', () => {
    createComponent();
    fixture.componentInstance.togglePlanForm();
    fixture.componentInstance.planForm.setValue({
      name: 'Strength Starter',
      difficulty: 2,
      description: 'A progressive strength plan.',
      durationWeeks: 6,
      trainingFrequencyDaysPerWeek: 4,
    });

    fixture.componentInstance.createPlan();
    fixture.detectChanges();

    expect(workoutPlansClient.createWorkoutPlan).toHaveBeenCalledWith({
      name: 'Strength Starter',
      difficulty: 2,
      description: 'A progressive strength plan.',
      durationWeeks: 6,
      trainingFrequencyDaysPerWeek: 4,
    });
    expect(fixture.componentInstance.isPlanFormOpen()).toBe(false);
    expect(fixture.componentInstance.successMessage()).toContain('Plan created as a draft.');
    expect(dashboardClient.getCoachWorkoutPlans).toHaveBeenCalledTimes(2);
  });

  it('creates a movement, closes the form, and refreshes the movement list', () => {
    createComponent();
    fixture.componentInstance.selectTab('movements');
    fixture.componentInstance.toggleMovementForm();
    fixture.componentInstance.movementForm.setValue({
      name: 'Reverse Lunge',
      description: 'Step back with control.',
      defaultSets: 4,
      defaultReps: 8,
      defaultRestSeconds: 75,
    });

    fixture.componentInstance.createMovement();
    fixture.detectChanges();

    expect(movementsClient.createMovement).toHaveBeenCalledWith({
      name: 'Reverse Lunge',
      description: 'Step back with control.',
      defaultSets: 4,
      defaultReps: 8,
      defaultRestSeconds: 75,
    });
    expect(fixture.componentInstance.isMovementFormOpen()).toBe(false);
    expect(fixture.componentInstance.successMessage()).toContain('Movement added');
    expect(dashboardClient.getMovements).toHaveBeenCalledTimes(2);
  });

  it('does not publish a draft without workouts', () => {
    const emptyPlan = { ...plan, workoutCount: 0 };
    dashboardClient.getCoachWorkoutPlans.mockReturnValue(of([emptyPlan]));
    createComponent();

    const publishButton = fixture.nativeElement.querySelector('.button--compact') as HTMLButtonElement;
    expect(publishButton.disabled).toBe(true);
    expect(publishButton.textContent).toContain('No workouts');

    fixture.componentInstance.publishPlan(emptyPlan);
    expect(workoutPlansClient.publishWorkoutPlan).not.toHaveBeenCalled();
  });

  it('publishes a draft and refreshes plans', () => {
    dashboardClient.getCoachWorkoutPlans.mockReturnValue(of([plan]));
    createComponent();

    fixture.componentInstance.publishPlan(plan);
    fixture.detectChanges();

    expect(workoutPlansClient.publishWorkoutPlan).toHaveBeenCalledWith('plan-1');
    expect(fixture.componentInstance.publishingPlanId()).toBeNull();
    expect(fixture.componentInstance.successMessage()).toContain('Lower Body Foundation published.');
    expect(dashboardClient.getCoachWorkoutPlans).toHaveBeenCalledTimes(2);
  });

  it('retries failed plan and movement loads', () => {
    dashboardClient.getCoachWorkoutPlans
      .mockReturnValueOnce(throwError(() => new Error('plans failed')))
      .mockReturnValueOnce(of([plan]));
    dashboardClient.getMovements
      .mockReturnValueOnce(throwError(() => new Error('movements failed')))
      .mockReturnValueOnce(of([movement]));
    createComponent();

    (fixture.nativeElement.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(fixture.componentInstance.plans()).toEqual([plan]);

    fixture.componentInstance.selectTab('movements');
    fixture.detectChanges();
    (fixture.nativeElement.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(fixture.componentInstance.movements()).toEqual([movement]);
  });

  it('shows create and publish failures from generated-client responses', () => {
    workoutPlansClient.createWorkoutPlan.mockReturnValue(throwError(() => ({ result: { detail: 'Plan name is already in use.' } })));
    workoutPlansClient.publishWorkoutPlan.mockReturnValue(throwError(() => ({ result: { title: 'Publish failed' } })));
    createComponent();

    fixture.componentInstance.togglePlanForm();
    fixture.componentInstance.planForm.patchValue({ name: 'Duplicate', description: 'Description' });
    fixture.componentInstance.createPlan();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Plan name is already in use.');

    fixture.componentInstance.publishPlan(plan);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Publish failed');
  });
});
