import { expect, Page, test } from '@playwright/test';

test.use({ viewport: { width: 375, height: 812 } });

test('resumes an interrupted scheduled workout and shows detailed history at phone width', async ({
  page,
}) => {
  const scheduledDate = '2026-12-12';
  await page.addInitScript(
    ({ scheduledDate }) => {
      sessionStorage.setItem(
        `workout-draft:enrollment-1:workout-1:${scheduledDate}`,
        JSON.stringify({
          sets: [
            {
              workoutMovementId: 'workout-movement-1',
              setNumber: 1,
              repsCompleted: 9,
              weightUsed: 28,
              durationSeconds: 42,
            },
          ],
          notes: 'Resume this session',
        }),
      );
    },
    { scheduledDate },
  );
  await mockAuthenticatedStudent(page);
  await page.route('**/api/v1/my/schedule?*', route =>
    route.fulfill({
      contentType: 'application/json',
      json: {
        localDate: scheduledDate,
        hasWorkoutToday: true,
        workouts: [
          {
            planEnrollmentId: 'enrollment-1',
            planId: 'plan-1',
            workoutId: 'workout-1',
            scheduledDate,
            planName: 'Strength Foundations',
            workoutName: 'Lower Body Strength',
            estimatedDurationMinutes: 35,
            movementCount: 1,
            status: null,
          },
        ],
      },
    }),
  );
  await page.route('**/api/v1/my/workout-history', route =>
    route.fulfill({
      contentType: 'application/json',
      json: [
        {
          id: 'log-1',
          date: scheduledDate,
          loggedAt: '2026-12-12T12:00:00Z',
          workoutName: 'Lower Body Strength',
          planName: 'Strength Foundations',
          status: 'Completed',
          estimatedDurationMinutes: 35,
          missedReason: null,
          notes: 'Controlled session',
          feedback: { difficultyRating: 4, comment: 'Good pace' },
          movements: [
            {
              movementName: 'Goblet Squat',
              setNumber: 1,
              repsCompleted: 9,
              weightUsed: 28,
              durationSeconds: 42,
            },
          ],
        },
      ],
    }),
  );
  await page.route(
    '**/api/v1/my/plan-enrollments/enrollment-1/workouts/workout-1',
    route =>
      route.fulfill({
        contentType: 'application/json',
        json: {
          workoutId: 'workout-1',
          planEnrollmentId: 'enrollment-1',
          name: 'Lower Body Strength',
          description: 'Controlled reps.',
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
              prescribedSets: 1,
              prescribedReps: 10,
              prescribedRestSeconds: 60,
              previousSets: [],
            },
          ],
        },
      }),
  );

  await page.goto('/student');
  await page.getByRole('button', { name: 'Resume Lower Body Strength' }).click();
  await expect(page.getByLabel('Reps')).toHaveValue('9');
  await expect(page.getByLabel('Weight (kg)')).toHaveValue('28');
  await expect(page.getByLabel('Private notes')).toHaveValue('Resume this session');

  await page.goto('/student/history');
  await expect(page.getByRole('heading', { name: 'Lower Body Strength' })).toBeVisible();
  await expect(page.getByText('Goblet Squat · Set 1')).toBeVisible();
  await expect(page.getByText('Feedback sent · 4/5')).toBeVisible();
  await expect(page.getByText('Controlled session')).toBeVisible();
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
      json: { headerName: 'X-CSRF-TOKEN', requestToken: 'e2e-request-token' },
    }),
  );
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
}
