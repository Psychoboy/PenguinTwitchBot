import { Badge, Button, Group, Paper } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Backpack,
  Coins,
  Fish,
  Flame,
  HelpCircle,
  ShoppingCart,
  Trophy,
  Wrench,
  BarChart3,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { fetchFishingStatus, repairAllFishingEquipped } from '../../api/fishingApi';
import { castFishingLine } from '../../api/liveGamesApi';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';

interface FishingNavBarProps {
  activeTab: 'shop' | 'inventory' | 'leaderboard' | 'tournaments' | 'help';
  onDataChanged?: () => void;
}

export function FishingNavBar({ activeTab, onDataChanged }: FishingNavBarProps) {
  const queryClient = useQueryClient();
  const { isAuthenticated } = useAppBootstrap();
  const [nowMs, setNowMs] = useState(() => Date.now());

  const statusQuery = useQuery({
    queryKey: ['fishing-status'],
    queryFn: ({ signal }) => fetchFishingStatus(signal),
    staleTime: 10 * 1000,
  });

  useEffect(() => {
    const timer = window.setInterval(() => {
      setNowMs(Date.now());
    }, 1000);
    return () => window.clearInterval(timer);
  }, []);

  const status = statusQuery.data;
  const elapsedSeconds =
    statusQuery.dataUpdatedAt > 0
      ? Math.max(0, Math.floor((nowMs - statusQuery.dataUpdatedAt) / 1000))
      : 0;
  const cooldown = Math.max(0, (status?.castCooldownRemaining ?? 0) - elapsedSeconds);

  const invalidateFishing = () => {
    void queryClient.invalidateQueries({ queryKey: ['fishing-status'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-leaderboard'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-goals'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-fish-top'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-tournaments'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-shop'] });
    void queryClient.invalidateQueries({ queryKey: ['fishing-inventory'] });
    onDataChanged?.();
  };

  const castMutation = useMutation({
    mutationFn: castFishingLine,
    onSuccess: (res) => {
      notifications.show({
        title: res.success ? 'Cast Result' : 'Fishing',
        message: res.message,
        color: res.success ? (res.isAccident ? 'ptbWarning' : 'ptbSuccess') : 'ptbInfo',
      });
      invalidateFishing();
    },
    onError: (err) => {
      notifications.show({
        title: 'Cast Failed',
        message: err instanceof Error ? err.message : 'Unable to cast line.',
        color: 'ptbError',
      });
    },
  });

  const repairAllMutation = useMutation({
    mutationFn: repairAllFishingEquipped,
    onSuccess: (res) => {
      notifications.show({
        title: 'Gear Repaired',
        message: res.message,
        color: 'ptbSuccess',
      });
      invalidateFishing();
    },
    onError: (err) => {
      notifications.show({
        title: 'Repair Failed',
        message: err instanceof Error ? err.message : 'Unable to repair gear.',
        color: 'ptbError',
      });
    },
  });

  return (
    <Paper withBorder className="ptb-surface" p="xs" radius="md">
      <Group justify="space-between" align="center" wrap="wrap" gap="xs">
        <Group gap={6} wrap="wrap">
          <Button
            component={Link}
            to="/fishing/shop"
            size="xs"
            variant={activeTab === 'shop' ? 'filled' : 'subtle'}
            leftSection={<ShoppingCart size={14} />}
          >
            Shop
          </Button>
          <Button
            component={Link}
            to="/fishing/inventory"
            size="xs"
            variant={activeTab === 'inventory' ? 'filled' : 'subtle'}
            leftSection={<Backpack size={14} />}
          >
            Inventory
          </Button>
          <Button
            component={Link}
            to="/fishing/leaderboard"
            size="xs"
            variant={activeTab === 'leaderboard' ? 'filled' : 'subtle'}
            leftSection={<BarChart3 size={14} />}
          >
            Leaderboard &amp; Dex
          </Button>
          <Button
            component={Link}
            to="/fishing/tournaments"
            size="xs"
            variant={activeTab === 'tournaments' ? 'filled' : 'subtle'}
            leftSection={<Trophy size={14} />}
          >
            Tournaments
          </Button>
          <Button
            component={Link}
            to="/fishing/help"
            size="xs"
            variant={activeTab === 'help' ? 'filled' : 'subtle'}
            leftSection={<HelpCircle size={14} />}
          >
            Help
          </Button>
        </Group>

        <Group gap={6} wrap="wrap">
          {status?.activeFrenzy && (
            <Badge color="ptbWarning" variant="filled" leftSection={<Flame size={12} />}>
              {status.activeFrenzy.name} ({status.activeFrenzy.bonusSummary})
            </Badge>
          )}

          {(status?.activeTournamentCount ?? 0) > 0 && (
            <Badge
              component={Link}
              to="/fishing/tournaments"
              color="ptbInfo"
              variant="outline"
              leftSection={<Trophy size={12} />}
              style={{ cursor: 'pointer' }}
            >
              {status!.activeTournamentCount} Active {status!.activeTournamentCount === 1 ? 'Tournament' : 'Tournaments'}
            </Badge>
          )}

          {isAuthenticated && status && (
            <>
              {status.featureEnabled && status.fishingEnabled && (
                <Button
                  size="xs"
                  color="ptbSuccess"
                  leftSection={<Fish size={14} />}
                  loading={castMutation.isPending}
                  disabled={!status.fishingCanCast || cooldown > 0}
                  onClick={() => castMutation.mutate()}
                >
                  {!status.fishingCanCast
                    ? 'Stream Offline'
                    : cooldown > 0
                      ? `Cast (${cooldown}s)`
                      : 'Cast Line'}
                </Button>
              )}

              <Badge color="ptbWarning" variant="outline" leftSection={<Coins size={12} />}>
                {status.userGold.toLocaleString()} g
              </Badge>

              {status.repairCost > 0 && (
                <Button
                  size="xs"
                  color={status.hasBrokenGear ? 'ptbError' : 'ptbWarning'}
                  leftSection={<Wrench size={14} />}
                  loading={repairAllMutation.isPending}
                  disabled={status.userGold < status.repairCost}
                  onClick={() => repairAllMutation.mutate()}
                >
                  {status.hasBrokenGear ? 'Fix Broken' : 'Repair All'} ({status.repairCost.toLocaleString()}g)
                </Button>
              )}
            </>
          )}
        </Group>
      </Group>
    </Paper>
  );
}
