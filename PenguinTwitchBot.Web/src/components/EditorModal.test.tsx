import { MantineProvider, TextInput } from '@mantine/core';
import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { EditorModal } from './EditorModal';

function renderModal(pending: boolean) {
  return render(
    <MantineProvider>
      <EditorModal opened title="Edit" pending={pending} submitLabel="Save" onClose={vi.fn()} onSubmit={vi.fn()}>
        <TextInput label="Name" defaultValue="x" />
      </EditorModal>
    </MantineProvider>
  );
}

describe('EditorModal', () => {
  it('locks the form fields while a save is pending', () => {
    renderModal(true);

    expect(screen.getByLabelText('Name')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled();
  });

  it('keeps the form fields editable when idle', () => {
    renderModal(false);

    expect(screen.getByLabelText('Name')).toBeEnabled();
  });
});
