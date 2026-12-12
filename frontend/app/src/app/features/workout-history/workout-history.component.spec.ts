import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { StudentClient, WorkoutHistoryEntryDto } from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';
import { WorkoutHistoryComponent } from './workout-history.component';

const history: WorkoutHistoryEntryDto[] = [
  {
    id: 'log-1',
    date: '2026-12-12',
    loggedAt: '2026-12-12T12:00:00Z',
    workoutName: 'Lower Body Strength',
    planName: 'Strength Foundations',
    status: 'Completed',
    estimatedDurationMinutes: 35,
    missedReason: null,
    notes: 'Felt controlled.',
    feedback: { difficultyRating: 4, comment: 'Good pace' },
    movements: [
      {
        movementName: 'Goblet Squat',
        setNumber: 1,
        repsCompleted: 9,
        weightUsed: 30,
        durationSeconds: 45,
      },
    ],
  },
  {
    id: 'log-2',
    date: '2026-12-10',
    loggedAt: '2026-12-10T12:00:00Z',
    workoutName: 'Conditioning',
    planName: 'Cardio Plan',
    status: 'Missed',
    estimatedDurationMinutes: 25,
    missedReason: 'Unwell',
    notes: 'Rested instead.',
    feedback: null,
    movements: [],
  },
];

describe('WorkoutHistoryComponent', () => {
  let fixture: ComponentFixture<WorkoutHistoryComponent>;
  let studentClient: { getMyWorkoutHistory: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    studentClient = { getMyWorkoutHistory: vi.fn() };
    await TestBed.configureTestingModule({
      imports: [WorkoutHistoryComponent],
      providers: [
        provideRouter([]),
        { provide: StudentClient, useValue: studentClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
  });

  it('renders completed and missed details including actual sets, notes, and feedback', () => {
    studentClient.getMyWorkoutHistory.mockReturnValue(of(history));
    fixture = TestBed.createComponent(WorkoutHistoryComponent);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent;
    expect(text).toContain('Lower Body Strength');
    expect(text).toContain('Goblet Squat · Set 1');
    expect(text).toContain('9 reps');
    expect(text).toContain('30 kg');
    expect(text).toContain('Felt controlled.');
    expect(text).toContain('Feedback sent · 4/5');
    expect(text).toContain('Unwell');
    expect(text).toContain('Missed');
  });

  it('shows retryable loading errors', () => {
    studentClient.getMyWorkoutHistory.mockReturnValue(throwError(() => new Error('network')));
    fixture = TestBed.createComponent(WorkoutHistoryComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain(
      'Unable to load your workout history',
    );
  });
});
