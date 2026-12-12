import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import {
  Coach_DashboardClient,
  PlanEnrollmentClient,
  PlanEnrollmentDto,
  StudentRosterItemDto,
  StudentsClient,
  WorkoutPlanItemDto,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';
import { StudentsComponent } from './students.component';

describe('StudentsComponent', () => {
  let fixture: ComponentFixture<StudentsComponent>;
  let studentsClient: { getStudentsRoster: ReturnType<typeof vi.fn> };
  let coachDashboardClient: { getCoachWorkoutPlans: ReturnType<typeof vi.fn> };
  let planEnrollmentClient: { enrollStudentToPlan: ReturnType<typeof vi.fn> };

  const publishedPlan: WorkoutPlanItemDto = {
    id: 'plan-1',
    name: 'Strength Foundations',
    difficulty: 'Beginner',
    durationWeeks: 8,
    trainingFrequencyDaysPerWeek: 3,
    description: 'Three focused strength sessions.',
    enrolledStudentsCount: 4,
    workoutCount: 24,
    isPublished: true,
  };
  const draftPlan: WorkoutPlanItemDto = {
    ...publishedPlan,
    id: 'draft-plan',
    name: 'Unpublished Plan',
    isPublished: false,
  };
  const student: StudentRosterItemDto = {
    id: 'student-1',
    email: 'jamie@example.com',
    firstName: 'Jamie',
    lastName: 'Student',
    activePlanCount: 0,
    lastWorkoutDate: null,
    hasPendingFeedback: false,
    hasUnreadPrs: false,
    activeEnrollments: [],
  };

  beforeEach(async () => {
    studentsClient = { getStudentsRoster: vi.fn().mockReturnValue(of([student])) };
    coachDashboardClient = {
      getCoachWorkoutPlans: vi.fn().mockReturnValue(of([publishedPlan, draftPlan])),
    };
    planEnrollmentClient = { enrollStudentToPlan: vi.fn() };

    await TestBed.configureTestingModule({
      imports: [StudentsComponent],
      providers: [
        { provide: StudentsClient, useValue: studentsClient },
        { provide: Coach_DashboardClient, useValue: coachDashboardClient },
        { provide: PlanEnrollmentClient, useValue: planEnrollmentClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(StudentsComponent);
    fixture.detectChanges();
  }

  function today(daysFromNow = 0): string {
    const date = new Date();
    date.setDate(date.getDate() + daysFromNow);
    return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
  }

  function openAssignment(): void {
    const button = fixture.nativeElement.querySelector(
      '.student-card__assign-button',
    ) as HTMLButtonElement;
    button.click();
    fixture.detectChanges();
  }

  function selectPlan(planId = publishedPlan.id): void {
    const select = fixture.nativeElement.querySelector('select') as HTMLSelectElement;
    select.value = planId;
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  function setTrainingDay(index: number): void {
    const checkboxes = fixture.nativeElement.querySelectorAll(
      '.weekday-option input',
    ) as NodeListOf<HTMLInputElement>;
    const checkbox = checkboxes[index];
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  function saveButton(): HTMLButtonElement {
    return fixture.nativeElement.querySelector('.button--primary');
  }

  it('loads the roster and published plan options while showing the roster loading state', () => {
    const response = new Subject<StudentRosterItemDto[]>();
    studentsClient.getStudentsRoster.mockReturnValue(response);
    createComponent();

    expect(studentsClient.getStudentsRoster).toHaveBeenCalledTimes(1);
    expect(coachDashboardClient.getCoachWorkoutPlans).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.querySelector('.students__loading')?.textContent).toContain(
      'Loading students...',
    );

    response.next([student]);
    response.complete();
    fixture.detectChanges();
    openAssignment();

    const options = Array.from(
      fixture.nativeElement.querySelectorAll('option') as NodeListOf<HTMLOptionElement>,
    ).map(option => option.textContent);
    expect(options.join(' ')).toContain('Strength Foundations');
    expect(options.join(' ')).not.toContain('Unpublished Plan');
  });

  it('shows active enrollment names, date range, selected days, and count', () => {
    studentsClient.getStudentsRoster.mockReturnValue(of([{
      ...student,
      activePlanCount: 1,
      activeEnrollments: [{
        enrollmentId: 'enrollment-1',
        planId: publishedPlan.id,
        planName: publishedPlan.name,
        startDate: `${today()}T00:00:00Z`,
        endDate: `${today(21)}T00:00:00Z`,
        selectedTrainingDays: [1, 3, 5],
      }],
    }]));
    createComponent();

    const enrollment = fixture.nativeElement.querySelector('.enrollment-list__item');
    expect(enrollment.textContent).toContain('Strength Foundations');
    expect(enrollment.textContent).toContain('Mon, Wed, Fri');
    expect(fixture.nativeElement.querySelectorAll('.stat__value')[0]?.textContent).toContain('1');
  });

  it('opens a focused form with a today default and prefills an active plan assignment', () => {
    const startDate = today(2);
    studentsClient.getStudentsRoster.mockReturnValue(of([{
      ...student,
      activePlanCount: 1,
      activeEnrollments: [{
        enrollmentId: 'enrollment-1',
        planId: publishedPlan.id,
        planName: publishedPlan.name,
        startDate: `${startDate}T00:00:00Z`,
        endDate: `${today(30)}T00:00:00Z`,
        selectedTrainingDays: [1, 3, 5],
      }],
    }]));
    createComponent();
    openAssignment();

    const disclosure = fixture.nativeElement.querySelector(
      '.student-card__assign-button',
    ) as HTMLButtonElement;
    expect(disclosure.getAttribute('aria-expanded')).toBe('true');
    selectPlan();

    const dateInput = fixture.nativeElement.querySelector(
      'input[type="date"]',
    ) as HTMLInputElement;
    const checkedDays = fixture.nativeElement.querySelectorAll(
      '.weekday-option input:checked',
    );
    expect(dateInput.value).toBe(startDate);
    expect(dateInput.min).toBe(today());
    expect(checkedDays).toHaveLength(3);
  });

  it('advances a past active assignment start date to today when revising it', () => {
    studentsClient.getStudentsRoster.mockReturnValue(of([{
      ...student,
      activePlanCount: 1,
      activeEnrollments: [{
        enrollmentId: 'enrollment-1',
        planId: publishedPlan.id,
        planName: publishedPlan.name,
        startDate: `${today(-5)}T00:00:00Z`,
        endDate: `${today(21)}T00:00:00Z`,
        selectedTrainingDays: [1, 3, 5],
      }],
    }]));
    createComponent();
    openAssignment();
    selectPlan();

    const dateInput = fixture.nativeElement.querySelector(
      'input[type="date"]',
    ) as HTMLInputElement;
    expect(dateInput.value).toBe(today());
  });

  it('requires exactly the plan frequency of distinct days before enabling save', () => {
    createComponent();
    openAssignment();
    selectPlan();

    setTrainingDay(0);
    setTrainingDay(1);
    expect(saveButton().disabled).toBe(true);

    setTrainingDay(2);
    expect(saveButton().disabled).toBe(false);

    fixture.componentInstance.toggleTrainingDay(1, { target: { checked: true } } as unknown as Event);
    expect(fixture.componentInstance.selectedTrainingDays()).toEqual([1, 2, 3]);
  });

  it('posts the generated command and updates the roster locally after assignment', () => {
    const enrollment: PlanEnrollmentDto = {
      id: 'enrollment-2',
      studentId: student.id,
      planId: publishedPlan.id,
      startDate: `${today()}T00:00:00Z`,
      endDate: `${today(56)}T00:00:00Z`,
      selectedTrainingDays: [1, 3, 5],
      status: 'Active',
    };
    planEnrollmentClient.enrollStudentToPlan.mockReturnValue(of(enrollment));
    createComponent();
    openAssignment();
    selectPlan();
    setTrainingDay(0);
    setTrainingDay(2);
    setTrainingDay(4);
    saveButton().click();
    fixture.detectChanges();

    expect(planEnrollmentClient.enrollStudentToPlan).toHaveBeenCalledWith({
      studentId: student.id,
      workoutPlanId: publishedPlan.id,
      selectedTrainingDays: [1, 3, 5],
      startDate: today(),
    });
    expect(fixture.componentInstance.students()[0].activePlanCount).toBe(1);
    expect(fixture.componentInstance.students()[0].activeEnrollments).toEqual([{
      enrollmentId: enrollment.id,
      planId: enrollment.planId,
      planName: publishedPlan.name,
      startDate: enrollment.startDate,
      endDate: enrollment.endDate,
      selectedTrainingDays: enrollment.selectedTrainingDays,
    }]);
    expect(fixture.nativeElement.querySelector('.assignment-panel')).toBeNull();
    expect(fixture.nativeElement.querySelector('[role="status"]')?.textContent).toContain(
      'assigned',
    );
  });

  it('labels the primary action Update assignment for an active selected plan', () => {
    studentsClient.getStudentsRoster.mockReturnValue(of([{
      ...student,
      activePlanCount: 1,
      activeEnrollments: [{
        enrollmentId: 'enrollment-1',
        planId: publishedPlan.id,
        planName: publishedPlan.name,
        startDate: `${today()}T00:00:00Z`,
        endDate: `${today(56)}T00:00:00Z`,
        selectedTrainingDays: [1, 3, 5],
      }],
    }]));
    createComponent();
    openAssignment();
    selectPlan();

    expect(saveButton().textContent).toContain('Update assignment');
  });

  it('retains selected values and shows an error when save fails', () => {
    planEnrollmentClient.enrollStudentToPlan.mockReturnValue(
      throwError(() => new Error('save failed')),
    );
    createComponent();
    openAssignment();
    selectPlan();
    setTrainingDay(0);
    setTrainingDay(2);
    setTrainingDay(4);
    saveButton().click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.assignment-panel')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.assignment-panel__error')?.textContent).toContain(
      'Server error',
    );
    expect(fixture.componentInstance.selectedTrainingDays()).toEqual([1, 3, 5]);
    expect(fixture.componentInstance.startDate()).toBe(today());
    expect(fixture.componentInstance.selectedPlanId()).toBe(publishedPlan.id);
  });

  it('retries the roster after a load error', () => {
    studentsClient.getStudentsRoster
      .mockReturnValueOnce(throwError(() => new Error('load failed')))
      .mockReturnValueOnce(of([student]));
    createComponent();

    const retryButton = fixture.nativeElement.querySelector(
      '.students__error button',
    ) as HTMLButtonElement;
    retryButton.click();
    fixture.detectChanges();

    expect(studentsClient.getStudentsRoster).toHaveBeenCalledTimes(2);
    expect(fixture.nativeElement.querySelector('.student-card')).not.toBeNull();
  });

  it('shows a no-plans state when all available plans are drafts', () => {
    coachDashboardClient.getCoachWorkoutPlans.mockReturnValue(of([draftPlan]));
    createComponent();
    openAssignment();

    expect(fixture.nativeElement.querySelector('.assignment-panel__status')?.textContent).toContain(
      'No published plans are available.',
    );
    expect(fixture.nativeElement.querySelector('select')).toBeNull();
  });

  describe('getLastWorkoutDisplay', () => {
    it('formats never, today, yesterday, and older dates', () => {
      studentsClient.getStudentsRoster.mockReturnValue(of([]));
      createComponent();
      const component = fixture.componentInstance;
      const yesterday = new Date();
      yesterday.setDate(yesterday.getDate() - 1);
      const older = new Date();
      older.setDate(older.getDate() - 30);

      expect(component.getLastWorkoutDisplay(null)).toBe('Never');
      expect(component.getLastWorkoutDisplay(new Date().toISOString())).toBe('Today');
      expect(component.getLastWorkoutDisplay(yesterday.toISOString())).toBe('Yesterday');
      expect(component.getLastWorkoutDisplay(older.toISOString())).toBe(
        older.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }),
      );
    });
  });
});
