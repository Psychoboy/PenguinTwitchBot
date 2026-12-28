import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ActionTriggersPanel } from './ActionTriggersPanel';
import type { ManageActionsEditor } from './useManageActions';

const trigger = (id: string, name: string, type: string, defaultCommandId: string | null = null) => ({
  id,
  name,
  type,
  configuration: '',
  enabled: true,
  timerGroupId: null,
  commandId: null,
  defaultCommandId,
  keywordId: null,
});

describe('ActionTriggersPanel', () => {
  it('marks triggers whose feature is turned off', () => {
    const editor = {
      isNewAction: false,
      newTriggers: [],
      setNewTriggers: () => {},
      setTriggerModal: () => {},
      deleteTriggerMutation: { mutate: () => {} },
      activeAction: {
        triggers: [
          trigger('t1', 'Fishing.FishCaught', 'FishCatch'),
          trigger('t2', 'heist - Heist.Started', 'DefaultCommand', 'dc-heist'),
          trigger('t3', 'Manual Run', 'Manual'),
        ],
      },
      query: {
        data: {
          featureDisabledTriggerTypes: ['FishCatch'],
          defaultCommands: [{ id: 'dc-heist', name: '!heist', canonicalName: 'heist', featureDisabled: true }],
        },
      },
    } as unknown as ManageActionsEditor;

    render(
      <MemoryRouter>
        <MantineProvider>
          <ActionTriggersPanel editor={editor} />
        </MantineProvider>
      </MemoryRouter>,
    );

    expect(screen.getAllByText('Feature Disabled')).toHaveLength(2);
  });

  it('asks before deleting a saved trigger', async () => {
    const mutate = vi.fn();
    const editor = {
      isNewAction: false,
      newTriggers: [],
      setNewTriggers: () => {},
      setTriggerModal: () => {},
      deleteTriggerMutation: { mutate, isPending: false },
      activeAction: { triggers: [trigger('t3', 'Manual Run', 'Manual')] },
      query: { data: { featureDisabledTriggerTypes: [], defaultCommands: [] } },
    } as unknown as ManageActionsEditor;

    render(
      <MemoryRouter>
        <MantineProvider>
          <ActionTriggersPanel editor={editor} />
        </MantineProvider>
      </MemoryRouter>,
    );

    fireEvent.click(screen.getByRole('button', { name: /^Delete trigger/ }));
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Cancel' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(mutate).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: /^Delete trigger/ }));
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }));
    expect(mutate).toHaveBeenCalledWith('t3', expect.anything());
  });
});
