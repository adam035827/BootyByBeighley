import { expect, test } from '@playwright/test';

test.use({ viewport: { width: 375, height: 812 } });

test('coach assigns a published plan to a student at phone width', async ({ page }) => {
  let assignmentRequest: {
    body: Record<string, unknown> | null;
    csrfToken: string | null;
  } | null = null;

  await page.route('**/api/v1/auth/me', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        id: 'coach-1',
        email: 'coach@example.com',
        name: 'Coach Beighley',
        role: 'Coach',
      },
    }),
  );
  await page.route('**/api/v1/auth/csrf', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        headerName: 'X-CSRF-TOKEN',
        requestToken: 'coach-assignment-csrf',
      },
    }),
  );
  await page.route('**/api/v1/coach/students', route =>
    route.fulfill({
      contentType: 'application/json',
      json: [{
        id: 'student-1',
        email: 'jamie@example.com',
        firstName: 'Jamie',
        lastName: 'Student',
        activePlanCount: 0,
        lastWorkoutDate: null,
        hasPendingFeedback: false,
        hasUnreadPrs: false,
        activeEnrollments: [],
      }],
    }),
  );
  await page.route('**/api/v1/coach/plans', route =>
    route.fulfill({
      contentType: 'application/json',
      json: [
        {
          id: 'plan-1',
          name: 'Strength Foundations',
          difficulty: 'Beginner',
          durationWeeks: 8,
          trainingFrequencyDaysPerWeek: 3,
          description: 'Three focused strength sessions.',
          enrolledStudentsCount: 0,
          workoutCount: 24,
          isPublished: true,
        },
        {
          id: 'plan-draft',
          name: 'Draft Plan',
          difficulty: 'Intermediate',
          durationWeeks: 6,
          trainingFrequencyDaysPerWeek: 2,
          description: 'Not available to students.',
          enrolledStudentsCount: 0,
          workoutCount: 12,
          isPublished: false,
        },
      ],
    }),
  );
  await page.route('**/api/v1/plan-enrollments', async route => {
    assignmentRequest = {
      body: route.request().postDataJSON() as Record<string, unknown>,
      csrfToken: route.request().headers()['x-csrf-token'] ?? null,
    };
    const body = assignmentRequest.body as {
      studentId: string;
      workoutPlanId: string;
      selectedTrainingDays: number[];
      startDate: string;
    };

    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      json: {
        id: 'enrollment-1',
        studentId: body.studentId,
        planId: body.workoutPlanId,
        startDate: `${body.startDate}T00:00:00Z`,
        endDate: '2027-02-06T00:00:00Z',
        selectedTrainingDays: body.selectedTrainingDays,
        status: 'Active',
      },
    });
  });

  await page.goto('/coach/students');
  await expect(page.getByRole('heading', { name: 'Jamie Student' })).toBeVisible();
  await page.getByRole('button', { name: 'Assign plan' }).click();

  const planSelect = page.getByLabel('Workout plan');
  await expect(planSelect.locator('option')).toHaveCount(2);
  await expect(planSelect).not.toContainText('Draft Plan');
  await planSelect.selectOption('plan-1');
  await page.getByLabel('Monday').check();
  await page.getByLabel('Wednesday').check();
  await page.getByLabel('Friday').check();
  await page.getByRole('button', { name: 'Assign plan', exact: true }).click();

  await expect(page.getByRole('status')).toContainText('Strength Foundations assigned');
  await expect(page.getByText('Mon, Wed, Fri')).toBeVisible();
  expect(assignmentRequest).not.toBeNull();
  expect(assignmentRequest?.csrfToken).toBe('coach-assignment-csrf');
  expect(assignmentRequest?.body).toEqual({
    studentId: 'student-1',
    workoutPlanId: 'plan-1',
    selectedTrainingDays: [1, 3, 5],
    startDate: expect.any(String),
  });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});
