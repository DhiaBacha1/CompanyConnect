import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'http://localhost:5284';
const password = process.env.Demo__Password;
const presenter = process.env.Admin__Emails__0;
const [width, height] = [1920, 1080];

const pause = ms => new Promise(resolve => setTimeout(resolve, ms));

async function fillForm(page, button, fields) {
    await button.waitFor();
    for (let i = 0; i < 20 && !(await button.isEnabled()); i++) {
        for (const [placeholder, value] of fields) {
            await page.getByPlaceholder(placeholder).fill('');
            await page.getByPlaceholder(placeholder).fill(value);
        }
        await page.getByPlaceholder('Password').press('Tab');
        await pause(500);
    }
}

if (process.argv[2] === 'register') {
    const browser = await chromium.launch({ channel: 'chrome' });
    const page = await browser.newPage();
    await page.goto(`${base}/register`);
    const create = page.getByRole('button', { name: 'Create account' });
    await fillForm(page, create, [['Display name', 'Alex Taylor'], ['Email', presenter], ['Password', password]]);
    await create.click();
    await page.waitForURL('**/groups');
    await browser.close();
    process.exit(0);
}

function decorate() {
    const setUp = () => {
        if (document.getElementById('film-layer')) return;
        const layer = document.createElement('div');
        layer.id = 'film-layer';
        layer.innerHTML = `<style>
            * { cursor: none !important; }
            #film-layer { position: fixed; inset: 0; z-index: 2147483647; pointer-events: none; font-family: Mulish, sans-serif; }
            #film-caption { position: absolute; left: 50%; bottom: 26px; translate: -50% 12px; max-width: 78%; padding: 11px 24px;
                border-radius: 14px; background: rgba(17, 9, 54, .92); color: #fff; font-size: 23px; font-weight: 700; line-height: 1.35;
                text-align: center; opacity: 0; transition: opacity .35s ease, translate .35s ease; }
            #film-caption.on { opacity: 1; translate: -50% 0; }
            #film-card { position: absolute; inset: 0; display: grid; place-content: center; gap: 14px; text-align: center; color: #fff;
                background: linear-gradient(120deg, #160b45, #2b1a8a 55%, #2166f5); opacity: 0; transition: opacity .6s ease; }
            #film-card.on { opacity: 1; }
            #film-card b { font-size: 64px; font-weight: 850; }
            #film-card span { font-size: 27px; opacity: .92; }
            #film-pointer { position: absolute; left: 0; top: 0; width: 26px; height: 26px; filter: drop-shadow(0 2px 3px rgba(0, 0, 0, .45)); }
            .film-ring { position: absolute; width: 44px; height: 44px; margin: -22px; border: 3px solid #2166f5; border-radius: 50%; animation: film-ring .55s ease-out forwards; }
            @keyframes film-ring { from { scale: .2; opacity: 1; } to { scale: 1.25; opacity: 0; } }
        </style><div id="film-card"><b></b><span></span></div><div id="film-caption"></div>
        <svg id="film-pointer" viewBox="0 0 24 24"><path d="M4 2v18l5-4.6 3 6.6 3-1.4-3-6.4h7z" fill="#fff" stroke="#160b45" stroke-width="1.5" stroke-linejoin="round"/></svg>`;
        document.documentElement.append(layer);
        const pointer = layer.querySelector('#film-pointer');
        const place = () => pointer.style.transform = `translate(${sessionStorage.filmX ?? 640}px, ${sessionStorage.filmY ?? 400}px)`;
        place();
        addEventListener('mousemove', e => { sessionStorage.filmX = e.clientX; sessionStorage.filmY = e.clientY; place(); }, true);
        addEventListener('mousedown', e => {
            const ring = document.createElement('i');
            ring.className = 'film-ring';
            ring.style.left = `${e.clientX}px`;
            ring.style.top = `${e.clientY}px`;
            layer.append(ring);
            setTimeout(() => ring.remove(), 600);
        }, true);
        const caption = layer.querySelector('#film-caption');
        window.film = {
            say(text) {
                sessionStorage.filmText = text;
                caption.classList.remove('on');
                setTimeout(() => { if (text) { caption.textContent = text; caption.classList.add('on'); } }, 300);
            },
            card(title, text) {
                const card = layer.querySelector('#film-card');
                if (title) {
                    card.querySelector('b').textContent = title;
                    card.querySelector('span').textContent = text;
                }
                pointer.style.opacity = title ? 0 : 1;
                card.classList.toggle('on', Boolean(title));
            }
        };
        if (sessionStorage.filmText) {
            caption.textContent = sessionStorage.filmText;
            caption.classList.add('on');
        }
    };
    if (document.readyState === 'loading') addEventListener('DOMContentLoaded', setUp);
    else setUp();
}

