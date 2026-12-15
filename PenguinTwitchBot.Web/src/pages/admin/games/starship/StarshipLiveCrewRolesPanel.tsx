import { Badge, Button, Checkbox, Group, Select, Stack, Table, Text } from '@mantine/core';
import { useState } from 'react';
import {
  CREW_ROLE_IDS,
  crewRoleName,
  crewRoleRequiresShipSystems,
  type CrewRoleId,
  type StarshipExpeditionSnapshotDto,
} from '../../../../api/starshipApi';

interface StarshipLiveCrewRolesPanelProps {
  snapshot: StarshipExpeditionSnapshotDto;
  busy: boolean;
  onAssign: (roleId: CrewRoleId, userId: string) => void;
  onClear: (roleId: CrewRoleId, keepVacant: boolean) => void;
}

export function StarshipLiveCrewRolesPanel({ snapshot, busy, onAssign, onClear }: StarshipLiveCrewRolesPanelProps) {
  const [keepEmpty, setKeepEmpty] = useState<Partial<Record<CrewRoleId, boolean>>>({});
  const roles = snapshot.crewRoles;
  if (!roles) return null;

  const rules = roles.rules;
  const shipSystemsOn = snapshot.shipSystems?.integrationEnabled === true;
  const available = CREW_ROLE_IDS.filter(
    (roleId) => !(rules.disabledRoles ?? []).includes(roleId) && (!crewRoleRequiresShipSystems(roleId) || shipSystemsOn),
  );
  const nameOf = (userId: string) =>
    snapshot.crew.find((member) => member.userId.toLowerCase() === userId.toLowerCase())?.displayName ?? userId;
  const crewOptions = [...snapshot.crew]
    .sort((a, b) => a.displayName.localeCompare(b.displayName))
    .map((member) => ({ value: member.userId, label: member.displayName }));

  return (
    <Stack gap={4}>
      <Text size="xs" fw={700}>
        Crew Roles
      </Text>
      <Table verticalSpacing={4} fz="xs">
        <Table.Tbody>
          {available.map((roleId) => {
            const holder = roles.assignments.find(
              (item) => item.roleId === roleId && (item.endedAtSequence === null || item.endedAtSequence === undefined),
            );
            const heldEmpty = (roles.heldVacantRoles ?? []).includes(roleId);
            const keepVacant = keepEmpty[roleId] ?? false;
            return (
              <Table.Tr key={roleId}>
                <Table.Td fw={600}>{crewRoleName(rules, roleId)}</Table.Td>
                <Table.Td>
                  <Group gap={6} wrap="nowrap">
                    {holder ? (
                      <Text size="xs">{nameOf(holder.userId)}</Text>
                    ) : (
                      <Text size="xs" c="dimmed">
                        {heldEmpty ? 'Kept empty' : 'Vacant'}
                      </Text>
                    )}
                    {holder?.manuallyAssigned && (
                      <Badge size="xs" variant="light" color="ptbInfo">
                        Pinned
                      </Badge>
                    )}
                    {holder && holder.consecutiveMissedEvents > 0 && (
                      <Badge size="xs" variant="light" color="ptbWarning">
                        Missed {holder.consecutiveMissedEvents}
                      </Badge>
                    )}
                  </Group>
                </Table.Td>
                <Table.Td w={200}>
                  <Select
                    size="xs"
                    searchable
                    placeholder="Assign crew member"
                    aria-label={`Assign ${crewRoleName(rules, roleId)}`}
                    data={crewOptions}
                    value={null}
                    disabled={busy || crewOptions.length === 0}
                    onChange={(userId) => userId && onAssign(roleId, userId)}
                  />
                </Table.Td>
                <Table.Td w={190}>
                  <Group gap={6} wrap="nowrap">
                    <Checkbox
                      size="xs"
                      label="Keep empty"
                      checked={keepVacant}
                      onChange={(e) => {
                        const checked = e.currentTarget.checked;
                        setKeepEmpty((prev) => ({ ...prev, [roleId]: checked }));
                      }}
                    />
                    <Button
                      size="compact-xs"
                      variant="outline"
                      color="ptbError"
                      disabled={busy || (!holder && heldEmpty === keepVacant)}
                      onClick={() => onClear(roleId, keepVacant)}
                    >
                      {!holder && heldEmpty && !keepVacant ? 'Allow refill' : 'Clear'}
                    </Button>
                  </Group>
                </Table.Td>
              </Table.Tr>
            );
          })}
        </Table.Tbody>
      </Table>
    </Stack>
  );
}
