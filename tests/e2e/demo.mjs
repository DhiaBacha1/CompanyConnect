import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'http://localhost:5284';
const browser = await chromium.launch({ channel: 'chrome' });
const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
try {
    await page.goto(`${base}/login`);
    const signIn = page.getByRole('button', { name: 'Sign in' });
    await signIn.waitFor();
    for (let i = 0; i < 20 && !(await signIn.isEnabled()); i++) {
        await page.getByPlaceholder('Email').fill('');
        await page.getByPlaceholder('Email').fill('lucas.moreau@demo.example.com');
        await page.getByPlaceholder('Password').fill('');
        await page.getByPlaceholder('Password').fill(process.env.Demo__Password);
        await page.getByPlaceholder('Password').blur();
        await page.waitForTimeout(500);
    }
    await signIn.click();
    await page.waitForURL('**/groups');
    await page.goto(`${base}/feed`);
    await page.locator('.post-card').nth(5).waitFor();
    await page.locator('.post-card', { hasText: 'next team evening' }).first().waitFor();
    for (const [path, text] of [['kudos', 'Your new flow saves us'], ['events', 'Online quiz night'], ['quizzes', 'How well do you know the job?'], ['groups', 'Tech Corner'], ['messages', 'show me around']]) {
        await page.goto(`${base}/${path}`);
        await page.getByText(text).first().waitFor();
    }
    assert.equal(await page.locator('#blazor-error-ui').isVisible(), false);
    console.log('Demo data test passed');
} catch (error) {
    await page.screenshot({ path: 'demo-failure.png' });
    throw error;
} finally {
    await browser.close();
}
