import { Badge } from '@mantine/core';

export function getRankBadgeColor(rank: string): string {
  switch (rank.toLowerCase()) {
    case 'viewer':
      return 'ptbSuccess';
    case 'subscriber':
      return 'ptbSecondary';
    case 'vip':
      return 'ptbInfo';
    case 'moderator':
      return 'ptbWarning';
    case 'streamer':
      return 'ptbError';
    default:
      return 'ptbPrimary';
  }
}

export function RankBadge({ rank }: { rank: string }) {
  return (
    <Badge size="sm" variant="light" color={getRankBadgeColor(rank)}>
      {rank}
    </Badge>
  );
}
