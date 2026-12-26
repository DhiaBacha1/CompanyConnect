// Opens the real site (Web + API + SQL Server), registers, publishes, then searches.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';

const base = process.env.BASE_URL ?? 'http://localhost:5284';
const browser = await chromium.launch({ channel: 'chrome' });
const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });

try {
    await page.goto(`${base}/register`, { waitUntil: 'networkidle' });
    await page.getByPlaceholder('Display name').fill('Smoke Tester');
    await page.getByPlaceholder('Email').fill(`smoke-${Date.now()}@example.com`);
    await page.getByPlaceholder('Password').fill('Smoke-Test-1!');
    await page.getByPlaceholder('Password').press('Tab');
    await page.getByRole('button', { name: 'Create account' }).click();
    await page.waitForURL(url => !url.pathname.startsWith('/register'));

    await page.getByRole('link', { name: 'Feed', exact: false }).first().click();
    await page.locator('.composer textarea').fill('Our travel budget is ready #budget2027');
    await page.getByRole('button', { name: 'Publish' }).click();
    await page.locator('.post-card', { hasText: 'travel budget' }).waitFor();

    const box = page.locator('.app-topbar').getByRole('searchbox');
    await box.fill('budget');
    await box.press('Enter');
    await page.waitForURL('**/search?q=budget');
    await page.locator('.search-section .post-card', { hasText: 'travel budget' }).waitFor();
    await page.locator('.search-section .hashtag-chip', { hasText: '#budget2027' }).waitFor();
    await page.screenshot({ path: 'search-desktop.png' });

    // Searching again from the same page must refresh the results.
    await box.fill('Smoke');
    await box.press('Enter');
    await page.locator('.search-hit', { hasText: 'Smoke Tester' }).waitFor();
    assert.equal(await page.locator('.search-section .post-card').count(), 0);

    await page.setViewportSize({ width: 390, height: 800 });
    await page.screenshot({ path: 'search-mobile.png' });
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'the page overflows on mobile');
    console.log('Smoke test passed');
} catch (error) {
    await page.screenshot({ path: 'failure.png' });
    throw error;
} finally {
    await browser.close();
}
