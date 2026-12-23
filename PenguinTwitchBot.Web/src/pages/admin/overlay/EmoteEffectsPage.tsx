import {
  Accordion,
  ActionIcon,
  Alert,
  Badge,
  Button,
  Chip,
  Container,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Eraser, ExternalLink, Flame, Gift, Play, Plus, Save, Settings, Sparkles, Terminal, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { SeasonDateOverrides } from './SeasonDateOverrides';
import {
  clearEmoteEffects,
  COUNTER_POSITIONS,
  fetchEmoteEffects,
  PROVIDER_OPTIONS,
  RANK_OPTIONS,
  saveEmoteEffects,
  SEASON_OPTIONS,
  seasonLabel,
  SPIN_OPTIONS,
  testEmoteEffect,
  type EmoteEffectsSettingsDto,
  type EmoteEffectStyleDto,
} from '../../../api/emoteEffectsApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { HelpButton } from '../../../components/help/HelpButton';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

const toList = (value: string) =>
  value
    .split(/[,\n]+/)
    .map((v) => v.trim())
    .filter(Boolean);

const MAX_COMBO_LEVEL = 10000;

const errorMessage = (err: unknown) => (err instanceof Error ? err.message : 'Something went wrong.');

export function EmoteEffectsPage() {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: ['emote-effects'], queryFn: ({ signal }) => fetchEmoteEffects(signal) });
  const [draft, setDraft] = useState<EmoteEffectsSettingsDto | null>(null);
  const [testEmotes, setTestEmotes] = useState('');
  const [testText, setTestText] = useState('HYPE');

  const save = useMutation({
    mutationFn: saveEmoteEffects,
    onSuccess: (state, submitted) => {
      queryClient.setQueryData(['emote-effects'], state);
      setDraft((current) => (current === submitted ? null : current));
      notifications.show({ title: 'Saved', message: 'Emote Effects settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const test = useMutation({
    mutationFn: (effect: string) => testEmoteEffect(effect, testEmotes, testText),
    onError: (err) => notifications.show({ title: 'Test Failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const clear = useMutation({
    mutationFn: clearEmoteEffects,
    onSuccess: () => notifications.show({ message: 'Sent a clear to the overlay.', color: 'ptbInfo' }),
    onError: (err) => notifications.show({ title: 'Clear Failed', message: errorMessage(err), color: 'ptbError' }),
  });

  const state = query.data;
  const s = draft ?? state?.settings ?? null;
  const nextLevelCount = s ? Math.max(s.combo.threshold, ...s.combo.levels.map((l) => l.count)) + 10 : 0;
  const patch = (p: Partial<EmoteEffectsSettingsDto>) => s && setDraft({ ...s, ...p });
  const patchCombo = (p: Partial<EmoteEffectsSettingsDto['combo']>) => s && patch({ combo: { ...s.combo, ...p } });
  const patchSeasonal = (p: Partial<EmoteEffectsSettingsDto['seasonal']>) => s && patch({ seasonal: { ...s.seasonal, ...p } });
  const patchStyle = (kind: string, p: Partial<EmoteEffectStyleDto>) =>
    s && patch({ effects: { ...s.effects, [kind]: { ...s.effects[kind], ...p } } });
  const effectOptions = (state?.effects ?? []).map((e) => ({ value: e.kind, label: e.displayName }));
  const overlayUrl = state?.overlayKey ? `/emotes.html?key=${encodeURIComponent(state.overlayKey)}` : undefined;
  const int = (v: string | number) => (typeof v === 'number' ? v : 0);

  return (
    <AdminAccessGuard>
      <Container fluid px="md" py="sm">
        <Stack gap="md">
          <Group justify="space-between" align="center" wrap="wrap" gap="sm">
            <Group gap="sm" align="center">
              <Sparkles size={26} color="var(--ptb-primary)" />
              <div>
                <Group gap="xs" align="center">
                  <Title order={2}>Emote Effects</Title>
                  {state && (
                    <Badge size="sm" variant="outline" color={state.featureEnabled ? 'ptbSuccess' : 'gray'}>
                      {state.featureEnabled ? 'Enabled' : 'Disabled'}
                    </Badge>
                  )}
                  <HelpButton topic="emote-effects" />
                </Group>
                <Text size="xs" c="dimmed">
                  Emotes from chat float up, commands and actions rain, explode or spell words, and combos build on screen.
                </Text>
              </div>
            </Group>
            <Group gap="xs">
              <Button size="sm" variant="outline" color="ptbWarning" leftSection={<Eraser size={14} />} loading={clear.isPending} onClick={() => clear.mutate()}>
                Clear Overlay
              </Button>
              {overlayUrl && (
                <Button component="a" href={overlayUrl} target="_blank" rel="noopener noreferrer" variant="outline" size="sm" rightSection={<ExternalLink size={14} />}>
                  Open Overlay
                </Button>
              )}
              <Button size="sm" leftSection={<Save size={15} />} loading={save.isPending} disabled={!s} onClick={() => s && save.mutate(s)}>
                Save Settings
              </Button>
            </Group>
          </Group>

          {query.isError && !state && <QueryErrorAlert title="Failed to load Emote Effects" error={query.error} onRetry={() => void query.refetch()} />}
          {state && !state.featureEnabled && (
            <Alert color="ptbWarning" icon={<AlertCircle size={16} />}>
              Emote Effects is turned off. Turn it on under <Link to="/settings/app?tab=features">App Settings &gt; Features</Link>.
            </Alert>
          )}
          {state && !state.hasWidget && (
            <Alert color="ptbInfo" icon={<AlertCircle size={16} />}>
              No overlay layout has the Emote Effects widget yet. Add it in the <Link to="/overlay/editor">Overlay Editor</Link> to see effects in OBS.
            </Alert>
          )}

          {!s ? (
            query.isLoading && <Skeleton height={420} />
          ) : (
            <Tabs defaultValue="general">
              <Tabs.List>
                <Tabs.Tab value="general" leftSection={<Settings size={14} />}>General & Limits</Tabs.Tab>
                <Tabs.Tab value="effects" leftSection={<Sparkles size={14} />}>Effects</Tabs.Tab>
                <Tabs.Tab value="combos" leftSection={<Flame size={14} />}>Combos</Tabs.Tab>
                <Tabs.Tab value="seasonal" leftSection={<Gift size={14} />}>Seasonal</Tabs.Tab>
                <Tabs.Tab value="commands" leftSection={<Terminal size={14} />}>Commands</Tabs.Tab>
              </Tabs.List>

              <Tabs.Panel value="general" pt="md">
                <Stack gap="md">
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Text fw={700} size="sm">Emotes in Chat</Text>
                      <Switch
                        label="Show emotes used in chat"
                        description="Each emote a viewer sends in chat appears on the overlay."
                        checked={s.passiveEnabled}
                        onChange={(e) => patch({ passiveEnabled: e.currentTarget.checked })}
                      />
                      <SimpleGrid cols={{ base: 1, sm: 3 }}>
                        <Select label="Effect" data={effectOptions} value={s.passiveEffect} allowDeselect={false} onChange={(v) => v && patch({ passiveEffect: v })} />
                        <Select label="Who" data={RANK_OPTIONS} value={s.passiveMinimumRank} allowDeselect={false} onChange={(v) => v && patch({ passiveMinimumRank: v })} />
                        <NumberInput allowDecimal={false} label="Cooldown per viewer (seconds)" min={0} max={3600} value={s.passiveUserCooldownSeconds} onChange={(v) => patch({ passiveUserCooldownSeconds: int(v) })} />
                      </SimpleGrid>
                      <SimpleGrid cols={{ base: 1, sm: 3 }}>
                        <NumberInput allowDecimal={false} label="Max emotes from one message" min={1} max={50} value={s.maxEmotesPerMessage} onChange={(v) => patch({ maxEmotesPerMessage: int(v) })} />
                        <Switch
                          mt="lg"
                          label="Show repeated emotes"
                          description="Kappa Kappa Kappa shows 3. Combos count it once either way"
                          checked={s.countDuplicates}
                          onChange={(e) => patch({ countDuplicates: e.currentTarget.checked })}
                        />
                        <Switch mt="lg" label="Ignore Known Bots" checked={s.ignoreKnownBots} onChange={(e) => patch({ ignoreKnownBots: e.currentTarget.checked })} />
                      </SimpleGrid>
                      <div>
                        <Text size="sm" fw={500} mb={4}>Emote sources</Text>
                        <Chip.Group multiple value={s.providers} onChange={(v) => patch({ providers: v })}>
                          <Group gap="xs">
                            {PROVIDER_OPTIONS.map((p) => (
                              <Chip key={p.value} value={p.value} size="sm">{p.label}</Chip>
                            ))}
                          </Group>
                        </Chip.Group>
                      </div>
                    </Stack>
                  </Paper>

                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Text fw={700} size="sm">Limits</Text>
                      <Text size="xs" c="dimmed">
                        These keep a busy chat from overloading OBS. Each widget also has a max on screen in the Overlay Editor.
                      </Text>
                      <SimpleGrid cols={{ base: 1, sm: 3 }}>
                        <NumberInput allowDecimal={false} label="Emotes per second" description="Shared by chat, commands and actions" min={1} max={500} value={s.spawnBudgetPerSecond} onChange={(v) => patch({ spawnBudgetPerSecond: int(v) })} />
                        <NumberInput allowDecimal={false} label="Max emotes per effect" description="Caps counts asked for in commands" min={1} max={500} value={s.maxCountPerEffect} onChange={(v) => patch({ maxCountPerEffect: int(v) })} />
                        <NumberInput allowDecimal={false} label="Max Spell Text length" description="From chat. Actions can use up to 30" min={1} max={30} value={s.maxSpellLength} onChange={(v) => patch({ maxSpellLength: int(v) })} />
                      </SimpleGrid>
                    </Stack>
                  </Paper>

                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Text fw={700} size="sm">Emote Lists</Text>
                      <MediaUrlPicker
                        label="Fallback emotes"
                        helperText="Used when a command or action has no emotes in it."
                        value={s.fallbackEmotes.join(', ')}
                        onChange={(v) => patch({ fallbackEmotes: toList(v) })}
                        allowEmotes
                        allowMultiple
                      />
                      <Switch
                        label="Use random channel emotes when the list is empty"
                        checked={s.fallbackRandomChannelEmotes}
                        onChange={(e) => patch({ fallbackRandomChannelEmotes: e.currentTarget.checked })}
                      />
                      <Switch
                        label="Chat commands need emotes"
                        description="A command with no emotes does nothing and its cooldown doesn't start. Actions and combos still use the fallback."
                        checked={s.commandsRequireEmotes}
                        onChange={(e) => patch({ commandsRequireEmotes: e.currentTarget.checked })}
                      />
                      <Switch
                        label="Reply with how to use a command"
                        description="When a command is missing its emotes or Spell Text's text. Only people allowed to use the command get a reply."
                        checked={s.replyWithUsage}
                        onChange={(e) => patch({ replyWithUsage: e.currentTarget.checked })}
                      />
                      <MediaUrlPicker
                        label="Blocked emotes"
                        helperText="Never shown, from chat, commands or combos."
                        value={s.blockedEmotes.join(', ')}
                        onChange={(v) => patch({ blockedEmotes: toList(v) })}
                        allowEmotes
                        allowMultiple
                        allowBrowse={false}
                      />
                    </Stack>
                  </Paper>
                </Stack>
              </Tabs.Panel>

              <Tabs.Panel value="effects" pt="md">
                <Stack gap="md">
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <SimpleGrid cols={{ base: 1, sm: 2 }}>
                      <MediaUrlPicker
                        label="Test with these emotes"
                        helperText="Leave empty to test with the fallback emotes."
                        value={testEmotes}
                        onChange={setTestEmotes}
                        allowEmotes
                        allowMultiple
                        allowBrowse={false}
                      />
                      <TextInput label="Test text for Spell Text" value={testText} onChange={(e) => setTestText(e.currentTarget.value)} />
                    </SimpleGrid>
                  </Paper>
                  <Accordion variant="separated" multiple>
                    {(state?.effects ?? []).map((info) => {
                      const style = s.effects[info.kind];
                      if (!style) return null;
                      return (
                        <Accordion.Item key={info.kind} value={info.kind}>
                          <Accordion.Control>
                            <Group gap="xs">
                              <Text fw={600} size="sm">{info.displayName}</Text>
                              <Badge size="xs" variant="light">!{info.commandName}</Badge>
                            </Group>
                          </Accordion.Control>
                          <Accordion.Panel>
                            {info.kind === 'splosion' ? (
                              <Stack gap="sm">
                                <Text size="sm" c="dimmed">
                                  Each time picks one of the styles below at random, using that style's settings, with a lot more emotes.
                                  The emotes typed are mixed by how often each was typed. From its chat command it skips Max emotes per effect and Emotes per second.
                                </Text>
                                <NumberInput w={160} allowDecimal={false} label="Count" min={1} max={500} value={style.count} onChange={(v) => patchStyle(info.kind, { count: int(v) })} />
                                <Chip.Group multiple value={s.splosionStyles} onChange={(v) => v.length > 0 && patch({ splosionStyles: v })}>
                                  <Group gap="xs" aria-label="Splosion styles">
                                    {(state?.effects ?? []).filter((e) => e.splosionChoice).map((e) => (
                                      <Chip key={e.kind} value={e.kind} size="xs">{e.displayName}</Chip>
                                    ))}
                                  </Group>
                                </Chip.Group>
                                <Group>
                                  <Button
                                    size="xs"
                                    variant="light"
                                    leftSection={<Play size={13} />}
                                    loading={test.isPending && test.variables === info.kind}
                                    onClick={() => test.mutate(info.kind)}
                                  >
                                    Test (saved settings)
                                  </Button>
                                </Group>
                              </Stack>
                            ) : (
                            <Stack gap="sm">
                              <SimpleGrid cols={{ base: 2, sm: 4, lg: 7 }}>
                                {info.kind !== 'spell' && (
                                  <NumberInput allowDecimal={false} label="Count" min={1} max={500} value={style.count} onChange={(v) => patchStyle(info.kind, { count: int(v) })} />
                                )}
                                <NumberInput allowDecimal={false} label="Duration (ms)" min={500} max={60000} step={250} value={style.durationMs} onChange={(v) => patchStyle(info.kind, { durationMs: int(v) })} />
                                {info.kind !== 'spell' && (
                                  <NumberInput allowDecimal={false} label="Size (px)" min={8} max={1080} value={style.size} onChange={(v) => patchStyle(info.kind, { size: int(v) })} />
                                )}
                                {info.kind !== 'spell' && (
                                  <NumberInput allowDecimal={false} label="Size variance (%)" min={0} max={90} value={style.sizeVariance} onChange={(v) => patchStyle(info.kind, { sizeVariance: int(v) })} />
                                )}
                                <NumberInput label="Speed" min={0.1} max={5} step={0.1} decimalScale={1} value={style.speed} onChange={(v) => typeof v === 'number' && patchStyle(info.kind, { speed: v })} />
                                <NumberInput allowDecimal={false} label="Tilt (±°)" description="Random fixed angle" min={0} max={180} value={style.tilt} onChange={(v) => patchStyle(info.kind, { tilt: int(v) })} />
                                <NumberInput allowDecimal={false} label="Randomness (%)" description="Spread and timing" min={0} max={100} value={style.randomness} onChange={(v) => patchStyle(info.kind, { randomness: int(v) })} />
                              </SimpleGrid>
                              <Group gap="lg" wrap="wrap" align="flex-end">
                                <Select w={140} label="Spin" data={SPIN_OPTIONS} value={style.spin} allowDeselect={false} onChange={(v) => v && patchStyle(info.kind, { spin: v })} />
                                <Switch label="Wobble" checked={style.wobble} onChange={(e) => patchStyle(info.kind, { wobble: e.currentTarget.checked })} />
                                <Switch label="Pulse" checked={style.pulse} onChange={(e) => patchStyle(info.kind, { pulse: e.currentTarget.checked })} />
                                <Switch label="Fade out" checked={style.fade} onChange={(e) => patchStyle(info.kind, { fade: e.currentTarget.checked })} />
                                <Switch label="Glow" checked={style.glow} onChange={(e) => patchStyle(info.kind, { glow: e.currentTarget.checked })} />
                                <Switch label="Rainbow" description="Uses more GPU" checked={style.rainbow} onChange={(e) => patchStyle(info.kind, { rainbow: e.currentTarget.checked })} />
                                <Switch label="Seasonal decorations" checked={style.seasonal} onChange={(e) => patchStyle(info.kind, { seasonal: e.currentTarget.checked })} />
                                <Button
                                  size="xs"
                                  variant="light"
                                  leftSection={<Play size={13} />}
                                  loading={test.isPending && test.variables === info.kind}
                                  onClick={() => test.mutate(info.kind)}
                                >
                                  Test (saved settings)
                                </Button>
                              </Group>
                            </Stack>
                            )}
                          </Accordion.Panel>
                        </Accordion.Item>
                      );
                    })}
                  </Accordion>
                </Stack>
              </Tabs.Panel>

              <Tabs.Panel value="combos" pt="md">
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Switch
                      label="Track emote combos"
                      description="A combo grows each time chat uses the same emote within the window of the last use."
                      checked={s.combo.enabled}
                      onChange={(e) => patchCombo({ enabled: e.currentTarget.checked })}
                    />
                    <SimpleGrid cols={{ base: 1, sm: 2 }}>
                      <NumberInput allowDecimal={false} label="Combo starts at" min={2} max={1000} disabled={!s.combo.enabled} value={s.combo.threshold} onChange={(v) => patchCombo({ threshold: int(v) })} />
                      <NumberInput allowDecimal={false} label="Window between uses (seconds)" min={1} max={300} disabled={!s.combo.enabled} value={s.combo.windowSeconds} onChange={(v) => patchCombo({ windowSeconds: int(v) })} />
                    </SimpleGrid>
                    <Group gap="lg" align="flex-end">
                      <Switch label="Show the combo counter" disabled={!s.combo.enabled} checked={s.combo.showCounter} onChange={(e) => patchCombo({ showCounter: e.currentTarget.checked })} />
                      <Select w={180} label="Counter position" data={COUNTER_POSITIONS} disabled={!s.combo.enabled || !s.combo.showCounter} value={s.combo.counterPosition} allowDeselect={false} onChange={(v) => v && patchCombo({ counterPosition: v })} />
                    </Group>
                    <Switch
                      label="Fire the Emote Combo trigger"
                      description="Fires when a combo starts and at each level below. Add it to an action under Chat & Commands > Emote Combo; it has %Emote%, %EmoteUrl% and %ComboCount%."
                      disabled={!s.combo.enabled}
                      checked={s.combo.fireTrigger}
                      onChange={(e) => patchCombo({ fireTrigger: e.currentTarget.checked })}
                    />
                    <Switch label="Play an effect at combo levels" disabled={!s.combo.enabled} checked={s.combo.levelEffects} onChange={(e) => patchCombo({ levelEffects: e.currentTarget.checked })} />
                    {s.combo.levels.map((level, index) => (
                      <Group key={index} gap="xs" align="flex-end">
                        <NumberInput
                          w={140}
                          label="At combo"
                          allowDecimal={false}
                          min={2}
                          max={10000}
                          disabled={!s.combo.enabled}
                          value={level.count}
                          onChange={(v) => patchCombo({ levels: s.combo.levels.map((l, i) => (i === index ? { ...l, count: int(v) } : l)) })}
                        />
                        <Select
                          w={200}
                          label="Effect"
                          data={effectOptions}
                          disabled={!s.combo.enabled}
                          value={level.effect}
                          allowDeselect={false}
                          onChange={(v) => v && patchCombo({ levels: s.combo.levels.map((l, i) => (i === index ? { ...l, effect: v } : l)) })}
                        />
                        <ActionIcon
                          variant="subtle"
                          color="ptbError"
                          size="lg"
                          aria-label="Remove combo level"
                          onClick={() => patchCombo({ levels: s.combo.levels.filter((_, i) => i !== index) })}
                        >
                          <Trash2 size={16} />
                        </ActionIcon>
                      </Group>
                    ))}
                    <Group>
                      <Button
                        size="xs"
                        variant="light"
                        leftSection={<Plus size={13} />}
                        disabled={!s.combo.enabled || s.combo.levels.length >= 20 || nextLevelCount > MAX_COMBO_LEVEL}
                        onClick={() => patchCombo({ levels: [...s.combo.levels, { count: nextLevelCount, effect: 'explode' }] })}
                      >
                        Add Level
                      </Button>
                    </Group>
                  </Stack>
                </Paper>
              </Tabs.Panel>

              <Tabs.Panel value="seasonal" pt="md">
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text size="sm">
                      Puts a hat or decoration on each emote. Auto picks one by date. Today:{' '}
                      <Text span fw={700}>{seasonLabel(state?.currentSeason ?? 'off')}</Text>.
                    </Text>
                    <SimpleGrid cols={{ base: 1, sm: 2 }}>
                      <Select label="Decoration" data={SEASON_OPTIONS} value={s.seasonal.mode} allowDeselect={false} onChange={(v) => v && patchSeasonal({ mode: v })} />
                      <NumberInput allowDecimal={false} label="Emotes that get one (%)" min={0} max={100} value={s.seasonal.chance} onChange={(v) => patchSeasonal({ chance: int(v) })} />
                    </SimpleGrid>
                    {s.seasonal.mode === 'custom' && (
                      <MediaUrlPicker
                        label="Custom decoration image"
                        helperText="A transparent PNG, GIF, WebP or SVG works best."
                        value={s.seasonal.customImage}
                        onChange={(v) => patchSeasonal({ customImage: v })}
                        required
                      />
                    )}
                    <SimpleGrid cols={{ base: 1, sm: 3 }}>
                      <NumberInput allowDecimal={false} label="Scale (%)" min={10} max={300} value={s.seasonal.scale} onChange={(v) => patchSeasonal({ scale: int(v) })} />
                      <NumberInput allowDecimal={false} label="Move right (% of emote)" min={-100} max={100} value={s.seasonal.offsetX} onChange={(v) => patchSeasonal({ offsetX: int(v) })} />
                      <NumberInput allowDecimal={false} label="Move down (% of emote)" min={-100} max={100} value={s.seasonal.offsetY} onChange={(v) => patchSeasonal({ offsetY: int(v) })} />
                    </SimpleGrid>
                    {s.seasonal.mode === 'auto' && (
                      <SeasonDateOverrides value={s.seasonal.dateOverrides} onChange={(dateOverrides) => patchSeasonal({ dateOverrides })} />
                    )}
                    <Switch
                      label="Falling snow, hearts, confetti or leaves"
                      description="A light layer for the current season, behind the emotes."
                      checked={s.seasonal.ambient}
                      onChange={(e) => patchSeasonal({ ambient: e.currentTarget.checked })}
                    />
                    <Group>
                      <Button size="xs" variant="light" leftSection={<Play size={13} />} loading={test.isPending} onClick={() => test.mutate('rain')}>
                        Test with Rain (saved settings)
                      </Button>
                    </Group>
                  </Stack>
                </Paper>
              </Tabs.Panel>

              <Tabs.Panel value="commands" pt="md">
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="sm">
                    <Text size="sm">
                      Viewers put emotes after the command, for example <Text span ff="monospace">!emoterain Kappa PogChamp 30</Text>. A number sets the count, up to the max per effect.
                      Cooldowns, cost, rank and aliases are set on the Default Commands page.
                    </Text>
                    <Group>
                      <Button component={Link} to="/commands/default?search=EmoteEffects" size="xs" variant="light" rightSection={<ExternalLink size={13} />}>
                        Open Default Commands
                      </Button>
                    </Group>
                    <Table striped withTableBorder>
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Command</Table.Th>
                          <Table.Th>Effect</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {(state?.effects ?? []).map((e) => (
                          <Table.Tr key={e.kind}>
                            <Table.Td ff="monospace">!{e.commandName}{e.kind === 'spell' ? ' <text>' : ''}</Table.Td>
                            <Table.Td>{e.displayName}</Table.Td>
                          </Table.Tr>
                        ))}
                        <Table.Tr>
                          <Table.Td ff="monospace">!emoteclear</Table.Td>
                          <Table.Td>Clears the overlay (moderators)</Table.Td>
                        </Table.Tr>
                      </Table.Tbody>
                    </Table>
                  </Stack>
                </Paper>
              </Tabs.Panel>
            </Tabs>
          )}
        </Stack>
      </Container>
    </AdminAccessGuard>
  );
}
