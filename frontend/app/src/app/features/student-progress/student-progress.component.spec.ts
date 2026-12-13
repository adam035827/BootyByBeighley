import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ProgressClient, StudentProgressDto } from '../../core/api/api';
import { ErrorService } from '../../core/services/error.service';
import { StudentProgressComponent } from './student-progress.component';

const progress: StudentProgressDto = {
  workoutsCompleted: 8,
  workoutsMissed: 1,
  personalRecords: 2,
  movements: [
    {
      movementId: 'movement-1',
      movementName: 'Back Squat',
      maxWeightKg: 90,
      achievedAt: '2026-12-10T12:00:00Z',
      history: [
        { date: '2026-12-03', maxWeightKg: 82.5, bestReps: 8 },
        { date: '2026-12-10', maxWeightKg: 90, bestReps: 5 },
      ],
    },
    {
      movementId: 'movement-2',
      movementName: 'Bench Press',
      maxWeightKg: 60,
      achievedAt: '2026-12-08T12:00:00Z',
      history: [{ date: '2026-12-08', maxWeightKg: 60, bestReps: 6 }],
    },
  ],
};

describe('StudentProgressComponent', () => {
  let fixture: ComponentFixture<StudentProgressComponent>;
  let progressClient: { getMyProgress: ReturnType<typeof vi.fn> };
  let router: Router;

  beforeEach(async () => {
    progressClient = { getMyProgress: vi.fn().mockReturnValue(of(progress)) };
    await TestBed.configureTestingModule({
      imports: [StudentProgressComponent],
      providers: [
        provideRouter([]),
        { provide: ProgressClient, useValue: progressClient },
        { provide: ErrorService, useValue: { extractMessage: vi.fn().mockReturnValue('Server error') } },
      ],
    }).compileComponents();
    router = TestBed.inject(Router);
  });

  function createComponent(): void {
    fixture = TestBed.createComponent(StudentProgressComponent);
    fixture.detectChanges();
  }

  it('renders summary, current record, and chronological movement history', () => {
    createComponent();

    expect(fixture.nativeElement.textContent).toContain('8');
    expect(fixture.nativeElement.textContent).toContain('90');
    expect(fixture.nativeElement.textContent).toContain('82.5');
    expect(fixture.nativeElement.querySelectorAll('.student-progress__bar')).toHaveLength(2);
  });

  it('switches the chart to the selected movement', () => {
    createComponent();
    fixture.componentInstance.selectMovement({ target: { value: 'movement-2' } } as unknown as Event);
    fixture.detectChanges();

    expect(fixture.componentInstance.selectedMovement()?.movementName).toBe('Bench Press');
    expect(fixture.nativeElement.querySelectorAll('.student-progress__bar')).toHaveLength(1);
  });

  it('shows the empty state when no weighted records exist', () => {
    progressClient.getMyProgress.mockReturnValue(of({
      workoutsCompleted: 0,
      workoutsMissed: 0,
      personalRecords: 0,
      movements: [],
    }));
    createComponent();

    expect(fixture.nativeElement.textContent).toContain('Weighted sets become progress.');
  });

  it('shows a retryable error', () => {
    progressClient.getMyProgress.mockReturnValue(throwError(() => new Error('network')));
    createComponent();

    expect(fixture.nativeElement.querySelector('.student-progress__error')?.textContent).toContain('Server error');
  });

  it('returns to student home', async () => {
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    createComponent();

    await fixture.componentInstance.backHome();

    expect(navigate).toHaveBeenCalledWith('/student');
  });
});