const helper = await chromium.launch({ channel: 'chrome' });
const lucas = await helper.newPage();
lucas.setDefaultTimeout(20000);
await lucas.goto(`${base}/login`);
const lucasSignIn = lucas.getByRole('button', { name: 'Sign in' });
await fillForm(lucas, lucasSignIn, [['Email', 'lucas.moreau@demo.example.com'], ['Password', password]]);
await lucasSignIn.click();
await lucas.waitForURL('**/groups');
await lucas.goto(`${base}/messages`);
await lucas.locator('.messenger .conversation', { hasText: 'Alex Taylor' }).click();
const lucasBox = lucas.locator('.messenger-thread').getByPlaceholder('Aa');
await lucasBox.waitFor();

const browser = await chromium.launch({
    channel: 'chrome',
    headless: false,
    ignoreDefaultArgs: ['--enable-automation'],
    args: ['--window-position=0,0', '--window-size=1280,800', '--force-device-scale-factor=1.5',
        '--disable-infobars', '--test-type', '--hide-scrollbars', '--lang=en-US']
});
const context = await browser.newContext({ viewport: null, colorScheme: 'light', locale: 'en-US' });
await context.addInitScript(decorate);
const page = await context.newPage();
page.setDefaultTimeout(20000);

const cdp = await context.newCDPSession(page);
const { windowId } = await cdp.send('Browser.getWindowForTarget');
await cdp.send('Browser.setWindowBounds', { windowId, bounds: { left: 0, top: 0, width: 1280, height: 800 } });
await pause(1000);
const bar = await page.evaluate(() => outerHeight - innerHeight);
await cdp.send('Browser.setWindowBounds', { windowId, bounds: { left: 0, top: -bar, width: 1280, height: 720 + bar } });
await pause(1000);
const size = await page.evaluate(() => [innerWidth, innerHeight, screenX, screenY, devicePixelRatio]);
console.log('Window:', size.join(' '), 'bar', bar);
if (Math.abs(size[0] - 1280) > 4 || Math.abs(size[1] - 720) > 4) throw new Error('The window does not fill the picture.');

let at = [640, 400];
const say = async (text, ms = 600) => { await page.evaluate(t => window.film.say(t), text); await pause(ms); };
const card = (title, text) => page.evaluate(([a, b]) => window.film.card(a, b), [title, text]);
const ease = t => t < .5 ? 2 * t * t : 1 - (2 - 2 * t) ** 2 / 2;

async function scroll(distance, ms = 1300) {
    await page.evaluate(([by, time]) => new Promise(done => {
        const from = scrollY;
        const target = Math.max(0, Math.min(from + by, document.documentElement.scrollHeight - innerHeight));
        const start = performance.now();
        const step = now => {
            const t = Math.min(1, (now - start) / time);
            scrollTo({ top: from + (target - from) * (t < .5 ? 2 * t * t : 1 - (2 - 2 * t) ** 2 / 2), behavior: 'instant' });
            t < 1 ? requestAnimationFrame(step) : done();
        };
        requestAnimationFrame(step);
    }), [distance, ms]);
}

const top = () => scroll(-20000, 900);

async function show(locator, place = .42) {
    await locator.waitFor();
    const box = await locator.boundingBox();
    const view = await page.evaluate(() => innerHeight);
    if (box.y < 90 || box.y + Math.min(box.height, view * .5) > view - 110)
        await scroll(box.y - view * place);
    await pause(250);
}

