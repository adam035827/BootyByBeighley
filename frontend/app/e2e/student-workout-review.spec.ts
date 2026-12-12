import { expect, Page, test } from '@playwright/test';

const enrollmentId = 'review-enrollment';
const workoutId = 'review-workout';

const plan = {
  enrollmentId,
  planId: 'review-plan',
  name: 'Review Plan',
  startDate: '2026-12-01T00:00:00Z',
  plannedEndDate: '2027-02-01T00:00:00Z',
  trainingDays: [1, 3, 5],
  workouts: [
    {
      id: workoutId,
      name: 'Review Workout',
      description: 'Review the full logging path.',
      estimatedDurationMinutes: 30,
      order: 1,
      movementCount: 1,
    },
  ],
};

const workout = {
  workoutId,
  planEnrollmentId: enrollmentId,
  name: 'Review Workout',
  description: 'Review the full logging path.',
  estimatedDurationMinutes: 30,
  previouslyCompletedAt: '2026-12-01T12:00:00Z',
  movements: [
    {
      workoutMovementId: 'review-workout-movement',
      movementId: 'review-movement',
      name: 'Goblet Squat',
      description: 'Keep your chest tall.',
      videoUrl: null,
      videoCaption: null,
      order: 1,
      prescribedSets: 2,
      prescribedReps: 10,
      prescribedRestSeconds: 60,
      previousSets: [
        {
          setNumber: 1,
          repsCompleted: 8,
          weightUsed: 20,
          durationSeconds: null,
        },
      ],
    },
  ],
};

test.use({ viewport: { width: 375, height: 812 } });

