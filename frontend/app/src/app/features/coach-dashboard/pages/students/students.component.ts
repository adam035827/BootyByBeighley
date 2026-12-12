import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  Coach_DashboardClient,
  EnrollStudentToPlanCommand,
  PlanEnrollmentClient,
  PlanEnrollmentLifecycleDto,
  StudentActiveEnrollmentDto,
  StudentPlanEnrollmentDto,
  StudentRosterItemDto,
  StudentsClient,
  SwapPlanEnrollmentRequest,
  WorkoutPlanItemDto,
} from '../../../../core/api/api';
import { ErrorService } from '../../../../core/services/error.service';

@Component({
  selector: 'app-students',
  standalone: true,
  imports: [],
  templateUrl: './students.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StudentsComponent implements OnInit {
  private readonly studentsClient = inject(StudentsClient);
  private readonly coachDashboardClient = inject(Coach_DashboardClient);
  private readonly planEnrollmentClient = inject(PlanEnrollmentClient);
  private readonly errorService = inject(ErrorService);
  private readonly destroyRef = inject(DestroyRef);

  readonly students = signal<StudentRosterItemDto[]>([]);
  readonly publishedPlans = signal<WorkoutPlanItemDto[]>([]);
  readonly isLoading = signal(true);
  readonly arePlansLoading = signal(true);
  readonly error = signal<string | null>(null);
  readonly plansError = signal<string | null>(null);
  readonly assignmentStudentId = signal<string | null>(null);
  readonly selectedPlanId = signal('');
  readonly startDate = signal(this.todayString());
  readonly selectedTrainingDays = signal<number[]>([]);
  readonly isSaving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);
  readonly studentEnrollments = signal<StudentPlanEnrollmentDto[]>([]);
  readonly areEnrollmentsLoading = signal(false);
  readonly enrollmentsError = signal<string | null>(null);
  readonly lifecycleEnrollmentId = signal<string | null>(null);
  readonly lifecycleError = signal<string | null>(null);
  readonly lifecycleConfirmation = signal<{
    enrollment: StudentPlanEnrollmentDto;
    action: 'complete' | 'archive';
  } | null>(null);
  readonly assignmentMode = signal<'assign' | 'swap'>('assign');
  readonly swapSourceEnrollment = signal<StudentPlanEnrollmentDto | null>(null);
  readonly today = this.todayString();
  readonly weekdays = [
    { value: 1, short: 'Mon', name: 'Monday' },
    { value: 2, short: 'Tue', name: 'Tuesday' },
    { value: 3, short: 'Wed', name: 'Wednesday' },
    { value: 4, short: 'Thu', name: 'Thursday' },
    { value: 5, short: 'Fri', name: 'Friday' },
    { value: 6, short: 'Sat', name: 'Saturday' },
    { value: 0, short: 'Sun', name: 'Sunday' },
  ];

  readonly selectedPlan = computed(() =>
    this.publishedPlans().find(plan => plan.id === this.selectedPlanId()) ?? null,
  );
  readonly activeEnrollment = computed(() =>
    this.assignmentStudent()
      ?.activeEnrollments.find(enrollment => enrollment.planId === this.selectedPlanId()) ?? null,
  );
  readonly assignmentActionLabel = computed(() => {
    if (this.assignmentMode() === 'swap') return 'Swap plan';
    return this.activeEnrollment() ? 'Update assignment' : 'Assign plan';
  });
  readonly canSaveAssignment = computed(() => {
    const plan = this.selectedPlan();
    const selectedDays = this.selectedTrainingDays();
    const isValidSwap = this.assignmentMode() !== 'swap'
      || (this.swapSourceEnrollment() !== null
        && plan?.id !== this.swapSourceEnrollment()?.planId);
    return !!plan
      && this.assignmentStudentId() !== null
      && this.startDate() >= this.today
      && selectedDays.length === plan.trainingFrequencyDaysPerWeek
      && new Set(selectedDays).size === plan.trainingFrequencyDaysPerWeek
      && isValidSwap
      && !this.isSaving();
  });

  ngOnInit(): void {
    this.loadRoster();
    this.loadPublishedPlans();
  }

  loadRoster(): void {
    this.isLoading.set(true);
    this.error.set(null);
    this.studentsClient.getStudentsRoster()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => {
          this.students.set(data);
          this.isLoading.set(false);
        },
        error: error => {
          this.error.set(`Failed to load students: ${this.errorService.extractMessage(error)}`);
          this.isLoading.set(false);
        },
      });
  }

  loadPublishedPlans(): void {
    this.arePlansLoading.set(true);
    this.plansError.set(null);
    this.coachDashboardClient.getCoachWorkoutPlans()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: plans => {
          this.publishedPlans.set(plans.filter(plan => plan.isPublished));
          this.arePlansLoading.set(false);
        },
        error: error => {
          this.plansError.set(`Failed to load plans: ${this.errorService.extractMessage(error)}`);
          this.arePlansLoading.set(false);
        },
      });
  }

  openAssignment(student: StudentRosterItemDto): void {
    if (this.assignmentStudentId() === student.id) {
      this.closeAssignment();
      return;
    }

    this.assignmentStudentId.set(student.id);
    this.resetAssignmentForm();
    this.studentEnrollments.set([]);
    this.enrollmentsError.set(null);
    this.lifecycleError.set(null);
    this.successMessage.set(null);
    this.loadStudentEnrollments(student.id);
  }

  closeAssignment(): void {
    if (this.isSaving()) return;
    this.assignmentStudentId.set(null);
    this.studentEnrollments.set([]);
    this.saveError.set(null);
    this.lifecycleError.set(null);
    this.lifecycleConfirmation.set(null);
    this.resetAssignmentForm();
  }

  loadStudentEnrollments(studentId: string): void {
    this.areEnrollmentsLoading.set(true);
    this.enrollmentsError.set(null);
    this.planEnrollmentClient.getStudentPlanEnrollments(studentId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: enrollments => {
          this.studentEnrollments.set(enrollments);
          this.areEnrollmentsLoading.set(false);
        },
        error: error => {
          this.enrollmentsError.set(this.errorService.extractMessage(error));
          this.areEnrollmentsLoading.set(false);
        },
      });
  }

  beginAssignment(): void {
    this.assignmentMode.set('assign');
    this.swapSourceEnrollment.set(null);
    this.selectedPlanId.set('');
    this.startDate.set(this.today);
    this.selectedTrainingDays.set([]);
    this.saveError.set(null);
  }

  beginSwap(enrollment: StudentPlanEnrollmentDto): void {
    this.assignmentMode.set('swap');
    this.swapSourceEnrollment.set(enrollment);
    this.selectedPlanId.set('');
    this.startDate.set(this.today);
    this.selectedTrainingDays.set([]);
    this.saveError.set(null);
  }

  onPlanChanged(event: Event): void {
    const planId = (event.target as HTMLSelectElement).value;
    this.selectedPlanId.set(planId);
    this.saveError.set(null);

    const enrollment = this.assignmentMode() === 'assign'
      ? this.assignmentStudent()?.activeEnrollments.find(item => item.planId === planId)
      : null;
    if (enrollment) {
      const existingStartDate = enrollment.startDate.slice(0, 10);
      this.startDate.set(existingStartDate < this.today ? this.today : existingStartDate);
      this.selectedTrainingDays.set([...enrollment.selectedTrainingDays]);
      return;
    }

    this.startDate.set(this.today);
    this.selectedTrainingDays.set([]);
  }

  onStartDateChanged(event: Event): void {
    this.startDate.set((event.target as HTMLInputElement).value);
    this.saveError.set(null);
  }

  toggleTrainingDay(day: number, event: Event): void {
    const isSelected = (event.target as HTMLInputElement).checked;
    this.selectedTrainingDays.update(days =>
      isSelected
        ? [...new Set([...days, day])]
        : days.filter(selectedDay => selectedDay !== day),
    );
    this.saveError.set(null);
  }

  saveAssignment(student: StudentRosterItemDto): void {
    const plan = this.selectedPlan();
    if (!plan || !this.canSaveAssignment()) return;

    const isUpdate = this.activeEnrollment() !== null;
    const command: EnrollStudentToPlanCommand = {
      studentId: student.id,
      workoutPlanId: plan.id,
      selectedTrainingDays: [...this.selectedTrainingDays()].sort((a, b) => a - b),
      startDate: this.startDate(),
    };

    this.isSaving.set(true);
    this.saveError.set(null);
    const swapSource = this.swapSourceEnrollment();
    const request = this.assignmentMode() === 'swap' && swapSource
      ? this.planEnrollmentClient.swapPlanEnrollment(swapSource.enrollmentId, {
          workoutPlanId: command.workoutPlanId,
          selectedTrainingDays: command.selectedTrainingDays,
          startDate: this.today,
        } satisfies SwapPlanEnrollmentRequest)
      : this.planEnrollmentClient.enrollStudentToPlan(command);

    request
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: enrollment => {
          const replacedPlanId = this.assignmentMode() === 'swap' ? swapSource?.planId : null;
          this.students.update(students => students.map(item => {
            if (item.id !== student.id) return item;

            const activeEnrollment: StudentActiveEnrollmentDto = {
              enrollmentId: enrollment.id,
              planId: enrollment.planId,
              planName: plan.name,
              startDate: enrollment.startDate,
              endDate: enrollment.endDate,
              selectedTrainingDays: [...enrollment.selectedTrainingDays],
            };
            const activeEnrollments = [
              ...item.activeEnrollments.filter(existing =>
                existing.planId !== enrollment.planId && existing.planId !== replacedPlanId,
              ),
              activeEnrollment,
            ];

            return {
              ...item,
              activeEnrollments,
              activePlanCount: activeEnrollments.length,
            };
          }));
          this.isSaving.set(false);
          this.assignmentStudentId.set(null);
          this.successMessage.set(
            `${plan.name} ${this.assignmentMode() === 'swap' ? 'swapped' : isUpdate ? 'updated' : 'assigned'} for ${student.firstName} ${student.lastName}.`,
          );
          this.resetAssignmentForm();
        },
        error: error => {
          this.saveError.set(this.errorService.extractMessage(error));
          this.isSaving.set(false);
        },
      });
  }

  requestLifecycleAction(
    enrollment: StudentPlanEnrollmentDto,
    action: 'pause' | 'resume' | 'complete' | 'archive',
  ): void {
    if (action === 'complete' || action === 'archive') {
      this.lifecycleConfirmation.set({ enrollment, action });
      this.lifecycleError.set(null);
      return;
    }
    this.performLifecycleAction(enrollment, action);
  }

  cancelLifecycleConfirmation(): void {
    this.lifecycleConfirmation.set(null);
  }

  confirmLifecycleAction(): void {
    const confirmation = this.lifecycleConfirmation();
    if (!confirmation) return;
    this.performLifecycleAction(confirmation.enrollment, confirmation.action);
  }

  performLifecycleAction(
    enrollment: StudentPlanEnrollmentDto,
    action: 'pause' | 'resume' | 'complete' | 'archive',
  ): void {
    const previousEnrollments = this.studentEnrollments();
    const previousStudents = this.students();
    const optimisticStatus = {
      pause: 'Paused',
      resume: 'Active',
      complete: 'Completed',
      archive: 'Archived',
    }[action];

    this.lifecycleEnrollmentId.set(enrollment.enrollmentId);
    this.lifecycleError.set(null);
    this.applyLifecycleLocally(enrollment, optimisticStatus);

    const request = action === 'pause'
      ? this.planEnrollmentClient.pausePlanEnrollment(enrollment.enrollmentId)
      : action === 'resume'
        ? this.planEnrollmentClient.resumePlanEnrollment(enrollment.enrollmentId)
        : action === 'complete'
          ? this.planEnrollmentClient.completePlanEnrollment(enrollment.enrollmentId)
          : this.planEnrollmentClient.archivePlanEnrollment(enrollment.enrollmentId);

    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: lifecycle => {
        this.applyLifecycleResult(lifecycle);
        this.lifecycleEnrollmentId.set(null);
        this.lifecycleConfirmation.set(null);
        this.successMessage.set(`${enrollment.planName} ${action === 'pause' ? 'paused' : action === 'resume' ? 'resumed' : action === 'complete' ? 'completed' : 'archived'}.`);
      },
      error: error => {
        this.studentEnrollments.set(previousEnrollments);
        this.students.set(previousStudents);
        this.lifecycleEnrollmentId.set(null);
        this.lifecycleConfirmation.set(null);
        this.lifecycleError.set(this.errorService.extractMessage(error));
      },
    });
  }

  getTrainingDaysDisplay(days: number[]): string {
    return this.weekdays
      .filter(day => days.includes(day.value))
      .map(day => day.short)
      .join(', ');
  }

  formatEnrollmentDate(date: string): string {
    return new Date(`${date.slice(0, 10)}T00:00:00`).toLocaleDateString('en-US', {
      month: 'short',
      day: 'numeric',
      year: 'numeric',
    });
  }

  getLastWorkoutDisplay(date: string | null): string {
    if (!date) return 'Never';
    const d = new Date(date);
    const today = new Date();
    const yesterday = new Date(today);
    yesterday.setDate(yesterday.getDate() - 1);

    if (d.toDateString() === today.toDateString()) return 'Today';
    if (d.toDateString() === yesterday.toDateString()) return 'Yesterday';

    return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
  }

  private assignmentStudent(): StudentRosterItemDto | null {
    return this.students().find(student => student.id === this.assignmentStudentId()) ?? null;
  }

  private resetAssignmentForm(): void {
    this.assignmentMode.set('assign');
    this.swapSourceEnrollment.set(null);
    this.selectedPlanId.set('');
    this.startDate.set(this.today);
    this.selectedTrainingDays.set([]);
    this.saveError.set(null);
  }

  private applyLifecycleLocally(enrollment: StudentPlanEnrollmentDto, status: string): void {
    this.studentEnrollments.update(enrollments => enrollments.map(item =>
      item.enrollmentId === enrollment.enrollmentId ? { ...item, status } : item,
    ));
    this.students.update(students => students.map(student => {
      if (student.id !== this.assignmentStudentId()) return student;
      const activeEnrollments = student.activeEnrollments.filter(
        item => item.enrollmentId !== enrollment.enrollmentId,
      );
      if (status === 'Active') {
        activeEnrollments.push({
          enrollmentId: enrollment.enrollmentId,
          planId: enrollment.planId,
          planName: enrollment.planName,
          startDate: enrollment.startDate,
          endDate: enrollment.endDate,
          selectedTrainingDays: [...enrollment.selectedTrainingDays],
        });
      }
      return {
        ...student,
        activeEnrollments,
        activePlanCount: activeEnrollments.length,
      };
    }));
  }

  private applyLifecycleResult(lifecycle: PlanEnrollmentLifecycleDto): void {
    this.studentEnrollments.update(enrollments => enrollments.map(enrollment =>
      enrollment.enrollmentId === lifecycle.id
        ? { ...enrollment, status: lifecycle.status }
        : enrollment,
    ));
  }

  private todayString(): string {
    const today = new Date();
    const month = String(today.getMonth() + 1).padStart(2, '0');
    const day = String(today.getDate()).padStart(2, '0');
    return `${today.getFullYear()}-${month}-${day}`;
  }
}
