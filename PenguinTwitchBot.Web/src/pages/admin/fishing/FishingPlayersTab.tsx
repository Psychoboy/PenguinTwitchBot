import {
  Badge,
  Button,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Text,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Coins, Gift, Minus, Plus, SlidersHorizontal } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  getBoostTypeLabel,
  getEquipmentSlotLabel,
  givePlayerItem,
  managePlayerGold,
  type FishingPlayerGoldDto,
  type FishingShopItemAdminDto,
} from '../../../api/fishingAdminApi';

function playerName(player: FishingPlayerGoldDto) {
  return player.displayName || player.username;
}

function playerLabel(player: FishingPlayerGoldDto) {
  const name = playerName(player);
  return name.toLowerCase() === player.username.toLowerCase() ? name : `${name} (@${player.username})`;
}

interface FishingPlayersTabProps {
  players: FishingPlayerGoldDto[];
  shopItems: FishingShopItemAdminDto[];
  onRefresh: () => void;
}

export function FishingPlayersTab({
  players,
  shopItems,
  onRefresh,
}: FishingPlayersTabProps) {
  const [selectedUserId, setSelectedUserId] = useState<string | null>(null);
  const [goldAmount, setGoldAmount] = useState<number | string>(0);
  const [pendingGoldAction, setPendingGoldAction] = useState<'add' | 'remove' | 'set' | null>(null);
  const [selectedItemId, setSelectedItemId] = useState<string | null>(null);

  const selectedPlayer = useMemo(
    () => players.find((p) => p.userId === selectedUserId) ?? null,
    [players, selectedUserId],
  );

  const enabledShopItems = useMemo(
    () => shopItems.filter((i) => i.enabled).sort((a, b) => a.name.localeCompare(b.name)),
    [shopItems],
  );

  const parsedAmount =
    typeof goldAmount === 'number'
      ? Math.round(goldAmount)
      : Number.parseInt(String(goldAmount), 10) || 0;

  const goldMutation = useMutation({
    mutationFn: (action: 'add' | 'remove' | 'set') => {
      if (!selectedPlayer) throw new Error('Select a player first.');
      return managePlayerGold({
        userId: selectedPlayer.userId,
        username: selectedPlayer.username,
        action,
        amount: parsedAmount,
      });
    },
    onSuccess: (updated) => {
      setPendingGoldAction(null);
      notifications.show({
        color: 'ptbSuccess',
        message: `Updated ${playerName(updated)}'s gold balance to ${updated.totalGold.toLocaleString()}g.`,
      });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Gold operation failed.',
      }),
  });

  const giveItemMutation = useMutation({
    mutationFn: () => {
      if (!selectedPlayer || !selectedItemId) throw new Error('Select a player and item.');
      return givePlayerItem(selectedPlayer.userId, selectedItemId);
    },
    onSuccess: () => {
      const itemName = enabledShopItems.find((i) => i.id === selectedItemId)?.name ?? 'item';
      notifications.show({
        color: 'ptbSuccess',
        message: `Gave '${itemName}' to ${selectedPlayer ? playerName(selectedPlayer) : 'player'}.`,
      });
      setSelectedItemId(null);
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to give item to player.',
      }),
  });

  const projectedGold = () => {
    if (!selectedPlayer || !pendingGoldAction) return 0;
    if (pendingGoldAction === 'add') return selectedPlayer.totalGold + parsedAmount;
    if (pendingGoldAction === 'remove') return selectedPlayer.totalGold - parsedAmount;
    return parsedAmount;
  };

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Text fw={700} size="sm">Select Player</Text>
          <Select
            size="xs"
            searchable
            clearable
            placeholder="Search player by display name, username or user ID..."
            data={players.map((p) => ({
              value: p.userId,
              label: `${playerLabel(p)} (${p.totalGold.toLocaleString()}g) - ${p.userId}`,
            }))}
            value={selectedUserId}
            onChange={setSelectedUserId}
            style={{ maxWidth: 460 }}
          />
        </Stack>
      </Paper>

      {selectedPlayer && (
        <SimpleGrid cols={{ base: 1, lg: 2 }} spacing="md">
          <Paper withBorder p="md" radius="sm" className="ptb-surface">
            <Stack gap="sm">
              <Group justify="space-between">
                <div>
                  <Text fw={700} size="sm">{playerLabel(selectedPlayer)}</Text>
                  <Text size="xs" c="dimmed" ff="monospace">{selectedPlayer.userId}</Text>
                </div>
                <Badge size="md" variant="light" color="yellow" leftSection={<Coins size={13} />}>
                  {selectedPlayer.totalGold.toLocaleString()}g
                </Badge>
              </Group>

              <NumberInput
                size="xs"
                label="Gold Amount"
                min={0}
                allowDecimal={false}
                value={goldAmount}
                onChange={setGoldAmount}
              />

              <Group gap="xs" wrap="wrap">
                <Button
                  size="xs"
                  color="ptbSuccess"
                  leftSection={<Plus size={13} />}
                  disabled={
                    parsedAmount <= 0 ||
                    goldMutation.isPending ||
                    (selectedPlayer != null && selectedPlayer.totalGold + parsedAmount > 2147483647)
                  }
                  onClick={() => setPendingGoldAction('add')}
                >
                  Add Gold
                </Button>
                <Button
                  size="xs"
                  color="ptbWarning"
                  leftSection={<Minus size={13} />}
                  disabled={
                    parsedAmount <= 0 ||
                    goldMutation.isPending ||
                    (selectedPlayer != null && parsedAmount > selectedPlayer.totalGold)
                  }
                  title={
                    selectedPlayer != null && parsedAmount > selectedPlayer.totalGold
                      ? 'Amount exceeds the player\'s current balance.'
                      : undefined
                  }
                  onClick={() => setPendingGoldAction('remove')}
                >
                  Remove Gold
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<SlidersHorizontal size={13} />}
                  disabled={parsedAmount < 0 || goldMutation.isPending}
                  onClick={() => setPendingGoldAction('set')}
                >
                  Set Gold
                </Button>
              </Group>
            </Stack>
          </Paper>

          <Paper withBorder p="md" radius="sm" className="ptb-surface">
            <Stack gap="sm">
              <Text fw={700} size="sm">Give Shop Item (includes Admin-Only items)</Text>
              <Select
                size="xs"
                searchable
                clearable
                placeholder="Select an enabled shop item..."
                data={enabledShopItems.map((i) => ({
                  value: i.id,
                  label: `${i.name} [${getEquipmentSlotLabel(i.equipmentSlot)} · ${getBoostTypeLabel(i.boostType)}]${i.isAdminOnly ? ' (Admin)' : ''}`,
                }))}
                value={selectedItemId}
                onChange={setSelectedItemId}
              />
              <Group>
                <Button
                  size="xs"
                  leftSection={<Gift size={13} />}
                  loading={giveItemMutation.isPending}
                  disabled={!selectedItemId || giveItemMutation.isPending}
                  onClick={() => giveItemMutation.mutate()}
                >
                  Give Item to Player
                </Button>
              </Group>
            </Stack>
          </Paper>
        </SimpleGrid>
      )}

      <Modal
        opened={Boolean(pendingGoldAction)}
        onClose={() => {
          if (!goldMutation.isPending) setPendingGoldAction(null);
        }}
        closeOnClickOutside={!goldMutation.isPending}
        closeOnEscape={!goldMutation.isPending}
        withCloseButton={!goldMutation.isPending}
        title="Confirm Gold Operation"
        size="sm"
        centered
      >
        <Stack gap="md">
          <Text size="sm">
            {pendingGoldAction === 'add'
              ? `Add ${parsedAmount.toLocaleString()}g to ${selectedPlayer ? playerName(selectedPlayer) : 'player'}?`
              : pendingGoldAction === 'remove'
                ? `Remove ${parsedAmount.toLocaleString()}g from ${selectedPlayer ? playerName(selectedPlayer) : 'player'}?`
                : `Set ${selectedPlayer ? playerName(selectedPlayer) : 'player'}'s gold to ${parsedAmount.toLocaleString()}g?`}
          </Text>
          <Text size="xs" c="dimmed">
            Current: {selectedPlayer?.totalGold.toLocaleString()}g -&gt; Projected: {projectedGold().toLocaleString()}g
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              size="xs"
              variant="default"
              disabled={goldMutation.isPending}
              onClick={() => setPendingGoldAction(null)}
            >
              Cancel
            </Button>
            <Button
              size="xs"
              loading={goldMutation.isPending}
              disabled={goldMutation.isPending}
              onClick={() => pendingGoldAction && goldMutation.mutate(pendingGoldAction)}
            >
              Confirm
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
