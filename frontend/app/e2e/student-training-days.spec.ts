import { expect, Page, test } from '@playwright/test';

test.use({ viewport: { width: 375, height: 812 } });

test('student replaces training days with the exact required count at phone width', async ({
  page,
}) => {
  const state = {
    saved: false,
    plansRequests: 0,
    scheduleRequests: 0,
    weekRequests: 0,
  };
  let updateRequest: {
    url: string;
    body: Record<string, unknown>;
    csrfToken: string | null;
  } | null = null;

  await mockAuthenticatedStudent(page);
  await page.route('**/api/v1/my/plans', route => {
    state.plansRequests += 1;
    return route.fulfill({
      contentType: 'application/json',
      json: [
        {
          enrollmentId: 'enrollment-1',
          planId: 'plan-1',
          name: 'Strength Foundations',
          startDate: '2026-12-01T00:00:00Z',
          plannedEndDate: '2027-02-01T00:00:00Z',
          trainingDays: state.saved ? [2, 4, 6] : [1, 3, 5],
          workouts: [],
        },
      ],
    });
  });
  await page.route('**/api/v1/my/schedule?*', route => {
    state.scheduleRequests += 1;
    const scheduledDate = state.saved ? '2026-12-15' : '2026-12-14';
    return route.fulfill({
      contentType: 'application/json',
      json: {
        localDate: '2026-12-12',
        hasWorkoutToday: false,
        workouts: [workout(scheduledDate, state.saved ? 'Tuesday Strength' : 'Monday Strength')],
      },
    });
  });
  await page.route('**/api/v1/my/schedule/week?*', route => {
    state.weekRequests += 1;
    const startDate = new URL(route.request().url()).searchParams.get('startDate') ?? '2026-12-07';
    const workouts = state.saved
      ? [workout(dateAt(startDate, 1), 'Tuesday Strength'), workout(dateAt(startDate, 3), 'Thursday Strength'), workout(dateAt(startDate, 5), 'Saturday Strength')]
      : [workout(dateAt(startDate, 0), 'Monday Strength'), workout(dateAt(startDate, 2), 'Wednesday Strength'), workout(dateAt(startDate, 4), 'Friday Strength')];
    return route.fulfill({
      contentType: 'application/json',
      json: {
        startDate,
        endDate: dateAt(startDate, 6),
        days: workouts.map(item => ({
          date: item.scheduledDate,
          workouts: [item],
        })),
      },
    });
  });
  await page.route('**/api/v1/my/plan-enrollments/enrollment-1/training-days', route => {
    updateRequest = {
      url: route.request().url(),
      body: route.request().postDataJSON() as Record<string, unknown>,
      csrfToken: route.request().headers()['x-csrf-token'] ?? null,
    };
    state.saved = true;
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      json: {
        id: 'replacement-enrollment-1',
        studentId: 'student-1',
        planId: 'plan-1',
        startDate: '2026-12-12T00:00:00Z',
        endDate: '2027-02-01T00:00:00Z',
        selectedTrainingDays: [2, 4, 6],
        status: 'Active',
      },
    });
  });

  await page.goto('/student');
  const plan = page.locator('.student-home__plan').filter({ hasText: 'Strength Foundations' });
  const calendar = page.locator('.student-home__calendar');
  await expect(plan.getByText('Mon · Wed · Fri')).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Monday Strength/ })).toBeVisible();

  await plan.getByRole('button', { name: 'Edit training days' }).click();
  const saveDays = plan.getByRole('button', { name: 'Save days' });
  await expect(plan.getByText('3/3')).toBeVisible();
  await expect(saveDays).toBeEnabled();

  await plan.getByLabel('Mon', { exact: true }).uncheck();
  await expect(plan.getByText('2/3')).toBeVisible();
  await expect(saveDays).toBeDisabled();
  await plan.getByLabel('Tue', { exact: true }).check();
  await expect(plan.getByText('3/3')).toBeVisible();
  await expect(saveDays).toBeEnabled();

  await plan.getByLabel('Wed', { exact: true }).uncheck();
  await plan.getByLabel('Thu', { exact: true }).check();
  await plan.getByLabel('Fri', { exact: true }).uncheck();
  await plan.getByLabel('Sat', { exact: true }).check();
  await expect(plan.locator('input:checked')).toHaveCount(3);
  await expect(plan.getByLabel('Tue', { exact: true })).toBeChecked();
  await expect(plan.getByLabel('Thu', { exact: true })).toBeChecked();
  await expect(plan.getByLabel('Sat', { exact: true })).toBeChecked();

  const updateResponsePromise = page.waitForResponse(
    response =>
      response.request().method() === 'PUT' &&
      new URL(response.url()).pathname ===
        '/api/v1/my/plan-enrollments/enrollment-1/training-days',
  );
  await saveDays.click();
  const updateResponse = await updateResponsePromise;

  expect(updateResponse.status()).toBe(200);
  expect(new URL(updateRequest?.url ?? '').pathname).toBe(
    '/api/v1/my/plan-enrollments/enrollment-1/training-days',
  );
  expect(updateRequest?.body).toEqual({ selectedTrainingDays: [2, 4, 6] });
  expect(updateRequest?.csrfToken).toBe('training-days-csrf');
  await expect(page.getByRole('status')).toContainText('Training days updated.');
  await expect(plan.getByText('Tue · Thu · Sat')).toBeVisible();
  await expect.poll(() => [state.plansRequests, state.scheduleRequests, state.weekRequests]).toEqual([
    2,
    2,
    2,
  ]);
  await expect(calendar.getByRole('button', { name: /Tuesday Strength/ })).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Thursday Strength/ })).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Saturday Strength/ })).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Monday Strength/ })).toHaveCount(0);

  await page.reload();
  await expect(plan.getByText('Tue · Thu · Sat')).toBeVisible();
  await expect(calendar.getByRole('button', { name: /Saturday Strength/ })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});

async function mockAuthenticatedStudent(page: Page): Promise<void> {
  await page.route('**/api/v1/auth/me', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        id: 'student-1',
        email: 'student@example.com',
        name: 'Jamie Student',
        role: 'Student',
      },
    }),
  );
  await page.route('**/api/v1/auth/csrf', route =>
    route.fulfill({
      contentType: 'application/json',
      json: { headerName: 'X-CSRF-TOKEN', requestToken: 'training-days-csrf' },
    }),
  );
}

function dateAt(startDate: string, offset: number): string {
  const date = new Date(`${startDate}T12:00:00`);
  date.setDate(date.getDate() + offset);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

function workout(scheduledDate: string, workoutName: string): Record<string, unknown> {
  return {
    planEnrollmentId: 'enrollment-1',
    planId: 'plan-1',
    workoutId: 'workout-1',
    scheduledDate,
    planName: 'Strength Foundations',
    workoutName,
    estimatedDurationMinutes: 35,
    movementCount: 4,
    status: null,
  };
}
