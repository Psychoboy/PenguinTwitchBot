import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { MediaUrlPicker } from './MediaUrlPicker';

afterEach(() => vi.restoreAllMocks());

it.each([false, true])('links the helper text to the input (allowMultiple: %s)', (allowMultiple) => {
  vi.spyOn(globalThis, 'fetch').mockImplementation(() => Promise.resolve(new Response('[]', { status: 200, headers: { 'Content-Type': 'application/json' } })));
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MantineProvider>
        <MediaUrlPicker label="Image" helperText="Pick a file." value="" onChange={vi.fn()} allowMultiple={allowMultiple} />
      </MantineProvider>
    </QueryClientProvider>
  );
  expect(screen.getByLabelText('Image', { selector: 'input' })).toHaveAccessibleDescription('Pick a file.');
});
