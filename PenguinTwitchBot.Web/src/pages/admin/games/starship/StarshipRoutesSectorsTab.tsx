import {
  ActionIcon,
  Badge,
  Button,
  Checkbox,
  Divider,
  Grid,
  Group,
  Paper,
  Stack,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { Plus, Save, Trash2 } from 'lucide-react';
import { useState } from 'react';
import type { StarshipExpeditionSettingsDto, StarshipMetadataDto } from '../../../../api/starshipApi';

interface StarshipRoutesSectorsTabProps {
  settings: StarshipExpeditionSettingsDto;
  metadata: StarshipMetadataDto;
  saving: boolean;
  onPatch: (patch: Partial<StarshipExpeditionSettingsDto>) => void;
  onSaveRoutes: () => void;
  onSaveSectors: () => void;
}

export function StarshipRoutesSectorsTab({
  settings,
  metadata,
  saving,
  onPatch,
  onSaveRoutes,
  onSaveSectors,
}: StarshipRoutesSectorsTabProps) {
  const [newRouteName, setNewRouteName] = useState('');
  const [newSectorName, setNewSectorName] = useState('');
  const [pendingEventOnlyRows, setPendingEventOnlyRows] = useState<number[]>([]);

  const getRouteDependentEvents = (routeName: string): string[] => {
    const key = routeName.trim().toLowerCase();
    if (!key) return [];
    return settings.eventCatalog
      .filter(
        (ev) =>
          ev.allowedRoutes.some((r) => r.trim().toLowerCase() === key) ||
          ev.steps.some((st) => st.targetRoute?.trim().toLowerCase() === key),
      )
      .map((ev) => ev.title || ev.eventType);
  };

  const getSectorDependentEvents = (sectorName: string): string[] => {
    const key = sectorName.trim().toLowerCase();
    if (!key) return [];
    return settings.eventCatalog
      .filter((ev) => ev.allowedSectors.some((s) => s.trim().toLowerCase() === key))
      .map((ev) => ev.title || ev.eventType);
  };

  const enabledBuiltInRoutes = metadata.builtInRoutes.filter(
    (r) => !settings.disabledBuiltInRoutes.some((d) => d.toLowerCase() === r.toLowerCase()),
  );
  const initialCustomRoutes = settings.customRoutes.filter(
    (r) =>
      r.trim().length > 0 &&
      !settings.eventOnlyRoutes.some((e) => e.trim().toLowerCase() === r.trim().toLowerCase()),
  );
  const effectiveRoutesCount = enabledBuiltInRoutes.length + initialCustomRoutes.length;

  const enabledBuiltInSectors = metadata.builtInSectors.filter(
    (s) => !settings.disabledBuiltInSectors.some((d) => d.toLowerCase() === s.toLowerCase()),
  );
  const effectiveSectorsCount =
    enabledBuiltInSectors.length + settings.customSectors.filter((s) => s.trim().length > 0).length;

  const toggleBuiltInRoute = (route: string, enabled: boolean) => {
    const next = settings.disabledBuiltInRoutes.filter((r) => r.toLowerCase() !== route.toLowerCase());
    if (!enabled) next.push(route);
    onPatch({ disabledBuiltInRoutes: next });
  };

  const toggleCustomRouteInitialVote = (idx: number, route: string, included: boolean) => {
    const normalized = route.trim();
    if (!normalized) {
      setPendingEventOnlyRows((prev) =>
        included ? prev.filter((i) => i !== idx) : prev.includes(idx) ? prev : [...prev, idx],
      );
      return;
    }
    const next = settings.eventOnlyRoutes.filter(
      (r) => r.trim().toLowerCase() !== normalized.toLowerCase(),
    );
    if (!included) next.push(normalized);
    setPendingEventOnlyRows((prev) => prev.filter((i) => i !== idx));
    onPatch({ eventOnlyRoutes: next });
  };

  const addRoute = () => {
    const trimmed = newRouteName.trim();
    if (!trimmed || settings.customRoutes.length >= metadata.maximumCustomRoutes) return;
    onPatch({ customRoutes: [...settings.customRoutes, trimmed] });
    setNewRouteName('');
  };

  const updateRouteName = (idx: number, val: string) => {
    const prevName = settings.customRoutes[idx]?.trim() ?? '';
    const nextName = val;
    const nextRoutes = settings.customRoutes.map((r, i) => (i === idx ? nextName : r));
    const trimmedNext = nextName.trim();
    const wasEventOnly =
      (prevName.length > 0 &&
        settings.eventOnlyRoutes.some(
          (e) => e.trim().toLowerCase() === prevName.toLowerCase(),
        )) ||
      pendingEventOnlyRows.includes(idx);

    let nextEventOnly = settings.eventOnlyRoutes.filter(
      (e) => e.trim().length > 0 && (!prevName || e.trim().toLowerCase() !== prevName.toLowerCase()),
    );
    if (wasEventOnly) {
      if (trimmedNext) {
        if (!nextEventOnly.some((e) => e.trim().toLowerCase() === trimmedNext.toLowerCase())) {
          nextEventOnly = [...nextEventOnly, trimmedNext];
        }
        setPendingEventOnlyRows((prev) => prev.filter((i) => i !== idx));
      } else {
        setPendingEventOnlyRows((prev) => (prev.includes(idx) ? prev : [...prev, idx]));
      }
    }
    onPatch({ customRoutes: nextRoutes, eventOnlyRoutes: nextEventOnly });
  };

  const removeRoute = (idx: number) => {
    const removed = settings.customRoutes[idx]?.trim() ?? '';
    setPendingEventOnlyRows((prev) =>
      prev.filter((i) => i !== idx).map((i) => (i > idx ? i - 1 : i)),
    );
    onPatch({
      customRoutes: settings.customRoutes.filter((_, i) => i !== idx),
      eventOnlyRoutes: settings.eventOnlyRoutes.filter(
        (e) => e.trim().toLowerCase() !== removed.toLowerCase(),
      ),
    });
  };

  const toggleBuiltInSector = (sector: string, enabled: boolean) => {
    const next = settings.disabledBuiltInSectors.filter(
      (s) => s.toLowerCase() !== sector.toLowerCase(),
    );
    if (!enabled) next.push(sector);
    onPatch({ disabledBuiltInSectors: next });
  };

  const addSector = () => {
    const trimmed = newSectorName.trim();
    if (!trimmed || settings.customSectors.length >= metadata.maximumCustomSectors) return;
    onPatch({ customSectors: [...settings.customSectors, trimmed] });
    setNewSectorName('');
  };

  return (
    <Grid gap="md" align="flex-start">
      <Grid.Col span={{ base: 12, md: 6 }}>
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <Stack gap="sm">
            <Group justify="space-between" align="center">
              <div>
                <Text fw={700} size="sm">
                  Voyage Routes
                </Text>
                <Text size="xs" c={effectiveRoutesCount < 1 ? 'ptbError' : 'dimmed'}>
                  {effectiveRoutesCount} available for Leg 1 vote (minimum 1)
                </Text>
              </div>
              <Button
                size="xs"
                leftSection={<Save size={13} />}
                loading={saving}
                disabled={saving}
                onClick={onSaveRoutes}
              >
                Save Routes
              </Button>
            </Group>

            <Group gap="md" wrap="wrap">
              {metadata.builtInRoutes.map((route) => (
                <Checkbox
                  key={route}
                  size="xs"
                  label={route}
                  checked={
                    !settings.disabledBuiltInRoutes.some(
                      (d) => d.toLowerCase() === route.toLowerCase(),
                    )
                  }
                  onChange={(e) => toggleBuiltInRoute(route, e.currentTarget.checked)}
                />
              ))}
            </Group>

            <Divider />

            <Group justify="space-between">
              <Text fw={600} size="xs">
                Custom Routes
              </Text>
              <Badge size="xs" variant="light">
                {settings.customRoutes.length} / {metadata.maximumCustomRoutes}
              </Badge>
            </Group>
            <Text size="xs" c="dimmed">
              Check the box to include a custom route in the Leg 1 route vote. Leave unchecked to make it reachable only via event transitions.
            </Text>

            <Stack gap="xs">
              {settings.customRoutes.map((routeName, idx) => {
                const inInitialVote =
                  !pendingEventOnlyRows.includes(idx) &&
                  !settings.eventOnlyRoutes.some(
                    (e) => e.trim().toLowerCase() === routeName.trim().toLowerCase(),
                  );
                const deps = getRouteDependentEvents(routeName);
                return (
                  <Group key={`route-${idx}`} gap="xs" wrap="nowrap">
                    <Tooltip label="Include in Leg 1 Route Choice vote (uncheck for event-only)">
                      <Checkbox
                        size="xs"
                        aria-label={`Include ${routeName} in initial route vote`}
                        checked={inInitialVote}
                        onChange={(e) =>
                          toggleCustomRouteInitialVote(idx, routeName, e.currentTarget.checked)
                        }
                      />
                    </Tooltip>
                    <TextInput
                      size="xs"
                      aria-label="Route Name"
                      value={routeName}
                      onChange={(e) => updateRouteName(idx, e.currentTarget.value)}
                      style={{ flex: 1 }}
                    />
                    {deps.length > 0 && (
                      <Tooltip
                        multiline
                        w={260}
                        label={`Referenced by ${deps.length} event(s): ${deps.slice(0, 5).join(', ')}${deps.length > 5 ? '...' : ''}. Update those events before renaming or removing.`}
                      >
                        <Badge size="xs" variant="light" color="ptbWarning">
                          {deps.length} ref{deps.length === 1 ? '' : 's'}
                        </Badge>
                      </Tooltip>
                    )}
                    <Tooltip label="Remove route">
                      <ActionIcon
                        size="sm"
                        variant="subtle"
                        color="ptbError"
                        aria-label="Remove custom route"
                        onClick={() => removeRoute(idx)}
                      >
                        <Trash2 size={14} />
                      </ActionIcon>
                    </Tooltip>
                  </Group>
                );
              })}

              <Group gap="xs" wrap="nowrap">
                <TextInput
                  size="xs"
                  placeholder="New Route Name"
                  value={newRouteName}
                  onChange={(e) => setNewRouteName(e.currentTarget.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      addRoute();
                    }
                  }}
                  style={{ flex: 1 }}
                />
                <Button
                  size="xs"
                  variant="light"
                  leftSection={<Plus size={13} />}
                  disabled={
                    settings.customRoutes.length >= metadata.maximumCustomRoutes ||
                    !newRouteName.trim()
                  }
                  onClick={addRoute}
                >
                  Add
                </Button>
              </Group>
            </Stack>
          </Stack>
        </Paper>
      </Grid.Col>

      <Grid.Col span={{ base: 12, md: 6 }}>
        <Paper withBorder p="md" radius="sm" className="ptb-surface">
          <Stack gap="sm">
            <Group justify="space-between" align="center">
              <div>
                <Text fw={700} size="sm">
                  Star Sectors
                </Text>
                <Text size="xs" c={effectiveSectorsCount < 2 ? 'ptbError' : 'dimmed'}>
                  {effectiveSectorsCount} available (minimum 2)
                </Text>
              </div>
              <Button
                size="xs"
                leftSection={<Save size={13} />}
                loading={saving}
                disabled={saving}
                onClick={onSaveSectors}
              >
                Save Sectors
              </Button>
            </Group>

            <Group gap="md" wrap="wrap">
              {metadata.builtInSectors.map((sector) => (
                <Checkbox
                  key={sector}
                  size="xs"
                  label={sector}
                  checked={
                    !settings.disabledBuiltInSectors.some(
                      (d) => d.toLowerCase() === sector.toLowerCase(),
                    )
                  }
                  onChange={(e) => toggleBuiltInSector(sector, e.currentTarget.checked)}
                />
              ))}
            </Group>

            <Divider />

            <Group justify="space-between">
              <Text fw={600} size="xs">
                Custom Sectors
              </Text>
              <Badge size="xs" variant="light">
                {settings.customSectors.length} / {metadata.maximumCustomSectors}
              </Badge>
            </Group>

            <Stack gap="xs">
              {settings.customSectors.map((sectorName, idx) => {
                const deps = getSectorDependentEvents(sectorName);
                return (
                  <Group key={`sector-${idx}`} gap="xs" wrap="nowrap">
                    <TextInput
                      size="xs"
                      aria-label="Sector Name"
                      value={sectorName}
                      onChange={(e) => {
                        const val = e.currentTarget.value;
                        onPatch({
                          customSectors: settings.customSectors.map((s, i) => (i === idx ? val : s)),
                        });
                      }}
                      style={{ flex: 1 }}
                    />
                    {deps.length > 0 && (
                      <Tooltip
                        multiline
                        w={260}
                        label={`Referenced by ${deps.length} event(s): ${deps.slice(0, 5).join(', ')}${deps.length > 5 ? '...' : ''}. Update those events before renaming or removing.`}
                      >
                        <Badge size="xs" variant="light" color="ptbWarning">
                          {deps.length} ref{deps.length === 1 ? '' : 's'}
                        </Badge>
                      </Tooltip>
                    )}
                    <Tooltip label="Remove sector">
                      <ActionIcon
                        size="sm"
                        variant="subtle"
                        color="ptbError"
                        aria-label="Remove custom sector"
                        onClick={() =>
                          onPatch({
                            customSectors: settings.customSectors.filter((_, i) => i !== idx),
                          })
                        }
                      >
                        <Trash2 size={14} />
                      </ActionIcon>
                    </Tooltip>
                  </Group>
                );
              })}

              <Group gap="xs" wrap="nowrap">
                <TextInput
                  size="xs"
                  placeholder="New Sector Name"
                  value={newSectorName}
                  onChange={(e) => setNewSectorName(e.currentTarget.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      addSector();
                    }
                  }}
                  style={{ flex: 1 }}
                />
                <Button
                  size="xs"
                  variant="light"
                  leftSection={<Plus size={13} />}
                  disabled={
                    settings.customSectors.length >= metadata.maximumCustomSectors ||
                    !newSectorName.trim()
                  }
                  onClick={addSector}
                >
                  Add
                </Button>
              </Group>
            </Stack>
          </Stack>
        </Paper>
      </Grid.Col>
    </Grid>
  );
}
