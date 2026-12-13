import { ActionIcon, Button, Card, Group, Loader, Stack, Table, Text, TextInput, Title, Tooltip } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Plus, Search, Trash2, Volume2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  PRONUNCIATION_SPOKEN_AS_MAX,
  PRONUNCIATION_WORD_MAX,
  updatePronunciations,
  type TtsPronunciationDto,
  type VoicesStateDto,
} from '../../../../api/settingsAdminApi';
import { TablePaginationFooter } from '../../../../components/TablePaginationFooter';

export function PronunciationsTab({
  state,
  onChanged,
  onTest,
  testing,
}: {
  state: VoicesStateDto;
  onChanged: () => void;
  onTest: (text: string) => void;
  testing: boolean;
}) {
  const [word, setWord] = useState('');
  const [spokenAs, setSpokenAs] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const entries = state.pronunciations;
  const trimmedWord = word.trim().replace(/^@+/, '');
  const duplicate = entries.some((p) => p.word.toLowerCase() === trimmedWord.toLowerCase());

  const saveMutation = useMutation({
    mutationFn: (next: TtsPronunciationDto[]) => updatePronunciations(next),
    onSuccess: () => onChanged(),
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const add = () => {
    const entry = { word: trimmedWord, spokenAs: spokenAs.trim() };
    saveMutation.mutate([...entries, entry], {
      onSuccess: () => {
        notifications.show({ title: 'Pronunciation Added', message: `${entry.word} will be spoken as "${entry.spokenAs}".`, color: 'ptbSuccess' });
        setWord('');
        setSpokenAs('');
      },
    });
  };

  const remove = (target: TtsPronunciationDto) =>
    saveMutation.mutate(entries.filter((p) => p.word !== target.word), {
      onSuccess: () => notifications.show({ title: 'Pronunciation Removed', message: `${target.word} removed.`, color: 'ptbInfo' }),
    });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return [...entries]
      .filter((p) => !term || p.word.toLowerCase().includes(term) || p.spokenAs.toLowerCase().includes(term))
      .sort((a, b) => a.word.localeCompare(b.word));
  }, [entries, search]);
  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, totalPages);
  const pageRows = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Stack gap={2}>
            <Title order={5}>Add Pronunciation</Title>
            <Text size="xs" c="dimmed">
              Replace a viewer name or word with how it should be said. Matches whole words, ignores case, and also covers @mentions.
            </Text>
          </Stack>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (trimmedWord && spokenAs.trim() && !duplicate) add();
            }}
          >
            <Group align="flex-start" gap="sm" wrap="wrap">
              <TextInput
                label="Word or name"
                placeholder="bu11etman"
                w={240}
                maxLength={PRONUNCIATION_WORD_MAX}
                value={word}
                onChange={(e) => setWord(e.currentTarget.value)}
                error={duplicate ? 'Already listed' : undefined}
              />
              <TextInput
                label="Say it as"
                placeholder="bulletman"
                w={280}
                maxLength={PRONUNCIATION_SPOKEN_AS_MAX}
                value={spokenAs}
                onChange={(e) => setSpokenAs(e.currentTarget.value)}
              />
              <Group gap="xs" mt={25}>
                <Tooltip label="Hear it with a pool voice">
                  <ActionIcon
                    size="lg"
                    variant="light"
                    color="ptbInfo"
                    disabled={!spokenAs.trim() || testing}
                    onClick={() => onTest(spokenAs.trim())}
                    aria-label="Test pronunciation"
                  >
                    {testing ? <Loader size={14} /> : <Volume2 size={16} />}
                  </ActionIcon>
                </Tooltip>
                <Button
                  type="submit"
                  leftSection={<Plus size={14} />}
                  loading={saveMutation.isPending}
                  disabled={!trimmedWord || !spokenAs.trim() || duplicate}
                >
                  Add
                </Button>
              </Group>
            </Group>
          </form>
        </Stack>
      </Card>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap">
            <Stack gap={2}>
              <Title order={5}>Pronunciations</Title>
              <Text size="xs" c="dimmed">Applied to every TTS message before it is spoken, with any engine.</Text>
            </Stack>
            <TextInput
              size="xs"
              w={220}
              placeholder="Search pronunciations"
              leftSection={<Search size={14} />}
              value={search}
              onChange={(e) => setSearch(e.currentTarget.value)}
              aria-label="Search pronunciations"
            />
          </Group>
          {entries.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="md">No pronunciations yet.</Text>
          ) : filtered.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="md">No pronunciations match your search.</Text>
          ) : (
            <>
              <Table.ScrollContainer minWidth={520}>
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Word</Table.Th>
                      <Table.Th>Said As</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {pageRows.map((p) => (
                      <Table.Tr key={p.word}>
                        <Table.Td><Text size="sm" fw={600}>{p.word}</Text></Table.Td>
                        <Table.Td><Text size="sm">{p.spokenAs}</Text></Table.Td>
                        <Table.Td>
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <Tooltip label="Hear it">
                              <ActionIcon size="sm" variant="subtle" color="ptbInfo" disabled={testing} onClick={() => onTest(p.word)} aria-label={`Test ${p.word}`}>
                                <Volume2 size={15} />
                              </ActionIcon>
                            </Tooltip>
                            <Tooltip label="Remove">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" disabled={saveMutation.isPending} onClick={() => remove(p)} aria-label={`Remove ${p.word}`}>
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
                totalCount={filtered.length}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
                compact
                labelPrefix="pronunciations"
              />
            </>
          )}
        </Stack>
      </Card>
    </Stack>
  );
}
