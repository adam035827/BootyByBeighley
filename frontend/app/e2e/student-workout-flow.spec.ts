import { expect, Page, test } from '@playwright/test';

const enrollmentId = 'enrollment-1';
const workoutId = 'workout-1';

const studentPlan = {
  enrollmentId,
  planId: 'plan-1',
  name: 'Strength Foundations',
  startDate: '2026-12-01T00:00:00Z',
  plannedEndDate: '2027-02-01T00:00:00Z',
  trainingDays: [1, 3, 5],
  workouts: [
    {
      id: workoutId,
      name: 'Lower Body Strength',
      description: 'Build a stable base.',
      estimatedDurationMinutes: 35,
      order: 1,
      movementCount: 2,
    },
  ],
};

const scheduledDate = '2026-12-12';
const schedule = {
  localDate: scheduledDate,
  hasWorkoutToday: true,
  workouts: [
    {
      planEnrollmentId: enrollmentId,
      planId: 'plan-1',
      workoutId,
      scheduledDate,
      planName: 'Strength Foundations',
      workoutName: 'Lower Body Strength',
      estimatedDurationMinutes: 35,
      movementCount: 2,
      status: null,
    },
  ],
};

const workout = {
  workoutId,
  planEnrollmentId: enrollmentId,
  name: 'Lower Body Strength',
  description: 'Controlled reps, steady pace.',
  estimatedDurationMinutes: 35,
  previouslyCompletedAt: null,
  movements: [
    {
      workoutMovementId: 'workout-movement-1',
      movementId: 'movement-1',
      name: 'Goblet Squat',
      description: 'Keep your chest tall.',
      videoUrl: null,
      videoCaption: null,
      order: 1,
      prescribedSets: 2,
      prescribedReps: 10,
      prescribedRestSeconds: 60,
      previousSets: [],
    },
    {
      workoutMovementId: 'workout-movement-2',
      movementId: 'movement-2',
      name: 'Romanian Deadlift',
      description: 'Hinge from the hips.',
      videoUrl: null,
      videoCaption: null,
      order: 2,
      prescribedSets: 1,
      prescribedReps: 8,
      prescribedRestSeconds: 75,
      previousSets: [],
    },
  ],
};

test.use({ viewport: { width: 375, height: 812 } });

