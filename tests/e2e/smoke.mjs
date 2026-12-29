// Opens the real site (Web + API + SQL Server), registers, publishes, then searches.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const base = process.env.BASE_URL ?? 'http://localhost:5284';
const browser = await chromium.launch({ channel: 'chrome' });
const problems = [];
const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });

page.setDefaultTimeout(15000);
page.on('pageerror', e => problems.push(e.message));

async function register(name, email = `smoke-${Date.now()}@example.com`) {
    await page.goto(`${base}/register`);
    const create = page.getByRole('button', { name: 'Create account' });
    // Until Blazor is connected, typing has no effect: retry until the button is enabled.
    for (let i = 0; i < 20 && !(await create.isEnabled()); i++) {
        await page.getByPlaceholder('Display name').fill('');
        await page.getByPlaceholder('Display name').fill(name);
        await page.getByPlaceholder('Email').fill('');
        await page.getByPlaceholder('Email').fill(email);
        await page.getByPlaceholder('Password').fill('');
        await page.getByPlaceholder('Password').fill('Smoke-Test-1!');
        await page.getByPlaceholder('Password').press('Tab');
        await page.waitForTimeout(500);
    }
    await create.click();
    await page.waitForURL(url => !url.pathname.startsWith('/register'));
}

async function assertFits() {
    const tooWide = await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth ? [] :
        [...document.querySelectorAll('body *')].filter(e => e.getBoundingClientRect().right > innerWidth)
            .map(e => `${e.tagName}.${e.className}`));
    assert.deepEqual(tooWide, [], `${page.url()} overflows on mobile`);
}

