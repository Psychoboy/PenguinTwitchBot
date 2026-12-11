import {
  ActionIcon,
  Badge,
  Card,
  Divider,
  Group,
  Paper,
  Select,
  Stack,
  Text,
  TextInput,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import {
  ChevronDown,
  ChevronRight,
  Folder,
  Plus,
  Search,
} from 'lucide-react';
import type { ManageActionsEditor } from './useManageActions';

export function ActionListPanel({ editor }: { editor: ManageActionsEditor }) {
  const {
    search,
    setSearch,
    groupFilter,
    setGroupFilter,
    expandedGroups,
    setExpandedGroups,
    actions,
    allGroups,
    groupedActions,
    activeAction,
    requestActionSelect,
    requestNewAction,
  } = editor;

  return (
    <Card withBorder className="ptb-surface" padding="sm" style={{ height: 'calc(100vh - 150px)', minHeight: 540, display: 'flex', flexDirection: 'column' }}>
      <Stack gap="xs" style={{ flex: 1, minHeight: 0 }}>
        <Group justify="space-between" wrap="nowrap">
          <Text fw={700} size="sm">Actions ({actions.length})</Text>
          <Tooltip label="New Action">
            <ActionIcon variant="filled" size="sm" onClick={requestNewAction} aria-label="New Action">
              <Plus size={14} />
            </ActionIcon>
          </Tooltip>
        </Group>

        <TextInput
          size="xs"
          placeholder="Search actions"
          leftSection={<Search size={14} />}
          value={search}
          onChange={(e) => setSearch(e.currentTarget.value)}
        />
        <Select
          size="xs"
          clearable
          placeholder="All Groups"
          data={allGroups}
          value={groupFilter}
          onChange={setGroupFilter}
        />

        <Divider />

        <Stack gap={6} style={{ flex: 1, overflowY: 'auto', minHeight: 0 }}>
          {groupedActions.length === 0 ? (
            <Text size="xs" c="dimmed" ta="center" py="sm">No actions found</Text>
          ) : (
            groupedActions.map(([groupName, groupItems]) => {
              const hasSelected = groupItems.some((item) => item.id === activeAction?.id);
              const isExpanded = Boolean(search.trim() || groupFilter || expandedGroups[groupName] || (hasSelected && expandedGroups[groupName] !== false));
              return (
                <Stack key={groupName} gap={4}>
                  <UnstyledButton
                    onClick={() =>
                      setExpandedGroups((prev) => ({ ...prev, [groupName]: !isExpanded }))
                    }
                    px="xs"
                    py={6}
                    style={{
                      borderRadius: 'var(--mantine-radius-sm)',
                      backgroundColor: 'rgba(255, 255, 255, 0.03)',
                    }}
                  >
                    <Group justify="space-between" wrap="nowrap" gap="xs">
                      <Group gap={6} wrap="nowrap" style={{ minWidth: 0 }}>
                        {isExpanded ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                        <Folder size={13} color="var(--ptb-primary)" />
                        <Text size="xs" fw={700} truncate>{groupName}</Text>
                      </Group>
                      <Badge size="xs" variant="light">{groupItems.length}</Badge>
                    </Group>
                  </UnstyledButton>
                  {isExpanded && (
                    <Stack gap={4} pl="xs">
                      {groupItems.map((a) => {
                        const isSel = activeAction?.id === a.id;
                        return (
                          <Paper
                            key={a.id}
                            withBorder
                            p="xs"
                            style={{
                              cursor: 'pointer',
                              borderColor: isSel ? 'var(--ptb-primary)' : undefined,
                              backgroundColor: isSel ? 'rgba(0, 212, 255, 0.08)' : undefined,
                            }}
                            onClick={() => requestActionSelect(a.id)}
                          >
                            <Stack gap={4}>
                              <Text size="sm" fw={isSel ? 700 : 600} truncate>{a.name}</Text>
                              <Group gap={4} wrap="wrap">
                                <Badge size="xs" color={a.enabled ? 'ptbSuccess' : 'ptbError'}>
                                  {a.enabled ? 'Enabled' : 'Disabled'}
                                </Badge>
                                <Badge size="xs" color="ptbInfo" variant="light">
                                  {a.subActions.length} SubActions
                                </Badge>
                                <Badge size="xs" color="gray" variant="light">
                                  {a.triggers.length} Triggers
                                </Badge>
                              </Group>
                            </Stack>
                          </Paper>
                        );
                      })}
                    </Stack>
                  )}
                </Stack>
              );
            })
          )}
        </Stack>
      </Stack>
    </Card>
  );
}
