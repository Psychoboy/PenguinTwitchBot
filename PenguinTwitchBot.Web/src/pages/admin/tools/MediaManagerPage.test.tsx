import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { saveMediaSettings, type MediaFileDto } from '../../../api/liveToolsApi';
import { MediaBrowserModal } from '../../../components/MediaBrowserModal';
import { MediaManagerPage } from './MediaManagerPage';

const SAMPLE_FILES: MediaFileDto[] = [
  {
    fileName: 'banner.png',
    baseName: 'banner',
    relativeUrl: '/media/banner.png',
    sizeBytes: 2048,
    lastModifiedUtc: '2026-12-09T12:00:00Z',
    extension: '.png',
    isImage: true,
    isVideo: false,
    isAudio: false,
  },
  {
    fileName: 'fanfare.mp3',
    baseName: 'fanfare',
    relativeUrl: '/media/fanfare.mp3',
    sizeBytes: 4096,
    lastModifiedUtc: '2026-12-09T12:05:00Z',
    extension: '.mp3',
    isImage: false,
    isVideo: false,
    isAudio: true,
  },
];

vi.mock('../../../hooks/useAppBootstrap', () => ({
  useAppBootstrap: () => ({
    isLoading: false,
    isAuthenticated: true,
    isStreamer: true,
    isEditorOrStreamer: true,
    isModeratorOrStreamer: true,
    user: { isAuthenticated: true, username: 'Streamer', roles: ['Streamer'] },
  }),
}));

vi.mock('../../../api/liveToolsApi', () => ({
  fetchMediaFiles: vi.fn(async () => SAMPLE_FILES),
  uploadMediaFile: vi.fn(async () => ({
    baseName: 'newimg',
    fileName: 'newimg.png',
    relativeUrl: '/media/newimg.png',
  })),
  deleteMediaFile: vi.fn(async () => undefined),
  fetchMediaSettings: vi.fn(async () => ({ maxUploadSizeMb: 50, maxAllowedUploadSizeMb: 100 })),
  saveMediaSettings: vi.fn(async (mb: number) => ({ maxUploadSizeMb: mb, maxAllowedUploadSizeMb: 100 })),
}));

function renderWithProviders(ui: React.ReactElement) {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={qc}>
      <MantineProvider>
        <MemoryRouter>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
}

describe('MediaManagerPage & MediaBrowserModal', () => {
  it('renders media files with filter counts and toggles between grid and list view', async () => {
    renderWithProviders(<MediaManagerPage />);

    await waitFor(() => {
      expect(screen.getByText('banner.png')).toBeInTheDocument();
      expect(screen.getByText('fanfare.mp3')).toBeInTheDocument();
    });

    expect(screen.getByRole('button', { name: 'All (2)' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Images (1)' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Audio (1)' })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Audio (1)' }));
    await waitFor(() => {
      expect(screen.queryByText('banner.png')).not.toBeInTheDocument();
      expect(screen.getByText('fanfare.mp3')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: 'All (2)' }));
    fireEvent.click(screen.getByRole('button', { name: 'Toggle grid or list view' }));
    await waitFor(() => {
      expect(screen.getByText('Relative URL')).toBeInTheDocument();
    });
  });

  it('saves the max upload size', async () => {
    renderWithProviders(<MediaManagerPage />);

    const input = await screen.findByLabelText('Max Upload Size (MB)');
    expect(input).toHaveValue('50');
    const save = screen.getByRole('button', { name: 'Save' });
    expect(save).toBeDisabled();

    fireEvent.change(input, { target: { value: '80' } });
    fireEvent.click(save);

    await waitFor(() => expect(saveMediaSettings).toHaveBeenCalledWith(80));
  });

  it('allows selecting a media file in MediaBrowserModal', async () => {
    const onSelect = vi.fn();
    const onClose = vi.fn();

    renderWithProviders(
      <MediaBrowserModal opened selectionMode imageVideoOnly onSelect={onSelect} onClose={onClose} />,
    );

    await waitFor(() => {
      expect(screen.getByText('banner.png')).toBeInTheDocument();
    });
    expect(screen.queryByText('fanfare.mp3')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Select' }));
    expect(onSelect).toHaveBeenCalledWith(SAMPLE_FILES[0]);
    expect(onClose).toHaveBeenCalled();
  });
});
