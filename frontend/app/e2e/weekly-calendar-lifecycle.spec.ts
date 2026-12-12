import { expect, Page, test } from '@playwright/test';

test.use({ viewport: { width: 375, height: 812 } });

test('student navigates a compact week and opens saved or upcoming occurrences', async ({ page }) => {
  let weekRequests = 0;
  await mockAuth(page, 'Student');
  await page.route('**/api/v1/my/plans', route =>
    route.fulfill({
      contentType: 'application/json',
      json: [
        {
          enrollmentId: 'enrollment-1',
          planId: 'plan-1',
          name: 'Strength Foundations',
          startDate: '2026-12-01T00:00:00Z',
          plannedEndDate: '2027-01-01T00:00:00Z',
          trainingDays: [1, 3, 5],
          workouts: [],
        },
      ],
    }),
  );
  await page.route('**/api/v1/my/schedule?*', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        localDate: '2026-12-12',
        hasWorkoutToday: true,
        workouts: [workout('2026-12-12', null)],
      },
    }),
  );
  await page.route('**/api/v1/my/schedule/week?*', route => {
    weekRequests += 1;
    const startDate = new URL(route.request().url()).searchParams.get('startDate') ?? '2026-12-07';
    const first = new Date(`${startDate}T12:00:00`);
    const dateAt = (offset: number) => {
      const date = new Date(first);
      date.setDate(date.getDate() + offset);
      return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
    };
    return route.fulfill({
      contentType: 'application/json',
      json: {
        startDate,
        endDate: dateAt(6),
        days: [
          { date: dateAt(0), workouts: [workout(dateAt(0), 'Completed')] },
          { date: dateAt(2), workouts: [workout(dateAt(2), 'Missed')] },
          { date: dateAt(4), workouts: [workout(dateAt(4), null)] },
        ],
      },
    });
  });
  await page.route('**/api/v1/my/workout-history', route =>
    route.fulfill({ contentType: 'application/json', json: [] }),
  );
  await page.route('**/api/v1/my/plan-enrollments/**/workouts/**', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        workoutId: 'workout-1',
        planEnrollmentId: 'enrollment-1',
        name: 'Lower Body',
        description: 'Controlled strength work.',
        estimatedDurationMinutes: 35,
        previouslyCompletedAt: null,
        movements: [],
      },
    }),
  );

  await page.goto('/student');
  const calendar = page.locator('.student-home__calendar');
  await expect(calendar.locator('.student-home__day')).toHaveCount(7);
  await expect(calendar.getByRole('button', { name: /Completed/ })).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Missed/ })).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Upcoming/ })).toBeVisible();

  await page.getByRole('button', { name: 'Previous week' }).click();
  await expect.poll(() => weekRequests).toBe(2);
  await page.getByRole('button', { name: 'Next week' }).click();
  await expect.poll(() => weekRequests).toBe(3);
  await page.getByRole('button', { name: 'Today', exact: true }).click();
  await expect.poll(() => weekRequests).toBe(4);

  await calendar.getByRole('button', { name: /Completed/ }).click();
  await expect(page).toHaveURL(/\/student\/history/);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});

