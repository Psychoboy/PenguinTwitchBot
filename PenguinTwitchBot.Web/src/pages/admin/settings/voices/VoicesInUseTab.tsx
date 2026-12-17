import {
  ActionIcon,
  Alert,
  Button,
  Card,
  Group,
  SimpleGrid,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, Search, Trash2, UserPlus } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchPiperVoices,
  type VoiceDto,
  type VoicesStateDto,
} from '../../../../api/settingsAdminApi';
import { StatTile } from '../../../../components/StatTile';
import { UnmatchedBadge } from '../../../../components/UnmatchedBadge';
import { TablePaginationFooter } from '../../../../components/TablePaginationFooter';
import { formatBytes } from '../../../../utils/format';
import { PIPER_KEY, GOOGLE_NOT_CONFIGURED, engineMeta, voiceKey, EngineBadge, PreviewButton, type VoiceActions, type RemoveTarget } from './voiceShared';

export function InUseTab({
  state,
  actions,
  onRemove,
  onAssign,
}: {
  state: VoicesStateDto;
  actions: VoiceActions;
  onRemove: (target: RemoveTarget) => void;
  onAssign: () => void;
}) {
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const googleInUse = [...state.registeredVoices, ...state.userVoices].filter((v) => v.type === 'Google').length;
  const piperInUse = [...state.registeredVoices, ...state.userVoices].some((v) => v.type === 'Piper');
  const piperQuery = useQuery({ queryKey: PIPER_KEY, queryFn: ({ signal }) => fetchPiperVoices(signal), enabled: piperInUse });
  const incompatibleInUse = useMemo(() => {
    const incompatible = new Set((piperQuery.data ?? []).filter((v) => !v.isCompatible).map((v) => v.name));
    return [...new Set([...state.registeredVoices, ...state.userVoices].filter((v) => v.type === 'Piper' && incompatible.has(v.name)).map((v) => v.name))];
  }, [piperQuery.data, state.registeredVoices, state.userVoices]);
  const enginesInPool = new Set(state.registeredVoices.map((v) => v.type));
  const cachedBytes = state.piperCachedModels.reduce((sum, m) => sum + m.sizeBytes, 0);

  const viewers = useMemo(() => {
    const term = search.trim().toLowerCase();
    return state.userVoices.filter((v) => !term || v.username.toLowerCase().includes(term) || v.name.toLowerCase().includes(term));
  }, [state.userVoices, search]);
  const totalPages = Math.max(1, Math.ceil(viewers.length / pageSize));
  const currentPage = Math.min(page, totalPages);
  const pageRows = viewers.slice((currentPage - 1) * pageSize, currentPage * pageSize);

  const googleWarning = (v: VoiceDto) =>
    v.type === 'Google' && !actions.googleConfigured ? (
      <Tooltip label={GOOGLE_NOT_CONFIGURED}>
        <AlertTriangle size={14} color="var(--mantine-color-ptbWarning-6)" aria-label="Google not configured" />
      </Tooltip>
    ) : null;

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 2, md: 4 }} spacing="md">
        <StatTile
          label="Pool Voices"
          value={state.registeredVoices.length}
          hint={enginesInPool.size > 0 ? [...enginesInPool].map((t) => engineMeta(t)?.label ?? t).join(', ') : 'Pool is empty'}
        />
        <StatTile label="Viewer Voices" value={state.userVoices.length} hint="Viewers with their own voice" />
        <StatTile label="Piper Models" value={state.piperCachedModels.length} hint={`${formatBytes(cachedBytes)} cached`} />
        <StatTile
          label="Google Voices"
          value={state.google.configured ? state.google.voiceCount : 'Off'}
          color={state.google.configured ? undefined : 'dimmed'}
          hint={state.google.configured ? 'Cached voice list' : 'Credentials not configured'}
        />
      </SimpleGrid>

      {googleInUse > 0 && !state.google.configured && (
        <Alert color="ptbWarning" icon={<AlertTriangle size={16} />} title="Google voices are in use without credentials">
          {googleInUse} {googleInUse === 1 ? 'voice relies' : 'voices rely'} on Google Cloud, which is not configured. They cannot be spoken until credentials are added.
        </Alert>
      )}

      {incompatibleInUse.length > 0 && (
        <Alert color="ptbWarning" icon={<AlertTriangle size={16} />} title="Some Piper voices in use cannot be spoken">
          {incompatibleInUse.join(', ')} {incompatibleInUse.length === 1 ? 'is' : 'are'} not compatible with the Piper engine, so messages using {incompatibleInUse.length === 1 ? 'it' : 'them'} are skipped. Remove {incompatibleInUse.length === 1 ? 'it' : 'them'} from the pool and viewers.
        </Alert>
      )}

      {state.registeredVoices.length === 0 && (
        <Alert color="ptbInfo" variant="light">
          The voice pool is empty. Open the Engines tab and add voices to the pool so TTS has something to speak with.
        </Alert>
      )}

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Stack gap={2}>
            <Title order={5}>Voice Pool</Title>
            <Text size="xs" c="dimmed">Voices picked from for viewers without their own voice and for standard TTS alerts.</Text>
          </Stack>
          {state.registeredVoices.length > 0 && (
            <Table.ScrollContainer minWidth={640}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Voice</Table.Th>
                    <Table.Th>Engine</Table.Th>
                    <Table.Th>Language</Table.Th>
                    <Table.Th>Sex</Table.Th>
                    <Table.Th>Also Used By</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {state.registeredVoices.map((v) => {
                    const viewersUsing = actions.usage.get(voiceKey(v))?.viewers ?? 0;
                    return (
                      <Table.Tr key={v.id}>
                        <Table.Td>
                          <Group gap={6} wrap="nowrap">
                            <Text size="sm" fw={600}>{v.name}</Text>
                            {googleWarning(v)}
                          </Group>
                        </Table.Td>
                        <Table.Td><EngineBadge type={v.type} withResource /></Table.Td>
                        <Table.Td><Text size="sm">{v.languageCode || '-'}</Text></Table.Td>
                        <Table.Td><Text size="sm">{v.sex}</Text></Table.Td>
                        <Table.Td>
                          <Text size="xs" c="dimmed">{viewersUsing > 0 ? `${viewersUsing} ${viewersUsing === 1 ? 'viewer' : 'viewers'}` : 'None'}</Text>
                        </Table.Td>
                        <Table.Td>
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <PreviewButton voice={v} actions={actions} />
                            <Tooltip label="Remove from pool">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => onRemove({ kind: 'registered', voice: v })} aria-label={`Remove ${v.name}`}>
                                <Trash2 size={15} />
                              </ActionIcon>
                            </Tooltip>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    );
                  })}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Stack>
      </Card>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap">
            <Stack gap={2}>
              <Title order={5}>Viewer Voices</Title>
              <Text size="xs" c="dimmed">Viewers who always speak with a specific voice.</Text>
            </Stack>
            <Group gap="xs">
              <TextInput
                size="xs"
                w={220}
                placeholder="Search viewers or voices"
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
                aria-label="Search viewer voices"
              />
              <Button size="xs" variant="light" leftSection={<UserPlus size={14} />} onClick={onAssign}>Assign</Button>
            </Group>
          </Group>
          {state.userVoices.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="md">No viewers have their own voice yet.</Text>
          ) : viewers.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="md">No viewer voices match your search.</Text>
          ) : (
            <>
              <Table.ScrollContainer minWidth={640}>
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Viewer</Table.Th>
                      <Table.Th>Voice</Table.Th>
                      <Table.Th>Engine</Table.Th>
                      <Table.Th>Language</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {pageRows.map((v) => (
                      <Table.Tr key={v.id}>
                        <Table.Td>
                          <Group gap={6} wrap="nowrap">
                            <Text size="sm" fw={600}>{v.username}</Text>
                            {!v.isMatched && <UnmatchedBadge label="Name only" tooltip="No Twitch account found. Actions can still use this voice by its name." />}
                          </Group>
                        </Table.Td>
                        <Table.Td>
                          <Group gap={6} wrap="nowrap">
                            <Text size="sm">{v.name}</Text>
                            {googleWarning(v)}
                          </Group>
                        </Table.Td>
                        <Table.Td><EngineBadge type={v.type} withResource /></Table.Td>
                        <Table.Td><Text size="sm">{v.languageCode || '-'}</Text></Table.Td>
                        <Table.Td>
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <PreviewButton voice={v} actions={actions} />
                            <Tooltip label="Remove viewer voice">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => onRemove({ kind: 'user', voice: v })} aria-label={`Remove ${v.username}`}>
                                <Trash2 size={15} />
                              </ActionIcon>
                            </Tooltip>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
              <TablePaginationFooter
                page={currentPage}
                pageSize={pageSize}
                totalCount={viewers.length}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
                compact
                labelPrefix="viewer voices"
              />
            </>
          )}
        </Stack>
      </Card>
    </Stack>
  );
}
