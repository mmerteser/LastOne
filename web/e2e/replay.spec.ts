import { expect, test } from '@playwright/test';

test.beforeEach(async ({ page }) => {
  // Every request must stay on this origin: no fonts, scripts or analytics from elsewhere.
  page.on('request', (request) => {
    expect(new URL(request.url()).host, request.url()).toBe('127.0.0.1:4310');
  });
});

test('opens with a ready run so the value is visible at once', async ({ page }) => {
  await page.goto('./');

  await expect(page.getByTestId('oversell')).toHaveText('10');
  await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1);
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('LastOne');
  await expect(page.getByText('Kayıttan oynatma').first()).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'tr');
});

test('plays stage 4 under duplicated messages to zero damage', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('radio', { name: '4 Mükerrer mesaj kontrolü (inbox)' }).check({ force: true });
  await page.getByRole('radio', { name: 'Mesajlar mükerrer gelir' }).check({ force: true });

  await page.getByRole('button', { name: /eşzamanlı sipariş/ }).click();
  await expect(page.getByRole('button', { name: 'Oynatılıyor…' })).toBeVisible();
  await page.getByRole('button', { name: 'Sonuca geç' }).click();

  await expect(page.getByTestId('oversell')).toHaveText('0');
  await expect(page.getByTestId('cancelled')).toHaveText('0');
  await expect(page.getByTestId('missed')).toHaveText('0');
  await expect(page.getByRole('heading', { name: /Ne oldu/ })).toContainText('Aşama 4');
  await expect(page.getByText(/Simülasyon bitti: 0 fazla satış/)).toBeAttached();
});

test('a broker outage on stage 2 shows the dual-write damage and stage 3 removes it', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('radio', { name: 'Mesaj kuyruğu durur' }).check({ force: true });
  await page.getByRole('radio', { name: '2 Satıştan önce rezervasyon' }).check({ force: true });

  await expect(page.getByTestId('oversell')).toHaveText('0');
  await expect(page.getByTestId('cancelled')).not.toHaveText('0');

  await page.getByRole('row', { name: /3 Outbox/ }).getByRole('button').click();
  await expect(page.getByTestId('cancelled')).toHaveText('0');
  await expect(page.getByRole('row', { name: /3 Outbox/ })).toHaveAttribute('aria-current', 'true');
});

test('works with the keyboard alone', async ({ page }) => {
  await page.goto('./');
  await expect(page.getByTestId('oversell')).toHaveText('10');

  await page.getByRole('radio', { name: '0 Aralıklı stok eşitleme' }).focus();
  await page.keyboard.press('ArrowRight');
  await expect(page.getByRole('radio', { name: '1 Anlık stok bildirimi' })).toBeChecked();
  await expect(page.getByTestId('oversell')).toHaveText('5');

  await page.getByRole('switch', { name: 'Emniyet stoğu' }).focus();
  await page.keyboard.press('Space');
  await expect(page.getByRole('switch', { name: 'Emniyet stoğu' })).toBeChecked();

  await page.getByRole('button', { name: /eşzamanlı sipariş/ }).focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('button', { name: 'Sonuca geç' })).toBeVisible();
});

test('remembers the theme and applies it before the first paint', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.goto('./');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');

  await page.getByRole('button', { name: 'Açık temaya geç' }).click();
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'light');

  // The inline script must have set the theme before Angular boots.
  await page.addInitScript(() => {
    document.addEventListener('DOMContentLoaded', () => {
      (window as unknown as { themeAtLoad: string }).themeAtLoad = document.documentElement.dataset['theme'] ?? '';
    });
  });
  await page.reload();
  expect(await page.evaluate(() => (window as unknown as { themeAtLoad: string }).themeAtLoad)).toBe('light');
  await expect(page.getByRole('button', { name: 'Koyu temaya geç' })).toBeVisible();
});

test('has no horizontal scroll', async ({ page }) => {
  await page.goto('./');
  await expect(page.getByTestId('oversell')).toHaveText('10');

  const [scrollWidth, innerWidth] = await page.evaluate(() => [document.documentElement.scrollWidth, window.innerWidth]);
  expect(scrollWidth).toBeLessThanOrEqual(innerWidth);
});

test('with reduced motion a step-by-step summary replaces the animation', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('./');

  await expect(page.getByRole('heading', { name: 'Adım adım özet' })).toBeVisible();
  await page.getByRole('button', { name: /eşzamanlı sipariş/ }).click();
  await page.getByRole('button', { name: 'Sonuca geç' }).click();
  await expect(page.locator('circle.flight')).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'Adım adım özet' })).toBeVisible();
});

test('every recording in the index loads and ends with its recorded metrics', async ({ page, request }) => {
  const index = await (await request.get('runs/index.json')).json();
  expect(index.recordings).toHaveLength(50);
  for (const entry of index.recordings) {
    const record = await (await request.get(`runs/${entry.file}`)).json();
    expect(record.metrics).toEqual(entry.metrics);
  }

  await page.goto('./');
  await expect(page.getByRole('table').first().getByRole('row')).toHaveCount(6);
});

test('no element overflows its card, tables included', async ({ page }) => {
  await page.goto('./');
  await expect(page.getByTestId('oversell')).toHaveText('10');
  await expect(page.locator('app-comparison tbody tr')).toHaveCount(5);
  await expect(page.locator('app-safety-study tbody tr')).toHaveCount(6);

  const problems = await page.evaluate(() => {
    const found: string[] = [];
    const describe = (el: Element) =>
      `${el.tagName.toLowerCase()}${el.className && typeof el.className === 'string' ? '.' + el.className.split(' ').join('.') : ''}: ${(el.textContent ?? '').trim().slice(0, 40)}`;
    // Visually hidden for screen readers (1 px, clipped): not part of the layout.
    const hidden = (el: Element | null): boolean => {
      for (; el; el = el.parentElement) {
        const r = el.getBoundingClientRect();
        if (el.classList.contains('sr-only') || (r.width <= 1 && r.height <= 1)) return true;
      }
      return false;
    };
    for (const card of Array.from(document.querySelectorAll('.card'))) {
      const box = card.getBoundingClientRect();
      for (const el of Array.from(card.querySelectorAll('*'))) {
        if (hidden(el) || (el.closest('svg') !== null && el.tagName.toLowerCase() !== 'svg')) continue;
        const r = el.getBoundingClientRect();
        if (r.width === 0 && r.height === 0) continue;
        if (r.left < box.left - 0.5 || r.right > box.right + 0.5) {
          found.push(`sticks out of its card: ${describe(el)}`);
        }
        // Content hidden inside a scroll or clip container is overflow too, even if the page does not scroll.
        if (el.scrollWidth > el.clientWidth + 1 && getComputedStyle(el).overflowX !== 'visible') {
          found.push(`overflows inside: ${describe(el)} (${el.scrollWidth} > ${el.clientWidth})`);
        }
      }
    }
    return found;
  });

  expect(problems).toEqual([]);
});
