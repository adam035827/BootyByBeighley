import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import {
  CurrentUserDto,
  OnboardingClient,
  StudentClient,
  StudentPlanDto,
  StudentScheduleDto,
  StudentWeekScheduleDto,
} from '../../core/api/api';
import { AuthService } from '../../core/services/auth.service';
import { ErrorService } from '../../core/services/error.service';
import { StudentHomeComponent } from './student-home.component';

const student: CurrentUserDto = {
  id: 'student-1',
  email: 'student@example.com',
  name: 'Jamie Student',
  role: 'Student',
};

const plans: StudentPlanDto[] = [
  {
    enrollmentId: 'enrollment-1',
    planId: 'plan-1',
    name: 'Strength Foundations',
    startDate: '2026-12-01T00:00:00Z',
    plannedEndDate: '2027-02-01T00:00:00Z',
    trainingDays: [1, 3, 5],
    workouts: [],
  },
  {
    enrollmentId: 'enrollment-2',
    planId: 'plan-2',
    name: 'Conditioning',
    startDate: '2026-12-01T00:00:00Z',
    plannedEndDate: '2027-01-15T00:00:00Z',
    trainingDays: [2, 4],
    workouts: [],
  },
];

const todaySchedule: StudentScheduleDto = {
  localDate: '2026-12-12',
  hasWorkoutToday: true,
  workouts: [
    {
      planEnrollmentId: 'enrollment-1',
      planId: 'plan-1',
      workoutId: 'workout-1',
      scheduledDate: '2026-12-12',
      planName: 'Strength Foundations',
      workoutName: 'Lower Body',
      estimatedDurationMinutes: 35,
      movementCount: 4,
      status: null,
    },
    {
      planEnrollmentId: 'enrollment-2',
      planId: 'plan-2',
      workoutId: 'workout-2',
      scheduledDate: '2026-12-12',
      planName: 'Conditioning',
      workoutName: 'Intervals',
      estimatedDurationMinutes: 25,
      movementCount: 3,
      status: 'Completed',
    },
  ],
};

const weekSchedule: StudentWeekScheduleDto = {
  startDate: '2026-12-07',
  endDate: '2026-12-13',
  days: [],
};

