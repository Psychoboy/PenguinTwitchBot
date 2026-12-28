import { useState } from 'react';
import {
  ActionIcon,
  Badge,
  Divider,
  Group,
  MultiSelect,
  NumberInput,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { Plus, X } from 'lucide-react';
import {
  RANK_OPTIONS,
  type BaseCommandAdminFields,
  type CommandPointTypeDto,
} from '../../../api/commandsAdminApi';

export const DEFAULT_BASE_COMMAND_FIELDS: BaseCommandAdminFields = {
  category: '',
  description: '',
  minimumRank: 'Viewer',
  specificRanks: [],
  specificUserOnly: null,
  specificUsersOnly: [],
  cost: 0,
  pointTypeId: null,
  userCooldown: 0,
  userCooldownMax: 0,
  globalCooldown: 0,
  globalCooldownMax: 0,
  disabled: false,
  sayCooldown: true,
  sayRankRequirement: false,
  excludeFromUi: false,
  sourceOnly: true,
};

interface BaseCommandFieldsProps {
  value: BaseCommandAdminFields;
  onChange: (patch: Partial<BaseCommandAdminFields>) => void;
  pointTypes?: CommandPointTypeDto[];
  showEconomy?: boolean;
  requirePointTypeWhenCostPositive?: boolean;
}

export function BaseCommandFields({
  value,
  onChange,
  pointTypes = [],
  showEconomy = true,
  requirePointTypeWhenCostPositive = false,
}: BaseCommandFieldsProps) {
  const [newAllowedUser, setNewAllowedUser] = useState('');

  const addAllowedUser = () => {
    const trimmed = newAllowedUser.trim();
    if (!trimmed) return;
    const exists = value.specificUsersOnly.some((u) => u.toLowerCase() === trimmed.toLowerCase());
    if (!exists) {
      onChange({ specificUsersOnly: [...value.specificUsersOnly, trimmed] });
    }
    setNewAllowedUser('');
  };

  const removeAllowedUser = (user: string) => {
    onChange({ specificUsersOnly: value.specificUsersOnly.filter((u) => u !== user) });
  };

  const missingPointType = requirePointTypeWhenCostPositive && value.cost > 0 && !value.pointTypeId;

  return (
    <Stack gap="md">
      {/* Cooldowns */}
      <Stack gap="xs">
        <Text fw={700} size="sm" c="var(--ptb-primary)">
          Cooldowns
        </Text>
        <Divider />
        <SimpleGrid cols={{ base: 2, sm: 4 }} spacing="sm">
          <NumberInput
            label="User Min (sec)"
            inputWrapperOrder={['label', 'input', 'description', 'error']}
            value={value.userCooldown}
            onChange={(v) => onChange({ userCooldown: typeof v === 'number' ? Math.max(0, v) : 0 })}
            min={0}
            allowDecimal={false}
          />
          <NumberInput
            label="User Max (sec)"
            description="0 = use min only"
            inputWrapperOrder={['label', 'input', 'description', 'error']}
            value={value.userCooldownMax}
            onChange={(v) => onChange({ userCooldownMax: typeof v === 'number' ? Math.max(0, v) : 0 })}
            min={0}
            allowDecimal={false}
          />
          <NumberInput
            label="Global Min (sec)"
            inputWrapperOrder={['label', 'input', 'description', 'error']}
            value={value.globalCooldown}
            onChange={(v) => onChange({ globalCooldown: typeof v === 'number' ? Math.max(0, v) : 0 })}
            min={0}
            allowDecimal={false}
          />
          <NumberInput
            label="Global Max (sec)"
            description="0 = use min only"
            inputWrapperOrder={['label', 'input', 'description', 'error']}
            value={value.globalCooldownMax}
            onChange={(v) => onChange({ globalCooldownMax: typeof v === 'number' ? Math.max(0, v) : 0 })}
            min={0}
            allowDecimal={false}
          />
        </SimpleGrid>
      </Stack>

      {/* Economy & Cost */}
      {showEconomy && (
        <Stack gap="xs">
          <Text fw={700} size="sm" c="var(--ptb-primary)">
            Economy &amp; Cost
          </Text>
          <Divider />
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <NumberInput
              label="Point Cost"
              value={value.cost}
              onChange={(v) => onChange({ cost: typeof v === 'number' ? Math.max(0, v) : 0 })}
              min={0}
              allowDecimal={false}
            />
            <Select
              label="Point Type"
              clearable
              placeholder="None"
              data={pointTypes.map((p) => ({ value: p.id, label: p.name }))}
              value={value.pointTypeId ?? null}
              onChange={(v) => onChange({ pointTypeId: v })}
              error={missingPointType ? 'Point type is required when cost is greater than 0.' : undefined}
            />
          </SimpleGrid>
        </Stack>
      )}

      {/* Permissions & Restrictions */}
      <Stack gap="xs">
        <Text fw={700} size="sm" c="var(--ptb-primary)">
          Permissions &amp; Restrictions
        </Text>
        <Divider />
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <Select
            label="Minimum Rank"
            data={[...RANK_OPTIONS]}
            value={value.minimumRank}
            onChange={(v) => onChange({ minimumRank: v ?? 'Viewer' })}
            allowDeselect={false}
          />
          <MultiSelect
            label="Specific Ranks Allowed"
            placeholder="Any rank meeting minimum"
            data={[...RANK_OPTIONS]}
            value={value.specificRanks}
            onChange={(v) => onChange({ specificRanks: v })}
            clearable
          />
        </SimpleGrid>
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <TextInput
            label="Specific Single User (Optional)"
            placeholder="Leave empty to allow all users"
            value={value.specificUserOnly ?? ''}
            onChange={(e) => onChange({ specificUserOnly: e.currentTarget.value || null })}
          />
          <TextInput
            label="Add Allowed User"
            placeholder="Enter username and click +"
            value={newAllowedUser}
            onChange={(e) => setNewAllowedUser(e.currentTarget.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                e.preventDefault();
                addAllowedUser();
              }
            }}
            rightSection={
              <ActionIcon
                variant="subtle"
                color="ptbInfo"
                aria-label="Add allowed user"
                onClick={addAllowedUser}
                disabled={!newAllowedUser.trim()}
              >
                <Plus size={16} />
              </ActionIcon>
            }
          />
        </SimpleGrid>
        {value.specificUsersOnly.length > 0 && (
          <Group gap="xs" wrap="wrap">
            {value.specificUsersOnly.map((u) => (
              <Badge
                key={u}
                variant="light"
                rightSection={
                  <ActionIcon
                    size="xs"
                    variant="transparent"
                    aria-label={`Remove ${u}`}
                    onClick={() => removeAllowedUser(u)}
                  >
                    <X size={12} />
                  </ActionIcon>
                }
              >
                {u}
              </Badge>
            ))}
          </Group>
        )}
      </Stack>

      {/* Settings */}
      <Stack gap="xs">
        <Text fw={700} size="sm" c="var(--ptb-primary)">
          Settings
        </Text>
        <Divider />
        <Group gap="lg" wrap="wrap">
          <Switch
            label="Disabled"
            color="ptbError"
            checked={value.disabled}
            onChange={(e) => onChange({ disabled: e.currentTarget.checked })}
          />
          <Switch
            label="Say Cooldown"
            color="ptbInfo"
            checked={value.sayCooldown}
            onChange={(e) => onChange({ sayCooldown: e.currentTarget.checked })}
          />
          <Switch
            label="Say Rank Requirement"
            color="ptbInfo"
            checked={value.sayRankRequirement}
            onChange={(e) => onChange({ sayRankRequirement: e.currentTarget.checked })}
          />
        </Group>
        <Group gap="lg" wrap="wrap">
          <Switch
            label="Exclude from UI"
            color="ptbWarning"
            checked={value.excludeFromUi}
            onChange={(e) => onChange({ excludeFromUi: e.currentTarget.checked })}
          />
          <Tooltip
            label="When streaming with other streamers (Stream Together / Shared Chat), only respond to commands from your own chat and ignore other streamers' chats."
            multiline
            w={280}
          >
            <div>
              <Switch
                label="Source Only (Own Channel / Stream Together)"
                color="ptbWarning"
                checked={value.sourceOnly}
                onChange={(e) => onChange({ sourceOnly: e.currentTarget.checked })}
              />
            </div>
          </Tooltip>
        </Group>
      </Stack>
    </Stack>
  );
}