async function click(locator, after = 700) {
    if (!await locator.evaluate(element => Boolean(element.closest('.app-topbar, .app-sidebar, .chat-dock')))) await show(locator);
    const box = await locator.boundingBox();
    const to = [box.x + Math.min(box.width / 2, 160), box.y + box.height / 2];
    const steps = Math.max(14, Math.min(34, Math.round(Math.hypot(to[0] - at[0], to[1] - at[1]) / 22)));
    for (let i = 1; i <= steps; i++) {
        const t = ease(i / steps);
        await page.mouse.move(at[0] + (to[0] - at[0]) * t, at[1] + (to[1] - at[1]) * t);
        await pause(16);
    }
    at = to;
    await pause(200);
    await page.mouse.down();
    await pause(70);
    await page.mouse.up();
    await pause(after);
}

async function type(locator, text) {
    await click(locator, 200);
    await locator.pressSequentially(text, { delay: 38 });
    await pause(350);
}

async function menu(name) {
    const link = page.locator('.nav-panel a.nav-link', { hasText: name }).first();
    await link.evaluate(element => {
        const side = element.closest('.app-sidebar');
        const [box, frame] = [element.getBoundingClientRect(), side.getBoundingClientRect()];
        if (box.bottom > frame.bottom - 20 || box.top < frame.top)
            side.scrollBy({ top: box.top - frame.top - frame.height / 2, behavior: 'smooth' });
    });
    await pause(500);
    await click(link, 1200);
}

await page.goto(`${base}/login`);
const signIn = page.getByRole('button', { name: 'Sign in' });
await signIn.waitFor();
await pause(2500);
await card('5CA Connect', 'The social side of work');
await pause(1200);

const recorder = spawn('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'x11grab', '-draw_mouse', '0', '-framerate', '30',
    '-video_size', `${width}x${height}`, '-i', process.env.DISPLAY, '-c:v', 'libx264', '-preset', 'ultrafast', '-crf', '14',
    'raw.mkv'], { stdio: ['pipe', 'inherit', 'inherit'] });
const recorded = once(recorder, 'exit');
const started = Date.now();
const chapter = name => console.log(`${((Date.now() - started) / 1000).toFixed(1)}s ${name}`);

