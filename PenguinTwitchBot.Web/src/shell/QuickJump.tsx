import { Button, Group, Loader, NavLink, Paper, Stack, Text, TextInput } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import { Search } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { fetchQuickSearch } from '../api/appApi';
import { searchNavPages, type NavContext } from './navCatalog';

interface JumpResult {
  title: string;
  href: string;
  category: string;
  subtitle?: string | null;
  newTab?: boolean;
}

export function QuickJump({ ctx }: { ctx: NavContext }) {
  const [searchText, setSearchText] = useState('');
  const [debouncedText] = useDebouncedValue(searchText, 250);
  const query = searchText.trim();
  const debouncedQuery = debouncedText.trim();

  const searchQuery = useQuery({
    queryKey: ['quick-search', debouncedQuery],
    queryFn: ({ signal }) => fetchQuickSearch(debouncedQuery, signal),
    enabled: debouncedQuery.length > 0,
    staleTime: 30 * 1000,
  });
  const searchPending = searchQuery.isFetching || debouncedQuery !== query;

  const pages: JumpResult[] = searchNavPages(query, ctx).map((p) => ({ ...p, category: 'Pages', subtitle: p.path }));
  const records: JumpResult[] = debouncedQuery === query ? (searchQuery.data?.results ?? []) : [];
  const resultGroups = new Map<string, JumpResult[]>();
  for (const item of [...pages, ...records]) {
    resultGroups.set(item.category, [...(resultGroups.get(item.category) ?? []), item]);
  }

  return (
    <Paper withBorder className="ptb-surface" p="xs" my="xs" radius="sm">
      <Stack gap={6}>
        <Text size="xs" tt="uppercase" fw={700} c="dimmed">
          Quick Jump
        </Text>
        <TextInput
          size="xs"
          placeholder="Search pages, commands, actions..."
          leftSection={searchQuery.isFetching ? <Loader size={12} /> : <Search size={13} />}
          value={searchText}
          onChange={(e) => setSearchText(e.currentTarget.value)}
          aria-label="Quick Jump search"
        />
        {query.length > 0 && (
          <Stack gap={4} mah="min(340px, 45vh)" style={{ overflowY: 'auto' }}>
            {Array.from(resultGroups, ([category, items]) => (
              <Stack key={category} gap={2}>
                <Text
                  size="xs"
                  fw={700}
                  tt="uppercase"
                  px={6}
                  pt={4}
                  style={{ color: 'var(--ptb-primary)', fontSize: '0.68rem', letterSpacing: '0.5px' }}
                >
                  {category}
                </Text>
                {items.map((item, idx) => (
                  <NavLink
                    key={`${item.href}-${idx}`}
                    component={Link}
                    to={item.href}
                    {...(item.newTab ? { target: '_blank', rel: 'noreferrer' } : {})}
                    label={item.title}
                    description={item.subtitle || undefined}
                    onClick={() => setSearchText('')}
                    className="ptb-nav-link"
                    py={4}
                  />
                ))}
              </Stack>
            ))}
            {searchQuery.isError && !searchQuery.data ? (
              <Group justify="space-between" align="center" px={4} gap="xs">
                <Text size="xs" c="ptbError">
                  Search failed.
                </Text>
                <Button size="compact-xs" variant="subtle" onClick={() => void searchQuery.refetch()}>
                  Retry
                </Button>
              </Group>
            ) : (
              !searchPending &&
              resultGroups.size === 0 && (
                <Text size="xs" c="dimmed" px={4}>
                  No matching items found.
                </Text>
              )
            )}
          </Stack>
        )}
      </Stack>
    </Paper>
  );
}
