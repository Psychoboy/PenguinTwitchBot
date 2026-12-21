import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SubActionEditorModal } from './SubActionEditorModal';
import { obsColorToPicker, pickerColorToObs } from './subActionEditor/ObsColorField';

const field = (overrides: Record<string, unknown>) => ({
  helperText: null,
  required: false,
  defaultValue: null,
  lines: null,
  min: null,
  max: null,
  step: null,
  clearable: false,
  options: null,
  selectOptions: null,
  allowCustomValue: false,
  severity: null,
  dependsOn: null,
  ...overrides,
});

function renderModal(onSave = vi.fn(), initial: { subActionType: string; properties: Record<string, unknown> } = { subActionType: 'CheckPoints', properties: { TargetUser: '%user%' } }) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <SubActionEditorModal
          opened
          initial={{ id: null, index: 0, text: '', enabled: true, ...initial }}
          onClose={() => {}}
          onSave={onSave}
        />
      </MantineProvider>
    </QueryClientProvider>,
  );
  return onSave;
}

function mockSchema(validationFor: (values: Record<string, unknown>) => string | null) {
  const schemaCalls: Record<string, unknown>[] = [];
  vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (url.includes('subaction-schema')) {
      const body = JSON.parse(String(init?.body ?? '{}')) as { values?: Record<string, unknown> };
      const values = body.values ?? {};
      schemaCalls.push(values);
      return Promise.resolve(
        new Response(
          JSON.stringify({
            subActionType: 'CheckPoints',
            displayName: 'Check Points',
            fields: [
              field({ propertyName: 'TargetUser', label: 'Target User', fieldType: 'Text', required: true }),
              field({ propertyName: 'Info1', label: 'Info', fieldType: 'Info', defaultValue: 'Populates %TargetPoints%.' }),
            ],
            values,
            validationError: validationFor(values),
          }),
          { status: 200 },
        ),
      );
    }
    return Promise.resolve(new Response(JSON.stringify([]), { status: 200 }));
  });
  return schemaCalls;
}

