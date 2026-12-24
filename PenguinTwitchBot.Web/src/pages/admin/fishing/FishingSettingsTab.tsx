import {
  Alert,
  Button,
  Divider,
  Group,
  Modal,
  NumberInput,
  Paper,
  SimpleGrid,
  Stack,
  Switch,
  Text,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { AlertTriangle, RefreshCw, Save, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  resetAllFishingUserData,
  saveFishingCoreSettings,
  syncFishRarities,
  type FishingSettingsDto,
} from '../../../api/fishingAdminApi';

interface FishingSettingsTabProps {
  settings: FishingSettingsDto;
  activeFishCommandName: string;
  hasConflictingFishActionCommand: boolean;
  onRefresh: () => void;
}

export function FishingSettingsTab({
  settings,
  activeFishCommandName,
  hasConflictingFishActionCommand,
  onRefresh,
}: FishingSettingsTabProps) {
  const [draft, setDraft] = useState<FishingSettingsDto>(settings);
  // Adopt refreshed settings only while the draft has no local edits.
  const [baseline, setBaseline] = useState<FishingSettingsDto>(settings);
  if (settings !== baseline) {
    setBaseline(settings);
    if (draft === baseline) setDraft(settings);
  }
  const [resetOpen, setResetOpen] = useState(false);

  const thresholdsValid =
    draft.rarityUncommonThreshold >= 1 &&
    draft.rarityUncommonThreshold < draft.rarityRareThreshold &&
    draft.rarityRareThreshold < draft.rarityEpicThreshold &&
    draft.rarityEpicThreshold < draft.rarityLegendaryThreshold &&
    draft.rarityLegendaryThreshold < draft.rarityMythicalThreshold;

  const saveMutation = useMutation({
    mutationFn: (submitted: FishingSettingsDto) =>
      saveFishingCoreSettings({
        enabled: submitted.enabled,
        onlineOnly: submitted.onlineOnly,
        boostMode: submitted.boostMode,
        boostModeRarityMultiplier: submitted.boostModeRarityMultiplier,
        normalCooldownSeconds: submitted.normalCooldownSeconds,
        tournamentCooldownSeconds: submitted.tournamentCooldownSeconds,
        announceCooldownInChat: submitted.announceCooldownInChat,
        announceTournamentLeadChanges: submitted.announceTournamentLeadChanges,
        announceTournamentCountdown: submitted.announceTournamentCountdown,
        lineSnapChance: submitted.lineSnapChance,
        rodSnapChance: submitted.rodSnapChance,
        reelJamChance: submitted.reelJamChance,
        tackleBoxLostChance: submitted.tackleBoxLostChance,
        netBreakChance: submitted.netBreakChance,
        repairCostMultiplier: submitted.repairCostMultiplier,
        extraCatchChance: submitted.extraCatchChance,
        predatorChance: submitted.predatorChance,
        rarityUncommonThreshold: submitted.rarityUncommonThreshold,
        rarityRareThreshold: submitted.rarityRareThreshold,
        rarityEpicThreshold: submitted.rarityEpicThreshold,
        rarityLegendaryThreshold: submitted.rarityLegendaryThreshold,
        rarityMythicalThreshold: submitted.rarityMythicalThreshold,
      }),
    onSuccess: (saved, submitted) => {
      setDraft((current) => current === submitted ? saved : current);
      notifications.show({ color: 'ptbSuccess', message: 'Fishing settings saved.' });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save fishing settings.',
      }),
  });

  const syncMutation = useMutation({
    mutationFn: syncFishRarities,
    onSuccess: (res) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Synced rarities for ${res.updatedCount} fish type(s).`,
      });
      if (res.updatedCount > 0) onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to sync fish rarities.',
      }),
  });

  const resetMutation = useMutation({
    mutationFn: resetAllFishingUserData,
    onSuccess: () => {
      setResetOpen(false);
      notifications.show({
        color: 'ptbWarning',
        message: 'All fishing user data (catches, gold, inventory) has been reset.',
      });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to reset user data.',
      }),
  });

  return (
    <Stack gap="md">
      {hasConflictingFishActionCommand && (
        <Alert color="ptbWarning" icon={<AlertTriangle size={16} />} title="Conflicting Action Command">
          An enabled Action Command named <b>!{activeFishCommandName}</b> conflicts with the built-in fishing command. Disable or rename it in Action Commands to avoid duplicate handling.
        </Alert>
      )}

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="md">
          <Group justify="space-between" align="center" wrap="wrap">
            <Text fw={700} size="sm">Core Fishing Settings</Text>
            <Button
              size="xs"
              leftSection={<Save size={13} />}
              loading={saveMutation.isPending}
              disabled={!thresholdsValid || saveMutation.isPending}
              onClick={() => saveMutation.mutate(draft)}
            >
              Save Settings
            </Button>
          </Group>

          <Group gap="lg" wrap="wrap">
            <Switch
              size="xs"
              label="Enable Fishing"
              checked={draft.enabled}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((p) => ({ ...p, enabled: checked }));
              }}
            />
            <Switch
              size="xs"
              label={`Online Only (require stream live for !${activeFishCommandName})`}
              checked={draft.onlineOnly}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((p) => ({ ...p, onlineOnly: checked }));
              }}
            />
            <Switch
              size="xs"
              label="Boost Mode"
              checked={draft.boostMode}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((p) => ({ ...p, boostMode: checked }));
              }}
            />
          </Group>

          <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
            <NumberInput
              size="xs"
              label="Boost Mode Rarity Multiplier"
              min={1.0}
              max={10.0}
              step={0.1}
              decimalScale={2}
              suffix="x"
              value={draft.boostModeRarityMultiplier}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, boostModeRarityMultiplier: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Normal Cooldown (seconds)"
              min={0}
              max={3600}
              allowDecimal={false}
              value={draft.normalCooldownSeconds}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, normalCooldownSeconds: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Tournament Cooldown (seconds)"
              min={0}
              max={3600}
              allowDecimal={false}
              value={draft.tournamentCooldownSeconds}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, tournamentCooldownSeconds: v }))
              }
            />
          </SimpleGrid>

          <Group gap="lg" wrap="wrap">
            <Switch
              size="xs"
              label="Announce Cooldown in Chat"
              checked={draft.announceCooldownInChat}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((p) => ({ ...p, announceCooldownInChat: checked }));
              }}
            />
            <Switch
              size="xs"
              label="Announce Tournament Lead Changes"
              checked={draft.announceTournamentLeadChanges}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((p) => ({ ...p, announceTournamentLeadChanges: checked }));
              }}
            />
            <Switch
              size="xs"
              label="Announce Tournament Countdowns"
              checked={draft.announceTournamentCountdown}
              onChange={(e) => {
                const checked = e.currentTarget.checked;
                setDraft((p) => ({ ...p, announceTournamentCountdown: checked }));
              }}
            />
          </Group>

          <Divider label="Equipment Failure & Accident Probabilities (0.0 - 1.0)" labelPosition="left" />
          <SimpleGrid cols={{ base: 1, sm: 3, md: 6 }} spacing="sm">
            <NumberInput
              size="xs"
              label="Line Snap"
              min={0}
              max={1}
              step={0.001}
              decimalScale={4}
              value={draft.lineSnapChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, lineSnapChance: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Rod Snap"
              min={0}
              max={1}
              step={0.0001}
              decimalScale={5}
              value={draft.rodSnapChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, rodSnapChance: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Reel Jam"
              min={0}
              max={1}
              step={0.001}
              decimalScale={4}
              value={draft.reelJamChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, reelJamChance: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Tackle Box Lost"
              min={0}
              max={1}
              step={0.001}
              decimalScale={4}
              value={draft.tackleBoxLostChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, tackleBoxLostChance: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Net Break"
              min={0}
              max={1}
              step={0.001}
              decimalScale={4}
              value={draft.netBreakChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, netBreakChance: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Repair Cost Multiplier"
              description="0 disables repairs"
              min={0}
              max={10}
              step={0.01}
              decimalScale={2}
              value={draft.repairCostMultiplier}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, repairCostMultiplier: v }))
              }
            />
          </SimpleGrid>

          <Divider label="Lucky Casts (0.0 - 1.0)" labelPosition="left" />
          <SimpleGrid cols={{ base: 1, sm: 2, md: 6 }} spacing="sm">
            <NumberInput
              size="xs"
              label="Extra Catch"
              description="A second fish on the same cast"
              min={0}
              max={1}
              step={0.001}
              decimalScale={4}
              value={draft.extraCatchChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, extraCatchChance: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Predator"
              description="A bigger fish eats the catch"
              min={0}
              max={1}
              step={0.001}
              decimalScale={4}
              value={draft.predatorChance}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, predatorChance: v }))
              }
            />
          </SimpleGrid>

          <Divider label="Rarity Gold Thresholds (Common is below Uncommon)" labelPosition="left" />
          <SimpleGrid cols={{ base: 2, sm: 5 }} spacing="sm">
            <NumberInput
              size="xs"
              label="Uncommon"
              min={1}
              allowDecimal={false}
              value={draft.rarityUncommonThreshold}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, rarityUncommonThreshold: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Rare"
              min={1}
              allowDecimal={false}
              value={draft.rarityRareThreshold}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, rarityRareThreshold: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Epic"
              min={1}
              allowDecimal={false}
              value={draft.rarityEpicThreshold}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, rarityEpicThreshold: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Legendary"
              min={1}
              allowDecimal={false}
              value={draft.rarityLegendaryThreshold}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, rarityLegendaryThreshold: v }))
              }
            />
            <NumberInput
              size="xs"
              label="Mythical"
              min={1}
              allowDecimal={false}
              value={draft.rarityMythicalThreshold}
              onChange={(v) =>
                typeof v === 'number' && setDraft((p) => ({ ...p, rarityMythicalThreshold: v }))
              }
            />
          </SimpleGrid>

          {!thresholdsValid && (
            <Alert color="ptbError" py="xs">
              Rarity thresholds must be at least 1 and strictly increasing (Uncommon &lt; Rare &lt; Epic &lt; Legendary &lt; Mythical).
            </Alert>
          )}

          <Group>
            <Button
              size="xs"
              variant="outline"
              leftSection={<RefreshCw size={13} />}
              loading={syncMutation.isPending}
              disabled={syncMutation.isPending}
              onClick={() => syncMutation.mutate()}
            >
              Sync All Fish Rarities
            </Button>
          </Group>
        </Stack>
      </Paper>

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Group justify="space-between" align="center" wrap="wrap">
          <div>
            <Text fw={700} size="sm" c="ptbError">Danger Zone</Text>
            <Text size="xs" c="dimmed">
              Permanently deletes all player catches, gold balances, purchased items, and accident and repair history. Fish types, shop items, tournament history, and saved loadout slots remain intact. How often viewers fish is saved first, so prices can still be worked out.
            </Text>
          </div>
          <Button
            size="xs"
            color="ptbError"
            variant="outline"
            leftSection={<Trash2 size={13} />}
            onClick={() => setResetOpen(true)}
          >
            Reset All User Data
          </Button>
        </Group>
      </Paper>

      <Modal
        opened={resetOpen}
        onClose={() => {
          if (!resetMutation.isPending) setResetOpen(false);
        }}
        closeOnClickOutside={!resetMutation.isPending}
        closeOnEscape={!resetMutation.isPending}
        withCloseButton={!resetMutation.isPending}
        title="Confirm Reset All User Data"
        size="sm"
        centered
      >
        <Stack gap="md">
          <Text size="sm">
            Are you sure you want to permanently wipe all player catches, gold balances, and inventories? This cannot be undone.
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              size="xs"
              variant="default"
              disabled={resetMutation.isPending}
              onClick={() => setResetOpen(false)}
            >
              Cancel
            </Button>
            <Button
              size="xs"
              color="ptbError"
              loading={resetMutation.isPending}
              disabled={resetMutation.isPending}
              onClick={() => resetMutation.mutate()}
            >
              Yes, Reset Everything
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