describe('StudentHomeComponent', () => {
  let fixture: ComponentFixture<StudentHomeComponent>;
  let router: Router;
  let onboardingClient: {
    getOnboardingStatus: ReturnType<typeof vi.fn>;
    acceptPhaseRecommendation: ReturnType<typeof vi.fn>;
  };
  let studentClient: {
    getMyPlans: ReturnType<typeof vi.fn>;
    getMySchedule: ReturnType<typeof vi.fn>;
    getMyWeekSchedule: ReturnType<typeof vi.fn>;
    getMyPlanProgression: ReturnType<typeof vi.fn>;
    progressMyPlanEnrollment: ReturnType<typeof vi.fn>;
    updateMyTrainingDays: ReturnType<typeof vi.fn>;
  };
  const auth = {
    currentUser: signal<CurrentUserDto | null>(student),
    logout: vi.fn(),
  };

  beforeEach(async () => {
    vi.clearAllMocks();
    globalThis.sessionStorage.clear();
    auth.currentUser.set(student);
    auth.logout.mockResolvedValue(undefined);
    onboardingClient = {
      getOnboardingStatus: vi.fn().mockReturnValue(of({
        isComplete: true,
        hasSubmission: true,
        requiresOnboarding: false,
        requiresCoachReview: false,
        requiresStudentAcceptance: false,
        lastSubmittedAt: '2026-12-12T00:00:00Z',
        latestSubmission: null,
        questions: [],
      })),
      acceptPhaseRecommendation: vi.fn().mockReturnValue(of({})),
    };
    studentClient = {
      getMyPlans: vi.fn(),
      getMySchedule: vi.fn(),
      getMyWeekSchedule: vi.fn().mockReturnValue(of(weekSchedule)),
      getMyPlanProgression: vi.fn().mockReturnValue(of([])),
      progressMyPlanEnrollment: vi.fn().mockReturnValue(of({})),
      updateMyTrainingDays: vi.fn().mockReturnValue(of({
        id: 'replacement-1',
        studentId: 'student-1',
        planId: 'plan-1',
        startDate: '2026-12-12T00:00:00Z',
        endDate: '2027-02-01T00:00:00Z',
        selectedTrainingDays: [2, 4, 6],
        status: 'Active',
      })),
    };

    await TestBed.configureTestingModule({
      imports: [StudentHomeComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: auth },
        { provide: OnboardingClient, useValue: onboardingClient },
        { provide: StudentClient, useValue: studentClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(StudentHomeComponent);
    fixture.detectChanges();
  }

  it('shows every workout scheduled today and starts one with its occurrence date', async () => {
    const planResponse = new Subject<StudentPlanDto[]>();
    const scheduleResponse = new Subject<StudentScheduleDto>();
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    studentClient.getMyPlans.mockReturnValue(planResponse);
    studentClient.getMySchedule.mockReturnValue(scheduleResponse);
    createComponent();

    expect(fixture.componentInstance.isLoading()).toBe(true);
    planResponse.next(plans);
    planResponse.complete();
    scheduleResponse.next(todaySchedule);
    scheduleResponse.complete();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('.student-home__workout')).toHaveLength(2);
    expect(fixture.nativeElement.textContent).toContain('Lower Body');
    expect(fixture.nativeElement.textContent).toContain('Completed');

    await fixture.componentInstance.startWorkout(todaySchedule.workouts[0]);
    expect(navigate).toHaveBeenCalledWith(
      ['/student/workouts', 'enrollment-1', 'workout-1'],
      { queryParams: { scheduledDate: '2026-12-12' } },
    );
  });

  it('labels an interrupted occurrence Resume using its session draft', () => {
    globalThis.sessionStorage.setItem(
      'workout-draft:enrollment-1:workout-1:2026-12-12',
      JSON.stringify({ sets: [], notes: 'Draft' }),
    );
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    createComponent();

    expect(fixture.nativeElement.textContent).toContain('Resume');
  });

  it('shows next upcoming when nothing is scheduled today', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(
      of({ ...todaySchedule, hasWorkoutToday: false, localDate: '2026-12-13' }),
    );
    createComponent();

    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('Next workout');
    expect(fixture.nativeElement.textContent).toContain('Coming up');
  });

  it('renders seven local Monday-based days and navigates by occurrence status', async () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    studentClient.getMyWeekSchedule.mockReturnValue(of({
      startDate: '2026-12-07',
      endDate: '2026-12-13',
      days: [
        {
          date: '2026-12-07',
          workouts: [
            { ...todaySchedule.workouts[0], scheduledDate: '2026-12-07', status: 'Completed' },
          ],
        },
        {
          date: '2026-12-09',
          workouts: [
            { ...todaySchedule.workouts[0], scheduledDate: '2026-12-09', status: 'Missed' },
          ],
        },
        {
          date: '2026-12-11',
          workouts: [todaySchedule.workouts[0]],
        },
      ],
    }));
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    createComponent();

    expect(studentClient.getMyWeekSchedule.mock.calls[0][0]).toMatch(/-?12-?07$/);
    expect(studentClient.getMyWeekSchedule.mock.calls[0][1]).toMatch(/-?12-?13$/);
    expect(fixture.nativeElement.querySelectorAll('.student-home__day')).toHaveLength(7);
    expect(fixture.nativeElement.textContent).toContain('Upcoming');
    expect(fixture.nativeElement.textContent).toContain('Completed');
    expect(fixture.nativeElement.textContent).toContain('Missed');

    await fixture.componentInstance.openCalendarWorkout({
      ...todaySchedule.workouts[0],
      status: 'Completed',
    });
    expect(navigate).toHaveBeenCalledWith(['/student/history'], {
      queryParams: { scheduledDate: '2026-12-12' },
    });
  });

  it('loads previous, today, and next weeks from local Monday starts', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    createComponent();
    fixture.componentInstance.previousWeek();
    const previous = studentClient.getMyWeekSchedule.mock.calls.at(-1);
    fixture.componentInstance.showToday();
    const today = studentClient.getMyWeekSchedule.mock.calls.at(-1);
    fixture.componentInstance.nextWeek();
    const next = studentClient.getMyWeekSchedule.mock.calls.at(-1);

    expect(previous).not.toEqual(today);
    expect(next).not.toEqual(today);
  });

  it('offers the linked next phase before the current plan ends', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    studentClient.getMyPlanProgression.mockReturnValue(of([{
      enrollmentId: 'enrollment-1',
      planId: 'plan-1',
      planName: 'Strength Foundations',
      endDate: '2026-12-20',
      daysRemaining: 8,
      isExpired: false,
      action: 'Advance',
      nextPlanId: 'plan-next',
      nextPlanName: 'Strength Build',
      nextStartDate: '2026-12-21',
      selectedTrainingDays: [1, 3, 5],
      requiredTrainingDays: 3,
    }]));
    createComponent();

    expect(fixture.nativeElement.textContent).toContain('Strength Build is next.');
    fixture.componentInstance.advanceProgression();
    expect(studentClient.progressMyPlanEnrollment).toHaveBeenCalledWith('enrollment-1', {
      operationId: expect.any(String),
      choice: 2,
      selectedTrainingDays: [1, 3, 5],
    });
  });

  it('automatically renews an expired plan without a linked phase', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    studentClient.getMyPlanProgression.mockReturnValue(of([{
      enrollmentId: 'enrollment-1',
      planId: 'plan-1',
      planName: 'Strength Foundations',
      endDate: '2026-12-11',
      daysRemaining: 0,
      isExpired: true,
      action: 'Renew',
      nextPlanId: null,
      nextPlanName: null,
      nextStartDate: '2026-12-12',
      selectedTrainingDays: [1, 3, 5],
      requiredTrainingDays: 3,
    }]));
    createComponent();

    expect(studentClient.progressMyPlanEnrollment).toHaveBeenCalledWith('enrollment-1', {
      operationId: expect.any(String),
      choice: 1,
      selectedTrainingDays: [1, 3, 5],
    });
  });

  it('requires explicit acceptance of a coach-approved phase recommendation', () => {
    onboardingClient.getOnboardingStatus.mockReturnValue(of({
      isComplete: false,
      hasSubmission: true,
      requiresOnboarding: false,
      requiresCoachReview: false,
      requiresStudentAcceptance: true,
      lastSubmittedAt: '2026-12-12T18:00:00Z',
      latestSubmission: {
        id: 'submission-phase',
        operationId: 'operation-phase',
        submittedAt: '2026-12-12T18:00:00Z',
        status: 'PhaseStudentAcceptance',
        answers: { primary_goal: 'Build strength' },
        selectedTrainingDays: [1, 3, 5],
        matchedRuleId: 'rule-1',
        matchedPlanId: 'plan-next',
        matchedPlanName: 'Strength Build',
        enrollmentId: null,
      },
      questions: [],
    }));
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    createComponent();

    expect(fixture.nativeElement.textContent).toContain('Strength Build is ready.');
    fixture.componentInstance.acceptPhaseRecommendation();
    expect(onboardingClient.acceptPhaseRecommendation).toHaveBeenCalledWith('submission-phase');
  });

  it('requires the plan frequency and saves student training days through the generated client', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    createComponent();

    fixture.componentInstance.beginTrainingDayEdit(plans[0]);
    fixture.componentInstance.toggleTrainingDay(1, { target: { checked: false } } as unknown as Event);
    fixture.detectChanges();
    expect(fixture.componentInstance.canSaveTrainingDays()).toBe(false);

    fixture.componentInstance.toggleTrainingDay(2, { target: { checked: true } } as unknown as Event);
    fixture.componentInstance.saveTrainingDays(plans[0]);

    expect(studentClient.updateMyTrainingDays).toHaveBeenCalledWith('enrollment-1', {
      selectedTrainingDays: [3, 5, 2],
    });
    expect(fixture.componentInstance.trainingDaysSaved()).toBe(true);
    expect(studentClient.getMyWeekSchedule).toHaveBeenCalledTimes(2);
  });

  it('retains selected training days and shows the error when save fails', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    studentClient.updateMyTrainingDays.mockReturnValue(throwError(() => new Error('network')));
    createComponent();

    fixture.componentInstance.beginTrainingDayEdit(plans[1]);
    fixture.componentInstance.toggleTrainingDay(2, { target: { checked: false } } as unknown as Event);
    fixture.componentInstance.toggleTrainingDay(1, { target: { checked: true } } as unknown as Event);
    fixture.componentInstance.saveTrainingDays(plans[1]);

    expect(fixture.componentInstance.editedTrainingDays()).toEqual([4, 1]);
    expect(fixture.componentInstance.trainingDaysError()).toBe('Server error');
    expect(fixture.componentInstance.editingEnrollmentId()).toBe('enrollment-2');
  });

  it('routes a student with no active plan and incomplete onboarding to the questionnaire', () => {
    studentClient.getMyPlans.mockReturnValue(of([]));
    studentClient.getMySchedule.mockReturnValue(
      of({ localDate: '2026-12-12', hasWorkoutToday: false, workouts: [] }),
    );
    onboardingClient.getOnboardingStatus.mockReturnValue(of({
      isComplete: false,
      hasSubmission: false,
      requiresOnboarding: true,
      requiresCoachReview: false,
      lastSubmittedAt: null,
      latestSubmission: null,
      questions: [],
    }));
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    createComponent();

    expect(navigate).toHaveBeenCalledWith('/student/onboarding');
    expect(studentClient.getMyWeekSchedule).not.toHaveBeenCalled();
  });

  it('shows an empty state without active schedule data after onboarding is complete', () => {
    studentClient.getMyPlans.mockReturnValue(of([]));
    studentClient.getMySchedule.mockReturnValue(
      of({ localDate: '2026-12-12', hasWorkoutToday: false, workouts: [] }),
    );
    createComponent();

    expect(fixture.nativeElement.querySelector('.student-home__empty')?.textContent).toContain(
      'Nothing scheduled yet',
    );
  });

  it('shows a retryable schedule error', () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(throwError(() => new Error('boom')));
    createComponent();

    expect(fixture.nativeElement.querySelector('.student-home__error')?.textContent).toContain(
      'Unable to load your schedule',
    );
  });

  it('navigates to history and signs out', async () => {
    studentClient.getMyPlans.mockReturnValue(of(plans));
    studentClient.getMySchedule.mockReturnValue(of(todaySchedule));
    createComponent();
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    await fixture.componentInstance.showHistory();
    await fixture.componentInstance.showProgress();
    await fixture.componentInstance.logout();

    expect(navigate).toHaveBeenNthCalledWith(1, '/student/history');
    expect(navigate).toHaveBeenNthCalledWith(2, '/student/progress');
    expect(navigate).toHaveBeenNthCalledWith(3, '/login');
    expect(auth.logout).toHaveBeenCalledTimes(1);
  });
});
