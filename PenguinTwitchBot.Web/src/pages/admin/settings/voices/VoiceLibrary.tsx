import {
  ActionIcon,
  Badge,
  Card,
  Group,
  Select,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { Plus, Search, UserPlus } from 'lucide-react';
import { useMemo, useState, type ReactNode } from 'react';
import {
  type VoiceDto,
} from '../../../../api/settingsAdminApi';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';
import { TablePaginationFooter } from '../../../../components/TablePaginationFooter';
import { ALL, voiceKey, UsageBadges, blockedReason, PreviewButton, type VoiceActions } from './voiceShared';

export interface LibraryQuery<T extends VoiceDto> {
  data: T[] | undefined;
  isLoading: boolean;
  isError: boolean;
  error: unknown;
  refetch: () => unknown;
}

export interface LibraryCardProps<T extends VoiceDto> {
  title: string;
  description: string;
  query: LibraryQuery<T>;
  actions: VoiceActions;
  extraColumn?: { header: string; render: (voice: T) => ReactNode };
  emptyText?: string;
  tierOf?: (name: string) => string;
  toolbar?: ReactNode;
}

export function distinct(values: string[]): string[] {
  return [...new Set(values.filter(Boolean))].sort((a, b) => a.localeCompare(b));
}

export function LibraryCard<T extends VoiceDto>({ title, description, query, actions, extraColumn, emptyText, tierOf, toolbar }: LibraryCardProps<T>) {
  const [search, setSearch] = useState('');
  const [language, setLanguage] = useState(ALL);
  const [sex, setSex] = useState(ALL);
  const [tier, setTier] = useState(ALL);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const voices = useMemo(() => query.data ?? [], [query.data]);
  const languages = useMemo(() => distinct(voices.map((v) => v.languageCode ?? '')), [voices]);
  const sexes = useMemo(() => distinct(voices.map((v) => v.sex)), [voices]);
  const tiers = useMemo(() => (tierOf ? distinct(voices.map((v) => tierOf(v.name))) : []), [voices, tierOf]);

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return voices.filter(
      (v) =>
        (!term || v.name.toLowerCase().includes(term) || (v.languageCode ?? '').toLowerCase().includes(term)) &&
        (language === ALL || v.languageCode === language) &&
        (sex === ALL || v.sex === sex) &&
        (tier === ALL || !tierOf || tierOf(v.name) === tier)
    );
  }, [voices, search, language, sex, tier, tierOf]);

  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, totalPages);
  const pageRows = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);
  const filterChanged = <V,>(setter: (v: V) => void) => (v: V) => {
    setter(v);
    setPage(1);
  };
  const selectData = (label: string, values: string[]) => [{ value: ALL, label }, ...values.map((v) => ({ value: v, label: v }))];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap">
          <Stack gap={2}>
            <Title order={5}>{title}</Title>
            <Text size="xs" c="dimmed">{description}</Text>
          </Stack>
          {voices.length > 0 && <Badge variant="light" color="gray">{filtered.length} of {voices.length}</Badge>}
        </Group>
        {voices.length > 0 && (
          <Group gap="sm" wrap="wrap">
            <TextInput
              size="xs"
              w={220}
              placeholder="Search voices"
              leftSection={<Search size={14} />}
              value={search}
              onChange={(e) => filterChanged(setSearch)(e.currentTarget.value)}
              aria-label={`Search ${title}`}
            />
            {languages.length > 1 && (
              <Select
                size="xs"
                w={160}
                searchable
                allowDeselect={false}
                data={selectData('All languages', languages)}
                value={language}
                onChange={(v) => filterChanged(setLanguage)(v ?? ALL)}
                aria-label={`${title} language`}
              />
            )}
            {sexes.length > 1 && (
              <Select
                size="xs"
                w={130}
                allowDeselect={false}
                data={selectData('Any sex', sexes)}
                value={sex}
                onChange={(v) => filterChanged(setSex)(v ?? ALL)}
                aria-label={`${title} sex`}
              />
            )}
            {tiers.length > 1 && (
              <Select
                size="xs"
                w={150}
                allowDeselect={false}
                data={selectData('All tiers', tiers)}
                value={tier}
                onChange={(v) => filterChanged(setTier)(v ?? ALL)}
                aria-label={`${title} tier`}
              />
            )}
            {toolbar}
          </Group>
        )}
        {query.isLoading ? (
          <Skeleton height={240} />
        ) : query.isError && !query.data ? (
          <QueryErrorAlert title={`Could not load ${title.toLowerCase()}`} error={query.error} onRetry={() => void query.refetch()} />
        ) : voices.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="md">{emptyText ?? 'No voices available.'}</Text>
        ) : filtered.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="md">No voices match the current filters.</Text>
        ) : (
          <>
            <Table.ScrollContainer minWidth={760}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Voice</Table.Th>
                    <Table.Th>Language</Table.Th>
                    <Table.Th>Sex</Table.Th>
                    {tierOf && <Table.Th>Tier</Table.Th>}
                    {extraColumn && <Table.Th>{extraColumn.header}</Table.Th>}
                    <Table.Th>Usage</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {pageRows.map((v) => (
                    <LibraryRow key={voiceKey(v)} voice={v} actions={actions} extraColumn={extraColumn} tierOf={tierOf} />
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <TablePaginationFooter
              page={currentPage}
              pageSize={pageSize}
              totalCount={filtered.length}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size);
                setPage(1);
              }}
              compact
              labelPrefix={title}
            />
          </>
        )}
      </Stack>
    </Card>
  );
}

export function LibraryRow<T extends VoiceDto>({
  voice,
  actions,
  extraColumn,
  tierOf,
}: {
  voice: T;
  actions: VoiceActions;
  extraColumn?: { header: string; render: (voice: T) => ReactNode };
  tierOf?: (name: string) => string;
}) {
  const usage = actions.usage.get(voiceKey(voice));
  const blocked = blockedReason(voice, actions);
  const inPool = usage?.inPool ?? false;
  return (
    <Table.Tr style={{ opacity: blocked ? 0.65 : 1 }}>
      <Table.Td><Text size="sm" fw={600}>{voice.name}</Text></Table.Td>
      <Table.Td><Text size="sm">{voice.languageCode || '-'}</Text></Table.Td>
      <Table.Td><Text size="sm">{voice.sex}</Text></Table.Td>
      {tierOf && <Table.Td><Badge size="sm" variant="outline" color="gray">{tierOf(voice.name)}</Badge></Table.Td>}
      {extraColumn && <Table.Td>{extraColumn.render(voice)}</Table.Td>}
      <Table.Td><UsageBadges usage={usage} /></Table.Td>
      <Table.Td>
        <Group gap={4} justify="flex-end" wrap="nowrap">
          <PreviewButton voice={voice} actions={actions} />
          <Tooltip label={blocked ?? (inPool ? 'Already in the voice pool' : 'Add to the voice pool')}>
            <ActionIcon
              size="sm"
              variant="subtle"
              disabled={Boolean(blocked) || inPool}
              loading={actions.addingKey === voiceKey(voice)}
              onClick={() => actions.addToPool(voice)}
              aria-label={`Add ${voice.name} to pool`}
            >
              <Plus size={15} />
            </ActionIcon>
          </Tooltip>
          <Tooltip label={blocked ?? 'Assign to a viewer'}>
            <ActionIcon
              size="sm"
              variant="subtle"
              disabled={Boolean(blocked)}
              onClick={() => actions.assign(voice)}
              aria-label={`Assign ${voice.name} to a viewer`}
            >
              <UserPlus size={15} />
            </ActionIcon>
          </Tooltip>
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}
