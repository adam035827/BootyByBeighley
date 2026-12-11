import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { StudentRosterItemDto, StudentsClient } from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';
import { StudentsComponent } from './students.component';

describe('StudentsComponent', () => {
  let fixture: ComponentFixture<StudentsComponent>;
  let studentsClient: { getStudentsRoster: ReturnType<typeof vi.fn> };

  const student: StudentRosterItemDto = {
    id: 'student-1',
    email: 'jamie@example.com',
    firstName: 'Jamie',
    lastName: 'Student',
    activePlanCount: 2,
    lastWorkoutDate: null,
    hasPendingFeedback: false,
    hasUnreadPrs: false,
  };

  function daysAgo(days: number): Date {
    const date = new Date();
    date.setDate(date.getDate() - days);
    return date;
  }

  beforeEach(async () => {
    studentsClient = { getStudentsRoster: vi.fn() };

    await TestBed.configureTestingModule({
      imports: [StudentsComponent],
      providers: [
        { provide: StudentsClient, useValue: studentsClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(StudentsComponent);
    fixture.detectChanges();
  }

  it('requests the coach roster once on init and shows the loading state until it responds', () => {
    const response = new Subject<StudentRosterItemDto[]>();
    studentsClient.getStudentsRoster.mockReturnValue(response);
    createComponent();

    expect(studentsClient.getStudentsRoster).toHaveBeenCalledTimes(1);
    expect(fixture.componentInstance.isLoading()).toBe(true);
    expect(fixture.nativeElement.querySelector('.students__loading')?.textContent).toContain(
      'Loading students...',
    );

    response.next([]);
    response.complete();
    fixture.detectChanges();

    expect(fixture.componentInstance.isLoading()).toBe(false);
    expect(fixture.nativeElement.querySelector('.students__loading')).toBeNull();
  });

  it('renders the roster returned by the API', () => {
    studentsClient.getStudentsRoster.mockReturnValue(of([
      student,
      {
        ...student,
        id: 'student-2',
        email: 'alex@example.com',
        firstName: 'Alex',
        lastName: 'Lifter',
        activePlanCount: 1,
        hasPendingFeedback: true,
        hasUnreadPrs: true,
      },
    ]));
    createComponent();

    const cards = fixture.nativeElement.querySelectorAll('.student-card');
    expect(cards).toHaveLength(2);
    expect(cards[0].querySelector('.student-card__title')?.textContent).toContain('Jamie Student');
    expect(cards[0].querySelector('.student-card__email')?.textContent).toContain('jamie@example.com');
    expect(cards[0].querySelectorAll('.stat__value')[0]?.textContent).toContain('2');
    expect(cards[0].querySelectorAll('.badge')).toHaveLength(0);
    expect(cards[1].querySelector('.badge--feedback')?.textContent).toContain('Feedback');
    expect(cards[1].querySelector('.badge--pr')?.textContent).toContain('New PR');
    expect(fixture.nativeElement.querySelector('.students__empty')).toBeNull();
    expect(fixture.nativeElement.querySelector('.students__error')).toBeNull();
  });

  it('renders the relative last workout date for each student', () => {
    studentsClient.getStudentsRoster.mockReturnValue(of([
      { ...student, lastWorkoutDate: daysAgo(1).toISOString() },
    ]));
    createComponent();

    expect(fixture.nativeElement.querySelectorAll('.stat__value')[1]?.textContent).toContain('Yesterday');
  });

  it('shows the empty state when the roster is empty', () => {
    studentsClient.getStudentsRoster.mockReturnValue(of([]));
    createComponent();

    expect(fixture.componentInstance.students()).toEqual([]);
    expect(fixture.nativeElement.querySelector('.students__empty')?.textContent).toContain(
      'No students enrolled yet.',
    );
    expect(fixture.nativeElement.querySelectorAll('.student-card')).toHaveLength(0);
  });

  it('shows the error state when the request fails', () => {
    studentsClient.getStudentsRoster.mockReturnValue(throwError(() => new Error('boom')));
    createComponent();

    expect(fixture.componentInstance.isLoading()).toBe(false);
    expect(fixture.componentInstance.error()).toBe('Failed to load students: Server error');
    expect(fixture.nativeElement.querySelector('.students__error')?.textContent).toContain(
      'Failed to load students: Server error',
    );
    expect(fixture.nativeElement.querySelector('.students__empty')).toBeNull();
    expect(fixture.nativeElement.querySelectorAll('.student-card')).toHaveLength(0);
  });

  describe('getLastWorkoutDisplay', () => {
    let component: StudentsComponent;

    beforeEach(() => {
      studentsClient.getStudentsRoster.mockReturnValue(of([]));
      createComponent();
      component = fixture.componentInstance;
    });

    it('returns "Never" when there is no date', () => {
      expect(component.getLastWorkoutDisplay(null)).toBe('Never');
      expect(component.getLastWorkoutDisplay('')).toBe('Never');
    });

    it('returns "Today" for a date earlier today', () => {
      expect(component.getLastWorkoutDisplay(new Date().toISOString())).toBe('Today');
    });

    it('returns "Yesterday" for a date one day ago', () => {
      expect(component.getLastWorkoutDisplay(daysAgo(1).toISOString())).toBe('Yesterday');
    });

    it('falls back to a formatted date for older workouts', () => {
      const older = daysAgo(30);

      expect(component.getLastWorkoutDisplay(older.toISOString())).toBe(
        older.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }),
      );
    });
  });
});
