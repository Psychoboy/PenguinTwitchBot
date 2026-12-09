import {
  ActionIcon,
  Alert,
  Badge,
  Card,
  Container,
  Group,
  Pagination,
  Select,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import { AlertCircle, Pause, Play, Search, Volume2 } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { fetchAudioCommands } from '../../api/client';

const PAGE_SIZE_OPTIONS = ['10', '25', '50', '100'];

function getRankBadgeColor(rank: string): string {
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

export function AudioCommandsPage() {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 200);
  const [category, setCategory] = useState<string | null>(null);
  const [requestedPage, setRequestedPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [knownTotalPages, setKnownTotalPages] = useState<number | null>(null);
  const [playingCommand, setPlayingCommand] = useState<string | null>(null);
  const audioRef = useRef<HTMLAudioElement | null>(null);

  useEffect(() => {
    return () => {
      if (audioRef.current) {
        audioRef.current.pause();
        audioRef.current.src = '';
        audioRef.current = null;
      }
    };
  }, []);

  const togglePreview = (command: string, audioUrl: string) => {
    if (playingCommand === command && audioRef.current) {
      audioRef.current.pause();
      audioRef.current.currentTime = 0;
      setPlayingCommand(null);
      return;
    }

    if (audioRef.current) {
      audioRef.current.pause();
    }

    const audio = new Audio(audioUrl);
    audioRef.current = audio;
    audio.onended = () => setPlayingCommand((curr) => (curr === command ? null : curr));
    audio.onerror = () => setPlayingCommand((curr) => (curr === command ? null : curr));
    setPlayingCommand(command);
    void audio.play().catch(() => {
      setPlayingCommand((curr) => (curr === command ? null : curr));
    });
  };

  const page = knownTotalPages !== null ? Math.min(requestedPage, knownTotalPages) : requestedPage;

  const query = useQuery({
    queryKey: ['audio-commands', debouncedSearch, category, page, pageSize],
    queryFn: async ({ signal }) => {
      const result = await fetchAudioCommands(
        {
          search: debouncedSearch,
          category: category ?? undefined,
          page,
          pageSize,
        },
        signal
      );
      const nextTotalPages = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
      setKnownTotalPages(nextTotalPages);
      if (page > nextTotalPages) {
        setRequestedPage(nextTotalPages);
      }
      return result;
    },
    placeholderData: (prev) => prev,
  });

  const data = query.data;
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;
  const displayPage = Math.min(data?.page ?? page, totalPages);
  const rangeStart = data && data.totalCount > 0 ? (displayPage - 1) * data.pageSize + 1 : 0;
  const rangeEnd = data ? Math.min(displayPage * data.pageSize, data.totalCount) : 0;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <Volume2 size={24} />
          <Title order={2}>Audio Commands</Title>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Group justify="space-between" mb="md" gap="sm" wrap="wrap">
            <Group gap="sm">
              <Text fw={600}>Available Audio Commands</Text>
              {data && (
                <Badge variant="light" color="ptbPrimary">
                  {data.totalCount} total
                </Badge>
              )}
            </Group>

            <Group gap="sm" wrap="wrap">
              <Select
                placeholder="All Categories"
                clearable
                data={data?.categories ?? []}
                value={category}
                onChange={(val) => {
                  setCategory(val);
                  setRequestedPage(1);
                }}
                w={200}
                aria-label="Filter by category"
              />
              <TextInput
                placeholder="Search audio commands..."
                leftSection={<Search size={16} />}
                value={search}
                onChange={(e) => {
                  setSearch(e.currentTarget.value);
                  setRequestedPage(1);
                }}
                w={240}
                aria-label="Search audio commands"
              />
            </Group>
          </Group>

          {playingCommand && (
            <Alert color="ptbPrimary" variant="light" mb="md" py="xs">
              <Group justify="space-between" align="center" gap="sm">
                <Text size="sm">
                  Playing preview for <strong>{playingCommand}</strong>
                </Text>
                <ActionIcon
                  variant="filled"
                  color="ptbPrimary"
                  size="sm"
                  aria-label="Stop active audio preview"
                  onClick={() => {
                    if (audioRef.current) {
                      audioRef.current.pause();
                      audioRef.current.currentTime = 0;
                    }
                    setPlayingCommand(null);
                  }}
                >
                  <Pause size={14} />
                </ActionIcon>
              </Group>
            </Alert>
          )}

          {query.isError && (
            <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load audio commands">
              {query.error instanceof Error ? query.error.message : 'Unexpected error'}
            </Alert>
          )}

          {query.isLoading ? (
            <Stack gap="xs">
              <Skeleton height={32} />
              <Skeleton height={32} />
              <Skeleton height={32} />
            </Stack>
          ) : (
            <>
              <Table.ScrollContainer minWidth={640}>
                <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Command</Table.Th>
                      <Table.Th>Category</Table.Th>
                      <Table.Th>Description</Table.Th>
                      <Table.Th>Preview</Table.Th>
                      <Table.Th>Rank</Table.Th>
                      <Table.Th>Cost</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {data && data.items.length > 0 ? (
                      data.items.map((cmd) => {
                        const isPlaying = playingCommand === cmd.command;
                        return (
                          <Table.Tr key={cmd.command}>
                            <Table.Td>
                              <Text fw={600} ff="monospace">
                                {cmd.command}
                              </Text>
                            </Table.Td>
                            <Table.Td>{cmd.category}</Table.Td>
                            <Table.Td>{cmd.description}</Table.Td>
                            <Table.Td>
                              {cmd.audioUrl ? (
                                <Tooltip label={isPlaying ? 'Stop preview' : 'Play preview'}>
                                  <ActionIcon
                                    variant={isPlaying ? 'filled' : 'subtle'}
                                    color="ptbPrimary"
                                    radius="xl"
                                    aria-label={isPlaying ? `Pause preview of ${cmd.command}` : `Play preview of ${cmd.command}`}
                                    aria-pressed={isPlaying}
                                    onClick={() => togglePreview(cmd.command, cmd.audioUrl!)}
                                  >
                                    {isPlaying ? <Pause size={16} /> : <Play size={16} />}
                                  </ActionIcon>
                                </Tooltip>
                              ) : (
                                <Text size="xs" c="dimmed">
                                  -
                                </Text>
                              )}
                            </Table.Td>
                            <Table.Td>
                              <Badge size="sm" variant="light" color={getRankBadgeColor(cmd.rank)}>
                                {cmd.rank}
                              </Badge>
                            </Table.Td>
                            <Table.Td>{cmd.cost > 0 ? cmd.cost : 'Free'}</Table.Td>
                          </Table.Tr>
                        );
                      })
                    ) : (
                      <Table.Tr>
                        <Table.Td colSpan={6}>
                          <Text ta="center" c="dimmed" py="md">
                            No audio commands found matching your search.
                          </Text>
                        </Table.Td>
                      </Table.Tr>
                    )}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>

              {data && data.totalCount > 0 && (
                <Group justify="space-between" align="center" mt="md" gap="sm" wrap="wrap">
                  <Group gap="xs" align="center">
                    <Text size="sm" c="dimmed">
                      Rows per page:
                    </Text>
                    <Select
                      size="xs"
                      w={80}
                      allowDeselect={false}
                      data={PAGE_SIZE_OPTIONS}
                      value={String(pageSize)}
                      onChange={(val) => {
                        if (val) {
                          setPageSize(Number(val));
                          setRequestedPage(1);
                        }
                      }}
                      aria-label="Rows per page"
                    />
                    <Text size="sm" c="dimmed">
                      {rangeStart}-{rangeEnd} of {data.totalCount}
                    </Text>
                  </Group>
                  {totalPages > 1 && <Pagination value={displayPage} onChange={setRequestedPage} total={totalPages} size="sm" />}
                </Group>
              )}
            </>
          )}
        </Card>
      </Stack>
    </Container>
  );
}
