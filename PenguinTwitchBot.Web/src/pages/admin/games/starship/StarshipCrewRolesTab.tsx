import {
  Alert,
  Button,
  Group,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { Save } from 'lucide-react';
import {
  CREW_ROLE_DEFAULT_NAMES,
  CREW_ROLE_IDS,
  crewRoleRequiresShipSystems,
  crewRoleShortTag,
  type CrewRoleId,
  type StarshipCrewRoleSettingsDto,
  type StarshipOptionDto,
} from '../../../../api/starshipApi';

const EMPTY_GUID = '00000000-0000-0000-0000-000000000000';

type EffectKey = keyof Pick<
  StarshipCrewRoleSettingsDto,
  | 'navigatorSuccessBonusPercent'
  | 'engineerHullDamageReductionPercent'
  | 'quartermasterTravelSuppliesDiscount'
  | 'scienceOfficerTopTierWeightBonusPercent'
>;

const ROLE_EFFECTS: Record<CrewRoleId, { description: string; key?: EffectKey; label?: string; max?: number }> = {
  captain: { description: 'Breaks tied votes in favour of their choice.' },
  navigator: {
    description: 'Success chance bonus when they vote.',
    key: 'navigatorSuccessBonusPercent',
    label: 'Success bonus (%)',
    max: 20,
  },
  engineer: {
    description: 'Less hull damage on failure when they vote.',
    key: 'engineerHullDamageReductionPercent',
    label: 'Damage reduction (%)',
    max: 75,
  },
  quartermaster: {
    description: 'Cheaper travel on the next leg when they vote.',
    key: 'quartermasterTravelSuppliesDiscount',
    label: 'Supplies saved',
    max: 20,
  },
  scienceOfficer: {
    description: 'Better odds of the top reward tier when they vote.',
    key: 'scienceOfficerTopTierWeightBonusPercent',
    label: 'Top-tier weight bonus (%)',
    max: 100,
  },
};

interface StarshipCrewRolesTabProps {
  settings: StarshipCrewRoleSettingsDto;
  shipSystemsEnabled: boolean;
  pointTypes: StarshipOptionDto[];
  saving: boolean;
  onChange: (patch: Partial<StarshipCrewRoleSettingsDto>) => void;
  onSave: () => void;
}

export function StarshipCrewRolesTab({
  settings,
  shipSystemsEnabled,
  pointTypes,
  saving,
  onChange,
  onSave,
}: StarshipCrewRolesTabProps) {
  const disabledRoles = settings.disabledRoles ?? [];
  const setRoleText = (field: 'roleNames' | 'roleShortTags', roleId: CrewRoleId, value: string) =>
    onChange({ [field]: { ...(settings[field] ?? {}), [roleId]: value } });
  const setRoleEnabled = (roleId: CrewRoleId, enabled: boolean) =>
    onChange({
      disabledRoles: enabled ? disabledRoles.filter((id) => id !== roleId) : [...disabledRoles, roleId],
    });

  return (
    <Paper withBorder p="md" radius="sm" className="ptb-surface">
      <Stack gap="md">
        <Group justify="space-between" align="center">
          <div>
            <Text fw={700} size="sm">
              Crew Roles
            </Text>
            <Text size="xs" c="dimmed">
              Crew who vote earn roles. A role passes to another voter when its holder stops voting. Changes apply to
              the next voyage.
            </Text>
          </div>
          <Button size="xs" leftSection={<Save size={13} />} loading={saving} disabled={saving} onClick={onSave}>
            Save Crew Roles
          </Button>
        </Group>

        <Switch
          label="Enable crew roles"
          checked={settings.enabled}
          onChange={(e) => onChange({ enabled: e.currentTarget.checked })}
        />

        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <NumberInput
            label="Voters per role"
            description="One role opens for every this many voters (2 = 1-2 voters get a Captain only)"
            min={1}
            max={10}
            allowDecimal={false}
            value={settings.votersPerRole}
            onChange={(v) => typeof v === 'number' && onChange({ votersPerRole: v })}
          />
          <NumberInput
            label="Missed events before handoff"
            description="Events in a row a holder can skip before the role passes on"
            min={1}
            max={10}
            allowDecimal={false}
            value={settings.missedEventsBeforeHandoff}
            onChange={(v) => typeof v === 'number' && onChange({ missedEventsBeforeHandoff: v })}
          />
        </SimpleGrid>

        {!shipSystemsEnabled && (
          <Alert color="ptbInfo" variant="light" py={6}>
            <Text size="xs">Engineer and Quartermaster only fill when Ship Systems is enabled.</Text>
          </Alert>
        )}

        <Table.ScrollContainer minWidth={720}>
          <Table verticalSpacing="xs" fz="sm">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>On</Table.Th>
                <Table.Th>Role name</Table.Th>
                <Table.Th>Tag</Table.Th>
                <Table.Th>Effect</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {CREW_ROLE_IDS.map((roleId) => {
                const effect = ROLE_EFFECTS[roleId];
                const unavailable = crewRoleRequiresShipSystems(roleId) && !shipSystemsEnabled;
                return (
                  <Table.Tr key={roleId} opacity={unavailable ? 0.55 : 1}>
                    <Table.Td>
                      <Switch
                        size="xs"
                        aria-label={`Enable ${CREW_ROLE_DEFAULT_NAMES[roleId]}`}
                        checked={!disabledRoles.includes(roleId)}
                        onChange={(e) => setRoleEnabled(roleId, e.currentTarget.checked)}
                      />
                    </Table.Td>
                    <Table.Td>
                      <TextInput
                        size="xs"
                        aria-label={`${CREW_ROLE_DEFAULT_NAMES[roleId]} name`}
                        placeholder={CREW_ROLE_DEFAULT_NAMES[roleId]}
                        maxLength={24}
                        value={settings.roleNames?.[roleId] ?? ''}
                        onChange={(e) => setRoleText('roleNames', roleId, e.currentTarget.value)}
                      />
                    </Table.Td>
                    <Table.Td w={90}>
                      <TextInput
                        size="xs"
                        aria-label={`${CREW_ROLE_DEFAULT_NAMES[roleId]} tag`}
                        placeholder={crewRoleShortTag({ roleNames: settings.roleNames, roleShortTags: {} }, roleId)}
                        maxLength={4}
                        value={settings.roleShortTags?.[roleId] ?? ''}
                        onChange={(e) => setRoleText('roleShortTags', roleId, e.currentTarget.value)}
                      />
                    </Table.Td>
                    <Table.Td>
                      <Group gap="xs" wrap="nowrap" align="center">
                        {effect.key && (
                          <NumberInput
                            size="xs"
                            w={90}
                            aria-label={effect.label}
                            min={0}
                            max={effect.max}
                            allowDecimal={false}
                            value={settings[effect.key]}
                            onChange={(v) => typeof v === 'number' && onChange({ [effect.key!]: v })}
                          />
                        )}
                        <Text size="xs" c="dimmed">
                          {effect.label ? `${effect.label}. ` : ''}
                          {effect.description}
                        </Text>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                );
              })}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>

        <Stack gap="xs">
          <Switch
            label="End-of-voyage role bonus"
            description="Role holders who voted in the final event get a flat bonus, banked with their winnings. Not paid when a voyage is stopped."
            checked={settings.endOfVoyageBonusEnabled}
            onChange={(e) => onChange({ endOfVoyageBonusEnabled: e.currentTarget.checked })}
          />
          {settings.endOfVoyageBonusEnabled && (
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Select
                label="Bonus point type"
                placeholder="Choose a point type"
                data={pointTypes.map((p) => ({ value: p.id, label: p.name }))}
                value={settings.endOfVoyageBonusPointTypeId === EMPTY_GUID ? null : settings.endOfVoyageBonusPointTypeId}
                onChange={(v) => onChange({ endOfVoyageBonusPointTypeId: v ?? EMPTY_GUID })}
              />
              <NumberInput
                label="Bonus amount"
                min={0}
                max={10000}
                allowDecimal={false}
                value={settings.endOfVoyageBonusAmount}
                onChange={(v) => typeof v === 'number' && onChange({ endOfVoyageBonusAmount: v })}
              />
            </SimpleGrid>
          )}
        </Stack>
      </Stack>
    </Paper>
  );
}
