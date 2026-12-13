import { expect, test } from '@playwright/test';

test.use({ viewport: { width: 375, height: 812 } });

test('student completes onboarding and receives a matched plan at phone width', async ({ page }) => {
  let submissionBody: Record<string, unknown> | null = null;
  const questions = [
    { id: 'q-1', questionNumber: 1, key: 'fitness_level', question: 'Current fitness/experience level', options: ['Beginner', 'Intermediate', 'Advanced'] },
    { id: 'q-2', questionNumber: 2, key: 'primary_goal', question: 'Primary goal', options: ['Tone up', 'Lose weight', 'Build strength', 'Improve endurance'] },
    { id: 'q-3', questionNumber: 3, key: 'training_frequency', question: 'How many days per week can you train?', options: ['2', '3', '4', '5'] },
    { id: 'q-4', questionNumber: 4, key: 'limitations', question: 'Any injuries or limitations?', options: ['None', 'Upper body', 'Lower body', 'Back', 'Multiple'] },
    { id: 'q-5', questionNumber: 5, key: 'equipment', question: 'Equipment available', options: ['No equipment', 'Resistance bands', 'Dumbbells', 'Full gym'] },
  ];

  await page.route('**/api/v1/auth/me', route => route.fulfill({
    contentType: 'application/json',
    json: { id: 'student-1', email: 'jamie@example.com', name: 'Jamie Student', role: 'Student' },
  }));
  await page.route('**/api/v1/auth/csrf', route => route.fulfill({
    contentType: 'application/json',
    json: { headerName: 'X-CSRF-TOKEN', requestToken: 'onboarding-csrf' },
  }));
  await page.route('**/api/v1/my/onboarding', async route => {
    if (route.request().method() === 'GET') {
      await route.fulfill({
        contentType: 'application/json',
        json: {
          isComplete: false,
          hasSubmission: false,
          requiresOnboarding: true,
          requiresCoachReview: false,
          lastSubmittedAt: null,
          latestSubmission: null,
          questions,
        },
      });
      return;
    }

    submissionBody = route.request().postDataJSON() as Record<string, unknown>;
    expect(route.request().headers()['x-csrf-token']).toBe('onboarding-csrf');
    await route.fulfill({
      status: 201,
      contentType: 'application/json',
      json: {
        submissionId: 'submission-1',
        operationId: submissionBody?.operationId ?? 'operation-1',
        answeredAt: '2026-12-12T18:00:00Z',
        responseIds: ['response-1'],
        requiresCoachReview: false,
        matchedPlan: { id: 'plan-1', name: 'Strength Foundations', trainingFrequencyDaysPerWeek: 3 },
        enrollment: null,
      },
    });
  });

  await page.goto('/student/onboarding');
  for (const answer of ['Beginner', 'Build strength', '3', 'None', 'Dumbbells']) {
    await page.getByLabel(answer, { exact: true }).check();
    await page.getByRole('button', { name: 'Continue' }).click();
  }

  await expect(page.getByRole('heading', { name: 'Which 3 days work for you?' })).toBeVisible();
  await page.getByLabel('Monday').check();
  await page.getByLabel('Wednesday').check();
  await page.getByLabel('Friday').check();
  await page.getByRole('button', { name: 'Match plan' }).click();

  await expect(page.getByRole('heading', { name: 'You matched with Strength Foundations.' })).toBeVisible();
  expect(submissionBody).toEqual({
    operationId: expect.any(String),
    answers: {
      fitness_level: 'Beginner',
      primary_goal: 'Build strength',
      training_frequency: '3',
      limitations: 'None',
      equipment: 'Dumbbells',
    },
    selectedTrainingDays: [1, 3, 5],
  });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});
