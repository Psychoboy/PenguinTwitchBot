import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { SongItemDto } from '../../../api/musicApi';
import { ActivePlaylistCard } from './MusicQueuePanels';

function song(songId: string, title: string): SongItemDto {
  return { songId, title, duration: '3:00', requestedBy: 'viewer' } as SongItemDto;
}

describe('ActivePlaylistCard', () => {
  it('filters songs by search and distinguishes no matches from an empty playlist', async () => {
    const onQueue = vi.fn();
    render(
      <MantineProvider>
        <ActivePlaylistCard
          playlistName="Chill"
          songs={[song('a1', 'Alpha Song'), song('b2', 'Beta Track')]}
          pendingQueueSongIds={[]}
          onQueue={onQueue}
          onRemoveFromPlaylists={vi.fn()}
        />
      </MantineProvider>
    );

    expect(screen.getByText('Alpha Song')).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText('Queue Beta Track'));
    expect(onQueue).toHaveBeenCalledWith('b2');

    fireEvent.change(screen.getByPlaceholderText('Search songs...'), { target: { value: 'zzz' } });
    expect(await screen.findByText('No songs match your search.')).toBeInTheDocument();
  });

  it('shows the empty playlist message when there are no songs', () => {
    render(
      <MantineProvider>
        <ActivePlaylistCard playlistName={null} songs={[]} pendingQueueSongIds={[]} onQueue={vi.fn()} onRemoveFromPlaylists={vi.fn()} />
      </MantineProvider>
    );

    expect(screen.getByText('Active Playlist')).toBeInTheDocument();
    expect(screen.getByText('No songs in active playlist.')).toBeInTheDocument();
  });
});