try {
    // Before signing in, no part of the site is shown but the form.
    await page.goto(base);
    await page.waitForURL('**/login');
    await page.getByRole('button', { name: 'Sign in' }).waitFor();
    assert.equal(await page.locator('.app-topbar, .nav-panel').count(), 0, 'the sign-in page has no menu');
    await page.screenshot({ path: 'login.png' });
    await page.getByRole('link', { name: 'Create an account' }).click();
    await page.waitForURL('**/register');
    await page.getByRole('link', { name: 'Sign in' }).click();
    await page.waitForURL('**/login');

    await register('Smoke Tester', 'smoke-admin@example.com');
    await page.goto(`${base}/login`);
    await page.waitForURL('**/feed');   // already signed in

    await page.getByRole('link', { name: 'Feed', exact: false }).first().click();
    await page.locator('.composer textarea').fill('Our travel budget is ready #budget2027');
    await page.getByRole('button', { name: 'Publish' }).click();
    await page.locator('.post-card', { hasText: 'travel budget' }).waitFor();

    // A photo opens with its signed address only.
    const pixel = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==';
    const dot = { name: 'dot.png', mimeType: 'image/png', buffer: Buffer.from(pixel, 'base64') };
    await page.locator('.composer textarea').fill('Look at this photo');
    await page.locator('.composer .image-picker input[type=file]').setInputFiles(dot);
    await page.locator('.picker-item').waitFor();
    await page.getByRole('button', { name: 'Publish' }).click();
    const photo = page.locator('.post-card', { hasText: 'Look at this photo' }).locator('.post-images img');
    await photo.waitFor();
    const photoUrl = new URL(await photo.getAttribute('src'));
    assert.equal((await page.request.get(photoUrl.href)).status(), 200);
    photoUrl.search = '';
    assert.equal((await page.request.get(photoUrl.href)).status(), 404, 'a photo without its signature is refused');

    // A document: refused when it is not what it says, then published, found by its name and downloaded.
    const documents = page.locator('.composer .document-picker input[type=file]');
    const pdf = text => ({ name: 'Expenses guide.pdf', mimeType: 'application/pdf', buffer: Buffer.from(text) });
    await page.locator('.composer textarea').fill('Please read this');
    await documents.setInputFiles(pdf('not a pdf'));
    await page.locator('.composer .document-row', { hasText: 'Expenses guide.pdf' }).waitFor();
    await page.getByRole('button', { name: 'Publish' }).click();
    await page.locator('.composer').getByText('does not contain what its name says').waitFor();
    assert.equal(await page.locator('.post-card', { hasText: 'Please read this' }).count(), 0);
    await page.getByRole('button', { name: 'Remove Expenses guide.pdf' }).click();
    await documents.setInputFiles(pdf('%PDF-1.7 the real one'));
    await page.locator('.composer .document-row', { hasText: 'Expenses guide.pdf' }).waitFor();
    await page.getByRole('button', { name: 'Publish' }).click();
    const documentRow = page.locator('.post-card', { hasText: 'Please read this' }).locator('.document-row');
    await documentRow.waitFor();
    await page.screenshot({ path: 'documents.png' });
    const [download] = await Promise.all([page.waitForEvent('download'), documentRow.click()]);
    assert.equal(download.suggestedFilename(), 'Expenses guide.pdf');
    assert.equal(readFileSync(await download.path(), 'utf8'), '%PDF-1.7 the real one');
    const documentUrl = new URL(download.url());
    documentUrl.search = '';
    assert.equal((await page.request.get(documentUrl.href)).status(), 404, 'a document without its signature is refused');
    const find = page.locator('.app-topbar').getByRole('searchbox');
    await find.fill('expenses');
    await find.press('Enter');
    await page.locator('.search-section .post-card', { hasText: 'Please read this' }).waitFor();

    // The same goes for profile pictures.
    await page.goto(`${base}/profile`);
    const picture = page.locator('.profile-avatar img');
    await picture.waitFor({ state: 'attached' });
    await page.locator('.app-main input[type=file]').first().setInputFiles(dot);
    await page.waitForFunction(() => document.querySelector('.profile-avatar img')?.naturalWidth === 1);
    const pictureUrl = new URL(await picture.getAttribute('src'));
    assert.equal((await page.request.get(pictureUrl.href)).status(), 200);
    pictureUrl.searchParams.delete('t');
    assert.equal((await page.request.get(pictureUrl.href)).status(), 404, 'a profile picture without its token is refused');
    await page.locator('.nav-link', { hasText: 'Feed' }).click();

    // Poll, bookmark and announcement.
    await page.locator('.composer textarea').fill('Where do we eat?');
    await page.getByRole('button', { name: 'Add a poll' }).click();
    await page.getByLabel('Poll option 1').fill('Pizza place');
    await page.getByLabel('Poll option 2').fill('Salad bar');
    await page.getByRole('button', { name: 'Publish' }).click();
    const poll = page.locator('.post-card', { hasText: 'Where do we eat?' });
    await poll.getByRole('button', { name: /Pizza place/ }).click();
    await poll.locator('.poll-option.is-mine', { hasText: '100%' }).waitFor();
    await poll.getByRole('button', { name: 'Save for later' }).click();
    await poll.locator('.save-button.is-saved').waitFor();
    await poll.getByPlaceholder('Write a comment...').fill('Pizza please');
    await poll.getByPlaceholder('Write a comment...').press('Enter');
    await poll.locator('.comment-row', { hasText: 'Pizza please' }).waitFor();
    await poll.getByRole('button', { name: 'Pin as announcement' }).click();
    await page.locator('.post-card.is-pinned', { hasText: 'Where do we eat?' }).waitFor();
    await page.waitForTimeout(700);
    await page.screenshot({ path: 'feed-desktop.png', fullPage: true });
    await page.locator('.nav-link', { hasText: 'Saved' }).click();
    await page.locator('.post-card', { hasText: 'Where do we eat?' }).locator('.post-time').click();
    await page.waitForURL('**/posts/*');
    await page.locator('.comment-row', { hasText: 'Pizza please' }).waitFor();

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
    await assertFits();

    // On a phone, the menu link leads to the search page.
    await page.locator('.nav-link', { hasText: 'Search' }).click();
    // Blazor empties the box of the previous search: typing before that would be lost.
    await page.waitForFunction(() => location.search === '' && document.querySelector('.app-main input[type=search]')?.value === '');
    await page.locator('.app-main').getByRole('searchbox').fill('travel ready');
    await page.locator('.app-main').getByRole('searchbox').press('Enter');
    await page.locator('.search-section .post-card', { hasText: 'travel budget' }).first().waitFor();

    // Calendar: create an event, change the answer, then find it in the month.
    await page.setViewportSize({ width: 1280, height: 900 });
    await page.locator('.nav-link', { hasText: 'Events' }).click();
    await page.getByRole('button', { name: 'New event' }).click();
    await page.getByLabel('Title').fill('Team picnic');
    await page.getByLabel('Location').fill('City park');
    const soon = new Date(Date.now() + 2 * 86400000);
    const stamp = hour => `${soon.toISOString().slice(0, 10)}T${hour}:00`;
    await page.getByLabel('Starts').fill(stamp('12'));
    await page.getByLabel('Starts').press('Tab');
    await page.getByLabel('Ends').fill(stamp('14'));
    await page.getByRole('button', { name: 'Save event' }).click();
    await page.getByRole('heading', { name: 'Team picnic' }).waitFor();
    await page.getByRole('heading', { name: '1 going' }).waitFor();
    await page.getByText('12:00 – 14:00').waitFor();
    await page.getByRole('button', { name: 'Maybe' }).click();
    await page.getByRole('heading', { name: '0 going · 1 maybe' }).waitFor();
    await page.getByRole('link', { name: 'Back to the calendar' }).click();
    await page.getByRole('heading', { name: 'Events', exact: true }).waitFor();
    if (soon.getUTCMonth() !== new Date().getUTCMonth())
        await page.getByRole('button', { name: 'Next month' }).click();
    await page.locator('.calendar-event', { hasText: 'Team picnic' }).first().waitFor();
    await page.locator('.event-row', { hasText: 'Team picnic' }).waitFor();
    await page.screenshot({ path: 'events-desktop.png', fullPage: true });
    await page.setViewportSize({ width: 390, height: 800 });
    await assertFits();
    await page.screenshot({ path: 'events-mobile.png', fullPage: true });
    await page.locator('.event-row', { hasText: 'Team picnic' }).click();
    await page.getByRole('button', { name: 'Cancel the event' }).click();
    await page.getByRole('button', { name: 'Yes' }).click();
    await page.waitForURL('**/events');


    // Admin analytics.
    await page.setViewportSize({ width: 1280, height: 900 });
    await page.locator('.nav-link', { hasText: 'Dashboard' }).click();
    await page.getByRole('heading', { name: 'Engagement', exact: true }).waitFor();
    assert.equal(await page.locator('.heatmap tbody tr').count(), 7);
    await page.waitForTimeout(1300);
    await page.screenshot({ path: 'admin-desktop.png', fullPage: true });
    await page.setViewportSize({ width: 390, height: 800 });
    await assertFits();

    // Quiz: one person writes it, another plays and appears on the leaderboard.
    await page.setViewportSize({ width: 1280, height: 900 });
    await page.locator('.nav-link', { hasText: 'Quizzes' }).click();
    await page.getByRole('link', { name: 'New quiz' }).click();
    await page.getByLabel('Title').fill('Office trivia');
    await page.getByRole('textbox', { name: 'Question 1', exact: true }).fill('How many days in a week?');
    for (const [i, text] of ['Five', 'Seven', 'Nine'].entries())
        await page.getByLabel(`Question 1, option ${i + 1}`, { exact: true }).fill(text);
    await page.getByRole('button', { name: 'Publish quiz' }).click();
    await page.getByText('Question 1 needs exactly one right answer.').waitFor();
    await page.getByLabel('Question 1, option 2 is right').check();
    await page.getByRole('button', { name: 'Publish quiz' }).click();
    await page.getByText('You wrote this quiz').waitFor();
    const quizUrl = page.url();

    await page.locator('.app-topbar').getByRole('button', { name: 'Log out' }).click();
    await page.waitForURL('**/login');
    await register('Quiz Player');
    await page.locator('.nav-link', { hasText: 'Quizzes' }).click();
    await page.locator('.nav-link', { hasText: 'Kudos' }).click();
    await page.getByLabel('Who do you want to thank?').fill('Smoke');
    await page.locator('.mention-option', { hasText: 'Smoke Tester' }).first().click();
    await page.getByRole('button', { name: 'Problem solver' }).click();
    await page.getByLabel('What did they do?').fill('Thanks for the picnic idea');
    await page.getByRole('button', { name: 'Send kudos' }).click();
    await page.locator('.kudos-card', { hasText: 'Thanks for the picnic idea' }).waitFor();
    await page.waitForTimeout(2800);
    await page.screenshot({ path: 'kudos-desktop.png', fullPage: true });
    await page.setViewportSize({ width: 390, height: 800 });
    await assertFits();
    await page.locator('.nav-link', { hasText: 'Feed' }).click();
    await page.locator('.home-card', { hasText: 'Latest kudos' }).waitFor();
    await page.locator('.post-card.is-pinned').waitFor();
    await assertFits();
    await page.screenshot({ path: 'feed-mobile.png' });
    await page.setViewportSize({ width: 1280, height: 900 });
    await page.locator('.nav-link', { hasText: 'Quizzes' }).click();
    await page.locator('.event-row', { hasText: 'Office trivia' }).first().click();
    await page.waitForURL(quizUrl);
    await page.getByRole('button', { name: 'Start the quiz' }).click();
    await page.getByLabel('Seven').check();
    await page.getByRole('button', { name: 'Send my answers' }).click();
    await page.getByText('Rank 1 of 1').waitFor();
    await page.locator('.quiz-option.is-right', { hasText: 'Your answer' }).waitFor();
    await page.screenshot({ path: 'quiz-result.png', fullPage: true });
    await page.getByRole('link', { name: 'Back to the quizzes' }).click();
    await page.locator('.leaderboard-row.is-me', { hasText: '10 pts' }).waitFor();
    await page.screenshot({ path: 'quizzes-desktop.png', fullPage: true });
    await page.setViewportSize({ width: 390, height: 800 });
    await assertFits();
    await page.screenshot({ path: 'quizzes-mobile.png', fullPage: true });

    // Private messages: two people in two browsers.
    const otherContext = await browser.newContext({ viewport: { width: 1280, height: 900 } });
    const other = await otherContext.newPage();
    other.setDefaultTimeout(15000);
    other.on('pageerror', e => problems.push(e.message));
    await other.goto(`${base}/login`);
    const signIn = other.getByRole('button', { name: 'Sign in' });
    // Same as in register(): retry until Blazor is connected and the button is enabled.
    for (let i = 0; i < 20 && !(await signIn.isEnabled()); i++) {
        await other.getByPlaceholder('Email').fill('');
        await other.getByPlaceholder('Email').fill('smoke-admin@example.com');
        await other.getByPlaceholder('Password').fill('');
        await other.getByPlaceholder('Password').fill('Smoke-Test-1!');
        await other.getByPlaceholder('Password').press('Tab');
        await other.waitForTimeout(500);
    }
    await signIn.click();
    await other.locator('.topbar-chat').waitFor();

    await page.setViewportSize({ width: 1280, height: 900 });
    await page.locator('.nav-link', { hasText: 'People' }).click();
    await page.locator('.social-card', { hasText: 'smoke-admin@example.com' }).getByRole('button', { name: 'Message' }).click();
    const mine = page.locator('.chat-window');
    await mine.getByPlaceholder('Aa').fill('Hi! Lunch at https://example.com ?');
    await mine.getByPlaceholder('Aa').press('Enter');
    await mine.locator('.chat-row.is-mine', { hasText: 'Lunch' }).waitFor();
    await mine.getByText('Sent', { exact: true }).waitFor();
    assert.equal(await mine.getByPlaceholder('Aa').inputValue(), '');

    // It arrives without reloading: alert, badge, then the window.
    await other.locator('.topbar-chat .icon-badge', { hasText: '1' }).waitFor();
    await other.locator('.topbar-chat .icon-button').click();
    await other.locator('.topbar-panel .conversation.is-unread', { hasText: 'Quiz Player' }).click();
    const theirs = other.locator('.chat-window');
    await theirs.locator('.chat-row', { hasText: 'Lunch' }).waitFor();
    await mine.getByText('Seen', { exact: true }).waitFor();
    await other.locator('.topbar-chat .icon-badge').waitFor({ state: 'detached' });
    await mine.getByText('Active now').waitFor();

    await theirs.getByPlaceholder('Aa').pressSequentially('Yes', { delay: 60 });
    await mine.locator('.chat-typing').waitFor();
    await theirs.getByPlaceholder('Aa').press('Enter');
    await mine.locator('.chat-row:not(.is-mine)', { hasText: 'Yes' }).waitFor();

    // Fast typing keeps every letter, and a draft survives minimizing the window.
    await mine.getByPlaceholder('Aa').pressSequentially('A draft typed quickly', { delay: 5 });
    await mine.getByRole('button', { name: 'Minimize' }).click();
    await page.locator('.chat-minimized').click();
    await page.waitForFunction(() => document.querySelector('.chat-window textarea')?.value === 'A draft typed quickly');
    await mine.getByPlaceholder('Aa').fill('');

    // Reaction, photo, unsend.
    await mine.locator('.chat-row', { hasText: 'Yes' }).hover();
    await mine.locator('.chat-row', { hasText: 'Yes' }).getByRole('button', { name: 'React or unsend' }).click();
    await mine.getByRole('button', { name: 'React with 🎉' }).click();
    await theirs.locator('.chat-reactions', { hasText: '🎉' }).waitFor();
    await mine.locator('input[type=file]').setInputFiles(dot);
    await mine.locator('.chat-attachment').waitFor();
    await mine.getByRole('button', { name: 'Send', exact: true }).click();
    await theirs.locator('img.chat-photo:not(.is-loading)').waitFor();
    assert.equal(await theirs.locator('img.chat-photo').evaluate(i => i.naturalWidth), 1);
    await page.screenshot({ path: 'chat-window.png' });
    await mine.locator('.chat-row.is-mine', { hasText: 'Lunch' }).hover();
    await mine.locator('.chat-row.is-mine', { hasText: 'Lunch' }).getByRole('button', { name: 'React or unsend' }).click();
    await mine.getByRole('button', { name: 'Unsend', exact: true }).click();
    await theirs.getByText('Quiz Player unsent a message').waitFor();

    // The full page, in dark mode, then on a phone.
    await page.locator('.app-topbar').getByRole('button', { name: 'Switch between light and dark mode' }).click();
    assert.equal(await page.evaluate(() => document.documentElement.dataset.bsTheme), 'dark');
    await page.locator('.nav-link', { hasText: 'Messages' }).click();
    await page.locator('.messenger .conversation', { hasText: 'Smoke Tester' }).click();
    await page.locator('.messenger-thread .chat-row', { hasText: 'Yes' }).waitFor();
    await page.screenshot({ path: 'messages-dark.png' });
    await page.setViewportSize({ width: 390, height: 800 });
    await assertFits();
    await page.screenshot({ path: 'messages-mobile.png' });
    await page.getByRole('link', { name: 'Back to the conversations' }).click();
    await page.locator('.messenger .conversation', { hasText: 'Smoke Tester' }).waitFor();
    await page.reload();
    assert.equal(await page.evaluate(() => document.documentElement.dataset.bsTheme), 'dark', 'the theme is remembered');

    assert.deepEqual(problems, []);
    console.log('Smoke test passed');
} catch (error) {
    console.log('Page:', page.url(), problems, (await page.locator('body').innerText()).slice(0, 1500));
    await page.screenshot({ path: 'failure.png' });
    throw error;
} finally {
    await browser.close();
}
