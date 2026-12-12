import { act, fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { Link, MemoryRouter, useLocation } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { useDeepLink } from './useDeepLink';

function Harness({ ready, known }: { ready: boolean; known?: string[] }) {
  const [opened, setOpened] = useState<string[]>([]);
  const clear = useDeepLink('itemId', ready, (id) => {
    if (known && !known.includes(id)) return false;
    setOpened((prev) => [...prev, id]);
  });
  const location = useLocation();

  return (
    <div>
      <span data-testid="opened">{opened.join(',')}</span>
      <span data-testid="search">{location.search}</span>
      <Link to="/page?itemId=b">Open B</Link>
      <button onClick={clear}>Clear</button>
    </div>
  );
}

function renderHarness(initial: string, ready = true) {
  return render(
    <MemoryRouter initialEntries={[initial]}>
      <Harness ready={ready} />
    </MemoryRouter>
  );
}

describe('useDeepLink', () => {
  it('opens the linked id on load and again when the link changes on the same page', () => {
    renderHarness('/page?itemId=a');
    expect(screen.getByTestId('opened')).toHaveTextContent('a');

    fireEvent.click(screen.getByText('Open B'));
    expect(screen.getByTestId('opened')).toHaveTextContent('a,b');
  });

  it('removes the parameter so the same link can be opened again', () => {
    renderHarness('/page?itemId=b&tab=x');

    act(() => fireEvent.click(screen.getByText('Clear')));
    expect(screen.getByTestId('search')).toHaveTextContent('?tab=x');

    fireEvent.click(screen.getByText('Open B'));
    expect(screen.getByTestId('opened')).toHaveTextContent('b,b');
  });

  it('waits until ready before opening', () => {
    const { rerender } = renderHarness('/page?itemId=a', false);
    expect(screen.getByTestId('opened')).toHaveTextContent('');

    rerender(
      <MemoryRouter initialEntries={['/page?itemId=a']}>
        <Harness ready />
      </MemoryRouter>
    );
    expect(screen.getByTestId('opened')).toHaveTextContent('a');
  });

  it('keeps the link pending until the record is loaded', () => {
    const { rerender } = render(
      <MemoryRouter initialEntries={['/page?itemId=new']}>
        <Harness ready known={['old']} />
      </MemoryRouter>
    );
    expect(screen.getByTestId('opened')).toHaveTextContent('');

    rerender(
      <MemoryRouter initialEntries={['/page?itemId=new']}>
        <Harness ready known={['old', 'new']} />
      </MemoryRouter>
    );
    expect(screen.getByTestId('opened')).toHaveTextContent('new');
  });
});
