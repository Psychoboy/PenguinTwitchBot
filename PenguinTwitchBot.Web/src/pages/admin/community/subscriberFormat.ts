export function formatSubTier(tier: string): string {
  switch (tier) {
    case '1000':
      return 'Tier 1';
    case '2000':
      return 'Tier 2';
    case '3000':
      return 'Tier 3';
    default:
      return tier || 'Unknown';
  }
}

export function subTierColor(tier: string): string {
  if (tier === '3000') return 'ptbWarning';
  if (tier === '2000') return 'ptbSecondary';
  return 'ptbPrimary';
}
