import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Divider,
  Group,
  Modal,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Table,
  Tabs,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import {
  AlertCircle,
  BookOpen,
  Copy,
  Download,
  Edit,
  Eye,
  GitBranch,
  Plus,
  Save,
  Search,
  Settings,
  Shield,
  Sparkles,
  Trash2,
  Undo2,
  Upload,
} from 'lucide-react';
import {
  STARSHIP_EVENT_TEMPLATES,
} from './StarshipEventTemplates';
import { useStarshipEventEditor, type StarshipEventCatalogTabProps } from './eventEditor/useStarshipEventEditor';
import { EventBasicsPanel } from './eventEditor/EventBasicsPanel';
import { EventFlowPanel } from './eventEditor/EventFlowPanel';
import { EventStoriesPanel } from './eventEditor/EventStoriesPanel';
import { EventRewardsPanel } from './eventEditor/EventRewardsPanel';
import { EventPreviewPanel } from './eventEditor/EventPreviewPanel';

export function StarshipEventCatalogTab(props: StarshipEventCatalogTabProps) {
  const editor = useStarshipEventEditor(props);
  const {
    settings,
    onBeginMutation,
    search,
    setSearch,
    stateFilter,
    setStateFilter,
    templateModalOpen,
    setTemplateModalOpen,
    importModalOpen,
    setImportModalOpen,
    importJson,
    setImportJson,
    deleteTarget,
    setDeleteTarget,
    draft,
    originalId,
    editorTab,
    setEditorTab,
    previewResult,
    closeEditor,
    builtInSet,
    structuralSet,
    isStructural,
    filteredEvents,
    saveMutation,
    deleteMutation,
    importMutation,
    catalogBusy,
    openTemplate,
    openBlankEvent,
    openExisting,
    duplicateEvent,
    triggerSave,
    handleExportAll,
    handleExportSingle,
    getProfileName,
  } = editor;

  return (
    <Stack gap="md">
      {/* Catalog List Header & Table */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Group gap="xs" wrap="wrap">
              <TextInput
                size="xs"
                placeholder="Search events..."
                leftSection={<Search size={13} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
                style={{ width: 220 }}
              />
              <Select
                size="xs"
                allowDeselect={false}
                data={[
                  { value: 'all', label: `All (${settings.eventCatalog.length})` },
                  { value: 'enabled', label: 'Enabled' },
                  { value: 'disabled', label: 'Disabled' },
                  { value: 'custom', label: 'Custom Only' },
                ]}
                value={stateFilter}
                onChange={(v) => v && setStateFilter(v)}
                w={135}
              />
              <Button
                size="xs"
                leftSection={<Sparkles size={14} />}
                onClick={() => setTemplateModalOpen(true)}
              >
                New Event (Guided)
              </Button>
              <Button
                size="xs"
                variant="outline"
                leftSection={<Plus size={14} />}
                onClick={openBlankEvent}
              >
                New Blank Event
              </Button>
            </Group>

            <Group gap="xs" wrap="wrap">
              <Button
                size="xs"
                variant="outline"
                leftSection={<Upload size={13} />}
                onClick={() => setImportModalOpen(true)}
              >
                Import JSON
              </Button>
              <Button
                size="xs"
                variant="outline"
                leftSection={<Download size={13} />}
                onClick={() => void handleExportAll()}
              >
                Export All
              </Button>
            </Group>
          </Group>

          <Table.ScrollContainer minWidth={640}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Event</Table.Th>
                  <Table.Th>State</Table.Th>
                  <Table.Th>Flow</Table.Th>
                  <Table.Th>Reward Profile</Table.Th>
                  <Table.Th>Weight</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filteredEvents.map((ev) => {
                  const isStruct = structuralSet.has(ev.eventType.toLowerCase());
                  const isBuiltIn = builtInSet.has(ev.eventType.toLowerCase());
                  const isActive = originalId === ev.eventType;
                  return (
                    <Table.Tr
                      key={ev.eventType}
                      style={
                        isActive
                          ? { backgroundColor: 'color-mix(in srgb, var(--ptb-primary) 12%, transparent)' }
                          : undefined
                      }
                    >
                      <Table.Td>
                        <Text size="xs" fw={600}>{ev.title}</Text>
                        <Text size="10px" c="dimmed" ff="monospace">{ev.eventType}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Badge
                          size="xs"
                          variant="light"
                          color={isStruct ? 'ptbInfo' : ev.enabled ? 'ptbSuccess' : 'gray'}
                        >
                          {isStruct ? 'Structural' : ev.enabled ? 'Enabled' : 'Disabled'}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" c="dimmed">
                          {ev.steps.length > 0
                            ? `${ev.steps.length} steps`
                            : `${ev.choices.length} choices`}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{getProfileName(ev)}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{isStruct ? '-' : ev.weight}</Text>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edit event">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              aria-label={`Edit ${ev.eventType}`}
                              onClick={() => openExisting(ev)}
                            >
                              <Edit size={14} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Duplicate as custom">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              aria-label={`Duplicate ${ev.eventType}`}
                              onClick={() => duplicateEvent(ev)}
                            >
                              <Copy size={14} />
                            </ActionIcon>
                          </Tooltip>
                          {!isBuiltIn && (
                            <Tooltip label="Delete event">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbError"
                                aria-label={`Delete ${ev.eventType}`}
                                onClick={() => setDeleteTarget(ev.eventType)}
                              >
                                <Trash2 size={14} />
                              </ActionIcon>
                            </Tooltip>
                          )}
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>

      {/* Guided 5-Tab Event Builder / Editor Popup Dialog */}
      <Modal
        opened={Boolean(draft)}
        onClose={() => {
          if (saveMutation.isPending) return;
          closeEditor();
        }}
        closeOnClickOutside={false}
        closeOnEscape={!saveMutation.isPending}
        withCloseButton={!saveMutation.isPending}
        size="92%"
        styles={{ content: { maxWidth: 1180 } }}
        title={
          draft && (
            <Group gap="xs" wrap="wrap">
              <Text fw={700} size="md">
                {originalId ? `Edit Event: ${draft.title}` : `New Event: ${draft.title || 'Untitled'}`}
              </Text>
              <Badge size="xs" variant="outline" ff="monospace">
                {draft.eventType}
              </Badge>
            </Group>
          )
        }
      >
        {draft && (
          <Stack gap="md">
            <Group justify="space-between" align="center" wrap="wrap" gap="xs">
              <Text size="xs" c="dimmed">
                Work left-to-right across the tabs below. Click Save Event when ready.
              </Text>
              <Group gap="xs" wrap="wrap">
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Download size={13} />}
                  onClick={handleExportSingle}
                >
                  Export Draft JSON
                </Button>
                <Button
                  size="xs"
                  variant="default"
                  leftSection={<Undo2 size={13} />}
                  disabled={saveMutation.isPending}
                  onClick={closeEditor}
                >
                  Discard
                </Button>
                <Button
                  size="xs"
                  leftSection={<Save size={13} />}
                  loading={saveMutation.isPending}
                  disabled={catalogBusy}
                  onClick={triggerSave}
                >
                  Save Event
                </Button>
              </Group>
            </Group>

            {previewResult && !previewResult.valid && previewResult.validationError && (
              <Alert color="ptbError" icon={<AlertCircle size={15} />} py="xs">
                {previewResult.validationError}
              </Alert>
            )}

            <Tabs value={editorTab} onChange={setEditorTab} keepMounted={false}>
              <Tabs.List mb="md">
                <Tabs.Tab value="basics" leftSection={<Settings size={14} />}>
                  1. Basics & Media
                </Tabs.Tab>
                <Tabs.Tab value="flow" leftSection={<GitBranch size={14} />}>
                  2. Flow & Choices
                </Tabs.Tab>
                <Tabs.Tab value="stories" leftSection={<BookOpen size={14} />}>
                  3. Stories & Loot
                </Tabs.Tab>
                {!isStructural && (
                  <Tabs.Tab value="rewards" leftSection={<Shield size={14} />}>
                    4. Rewards & Ship Effects
                  </Tabs.Tab>
                )}
                <Tabs.Tab value="preview" leftSection={<Eye size={14} />}>
                  {isStructural ? '4.' : '5.'} Validate & Preview
                </Tabs.Tab>
              </Tabs.List>

              {/* SUB-TAB 1: BASICS & SCHEDULING */}
              <Tabs.Panel value="basics">
                <EventBasicsPanel editor={editor} />
              </Tabs.Panel>

              {/* SUB-TAB 2: FLOW & CHOICES */}
              <Tabs.Panel value="flow">
                <EventFlowPanel editor={editor} />
              </Tabs.Panel>

              {/* SUB-TAB 3: STORIES & LOOT WORDING */}
              <Tabs.Panel value="stories">
                <EventStoriesPanel editor={editor} />
              </Tabs.Panel>

              {/* SUB-TAB 4: REWARDS & SHIP EFFECTS */}
              {!isStructural && (
                <Tabs.Panel value="rewards">
                  <EventRewardsPanel editor={editor} />
                </Tabs.Panel>
              )}

              {/* SUB-TAB 5: VALIDATE & PREVIEW */}
              <Tabs.Panel value="preview">
                <EventPreviewPanel editor={editor} />
              </Tabs.Panel>
            </Tabs>
          </Stack>
        )}
      </Modal>

      {/* Guided Starter Template Picker Modal */}
      <Modal
        opened={templateModalOpen}
        onClose={() => setTemplateModalOpen(false)}
        title="Create New Starship Event"
        size="xl"
        centered
      >
        <Stack gap="md">
          <Text size="sm" c="dimmed">
            Pick a guided starter template to pre-wire steps, choices, ship effects, and sample stories, or start by cloning any existing event in your catalog.
          </Text>
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <Paper withBorder p="sm" radius="sm" className="ptb-surface">
              <Stack gap="xs" justify="space-between" h="100%">
                <div>
                  <Group justify="space-between" mb={4} wrap="wrap" gap={4}>
                    <Text fw={700} size="sm">Blank Event (From Scratch)</Text>
                    <Badge size="xs" variant="light" color="gray">Advanced</Badge>
                  </Group>
                  <Text size="xs" c="dimmed" mb={6}>
                    Empty event with no pre-filled steps, choices, stories, or loot tiers. Full manual control for experienced authors.
                  </Text>
                  <Group gap={4} wrap="wrap">
                    <Badge size="xs" variant="outline" color="gray">Empty canvas</Badge>
                    <Badge size="xs" variant="outline" color="gray">Custom steps or legacy choices</Badge>
                  </Group>
                </div>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Plus size={13} />}
                  onClick={openBlankEvent}
                >
                  Create Blank Event
                </Button>
              </Stack>
            </Paper>
            {STARSHIP_EVENT_TEMPLATES.map((tpl) => (
              <Paper key={tpl.id} withBorder p="sm" radius="sm" className="ptb-surface">
                <Stack gap="xs" justify="space-between" h="100%">
                  <div>
                    <Group justify="space-between" mb={4} wrap="wrap" gap={4}>
                      <Text fw={700} size="sm">{tpl.name}</Text>
                      <Badge size="xs" variant="light">{tpl.badge}</Badge>
                    </Group>
                    <Text size="xs" c="dimmed" mb={6}>{tpl.summary}</Text>
                    <Group gap={4} wrap="wrap">
                      {tpl.features.map((feat) => (
                        <Badge key={feat} size="xs" variant="outline" color="gray">
                          {feat}
                        </Badge>
                      ))}
                    </Group>
                  </div>
                  <Button
                    size="xs"
                    variant="light"
                    leftSection={<Sparkles size={13} />}
                    onClick={() => openTemplate(tpl)}
                  >
                    Use Template
                  </Button>
                </Stack>
              </Paper>
            ))}
          </SimpleGrid>

          {settings.eventCatalog.filter((e) => !structuralSet.has(e.eventType.toLowerCase())).length > 0 && (
            <>
              <Divider label="Or Clone an Existing Event as Your Starting Point" labelPosition="left" />
              <Group gap="xs" wrap="wrap">
                {settings.eventCatalog
                  .filter((e) => !structuralSet.has(e.eventType.toLowerCase()))
                  .map((ev) => (
                    <Button
                      key={ev.eventType}
                      size="compact-xs"
                      variant="outline"
                      leftSection={<Copy size={12} />}
                      onClick={() => {
                        duplicateEvent(ev);
                        setTemplateModalOpen(false);
                      }}
                    >
                      {ev.title}
                    </Button>
                  ))}
              </Group>
            </>
          )}
        </Stack>
      </Modal>

      {/* Import JSON Modal */}
      <Modal
        opened={importModalOpen}
        onClose={() => {
          if (!importMutation.isPending) setImportModalOpen(false);
        }}
        closeOnClickOutside={!importMutation.isPending}
        closeOnEscape={!importMutation.isPending}
        withCloseButton={!importMutation.isPending}
        title="Import Starship Events (JSON)"
        size="lg"
        centered
      >
        <Stack gap="sm">
          <Text size="xs" c="dimmed">
            Paste exported single-event JSON or a catalog JSON export (up to 256 KiB per import; split larger catalogs into batches).
          </Text>
          <Textarea
            minRows={8}
            placeholder='{ "events": [ ... ] }'
            value={importJson}
            onChange={(e) => setImportJson(e.currentTarget.value)}
            styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
          />
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={importMutation.isPending}
              onClick={() => setImportModalOpen(false)}
            >
              Cancel
            </Button>
            <Button
              leftSection={<Upload size={14} />}
              loading={importMutation.isPending}
              disabled={!importJson.trim() || catalogBusy}
              onClick={() => {
                if (catalogBusy) return;
                const byteLength = new TextEncoder().encode(importJson).length;
                if (byteLength > 262144) {
                  notifications.show({
                    color: 'ptbError',
                    message: `Import payload is ${Math.ceil(byteLength / 1024)} KiB, which exceeds the 256 KiB limit. Split the catalog into smaller batches.`,
                  });
                  return;
                }
                const token = onBeginMutation();
                importMutation.mutate({ json: importJson, token });
              }}
            >
              Import Events
            </Button>
          </Group>
        </Stack>
      </Modal>

      {/* Delete Event Confirm Modal */}
      <Modal
        opened={Boolean(deleteTarget)}
        onClose={() => {
          if (!deleteMutation.isPending) setDeleteTarget(null);
        }}
        closeOnClickOutside={!deleteMutation.isPending}
        closeOnEscape={!deleteMutation.isPending}
        withCloseButton={!deleteMutation.isPending}
        title="Delete Custom Event"
        centered
        size="sm"
      >
        <Stack gap="md">
          <Text size="sm">
            Delete custom event <b>{deleteTarget}</b>? This cannot be undone.
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={deleteMutation.isPending}
              onClick={() => setDeleteTarget(null)}
            >
              Cancel
            </Button>
            <Button
              color="ptbError"
              loading={deleteMutation.isPending}
              disabled={catalogBusy}
              onClick={() => {
                if (!deleteTarget || catalogBusy) return;
                const token = onBeginMutation();
                deleteMutation.mutate({ eventType: deleteTarget, token });
              }}
            >
              Delete Event
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
