import {
  Alert,
  Badge,
  Card,
  Code,
  Container,
  Divider,
  Group,
  Paper,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  Title,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import {
  Backpack,
  Coins,
  Diamond,
  Fish,
  Flame,
  HelpCircle,
  Lightbulb,
  Sparkles,
  Star,
  TrendingUp,
  Trophy,
} from 'lucide-react';
import { fetchFishingHelp } from '../../api/fishingApi';
import { FishingNavBar } from './FishingNavBar';
import { getRarityColor } from './fishingHelpers';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';

const RARITY_ORDER = ['Common', 'Uncommon', 'Rare', 'Epic', 'Legendary', 'Mythical'];

export function FishingHelpPage() {
  const query = useQuery({
    queryKey: ['fishing-help'],
    queryFn: ({ signal }) => fetchFishingHelp(signal),
    staleTime: 5 * 60 * 1000,
  });

  const resp = query.data;
  const help = resp?.data;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <FishingNavBar activeTab="help" />

        <div>
          <Group gap="xs">
            <HelpCircle size={28} color="var(--ptb-primary)" />
            <Title order={2} style={{ color: 'var(--ptb-primary)' }}>
              Fishing Guide
            </Title>
          </Group>
          <Text size="sm" c="dimmed">
            Learn everything you need to know about the fishing system!
          </Text>
        </div>

        {query.isLoading ? (
          <Stack gap="md">
            <Skeleton height={160} />
            <Skeleton height={220} />
            <Skeleton height={220} />
          </Stack>
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load fishing guide" error={query.error} onRetry={() => void query.refetch()} />
        ) : !resp?.featureEnabled || !help ? (
          <Alert color="ptbWarning">Fishing is currently disabled by the streamer.</Alert>
        ) : (
          <Stack gap="md">
            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group gap="xs">
                  <Fish size={22} color="var(--ptb-success)" />
                  <Title order={4} style={{ color: 'var(--ptb-success)' }}>
                    Getting Started
                  </Title>
                </Group>
                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
                  <Stack gap="xs">
                    <Text fw={600} size="sm">Basic Commands:</Text>
                    <Alert color="ptbInfo" py="xs">
                      <Code>{resp.fishCommandName}</Code> - Cast your line and catch a fish!
                    </Alert>
                    <Alert color="ptbInfo" py="xs">
                      <Code>Fish 5x</Code> - Channel point redemption to fish 5 times!
                    </Alert>
                  </Stack>
                  <Alert color="ptbSuccess">
                    <Text size="sm">
                      <strong>Pro Tip:</strong> Visit the Shop and Inventory pages on the website to manage your equipment and see detailed statistics!
                    </Text>
                  </Alert>
                </SimpleGrid>
              </Stack>
            </Card>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group gap="xs">
                  <Star size={22} color="var(--ptb-warning)" />
                  <Title order={4} style={{ color: 'var(--ptb-warning)' }}>
                    Fish Quality &amp; Rewards
                  </Title>
                </Group>
                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
                  <Stack gap="xs">
                    <Text fw={600} size="sm">Star Quality System</Text>
                    {[
                      {
                        stars: 3,
                        label: '3-Star Fish',
                        fallbackGold: '1.25-1.41x base gold',
                        fallbackWeight: '1.5x',
                        note: 'Perfect quality catch!',
                      },
                      {
                        stars: 2,
                        label: '2-Star Fish',
                        fallbackGold: '1.0-1.25x base gold',
                        fallbackWeight: '1.2x',
                        note: 'Good quality catch',
                      },
                      {
                        stars: 1,
                        label: '1-Star Fish',
                        fallbackGold: '0.75-1.0x base gold',
                        fallbackWeight: '1.0x',
                        note: 'Standard catch',
                      },
                    ].map((tier) => (
                      <Paper key={tier.stars} withBorder className="ptb-surface" p="xs" radius="sm">
                        <Group gap={4} mb={4}>
                          {Array.from({ length: tier.stars }).map((_, idx) => (
                            <Star key={idx} size={14} fill="var(--ptb-warning)" color="var(--ptb-warning)" />
                          ))}
                          <Text fw={600} size="sm">{tier.label}</Text>
                        </Group>
                        <Text size="xs" c="dimmed">
                          • {help.gold.goldRangePerStar[String(tier.stars)] ?? tier.fallbackGold}
                        </Text>
                        <Text size="xs" c="dimmed">
                          • Weight multiplier:{' '}
                          {help.starWeight.weightMultiplierPerStar[String(tier.stars)] != null
                            ? `${help.starWeight.weightMultiplierPerStar[String(tier.stars)].toFixed(1)}x`
                            : tier.fallbackWeight}
                        </Text>
                        <Text size="xs" c="dimmed">• {tier.note}</Text>
                      </Paper>
                    ))}
                  </Stack>

                  <Paper withBorder className="ptb-surface" p="sm" radius="sm">
                    <Stack gap="xs">
                      <Text fw={600} size="sm">How Weight Affects Gold:</Text>
                      <div
                        className="github-markdown"
                        style={{ fontSize: 12 }}
                        dangerouslySetInnerHTML={{ __html: help.gold.weightMultiplierNote }}
                      />
                      <Divider color="var(--ptb-divider)" />
                      <Text fw={600} size="xs" style={{ color: 'var(--ptb-success)' }}>
                        Example Values:
                      </Text>
                      <Stack gap={2}>
                        {help.gold.valueExamples.map((ex, idx) => (
                          <Text key={idx} size="xs">• {ex}</Text>
                        ))}
                      </Stack>
                    </Stack>
                  </Paper>
                </SimpleGrid>
              </Stack>
            </Card>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group gap="xs">
                  <Diamond size={22} color="var(--ptb-info)" />
                  <Title order={4} style={{ color: 'var(--ptb-info)' }}>
                    Rarity System
                  </Title>
                </Group>
                <Text size="sm" fw={600}>
                  Current Baseline Rarity Percentages (without equipment boosts):
                </Text>
                <SimpleGrid cols={{ base: 2, sm: 3 }} spacing="sm">
                  {Object.entries(help.rarityGuide.baselinePercentages)
                    .sort((a, b) => RARITY_ORDER.indexOf(a[0]) - RARITY_ORDER.indexOf(b[0]))
                    .map(([rarity, pct]) => (
                      <Paper key={rarity} withBorder className="ptb-surface" p="sm" radius="sm">
                        <Stack align="center" gap={4}>
                          <Badge color={getRarityColor(rarity)} variant="light" size="sm">
                            {rarity}
                          </Badge>
                          <Title order={4}>{pct.toFixed(1)}%</Title>
                        </Stack>
                      </Paper>
                    ))}
                </SimpleGrid>

                {help.rarityGuide.boostModeEnabled && (
                  <Alert color="ptbWarning" icon={<TrendingUp size={16} />}>
                    <strong>Boost Mode is Currently Active!</strong> Rare+ rarities are multiplied by{' '}
                    {help.rarityGuide.boostModeMultiplier}x.
                  </Alert>
                )}

                {help.rarityGuide.rarityBoostExamples.length > 0 && (
                  <>
                    <Divider color="var(--ptb-divider)" />
                    <Text fw={600} size="sm" style={{ color: 'var(--ptb-success)' }}>
                      Rarity-Boosting Equipment Examples:
                    </Text>
                    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                      {help.rarityGuide.rarityBoostExamples.slice(0, 3).map((item) => (
                        <Paper key={item.name} withBorder className="ptb-surface" p="sm" radius="sm">
                          <Stack gap={4}>
                            <Text fw={600} size="sm">{item.name}</Text>
                            <Text size="xs" c="dimmed">{item.description}</Text>
                            <Divider color="var(--ptb-divider)" />
                            <Group gap={4}>
                              <Coins size={12} color="var(--ptb-warning)" />
                              <Text size="xs" fw={600}>{item.cost} g</Text>
                            </Group>
                            <Text size="xs" fw={600} style={{ color: 'var(--ptb-info)' }}>
                              {item.boosts}
                            </Text>
                          </Stack>
                        </Paper>
                      ))}
                    </SimpleGrid>
                  </>
                )}

                {help.rarityGuide.effectsNoteHtml && (
                  <Alert color="ptbInfo">
                    <div
                      className="github-markdown"
                      style={{ fontSize: 13 }}
                      dangerouslySetInnerHTML={{ __html: help.rarityGuide.effectsNoteHtml }}
                    />
                  </Alert>
                )}
              </Stack>
            </Card>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group gap="xs">
                  <Backpack size={22} color="var(--ptb-secondary)" />
                  <Title order={4}>Equipment Slots</Title>
                </Group>
                <Text size="xs" c="dimmed">
                  Equip one item per slot to stack boosts. Different slots provide different bonuses:
                </Text>
                <SimpleGrid cols={{ base: 1, sm: 2, md: 3 }} spacing="sm">
                  {Object.entries(help.equipmentMeta.slotDescriptions)
                    .slice(0, 6)
                    .map(([slot, desc]) => (
                      <Paper key={slot} withBorder className="ptb-surface" p="sm" radius="sm">
                        <Text fw={600} size="sm" style={{ color: 'var(--ptb-primary)' }}>
                          {slot}
                        </Text>
                        <Text size="xs" c="dimmed">{desc}</Text>
                      </Paper>
                    ))}
                </SimpleGrid>
              </Stack>
            </Card>

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group gap="xs">
                  <Sparkles size={22} color="var(--ptb-info)" />
                  <Title order={4} style={{ color: 'var(--ptb-info)' }}>
                    Lucky Casts
                  </Title>
                </Group>
                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                  <Paper withBorder className="ptb-surface" p="sm" radius="sm">
                    <Text fw={600} size="sm">🎣 Double Catch · {help.luckyCasts.extraCatchPercent.toFixed(1)}%</Text>
                    <Text size="xs" c="dimmed">You land a second fish on the same cast. It counts as a full catch and doesn&apos;t use up any bait or durability.</Text>
                  </Paper>
                  <Paper withBorder className="ptb-surface" p="sm" radius="sm">
                    <Text fw={600} size="sm">🦈 Predator · {help.luckyCasts.predatorPercent.toFixed(1)}%</Text>
                    <Text size="xs" c="dimmed">A bigger fish eats the one on your line, and you reel in the bigger fish instead.</Text>
                  </Paper>
                </SimpleGrid>
                {help.luckyCasts.items.length > 0 && (
                  <Text size="xs" c="dimmed">
                    Gear that raises these chances: {help.luckyCasts.items.map((i) => `${i.name} (${i.boosts})`).join(', ')}
                  </Text>
                )}
              </Stack>
            </Card>

            {help.consumableRoster.consumableItems.length > 0 && (
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Group gap="xs">
                    <Flame size={22} color="var(--ptb-error)" />
                    <Title order={4} style={{ color: 'var(--ptb-error)' }}>
                      Consumable Items
                    </Title>
                  </Group>
                  <Text size="xs" c="dimmed">{help.consumableRoster.consumableNote}</Text>
                  <SimpleGrid cols={{ base: 1, sm: 2, md: 3 }} spacing="sm">
                    {help.consumableRoster.consumableItems.slice(0, 6).map((item) => (
                      <Paper key={item.name} withBorder className="ptb-surface" p="sm" radius="sm">
                        <Stack gap={4}>
                          <Text fw={600} size="sm">{item.name}</Text>
                          <Text size="xs" c="dimmed">{item.description}</Text>
                          <Divider color="var(--ptb-divider)" />
                          <Group gap={6}>
                            <Text size="xs" fw={600}>{item.cost} g</Text>
                            {item.maxUses > 0 && (
                              <Badge size="xs" color="ptbWarning" variant="light">
                                {item.maxUses} uses
                              </Badge>
                            )}
                          </Group>
                          {item.boosts && (
                            <Text size="xs" fw={600} style={{ color: 'var(--ptb-info)' }}>
                              {item.boosts}
                            </Text>
                          )}
                        </Stack>
                      </Paper>
                    ))}
                  </SimpleGrid>
                </Stack>
              </Card>
            )}

            {help.metaBuilds.builds.length > 0 && (
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="sm">
                  <Group gap="xs">
                    <Trophy size={22} color="var(--ptb-success)" />
                    <Title order={4} style={{ color: 'var(--ptb-success)' }}>
                      Recommended Playstyles
                    </Title>
                  </Group>
                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                    {help.metaBuilds.builds.map((build) => (
                      <Paper key={build.name} withBorder className="ptb-surface" p="md" radius="sm">
                        <Stack gap={6}>
                          <Title order={5} style={{ color: 'var(--ptb-primary)' }}>
                            {build.name}
                          </Title>
                          <Text size="sm"><strong>Playstyle:</strong> {build.playStyle}</Text>
                          <Text size="sm"><strong>Expected Outcome:</strong> {build.expectedOutcome}</Text>
                          <Divider color="var(--ptb-divider)" />
                          <Group gap={4}>
                            <Coins size={14} color="var(--ptb-warning)" />
                            <Text size="xs" fw={600}>~{build.approximateCostToSetUp} g to set up</Text>
                          </Group>
                        </Stack>
                      </Paper>
                    ))}
                  </SimpleGrid>
                </Stack>
              </Card>
            )}

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group gap="xs">
                  <Lightbulb size={22} color="var(--ptb-secondary)" />
                  <Title order={4}>Pro Tips</Title>
                </Group>
                <Alert color="ptbInfo">
                  <strong>Stacking Boosts:</strong> Each equipped item&apos;s boost is multiplied against the baseline. Stack multiple items in different slots for maximum effect!
                </Alert>
                <Alert color="ptbInfo">
                  <strong>Specific Fish Gear:</strong> Some consumable bait and lures target specific fish types, dramatically increasing your chances of catching them.
                </Alert>
                <Alert color="ptbInfo">
                  <strong>Budget Planning:</strong> Start with Entry-tier equipment and work your way up. Early purchases give you the best return on investment.
                </Alert>
                <Alert color="ptbInfo">
                  <strong>Catch Tracking:</strong> Check your Inventory page regularly to see what you&apos;ve caught and plan your next purchases!
                </Alert>
              </Stack>
            </Card>
          </Stack>
        )}
      </Stack>
    </Container>
  );
}