try {
    await pause(5000);
    await card();
    await pause(700);

    chapter('sign in');
    await say('Sign in to reach your community');
    await type(page.getByPlaceholder('Email'), presenter);
    await type(page.getByPlaceholder('Password'), password);
    await page.keyboard.press('Tab');
    await click(signIn, 200);
    await page.waitForURL('**/groups');
    await page.locator('.nav-panel').waitFor();

    chapter('feed');
    await menu('Feed');
    await page.locator('.post-card.is-pinned').waitFor();
    await say('News, announcements and people in one place', 1600);
    await say('Share an update, with photos or documents');
    await type(page.locator('.composer textarea'), 'The new team guide is ready. Have a look! #welcome');
    await page.locator('.composer .document-picker input[type=file]').setInputFiles({
        name: 'Team guide.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7 demo '.padEnd(420000, ' '))
    });
    await page.locator('.composer .document-row').waitFor();
    await pause(900);
    await click(page.getByRole('button', { name: 'Publish' }), 300);
    await show(page.locator('.post-card', { hasText: 'The new team guide is ready' }).first(), .3);
    await pause(1900);

    chapter('poll');
    await say('Ask the team with a poll');
    const poll = page.locator('.post-card', { hasText: 'next team evening' }).first();
    await click(poll.getByRole('button', { name: /Board games/ }), 2100);

    chapter('react');
    await say('React and comment in one click');
    const thanks = page.locator('.post-card', { hasText: 'Huge thanks to the evening shift' }).first();
    await click(thanks.getByRole('button', { name: 'React ▾' }), 500);
    await click(thanks.locator('.reaction-option[title=Celebrate]'), 900);
    const comment = thanks.getByPlaceholder('Write a comment...');
    await type(comment, 'Well done everyone!');
    await comment.press('Enter');
    await thanks.locator('.comment-row', { hasText: 'Well done everyone!' }).waitFor();
    await pause(1500);

    chapter('kudos');
    await say('');
    await top();
    await menu('Kudos');
    await say('Say thank you in public with kudos');
    await type(page.getByLabel('Who do you want to thank?'), 'Yasmine');
    await click(page.locator('.mention-option', { hasText: 'Yasmine Trabelsi' }).first(), 400);
    await click(page.locator('.kudos-choice', { hasText: 'Great idea' }), 300);
    await type(page.getByLabel('What did they do?'), 'Thanks for the brilliant onboarding week!');
    await click(page.getByRole('button', { name: 'Send kudos' }), 2600);
    await show(page.locator('.kudos-card', { hasText: 'brilliant onboarding' }), .3);
    await pause(1500);

    chapter('quiz');
    await say('');
    await top();
    await menu('Quizzes');
    await say('Learn and have fun with quizzes', 900);
    await click(page.locator('.event-row', { hasText: 'How well do you know the job?' }).first(), 900);
    await click(page.getByRole('button', { name: 'Start the quiz' }), 700);
    for (const answer of ['Listen', 'A different password for each account', 'Every twenty minutes', 'Customer Relationship Management'])
        await click(page.locator('.quiz-option', { hasText: answer }), 200);
    await click(page.getByRole('button', { name: 'Send my answers' }), 300);
    await page.locator('.quiz-score').waitFor();
    await top();
    await say('Everyone climbs the leaderboard', 1700);
    await show(page.locator('.leaderboard-row').first(), .25);
    await pause(1900);

    chapter('events');
    await say('');
    await top();
    await menu('Events');
    await say('Plan events in a shared calendar', 1200);
    if (new Date().getDate() > 20) await click(page.getByRole('button', { name: 'Next month' }), 1500);
    await show(page.locator('.calendar-event').first(), .4);
    await pause(1200);

    chapter('chat');
    await lucasBox.pressSequentially('Hey Alex! Are you coming to the quiz night?', { delay: 15 });
    await lucasBox.press('Enter');
    await page.locator('.chat-alert').waitFor();
    await say('Private messages arrive instantly', 900);
    await click(page.locator('.chat-alert'), 900);
    const chat = page.locator('.chat-window');
    await chat.locator('.chat-row', { hasText: 'quiz night' }).waitFor();
    await type(chat.getByPlaceholder('Aa'), 'Of course! Save me a seat 😄');
    await page.keyboard.press('Enter');
    await pause(1300);
    await lucasBox.pressSequentially('Great, see you there! 🎉', { delay: 85 });
    await lucasBox.press('Enter');
    await chat.locator('.chat-row', { hasText: 'see you there' }).waitFor();
    await pause(1700);
    await click(chat.getByRole('button', { name: 'Close' }), 400);

    chapter('admin');
    await say('');
    await menu('Dashboard');
    await page.getByRole('heading', { name: 'Engagement', exact: true }).waitFor();
    await say('Admins follow activity and moderate content', 1700);
    await scroll(520, 1700);
    await pause(1700);
    await scroll(650, 1700);
    await pause(1500);

    chapter('dark');
    await say('Light or dark mode, on computer and phone');
    await top();
    await click(page.locator('.app-topbar').getByRole('button', { name: 'Switch between light and dark mode' }), 1300);
    await menu('Feed');
    await page.locator('.post-card.is-pinned').waitFor();
    await scroll(620, 2200);
    await pause(900);
    await say('', 300);
    await card('5CA Connect', 'Ready for a pilot?');
    await pause(4000);
    chapter('end');
} catch (error) {
    await page.screenshot({ path: 'video-failure.png' });
    console.log(page.url(), (await page.locator('body').innerText()).slice(0, 1200));
    process.exitCode = 1;
    console.error(error);
} finally {
    recorder.stdin.write('q');
    await recorded;
    await browser.close();
    await helper.close();
}