test.describe('student workout review findings', () => {
  test('restores the same operation after browser Back recreates the route', async ({ page }) => {
    await mockStudentSession(page);
    const requests: Array<{ operationId: string }> = [];
    await page.route(
      `**/api/v1/my/plan-enrollments/${enrollmentId}/workouts/${workoutId}/complete`,
      async route => {
        const body = route.request().postDataJSON();
        requests.push({ operationId: body.operationId });
        if (requests.length === 1) {
          await route.fulfill({
            status: 500,
            contentType: 'application/json',
            json: { title: 'Temporary save failure' },
          });
          return;
        }
        await route.fulfill({
          contentType: 'application/json',
          json: savedLog(),
        });
      },
    );

    await page.goto('/student');
    await page.getByRole('button', { name: 'Start Review Workout' }).click();
    await page.getByLabel('Private notes').fill('This form state should reset on route reuse.');
    await page.getByRole('button', { name: 'Complete workout' }).click();
    await expect(page.getByRole('alert')).toContainText('Your workout was not saved.');

    await page.goBack();
    await expect(page.getByRole('heading', { name: 'Review Workout' })).toBeVisible();
    await page.getByRole('button', { name: 'Start Review Workout' }).click();
    await expect(page.getByLabel('Private notes')).toHaveValue('');
    await page.getByRole('button', { name: 'Complete workout' }).click();

    await expect(page.getByRole('heading', { name: 'Workout complete' })).toBeVisible();
    expect(requests).toHaveLength(2);
    expect(requests[1].operationId).toBe(requests[0].operationId);

    const storageKey = `workout-operation:${enrollmentId}:${workoutId}`;
    expect(await page.evaluate(key => sessionStorage.getItem(key), storageKey)).toBeTruthy();
    await page.getByRole('button', { name: 'Back to workouts' }).click();
    expect(await page.evaluate(key => sessionStorage.getItem(key), storageKey)).toBeNull();
  });

  test('adds and removes sets, enforces limits, and validates actual metrics in kg', async ({ page }) => {
    await mockStudentSession(page);
    await page.goto(`/student/workouts/${enrollmentId}/${workoutId}`);

    const movement = page.locator('.workout-execution__movement');
    const addSet = page.getByRole('button', { name: 'Add set to Goblet Squat' });
    await page.getByText('Previous performance').click();
    await expect(page.getByText('Set 1: 8 reps · 20 kg')).toBeVisible();

    for (let index = 0; index < 18; index += 1) await addSet.click();
    await expect(movement.locator('fieldset')).toHaveCount(20);
    await expect(addSet).toBeDisabled();
    await page.getByRole('button', { name: 'Remove set 7 from Goblet Squat' }).click();
    await expect(movement.locator('fieldset')).toHaveCount(19);
    await expect(movement.locator('legend').last()).toHaveText('Set 19');
    await expect(addSet).toBeEnabled();

    const firstSet = movement.locator('fieldset').first();
    await expect(firstSet.getByLabel('Weight (kg)')).toBeVisible();
    await firstSet.getByLabel('Weight (kg)').fill('501');
    await expect(page.getByRole('alert')).toContainText('0 to 500 kg');
    await expect(page.getByRole('button', { name: 'Complete workout' })).toBeDisabled();
    await firstSet.getByLabel('Weight (kg)').fill('22.5');
    await firstSet.getByLabel('Reps').fill('');
    await expect(page.getByRole('alert')).toContainText('whole-number reps');
    await firstSet.getByLabel('Reps').fill('8');
    await firstSet.getByLabel('Time (sec)').fill('1.5');
    await expect(page.getByRole('alert')).toContainText('whole-number seconds');
    await firstSet.getByLabel('Time (sec)').fill('45');
    await expect(page.getByRole('button', { name: 'Complete workout' })).toBeEnabled();

    const feedback = page.locator('.workout-execution__disclosure');
    await expect(feedback).toHaveAttribute('aria-controls', 'workout-feedback-form');
    await expect(feedback).toHaveAttribute('aria-expanded', 'false');
    await feedback.click();
    await expect(feedback).toHaveAttribute('aria-expanded', 'true');
  });

  test('shows response PRs and keeps Back available during feedback retry failure', async ({ page }) => {
    await mockStudentSession(page);
    await page.route(
      `**/api/v1/my/plan-enrollments/${enrollmentId}/workouts/${workoutId}/complete`,
      route =>
        route.fulfill({
          contentType: 'application/json',
          json: {
            ...savedLog(),
            newPRs: [{ movementId: 'review-movement', weight: 30 }],
          },
        }),
    );
    await page.route('**/api/v1/my/workout-logs/*/feedback', route =>
      route.fulfill({
        status: 500,
        contentType: 'application/json',
        json: { title: 'Feedback unavailable' },
      }),
    );

    await page.goto(`/student/workouts/${enrollmentId}/${workoutId}`);
    await page.getByRole('button', { name: 'Add workout feedback (optional)' }).click();
    await page.getByLabel('Difficulty').selectOption('4');
    await page.getByRole('button', { name: 'Complete workout' }).click();

    await expect(page.getByRole('heading', { name: 'New personal records' })).toBeVisible();
    await expect(page.getByText('Goblet Squat: 30 kg')).toBeVisible();
    await expect(page.getByRole('alert')).toContainText('Workout saved, but feedback was not.');
    await expect(page.getByRole('button', { name: 'Retry feedback' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Back to workouts' })).toBeVisible();
  });
});

async function mockStudentSession(page: Page): Promise<void> {
  await page.route('**/api/v1/auth/me', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        id: 'student-review',
        email: 'review@example.com',
        name: 'Review Student',
        role: 'Student',
      },
    }),
  );
  await page.route('**/api/v1/auth/csrf', route =>
    route.fulfill({
      contentType: 'application/json',
      json: { headerName: 'X-CSRF-TOKEN', requestToken: 'review-csrf' },
    }),
  );
  await page.route('**/api/v1/my/plans', route =>
    route.fulfill({ contentType: 'application/json', json: [plan] }),
  );
  await page.route(
    `**/api/v1/my/plan-enrollments/${enrollmentId}/workouts/${workoutId}`,
    route => route.fulfill({ contentType: 'application/json', json: workout }),
  );
}

function savedLog() {
  return {
    id: 'review-log',
    completedAt: '2026-12-11T12:00:00Z',
    status: 'Completed',
    newPRs: [],
  };
}
