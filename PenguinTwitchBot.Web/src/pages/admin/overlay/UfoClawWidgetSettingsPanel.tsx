import { Alert, Button, Divider, Group, NumberInput, Skeleton, Slider, Stack, Switch, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Maximize2, Save, Sliders } from 'lucide-react';
import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  fetchUfoClawState,
  patchUfoClawWidgetSettings,
  type UfoClawWidgetSettingsPatchRequest,
} from '../../../api/ufoClawApi';
import { HelpButton } from '../../../components/help/HelpButton';

interface UfoClawWidgetSettingsPanelProps {
  onFitFullScreen: () => void;
}

export function UfoClawWidgetSettingsPanel({ onFitFullScreen }: UfoClawWidgetSettingsPanelProps) {
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<{ values: UfoClawWidgetSettingsPatchRequest; rev: number } | null>(null);
  const nextRevRef = useRef(0);
  const saveSeqRef = useRef(0);

  const query = useQuery({
    queryKey: ['admin-ufoclaw-state'],
    queryFn: ({ signal }) => fetchUfoClawState(signal),
  });

  const serverValues: UfoClawWidgetSettingsPatchRequest | null = query.data
    ? {
        soundEnabled: query.data.settings.soundEnabled,
        volume: query.data.settings.volume,
        tease: query.data.settings.tease,
        slipChancePercent: query.data.settings.slipChancePercent,
        maxSuspenseDrops: query.data.settings.maxSuspenseDrops,
        autoHide: query.data.settings.autoHide,
        pitBackgroundEnabled: query.data.settings.pitBackgroundEnabled,
        leftSafeGapPixels: query.data.settings.leftSafeGapPixels,
        rightSafeGapPixels: query.data.settings.rightSafeGapPixels,
      }
    : null;

  const current = draft?.values ?? serverValues;

  const patch = (partial: Partial<UfoClawWidgetSettingsPatchRequest>) => {
    setDraft((prev) => {
      const base = prev?.values ?? serverValues;
      if (!base) return prev;
      nextRevRef.current += 1;
      return { values: { ...base, ...partial }, rev: nextRevRef.current };
    });
  };

  const saveMutation = useMutation({
    mutationFn: (vars: { values: UfoClawWidgetSettingsPatchRequest; rev: number | null; seq: number }) =>
      patchUfoClawWidgetSettings(vars.values),
    onSuccess: (updated, vars) => {
      if (vars.seq !== saveSeqRef.current) return;
      queryClient.setQueryData(['admin-ufoclaw-state'], updated);
      setDraft((prev) => {
        if (!prev || (vars.rev !== null && prev.rev === vars.rev)) return null;
        return prev;
      });
      notifications.show({ color: 'ptbSuccess', message: 'UFO claw settings saved.' });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save UFO claw settings.',
      });
    },
  });

  const handleSave = () => {
    if (!current || saveMutation.isPending) return;
    saveSeqRef.current += 1;
    saveMutation.mutate({ values: current, rev: draft?.rev ?? null, seq: saveSeqRef.current });
  };

  return (
    <Stack gap="xs">
      <Divider />
      <Text fw={700} size="xs">
        UFO Claw Settings
      </Text>
      <Button size="xs" variant="light" leftSection={<Maximize2 size={13} />} onClick={onFitFullScreen} fullWidth>
        Fit Full Screen
      </Button>

      {query.isLoading && <Skeleton height={160} />}

      {query.isError && (
        <Alert color="ptbError" variant="light" icon={<AlertCircle size={14} />} p="xs">
          <Stack gap={6}>
            <Text size="xs">Failed to load UFO Claw settings.</Text>
            <Button size="compact-xs" variant="light" onClick={() => void query.refetch()}>
              Retry
            </Button>
          </Stack>
        </Alert>
      )}

      {current && (
        <>
          <Switch
            size="xs"
            label="Sound"
            checked={current.soundEnabled}
            onChange={(e) => patch({ soundEnabled: e.currentTarget.checked })}
          />
          <div>
            <Text size="xs" fw={500} mb={2}>
              Volume: <b>{Math.round(current.volume * 100)}%</b>
            </Text>
            <Slider
              size="xs"
              min={0}
              max={1}
              step={0.05}
              value={current.volume}
              onChange={(v) => patch({ volume: v })}
            />
          </div>
          <Switch
            size="xs"
            label="Suspense drop and re-catch"
            checked={current.tease}
            onChange={(e) => patch({ tease: e.currentTarget.checked })}
          />
          <NumberInput
            size="xs"
            label="Suspense chance (%)"
            min={0}
            max={100}
            step={5}
            allowDecimal={false}
            value={current.slipChancePercent}
            onChange={(v) => typeof v === 'number' && patch({ slipChancePercent: v })}
          />
          <NumberInput
            size="xs"
            label="Maximum suspense drops"
            min={0}
            max={5}
            allowDecimal={false}
            value={current.maxSuspenseDrops}
            onChange={(v) => typeof v === 'number' && patch({ maxSuspenseDrops: v })}
          />
          <Switch
            size="xs"
            label="Auto-hide after reveal"
            checked={current.autoHide}
            onChange={(e) => patch({ autoHide: e.currentTarget.checked })}
          />
          <Switch
            size="xs"
            label="Show prize pit background"
            checked={current.pitBackgroundEnabled}
            onChange={(e) => patch({ pitBackgroundEnabled: e.currentTarget.checked })}
          />
          <NumberInput
            size="xs"
            label="Left Safe Gap (design px)"
            min={0}
            max={800}
            step={20}
            allowDecimal={false}
            value={current.leftSafeGapPixels}
            onChange={(v) => typeof v === 'number' && patch({ leftSafeGapPixels: v })}
          />
          <NumberInput
            size="xs"
            label="Right Safe Gap (design px)"
            description="Gaps use 1920x1080 scene coordinates and scale with the source."
            min={0}
            max={800}
            step={20}
            allowDecimal={false}
            value={current.rightSafeGapPixels}
            onChange={(v) => typeof v === 'number' && patch({ rightSafeGapPixels: v })}
          />
          <Button
            size="xs"
            leftSection={<Save size={13} />}
            loading={saveMutation.isPending}
            disabled={saveMutation.isPending}
            onClick={handleSave}
            fullWidth
          >
            Save Claw Settings
          </Button>
        </>
      )}

      <Button
        size="xs"
        variant="outline"
        component={Link}
        to="/games/ufoclaw"
        leftSection={<Sliders size={13} />}
        fullWidth
      >
        Manage UFO Claw
      </Button>
      <Group justify="flex-end">
        <HelpButton topic="ufoclaw" />
      </Group>
    </Stack>
  );
}
