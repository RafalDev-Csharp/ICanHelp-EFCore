import { expect, test } from '@playwright/test';

test('opens the search tab by default', async ({ page }) => {
  await page.goto('/');
  await expect(page).toHaveURL(/\/announcements$/);
  const tabBar = page.locator('ion-tab-bar');
  for (const label of ['Szukaj', 'Ulubione', 'Dodaj', 'Zlecenia', 'Konto']) {
    await expect(tabBar).toContainText(label);
  }
  await expect(tabBar).not.toContainText('Powiadomienia');
});

test('keeps the tab bar on a tab that needs an account and asks to sign in there', async ({ page }) => {
  await page.goto('/conversations');
  await expect(page).toHaveURL(/\/conversations$/);
  await expect(page.locator('ion-tab-bar')).toBeVisible();
  const prompt = page.locator('app-sign-in-prompt');
  await expect(prompt).toContainText('Twoje zlecenia');

  await prompt.getByRole('link', { name: 'Załóż konto' }).click();
  await expect(page).toHaveURL(/\/register\?returnUrl=%2Fconversations$/);
});

test('sends deeper screens that need an account to the login page', async ({ page }) => {
  await page.goto('/conversations/all');
  await expect(page).toHaveURL(/\/login\?returnUrl=%2Fconversations%2Fall$/);
  await expect(page.locator('ion-title').first()).toContainText('Logowanie');
});

test('opens the help window with the demo accounts', async ({ page }) => {
  await page.goto('/announcements');
  await page.getByRole('button', { name: /Jak to działa/ }).click();
  const modal = page.locator('ion-modal');
  await expect(modal).toContainText('anna@test.pl');
  await expect(modal).toContainText('marek@test.pl');
});