test.describe('authenticated student workout flow', () => {
  test('starts a published plan and retries an idempotent completion with edited sets', async ({
    page,
  }) => {
    await mockStudentSession(page);

    const completionRequests: Array<{
      body: {
        loggedSets: Array<{
          workoutMovementId: string;
          setNumber: number;
          repsCompleted: number;
          weightUsed: number | null;
          durationSeconds: number | null;
        }>;
        notes: string | null;
        completedAt: string;
        operationId: string;
        scheduledDate: string;
      };
      csrfToken: string | null;
    }> = [];

    await page.route(
      `**/api/v1/my/plan-enrollments/${enrollmentId}/workouts/${workoutId}/complete`,
      async route => {
        completionRequests.push({
          body: route.request().postDataJSON(),
          csrfToken: route.request().headers()['x-csrf-token'] ?? null,
        });

        if (completionRequests.length === 1) {
          await route.fulfill({
            status: 500,
            contentType: 'application/json',
            json: { title: 'Temporary save failure' },
          });
          return;
        }

        await route.fulfill({
          contentType: 'application/json',
          json: completedLog('log-completed', 'Completed'),
        });
      },
    );

    await page.goto('/student');

    await expect(page.locator('.student-home__workout-order')).toContainText(
      'Strength Foundations',
    );
    await expect(page.getByRole('heading', { name: 'Lower Body Strength' })).toBeVisible();
    await expect(page.getByText('35 min · 2 movements')).toBeVisible();

    await page.getByRole('button', { name: 'Start Lower Body Strength' }).click();

    await expect(page).toHaveURL(
      `/student/workouts/${enrollmentId}/${workoutId}?scheduledDate=${scheduledDate}`,
    );
    await expect(page.getByText('2 sets · 10 reps')).toBeVisible();
    await expect(page.getByText('1 sets · 8 reps')).toBeVisible();
    await expect(page.getByText('60 sec rest')).toBeVisible();

    const squatSets = page
      .locator('.workout-execution__movement')
      .filter({ has: page.getByRole('heading', { name: 'Goblet Squat' }) })
      .locator('fieldset');
    const deadliftSet = page
      .locator('.workout-execution__movement')
      .filter({ has: page.getByRole('heading', { name: 'Romanian Deadlift' }) })
      .locator('fieldset');

    await squatSets.nth(0).getByLabel('Reps').fill('8');
    await squatSets.nth(0).getByLabel('Weight (kg)').fill('35.5');
    await squatSets.nth(0).getByLabel('Time (sec)').fill('45');
    await squatSets.nth(1).getByLabel('Reps').fill('12');
    await squatSets.nth(1).getByLabel('Weight (kg)').fill('40');
    await deadliftSet.getByLabel('Weight (kg)').fill('55');
    await page.getByLabel('Private notes').fill('Felt stable and controlled.');

    await page.getByRole('button', { name: 'Complete workout' }).click();
    await expect(page.getByRole('alert')).toContainText('Your workout was not saved.');
    await expect(page.getByLabel('Private notes')).toHaveValue('Felt stable and controlled.');

    await page.getByRole('button', { name: 'Try saving again' }).click();

    await expect(page.getByRole('heading', { name: 'Workout complete' })).toBeVisible();
    await expect(page.getByText('Your sets and private notes are saved.')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Back to workouts' })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);

    expect(completionRequests).toHaveLength(2);
    expect(completionRequests[1].body.operationId).toBeTruthy();
    expect(completionRequests[1].body.operationId).toBe(
      completionRequests[0].body.operationId,
    );
    expect(completionRequests[1].body.loggedSets).toEqual(
      completionRequests[0].body.loggedSets,
    );
    expect(completionRequests[1].body).toMatchObject({
      notes: 'Felt stable and controlled.',
      scheduledDate,
      loggedSets: [
        {
          workoutMovementId: 'workout-movement-1',
          setNumber: 1,
          repsCompleted: 8,
          weightUsed: 35.5,
          durationSeconds: 45,
        },
        {
          workoutMovementId: 'workout-movement-1',
          setNumber: 2,
          repsCompleted: 12,
          weightUsed: 40,
          durationSeconds: null,
        },
        {
          workoutMovementId: 'workout-movement-2',
          setNumber: 1,
          repsCompleted: 8,
          weightUsed: 55,
          durationSeconds: null,
        },
      ],
    });
    expect(completionRequests.map(request => request.csrfToken)).toEqual([
      'e2e-request-token',
      'e2e-request-token',
    ]);
  });

  test('marks a workout missed and displays the saved outcome', async ({ page }) => {
    await mockStudentSession(page);

    let missedRequest: {
      reason: string | null;
      notes: string | null;
      operationId: string;
      scheduledDate: string;
    } | undefined;
    await page.route(
      `**/api/v1/my/plan-enrollments/${enrollmentId}/workouts/${workoutId}/missed`,
      async route => {
        missedRequest = route.request().postDataJSON();
        await route.fulfill({
          contentType: 'application/json',
          json: completedLog('log-missed', 'Missed'),
        });
      },
    );

    await page.goto(`/student/workouts/${enrollmentId}/${workoutId}?scheduledDate=${scheduledDate}`);
    await page.getByRole('button', { name: 'Mark as missed' }).click();
    await expect(page.getByRole('heading', { name: 'Mark this workout missed?' })).toBeVisible();

    await page.getByLabel('Reason (optional)').fill('Not feeling well');
    await page
      .getByLabel('Note for your coach (optional)')
      .fill('I will resume on the next training day.');
    await page.getByRole('button', { name: 'Confirm missed workout' }).click();

    await expect(page.getByRole('heading', { name: 'Workout marked missed' })).toBeVisible();
    await expect(
      page.getByText('Your coach can see that this workout was missed.'),
    ).toBeVisible();
    expect(missedRequest).toMatchObject({
      reason: 'Not feeling well',
      notes: 'I will resume on the next training day.',
      operationId: expect.any(String),
      scheduledDate,
    });
  });
});

async function mockStudentSession(page: Page): Promise<void> {
  await page.route('**/api/v1/auth/me', async route => {
    await route.fulfill({
      contentType: 'application/json',
      json: {
        id: 'student-1',
        email: 'student@example.com',
        name: 'Jamie Student',
        role: 'Student',
      },
    });
  });
  await page.route('**/api/v1/auth/csrf', async route => {
    await route.fulfill({
      contentType: 'application/json',
      json: {
        headerName: 'X-CSRF-TOKEN',
        requestToken: 'e2e-request-token',
      },
    });
  });
  await page.route('**/api/v1/my/plans', async route => {
    await route.fulfill({
      contentType: 'application/json',
      json: [studentPlan],
    });
  });
  await page.route('**/api/v1/my/schedule?*', async route => {
    await route.fulfill({
      contentType: 'application/json',
      json: schedule,
    });
  });
  await page.route(
    `**/api/v1/my/plan-enrollments/${enrollmentId}/workouts/${workoutId}`,
    async route => {
      await route.fulfill({
        contentType: 'application/json',
        json: workout,
      });
    },
  );
}

function completedLog(id: string, status: 'Completed' | 'Missed') {
  return {
    id,
    completedAt: '2026-12-11T12:00:00Z',
    status,
    newPRs: [],
  };
}
