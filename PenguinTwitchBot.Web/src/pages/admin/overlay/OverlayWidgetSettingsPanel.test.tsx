import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import type { OverlayEditorBootstrapDto, OverlayWidgetEditorDto } from '../../../api/overlayApi';
import { OverlayWidgetSettingsPanel } from './OverlayWidgetSettingsPanel';

function renderTimerPanel(settings: object) {
  const onUpdateSettings = vi.fn<(json: string) => void>();
  render(
    <MantineProvider>
      <MemoryRouter>
        <OverlayWidgetSettingsPanel
          widget={{ widgetType: 'timer', customSettings: JSON.stringify(settings) } as OverlayWidgetEditorDto}
          bootstrap={{ timerNames: ['Default'] } as unknown as OverlayEditorBootstrapDto}
          onUpdateSettings={onUpdateSettings}
          onFitFullScreen={vi.fn()}
          onTestFireworks={vi.fn()}
          testingFireworks={false}
          voteSample={{ moment: 'active', options: null }}
          onVoteSampleChange={vi.fn()}
        />
      </MemoryRouter>
    </MantineProvider>
  );
  return () => onUpdateSettings.mock.lastCall && JSON.parse(onUpdateSettings.mock.lastCall[0]);
}

describe('timer widget settings', () => {
  it('saves the text shown at zero', () => {
    const saved = renderTimerPanel({});
    fireEvent.change(screen.getByLabelText('Text at zero'), { target: { value: 'Happy New Year!' } });
    expect(saved().zeroText).toBe('Happy New Year!');
  });

  it('opens a color picker for the background and saves the typed color', () => {
    const saved = renderTimerPanel({});
    const input = screen.getByLabelText('Background color');
    fireEvent.focus(input);
    expect(screen.getAllByRole('slider').length).toBeGreaterThan(0);
    fireEvent.change(input, { target: { value: 'rgba(10, 20, 30, 0.4)' } });
    expect(saved().bgColor).toBe('rgba(10, 20, 30, 0.4)');
  });

  it('keeps a transparent background when the field loses focus', () => {
    const saved = renderTimerPanel({ bgColor: 'transparent' });
    const input = screen.getByLabelText('Background color');
    fireEvent.focus(input);
    fireEvent.blur(input);
    expect(input).toHaveValue('transparent');
    expect(saved()).toBeUndefined();
  });
});
