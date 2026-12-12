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
  await expect(page.getByText('Tekrar oynatma').first()).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'tr');
});

test('plays layer 4 under duplicated messages to zero damage', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('radio', { name: '4 Idempotent tüketici' }).check({ force: true });
  await page.getByRole('radio', { name: 'Mesaj çoğalır' }).check({ force: true });

  await page.getByRole('button', { name: /eşzamanlı sipariş/ }).click();
  await expect(page.getByRole('button', { name: 'Oynuyor…' })).toBeVisible();
  await page.getByRole('button', { name: 'Sona atla' }).click();

  await expect(page.getByTestId('oversell')).toHaveText('0');
  await expect(page.getByTestId('cancelled')).toHaveText('0');
  await expect(page.getByTestId('missed')).toHaveText('0');
  await expect(page.getByRole('heading', { name: /Ne oldu/ })).toContainText('Katman 4');
  await expect(page.getByText(/Koşu bitti: 0 fazla satış/)).toBeAttached();
});

test('a broker outage on layer 2 shows the dual-write damage and layer 3 removes it', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('radio', { name: 'Taşıyıcı durur' }).check({ force: true });
  await page.getByRole('radio', { name: '2 Merkezi rezervasyon' }).check({ force: true });

  await expect(page.getByTestId('oversell')).toHaveText('0');
  await expect(page.getByTestId('cancelled')).not.toHaveText('0');

  await page.getByRole('row', { name: /3 Transactional outbox/ }).getByRole('button').click();
  await expect(page.getByTestId('cancelled')).toHaveText('0');
  await expect(page.getByRole('row', { name: /3 Transactional outbox/ })).toHaveAttribute('aria-current', 'true');
});

test('works with the keyboard alone', async ({ page }) => {
  await page.goto('./');
  await expect(page.getByTestId('oversell')).toHaveText('10');

  await page.getByRole('radio', { name: '0 Saf senkron' }).focus();
  await page.keyboard.press('ArrowRight');
  await expect(page.getByRole('radio', { name: '1 Olayla stok yayını' })).toBeChecked();
  await expect(page.getByTestId('oversell')).toHaveText('5');

  await page.getByRole('switch', { name: 'Güvenlik stoğu' }).focus();
  await page.keyboard.press('Space');
  await expect(page.getByRole('switch', { name: 'Güvenlik stoğu' })).toBeChecked();

  await page.getByRole('button', { name: /eşzamanlı sipariş/ }).focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('button', { name: 'Sona atla' })).toBeVisible();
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
  await page.getByRole('button', { name: 'Sona atla' }).click();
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
