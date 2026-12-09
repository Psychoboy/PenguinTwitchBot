export function getRarityColor(rarity: string): string {
  switch (rarity.toLowerCase()) {
    case 'uncommon':
      return 'ptbSuccess';
    case 'rare':
      return 'ptbInfo';
    case 'epic':
      return 'ptbSecondary';
    case 'legendary':
      return 'ptbWarning';
    case 'mythical':
      return 'ptbError';
    default:
      return 'gray';
  }
}

export function getTierColor(tier: string): string {
  switch (tier.toLowerCase()) {
    case 'mid':
      return 'ptbInfo';
    case 'high':
      return 'ptbSecondary';
    case 'top':
      return 'ptbWarning';
    default:
      return 'gray';
  }
}

export function formatLocalDateTime(iso?: string | null): string {
  if (!iso) return '-';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '-';
  return date.toLocaleString(undefined, {
    month: 'numeric',
    day: 'numeric',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  });
}

export function formatLocalDate(iso?: string | null): string {
  if (!iso) return '-';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '-';
  return date.toLocaleDateString();
}

export function formatScore(score: number): string {
  return Math.abs(score % 1) < 0.0001
    ? Math.round(score).toLocaleString()
    : score.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}