describe('SubActionEditorModal', () => {
  afterEach(() => vi.restoreAllMocks());

  it('shows info text that the server sends as the default value', async () => {
    mockSchema(() => null);
    renderModal();
    expect(await screen.findByText('Populates %TargetPoints%.')).toBeInTheDocument();
  });

  it('re-validates before saving when a field changed after the last check', async () => {
    mockSchema((values) => (String(values.TargetUser ?? '').trim() ? null : 'Target user is required.'));
    const onSave = renderModal();

    const input = await screen.findByLabelText(/Target User/);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Update SubAction' })).toBeEnabled());
    fireEvent.change(input, { target: { value: '' } });
    fireEvent.click(screen.getByRole('button', { name: 'Update SubAction' }));

    expect(await screen.findByText('Target user is required.')).toBeInTheDocument();
    expect(onSave).not.toHaveBeenCalled();
  });

  it('converts OBS colors to and from the picker format', () => {
    expect(obsColorToPicker('#ff0000')).toBe('#FF0000FF');
    expect(obsColorToPicker('#80FF0000')).toBe('#FF000080');
    expect(obsColorToPicker('%color%')).toBe('');
    expect(pickerColorToObs('#ff0000ff')).toBe('#FF0000');
    expect(pickerColorToObs('#ff000080')).toBe('#80FF0000');
  });

  it('inserts a variable at the cursor and previews the message with sample values', async () => {
    const previews: unknown[] = [];
    mockApi({
      subActionType: 'SendMessage',
      fields: [field({ propertyName: 'Text', label: 'Message Text', fieldType: 'TextArea' })],
      preview: (body) => {
        previews.push(body);
        const text = String((body.values as Record<string, string>).Text ?? '');
        return { values: { Text: text.replace('%user%', 'PenguinFan') }, condition: null };
      },
    });
    renderModal(vi.fn(), { subActionType: 'SendMessage', properties: { Text: 'Hello world' } });

    const input = (await screen.findByLabelText('Message Text')) as HTMLTextAreaElement;
    input.setSelectionRange(6, 6);
    fireEvent.click(await screen.findByRole('button', { name: 'Insert variable into Message Text' }));
    fireEvent.click(await screen.findByRole('button', { name: /Viewer name/ }));

    await waitFor(() => expect(input.value).toBe('Hello %user%world'));
    expect(await screen.findByText('Hello PenguinFanworld', {}, { timeout: 2000 })).toBeInTheDocument();
    expect(previews[0]).toMatchObject({ variables: { user: 'PenguinFan' } });
    expect(screen.getByText('21/500')).toBeInTheDocument();
  });

  it('warns when a chat message will be split', async () => {
    mockApi({ subActionType: 'SendMessage', fields: [field({ propertyName: 'Text', label: 'Message Text', fieldType: 'TextArea' })] });
    renderModal(vi.fn(), { subActionType: 'SendMessage', properties: { Text: 'a'.repeat(600) } });
    expect(await screen.findByText('600/500 (sent as 2 messages)')).toBeInTheDocument();
  });

  it('builds an If/Else condition as a sentence and shows which branch runs', async () => {
    mockApi({
      subActionType: 'LogicIfElse',
      fields: [
        field({ propertyName: 'LeftValue', label: 'First Value', fieldType: 'Text' }),
        field({ propertyName: 'Operator', label: 'Comparison Operator', fieldType: 'Select', options: ['Equals', 'GreaterThan'] }),
        field({ propertyName: 'RightValue', label: 'Second Value', fieldType: 'Text' }),
      ],
      preview: (body) => {
        const cond = body.condition as { left: string; right: string };
        const vars = body.variables as Record<string, string>;
        const left = cond.left.replace('%points%', vars.points ?? '');
        return { values: {}, condition: { left, right: cond.right, result: Number(left) > Number(cond.right) } };
      },
      variables: [{ name: 'points', category: 'User', description: 'Points', exampleValue: '42' }],
    });
    renderModal(vi.fn(), { subActionType: 'LogicIfElse', properties: { LeftValue: '%points%', Operator: 'GreaterThan', RightValue: '100' } });

    expect(await screen.findByDisplayValue('is greater than')).toBeInTheDocument();
    expect(await screen.findByText('False branch runs', {}, { timeout: 2000 })).toBeInTheDocument();
    expect(screen.getByText(/Both sides must be numbers/)).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('%points%'), { target: { value: '500' } });
    expect(await screen.findByText('True branch runs', {}, { timeout: 2000 })).toBeInTheDocument();
  });

  it('inserts a variable chip into the lookup field that has focus', async () => {
    mockApi({
      subActionType: 'ResetCooldowns',
      fields: [
        field({ propertyName: 'CommandName', label: 'Command', fieldType: 'Select', allowCustomValue: true, selectOptions: [{ name: '!brawl (Default)', value: 'ffa' }] }),
        field({ propertyName: 'UserName', label: 'User', fieldType: 'Text' }),
      ],
    });
    renderModal(vi.fn(), { subActionType: 'ResetCooldowns', properties: { CommandName: 'ffa', UserName: 'someone' } });

    const user = (await screen.findByLabelText('User')) as HTMLInputElement;
    const command = screen.getAllByLabelText('Command').find((el) => el.tagName === 'INPUT') as HTMLInputElement;
    expect(command.value).toBe('!brawl (Default)');
    fireEvent.focus(user);
    fireEvent.focus(command);
    fireEvent.blur(command);
    fireEvent.click(await screen.findByText('%user%'));

    await waitFor(() => expect(command.value).toBe('%user%'));
    expect(user.value).toBe('someone');
  });

  it('test fires fireworks and explains a missing widget', async () => {
    const calls: unknown[] = [];
    mockApi({
      subActionType: 'Fireworks',
      fields: [
        field({ propertyName: 'Count', label: 'Burst Count', fieldType: 'Text' }),
        field({ propertyName: 'DelayMilliseconds', label: 'Delay Between Bursts (ms)', fieldType: 'Text' }),
      ],
      fireworks: (body) => {
        calls.push(body);
        return new Response(JSON.stringify({ title: 'No Fireworks widget' }), { status: 409, headers: { 'Content-Type': 'application/problem+json' } });
      },
    });
    renderModal(vi.fn(), { subActionType: 'Fireworks', properties: { Count: '3', DelayMilliseconds: '250' } });

    fireEvent.click(await screen.findByRole('button', { name: /Test fire on overlay/ }));
    await waitFor(() => expect(calls).toHaveLength(1));
    expect(calls[0]).toMatchObject({ burstCount: 3, delayMilliseconds: 250 });
    expect(await screen.findByText('No enabled Fireworks widget is set up in an overlay layout.')).toBeInTheDocument();
  });
});

interface MockApiOptions {
  subActionType: string;
  fields: ReturnType<typeof field>[];
  variables?: { name: string; category: string; description: string; exampleValue: string | null }[];
  preview?: (body: Record<string, unknown>) => unknown;
  fireworks?: (body: unknown) => Response;
}

function mockApi({ subActionType, fields, variables, preview, fireworks }: MockApiOptions) {
  const vars = variables ?? [{ name: 'user', category: 'Event', description: 'Viewer name', exampleValue: 'PenguinFan' }];
  vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    const body = JSON.parse(String(init?.body ?? '{}')) as Record<string, unknown>;
    const json = (data: unknown) => Promise.resolve(new Response(JSON.stringify(data), { status: 200 }));
    if (url.includes('subaction-schema')) {
      return json({ subActionType, displayName: subActionType, fields, values: body.values ?? {}, validationError: null });
    }
    if (url.includes('available-variables')) return json(vars);
    if (url.includes('subaction-preview')) return json(preview ? preview(body) : { values: {}, condition: null });
    if (url.includes('fireworks-test') && fireworks) return Promise.resolve(fireworks(body));
    return json([]);
  });
}
