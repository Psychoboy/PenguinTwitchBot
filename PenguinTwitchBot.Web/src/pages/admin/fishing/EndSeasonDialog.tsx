import { Alert, Button, Group, Modal, Skeleton, Stack, Text, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { endFishingSeason, fetchSeasonPreview } from '../../../api/fishingProgressApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { SEASON_BOARD_TITLES } from '../../fishing/fishingHelpers';

export function EndSeasonDialog({ onClose, onEnded }: { onClose: () => void; onEnded: () => void }) {
  const queryClient = useQueryClient();
  const [name, setName] = useState('');
  const preview = useQuery({ queryKey: ['fishing-season-preview'], queryFn: ({ signal }) => fetchSeasonPreview(signal), gcTime: 0 });
  const mutation = useMutation({
    mutationFn: endFishingSeason,
    onSuccess: (season) => {
      notifications.show({ color: 'ptbSuccess', message: `${season.name} was saved and a new season has started.` });
      void queryClient.invalidateQueries({ queryKey: ['fishing-seasons'] });
      onEnded();
      onClose();
    },
    onError: (err) =>
      notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Could not end the season. Nothing was changed.' }),
  });
  const data = preview.data;

  return (
    <Modal
      opened
      onClose={() => !mutation.isPending && onClose()}
      title="End Season & Reset"
      centered
      size="lg"
      closeOnClickOutside={!mutation.isPending}
      closeOnEscape={!mutation.isPending}
      withCloseButton={!mutation.isPending}
    >
      <Stack gap="md">
        {preview.isError ? (
          <QueryErrorAlert title="Could not load the standings" error={preview.error} onRetry={() => void preview.refetch()} />
        ) : !data ? (
          <Skeleton height={140} />
        ) : (
          <Stack gap={4}>
            <Text size="sm">
              {data.season.playerCount.toLocaleString()} players, {data.season.totalCatches.toLocaleString()} catches. These standings are saved:
            </Text>
            {data.boards.filter((x) => x.standings.length > 0).map((board) => (
              <Text key={board.board} size="xs">
                <b>{SEASON_BOARD_TITLES[board.board] ?? board.board}:</b>{' '}
                {board.standings.map((x) => `${x.rank}. ${x.name} (${x.value})`).join(', ')}
              </Text>
            ))}
          </Stack>
        )}
        <Alert color="ptbError">
          Then all catches, gold, gear and accident history are deleted for every player. This cannot be undone.
        </Alert>
        <TextInput label="Season name" placeholder="Season 1" maxLength={100} value={name} onChange={(e) => setName(e.currentTarget.value)} />
        <Group justify="flex-end">
          <Button variant="default" disabled={mutation.isPending} onClick={onClose}>Cancel</Button>
          <Button color="ptbError" disabled={!data || !name.trim()} loading={mutation.isPending} onClick={() => mutation.mutate(name.trim())}>
            End Season &amp; Reset
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