test('coach pauses, resumes, swaps, and archives an enrollment at phone width', async ({ page }) => {
  const state = {
    enrollments: [
      {
        enrollmentId: 'enrollment-1',
        planId: 'plan-1',
        planName: 'Strength Foundations',
        startDate: '2026-11-01T00:00:00Z',
        endDate: '2027-01-01T00:00:00Z',
        selectedTrainingDays: [1, 3, 5],
        status: 'Active',
      },
    ],
  };
  let swapRequest: { body: Record<string, unknown>; csrfToken: string | null } | null = null;

  await mockAuth(page, 'Coach');
  await page.route('**/api/v1/coach/students', route =>
    route.fulfill({
      contentType: 'application/json',
      json: [
        {
          id: 'student-1',
          email: 'jamie@example.com',
          firstName: 'Jamie',
          lastName: 'Student',
          activePlanCount: 1,
          lastWorkoutDate: null,
          hasPendingFeedback: false,
          hasUnreadPrs: false,
          activeEnrollments: state.enrollments
            .filter(enrollment => enrollment.status === 'Active')
            .map(enrollment => ({
              enrollmentId: enrollment.enrollmentId,
              planId: enrollment.planId,
              planName: enrollment.planName,
              startDate: enrollment.startDate,
              endDate: enrollment.endDate,
              selectedTrainingDays: enrollment.selectedTrainingDays,
            })),
        },
      ],
    }),
  );
  await page.route('**/api/v1/coach/plans', route =>
    route.fulfill({
      contentType: 'application/json',
      json: [
        plan('plan-1', 'Strength Foundations', 3),
        plan('plan-2', 'Conditioning', 2),
      ],
    }),
  );
  await page.route('**/api/v1/plan-enrollments/students/student-1', route =>
    route.fulfill({ contentType: 'application/json', json: state.enrollments }),
  );
  await page.route('**/api/v1/plan-enrollments/enrollment-1/pause', route => {
    state.enrollments[0].status = 'Paused';
    return route.fulfill({ contentType: 'application/json', json: lifecycle('Paused') });
  });
  await page.route('**/api/v1/plan-enrollments/enrollment-1/resume', route => {
    state.enrollments[0].status = 'Active';
    return route.fulfill({ contentType: 'application/json', json: lifecycle('Active') });
  });
  await page.route('**/api/v1/plan-enrollments/enrollment-1/swap', route => {
    swapRequest = {
      body: route.request().postDataJSON() as Record<string, unknown>,
      csrfToken: route.request().headers()['x-csrf-token'] ?? null,
    };
    state.enrollments[0].status = 'Archived';
    state.enrollments.push({
      enrollmentId: 'enrollment-2',
      planId: 'plan-2',
      planName: 'Conditioning',
      startDate: `${String(swapRequest.body.startDate).slice(0, 10)}T00:00:00Z`,
      endDate: '2027-02-01T00:00:00Z',
      selectedTrainingDays: swapRequest.body.selectedTrainingDays as number[],
      status: 'Active',
    });
    return route.fulfill({
      contentType: 'application/json',
      json: {
        id: 'enrollment-2',
        studentId: 'student-1',
        planId: 'plan-2',
        startDate: state.enrollments[1].startDate,
        endDate: state.enrollments[1].endDate,
        selectedTrainingDays: state.enrollments[1].selectedTrainingDays,
        status: 'Active',
      },
    });
  });
  await page.route('**/api/v1/plan-enrollments/enrollment-2/archive', route => {
    state.enrollments[1].status = 'Archived';
    return route.fulfill({
      contentType: 'application/json',
      json: {
        id: 'enrollment-2',
        studentId: 'student-1',
        planId: 'plan-2',
        status: 'Archived',
        completedAt: null,
      },
    });
  });

  await page.goto('/coach/students');
  await page.getByRole('button', { name: 'Manage plans' }).click();
  await expect(page.getByText('Loading all enrollments...')).toBeHidden();
  await page.getByRole('button', { name: 'Pause' }).click();
  await expect(page.locator('.enrollment-status').filter({ hasText: 'Paused' })).toBeVisible();
  await page.getByRole('button', { name: 'Resume' }).click();
  await expect(page.locator('.enrollment-status').filter({ hasText: 'Active' })).toBeVisible();

  await page.getByRole('button', { name: 'Swap' }).click();
  await page.getByLabel('Workout plan').selectOption('plan-2');
  await page.getByLabel('Monday').check();
  await page.getByLabel('Thursday').check();
  await expect(page.getByText(/Effective date/)).toBeVisible();
  await page.getByRole('button', { name: 'Swap plan', exact: true }).click();
  await expect(page.getByRole('status')).toContainText('Conditioning swapped');
  expect(swapRequest?.csrfToken).toBe('e2e-csrf');
  expect(swapRequest?.body).toEqual({
    workoutPlanId: 'plan-2',
    selectedTrainingDays: [1, 4],
    startDate: expect.any(String),
  });

  await page.getByRole('button', { name: 'Manage plans' }).click();
  const activeEnrollment = page.locator('.enrollment-detail-list__item').filter({ hasText: 'Conditioning' });
  await activeEnrollment.getByRole('button', { name: 'Archive' }).click();
  await expect(page.getByRole('alertdialog')).toBeVisible();
  await page.getByRole('button', { name: 'Archive plan' }).click();
  await expect(activeEnrollment.locator('.enrollment-status')).toHaveText('Archived');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});

async function mockAuth(page: Page, role: 'Student' | 'Coach'): Promise<void> {
  await page.route('**/api/v1/auth/me', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        id: `${role.toLowerCase()}-1`,
        email: `${role.toLowerCase()}@example.com`,
        name: role === 'Student' ? 'Jamie Student' : 'Coach Beighley',
        role,
      },
    }),
  );
  await page.route('**/api/v1/auth/csrf', route =>
    route.fulfill({
      contentType: 'application/json',
      json: { headerName: 'X-CSRF-TOKEN', requestToken: 'e2e-csrf' },
    }),
  );
}

function workout(scheduledDate: string, status: string | null): Record<string, unknown> {
  return {
    planEnrollmentId: 'enrollment-1',
    planId: 'plan-1',
    workoutId: 'workout-1',
    scheduledDate,
    planName: 'Strength Foundations',
    workoutName: 'Lower Body',
    estimatedDurationMinutes: 35,
    movementCount: 4,
    status,
  };
}

function plan(id: string, name: string, trainingFrequencyDaysPerWeek: number): Record<string, unknown> {
  return {
    id,
    name,
    difficulty: 'Beginner',
    durationWeeks: 8,
    trainingFrequencyDaysPerWeek,
    description: `${name} description`,
    enrolledStudentsCount: 1,
    workoutCount: 24,
    isPublished: true,
  };
}

function lifecycle(status: string): Record<string, unknown> {
  return {
    id: 'enrollment-1',
    studentId: 'student-1',
    planId: 'plan-1',
    status,
    completedAt: status === 'Completed' ? '2026-12-12T12:00:00Z' : null,
  };
}
