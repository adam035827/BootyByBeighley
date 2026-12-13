import { expect, test } from '@playwright/test';

test.use({ viewport: { width: 375, height: 812 } });

test('coach creates and deactivates a matching rule at phone width', async ({ page }) => {
  const questions = [
    { id: 'q-1', questionNumber: 1, key: 'primary_goal', question: 'Primary goal', options: ['Tone up', 'Build strength'] },
    { id: 'q-2', questionNumber: 2, key: 'training_frequency', question: 'How many days per week can you train?', options: ['2', '3', '4'] },
  ];
  const plan = {
    id: 'plan-1',
    name: 'Strength Foundations',
    difficulty: 'Beginner',
    durationWeeks: 8,
    trainingFrequencyDaysPerWeek: 3,
    description: 'Three focused strength sessions.',
    enrolledStudentsCount: 0,
    workoutCount: 12,
    isPublished: true,
  };
  let rules: Array<Record<string, unknown>> = [];
  let createBody: Record<string, unknown> | null = null;
  let deactivatedRuleId: string | null = null;

  await page.route('**/api/v1/auth/me', route => route.fulfill({
    contentType: 'application/json',
    json: { id: 'coach-1', email: 'coach@example.com', name: 'Coach Beighley', role: 'Coach' },
  }));
  await page.route('**/api/v1/auth/csrf', route => route.fulfill({
    contentType: 'application/json',
    json: { headerName: 'X-CSRF-TOKEN', requestToken: 'rule-csrf' },
  }));
  await page.route('**/api/v1/coach/plans', route => route.fulfill({
    contentType: 'application/json',
    json: [plan],
  }));
  await page.route('**/api/v1/coach/questionnaire', route => route.fulfill({
    contentType: 'application/json',
    json: questions,
  }));
  await page.route('**/api/v1/coach/onboarding-reviews', route => route.fulfill({
    contentType: 'application/json',
    json: [],
  }));
  await page.route('**/api/v1/coach/matching-rules**', async route => {
    const method = route.request().method();
    const url = route.request().url();
    if (url.endsWith('/deactivate')) {
      deactivatedRuleId = url.split('/').at(-2) ?? null;
      rules = rules.map(rule => ({ ...rule, isActive: rule.id === deactivatedRuleId ? false : rule.isActive }));
      await route.fulfill({ status: 204, body: '' });
      return;
    }
    if (method === 'GET') {
      await route.fulfill({ contentType: 'application/json', json: rules });
      return;
    }

    expect(route.request().headers()['x-csrf-token']).toBe('rule-csrf');
    createBody = route.request().postDataJSON() as Record<string, unknown>;
    const created = { id: 'rule-1', ...createBody, isActive: true };
    rules = [created];
    await route.fulfill({ status: 201, contentType: 'application/json', json: created });
  });

  await page.goto('/coach/content');
  await page.getByRole('button', { name: /Matching/ }).click();
  await page.getByRole('button', { name: 'New rule' }).click();
  await page.getByLabel('Priority').fill('5');
  await page.getByLabel('Target published plan').selectOption('plan-1');
  await page.getByLabel('1. Primary goal').selectOption('Build strength');
  await page.getByLabel('2. How many days per week can you train?').selectOption('3');
  await page.getByRole('button', { name: 'Create rule' }).click();

  await expect(page.getByRole('status')).toContainText('Matching rule created.');
  await expect(page.getByText('Priority 5')).toBeVisible();
  expect(createBody).toEqual({
    priority: 5,
    targetWorkoutPlanId: 'plan-1',
    conditions: { primary_goal: 'Build strength', training_frequency: '3' },
  });

  await page.getByRole('button', { name: 'Deactivate' }).click();
  await expect(page.getByRole('status')).toContainText('Matching rule deactivated.');
  expect(deactivatedRuleId).toBe('rule-1');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});
