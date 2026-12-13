import { expect, test } from '@playwright/test';

test('student reviews movement progress on mobile', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 812 });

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

  await page.route('**/api/v1/my/progress', async route => {
    await route.fulfill({
      contentType: 'application/json',
      json: {
        workoutsCompleted: 8,
        workoutsMissed: 1,
        personalRecords: 2,
        movements: [
          {
            movementId: 'squat',
            movementName: 'Back Squat',
            maxWeightKg: 90,
            achievedAt: '2026-12-10T12:00:00Z',
            history: [
              { date: '2026-12-03', maxWeightKg: 82.5, bestReps: 8 },
              { date: '2026-12-10', maxWeightKg: 90, bestReps: 5 },
            ],
          },
          {
            movementId: 'bench',
            movementName: 'Bench Press',
            maxWeightKg: 60,
            achievedAt: '2026-12-08T12:00:00Z',
            history: [{ date: '2026-12-08', maxWeightKg: 60, bestReps: 6 }],
          },
        ],
      },
    });
  });

  await page.goto('/student/progress');

  await expect(page.getByRole('heading', { name: 'Progress' })).toBeVisible();
  await expect(page.getByText('Current record')).toBeVisible();
  await expect(page.locator('.student-progress__bar')).toHaveCount(2);

  await page.getByRole('combobox', { name: /movement/i }).selectOption('bench');
  await expect(page.getByText('60 kg', { exact: true }).first()).toBeVisible();
  await expect(page.locator('.student-progress__bar')).toHaveCount(1);

  await expect(page.locator('body')).toHaveJSProperty('scrollWidth', 375);
});
