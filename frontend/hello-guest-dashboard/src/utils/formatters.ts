export function formatInr(amount: number | null | undefined): string {
  if (amount === null || amount === undefined) return '—';
  return new Intl.NumberFormat('en-IN', {
    style: 'currency',
    currency: 'INR',
    maximumFractionDigits: 2
  }).format(amount);
}

export function formatDateTime(iso: string | null | undefined, timezone = 'Asia/Kolkata'): string {
  if (!iso) return 'Never';
  return new Intl.DateTimeFormat('en-IN', {
    timeZone: timezone,
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit'
  }).format(new Date(iso));
}

export function formatBirthdayDisplay(
  dob: string | null,
  month: number | null,
  day: number | null,
  yearKnown: boolean
): string {
  if (!month || !day) return 'Not provided';
  const d = new Date(Date.UTC(2024, month - 1, day));
  const formatted = new Intl.DateTimeFormat('en-IN', {
    timeZone: 'UTC',
    day: '2-digit',
    month: 'short'
  }).format(d);
  if (yearKnown && dob) {
    return `${formatted} ${dob.slice(0, 4)}`;
  }
  return formatted;
}

export function rewardTypeLabel(rewardType: number, discountValue: number): string {
  switch (rewardType) {
    case 1:
      return `${discountValue}% Off`;
    case 2:
      return `${formatInr(discountValue)} Off`;
    case 3:
      return 'Free Item';
    default:
      return 'Special Offer';
  }
}
