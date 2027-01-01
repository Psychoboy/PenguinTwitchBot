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

export type TierComparison = 'New' | 'Equipped' | 'Upgrade' | 'Downgrade' | 'Sidegrade';

export function compareTierToEquipped(
  item: { equipmentSlot?: string | null; maxUses?: number | null; tierValue: number },
  equipped: { tierValue: number } | undefined,
  isEquipped: boolean,
): TierComparison | null {
  if (item.maxUses != null || !item.equipmentSlot) return null;
  if (isEquipped) return 'Equipped';
  if (!equipped) return 'New';
  if (item.tierValue > equipped.tierValue) return 'Upgrade';
  if (item.tierValue < equipped.tierValue) return 'Downgrade';
  return 'Sidegrade';
}

export const SEASON_BOARD_TITLES: Record<string, string> = {
  Gold: 'Most Gold',
  Catches: 'Most Catches',
  MostValuable: 'Most Valuable Catch',
  Heaviest: 'Heaviest Catch',
  SnapLoss: 'Most Gold Lost to Accidents',
};
