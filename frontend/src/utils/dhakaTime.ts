/**
 * Formats any ISO timestamp strictly in Asia/Dhaka (UTC+06:00),
 * independent of the cashier's browser or OS timezone.
 */
export function formatDhakaDateTime(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Dhaka',
    year: 'numeric',
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hour12: true
  }).format(date) + ' (BST)';
}

/** Returns today's calendar date (YYYY-MM-DD) in Asia/Dhaka timezone. */
export function todayInDhaka(): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Dhaka',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit'
  }).formatToParts(new Date());
  const y = parts.find((p) => p.type === 'year')?.value ?? '2026';
  const m = parts.find((p) => p.type === 'month')?.value ?? '12';
  const d = parts.find((p) => p.type === 'day')?.value ?? '01';
  return `${y}-${m}-${d}`;
}

/**
 * Converts a datetime-local input value (interpreted as Asia/Dhaka local time)
 * to an ISO-8601 string with explicit +06:00 offset.
 */
export function dhakaLocalInputToIso(localValue: string): string | undefined {
  if (!localValue.trim()) return undefined;
  return localValue.length === 16 ? `${localValue}:00+06:00` : `${localValue}+06:00`;
}

export function formatBdt(amount: number): string {
  return `৳ ${Math.trunc(amount).toLocaleString('en-US')}`;
}

export function generateIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return `idem-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
}
