import {
  Alert,
  Badge,
  Button,
  Divider,
  Group,
  Modal,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Coins, Shield, Timer, Wrench } from 'lucide-react';
import { fetchFishingItemPreview } from '../../api/fishingApi';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';

interface ItemPreviewModalProps {
  shopItemId: string | null;
  onClose: () => void;
}

export function ItemPreviewModal({ shopItemId, onClose }: ItemPreviewModalProps) {
  const query = useQuery({
    queryKey: ['fishing-item-preview', shopItemId],
    queryFn: ({ signal }) => fetchFishingItemPreview(shopItemId!, signal),
    enabled: Boolean(shopItemId),
  });

  const item = query.data?.shopItem;
  const rows = query.data?.comparisonRows ?? [];

  return (
    <Modal opened={Boolean(shopItemId)} onClose={onClose} title="Item Preview" size="lg" centered>
      {query.isLoading ? (
        <Stack gap="sm">
          <Skeleton height={28} />
          <Skeleton height={120} />
        </Stack>
      ) : query.isError && !query.data ? (
        <QueryErrorAlert title="Unable to load item preview" error={query.error} onRetry={() => void query.refetch()} />
      ) : item ? (
        <Stack gap="md">
          <div>
            <Title order={4}>{item.name}</Title>
            {item.description && (
              <Text size="sm" c="dimmed">
                {item.description}
              </Text>
            )}
          </div>

          <Group gap="xs" wrap="wrap">
            <Badge color="ptbWarning" variant="outline" leftSection={<Coins size={12} />}>
              {item.cost.toLocaleString()} Gold
            </Badge>
            {item.equipmentSlot && (
              <Badge color="ptbInfo" variant="outline">
                {item.equipmentSlot} Slot
              </Badge>
            )}
            {item.maxUses != null && (
              <Badge color="ptbSecondary" variant="outline" leftSection={<Timer size={12} />}>
                {item.maxUses} Uses
              </Badge>
            )}
            {item.maxDurability != null && (
              <Badge color="ptbInfo" variant="outline" leftSection={<Wrench size={12} />}>
                {item.maxDurability} Max Durability (-{item.durabilityLossPerUse ?? 1}/use)
              </Badge>
            )}
            {item.disableBreaking && (
              <Badge color="ptbSuccess" variant="outline" leftSection={<Shield size={12} />}>
                Unbreakable
              </Badge>
            )}
          </Group>

          {item.maxDurability != null ? (
            <Alert color="ptbInfo" py="xs">
              <Text size="xs">
                Durability equipment: Degrades by {item.durabilityLossPerUse ?? 1} per cast. Can be repaired in your inventory with gold.
              </Text>
            </Alert>
          ) : item.disableBreaking ? (
            <Alert color="ptbSuccess" py="xs">
              <Text size="xs">
                Unbreakable: Immune to snapping, jamming, breakage, and equipment accidents.
              </Text>
            </Alert>
          ) : null}

          <Divider color="var(--ptb-divider)" />

          <Stack gap="xs">
            <Text fw={600} size="sm">Boost Effects</Text>
            <Group gap="xs" wrap="wrap">
              {item.boosts.map((b, idx) => (
                <Badge key={idx} color={b.amount < 0 ? 'ptbError' : 'ptbSuccess'} variant="light">
                  {b.boostTypeDisplay} {b.formattedPercent}
                </Badge>
              ))}
            </Group>
            {item.targetFishName && (
              <Text size="xs" c="dimmed">
                Targets: <strong>{item.targetFishName}</strong>
              </Text>
            )}
            {item.targetCategory && (
              <Text size="xs" c="dimmed">
                Category: <strong>{item.targetCategory}</strong>
              </Text>
            )}
          </Stack>

          {rows.length > 0 && (
            <Stack gap="xs">
              <Text fw={600} size="sm">Current vs If Equipped</Text>
              <Table verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Metric</Table.Th>
                    <Table.Th>Current</Table.Th>
                    <Table.Th>New</Table.Th>
                    <Table.Th>Diff</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {rows.map((row) => (
                    <Table.Tr key={row.metric}>
                      <Table.Td><Text fw={600} size="xs">{row.metric}</Text></Table.Td>
                      <Table.Td><Text size="xs">{row.currentDisplay}</Text></Table.Td>
                      <Table.Td><Text size="xs">{row.newDisplay}</Text></Table.Td>
                      <Table.Td>
                        <Badge
                          size="xs"
                          color={row.diffValue > 0 ? 'ptbSuccess' : row.diffValue < 0 ? 'ptbError' : 'gray'}
                          variant="light"
                        >
                          {row.diffValue >= 0 ? '+' : ''}
                          {row.diffDisplay}
                        </Badge>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
              <Text size="xs" c="dimmed">
                Preview replaces your currently equipped item in the same slot (if any), so numbers match real equip behavior.
              </Text>
            </Stack>
          )}

          <Group justify="flex-end">
            <Button onClick={onClose}>Close</Button>
          </Group>
        </Stack>
      ) : null}
    </Modal>
  );
}
