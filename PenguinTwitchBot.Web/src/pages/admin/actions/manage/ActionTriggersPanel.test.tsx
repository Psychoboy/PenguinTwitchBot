import { MantineProvider } from '@mantine/core';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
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
});
