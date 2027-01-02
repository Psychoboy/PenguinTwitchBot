import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import script from '../../../../../PenguinTwitchBot/wwwroot/js/vote-overlay.js?raw';
import { VoteWidgetSettingsPanel } from './VoteWidgetSettingsPanel';
import { DEFAULT_VOTE_SETTINGS, DEFAULT_VOTE_TEXTS, VOTE_PRESETS, type VoteKind, type VoteWidgetSettings } from './voteWidgetSettings';

function renderPanel(kind: VoteKind, settings: Partial<VoteWidgetSettings> = {}) {
  const onChange = vi.fn<(settings: VoteWidgetSettings) => void>();
  const onSampleChange = vi.fn();
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MantineProvider>
        <VoteWidgetSettingsPanel
          kind={kind}
          customSettings={JSON.stringify(settings)}
          sample={{ moment: 'active', options: null }}
          onSampleChange={onSampleChange}
          onChange={onChange}
        />
      </MantineProvider>
    </QueryClientProvider>
  );
  return { saved: () => onChange.mock.lastCall?.[0], onSampleChange };
}

describe('poll and prediction widget settings', () => {
  it('uses the same defaults as the overlay page', () => {
    const block = /const DEFAULTS = (\{[\s\S]*?\n {4}\});/.exec(script)?.[1];
    expect(JSON.parse(block ?? 'null')).toEqual(DEFAULT_VOTE_SETTINGS);
    for (const texts of Object.values(DEFAULT_VOTE_TEXTS)) {
      for (const text of Object.values(texts)) expect(script).toContain(`"${text}"`);
    }
  });

  it('changes only the look when a preset is chosen', () => {
    const own = { votingText: 'Pick one', resultSeconds: 40, showTotal: false, titleSize: 50 };
    const { saved } = renderPanel('poll', own);
    fireEvent.click(screen.getByRole('button', { name: 'Neon' }));
    expect(saved()).toMatchObject({ ...own, ...VOTE_PRESETS.find((p) => p.name === 'Neon')!.look });
  });

  it('offers locking and payout settings only for predictions', () => {
    renderPanel('poll');
    expect(screen.queryByText('Payout ratio')).toBeNull();
    expect(screen.queryByText('Locked')).toBeNull();
  });

  it('switches the preview to another moment', () => {
    const { onSampleChange } = renderPanel('prediction');
    fireEvent.click(screen.getByText('Locked'));
    expect(onSampleChange).toHaveBeenCalledWith({ moment: 'locked', options: null });
  });

  it.each([
    ['poll', '3'],
    ['prediction', '2'],
  ] as const)('starts a %s example with %s options', (kind, expected) => {
    renderPanel(kind);
    expect(screen.getByLabelText('Options in the example')).toHaveValue(expected);
  });

  it('can show more options in the example', () => {
    const { onSampleChange } = renderPanel('prediction');
    fireEvent.change(screen.getByLabelText('Options in the example'), { target: { value: '10' } });
    expect(onSampleChange).toHaveBeenCalledWith({ moment: 'active', options: 10 });
  });

  it('saves a changed size', () => {
    const { saved } = renderPanel('prediction');
    fireEvent.change(screen.getByLabelText('Title size (px)'), { target: { value: '32' } });
    expect(saved()?.titleSize).toBe(32);
  });
});
