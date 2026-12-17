import { Divider, NumberInput, Paper, Select, SimpleGrid, Stack, Switch, Text } from '@mantine/core';
import { RANK_ENUM_OPTIONS, type DropGameCommonSessionHeader } from '../../../../api/dropGamesApi';

interface DropGameSessionDisplayPanelProps<T extends DropGameCommonSessionHeader> {
  gameName: string;
  commandPrefix: string;
  entryNoun: string;
  countLabel: string;
  countFieldKey: 'showDropCount' | 'showTokenCount';
  settings: T;
  onChange: (patch: Partial<T>) => void;
  showPlinkoExtras?: boolean;
  roundOnly?: boolean;
  maxHeaderYOffset?: number;
}

const HEADER_POSITIONS = [
  { value: 'TopCenter', label: 'Top Center (Centered across top)' },
  { value: 'TopLeft', label: 'Top Left (Corner)' },
  { value: 'TopRight', label: 'Top Right (Corner)' },
];

export function DropGameSessionDisplayPanel<T extends DropGameCommonSessionHeader>({
  gameName,
  commandPrefix,
  entryNoun,
  countLabel,
  countFieldKey,
  settings,
  onChange,
  showPlinkoExtras = false,
  roundOnly = false,
  maxHeaderYOffset = 200,
}: DropGameSessionDisplayPanelProps<T>) {
  const rec = settings as unknown as Record<string, unknown>;
  const countChecked = Boolean(rec[countFieldKey]);
  const autoAvoidOverlap = Boolean(rec.autoAvoidOverlap);
  const nameFontSize = typeof rec.nameFontSize === 'number' ? rec.nameFontSize : 18;

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <div>
            <Text fw={700} size="sm">Timed Session / Round Mode</Text>
            <Text size="xs" c="dimmed">
              Run timed {gameName} rounds (e.g., 100 seconds). Controls when viewers can participate and how rounds start and stop.
            </Text>
          </div>

          {!roundOnly && (
            <Switch
              label={`Enable Timed Session Mode (When off, ${entryNoun.toLowerCase()} run anytime in free-play mode)`}
              checked={settings.sessionModeEnabled}
              onChange={(e) => onChange({ sessionModeEnabled: e.currentTarget.checked } as Partial<T>)}
            />
          )}

          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <Select
              label="Control Command Minimum Rank"
              description={`Minimum rank required to run ${commandPrefix} start and ${commandPrefix} stop in chat.`}
              data={RANK_ENUM_OPTIONS}
              value={String(settings.controlCommandMinimumRank)}
              onChange={(v) =>
                v !== null &&
                onChange({ controlCommandMinimumRank: Number.parseInt(v, 10) } as Partial<T>)
              }
            />
          </SimpleGrid>

          {(roundOnly || settings.sessionModeEnabled) && (
            <>
              <Stack gap={4}>
                <Switch
                  label={`Auto-start Round on Command (Starts round automatically when someone types ${commandPrefix})`}
                  checked={settings.autoStartOnCommand}
                  onChange={(e) => onChange({ autoStartOnCommand: e.currentTarget.checked } as Partial<T>)}
                />
                <Text size="xs" c="dimmed">
                  When off, rounds can only be started or stopped via SubActions, mod commands ({commandPrefix} start [seconds]), or the Start Round button.
                </Text>
              </Stack>

              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                <NumberInput
                  label="Default Round Duration (Seconds)"
                  description="e.g. 100 seconds"
                  min={10}
                  max={600}
                  step={5}
                  allowDecimal={false}
                  value={settings.defaultSessionDurationSeconds}
                  onChange={(v) =>
                    typeof v === 'number' &&
                    onChange({ defaultSessionDurationSeconds: v } as Partial<T>)
                  }
                />
                {!roundOnly && (
                <NumberInput
                  label={`Max ${entryNoun} Per User Per Round`}
                  description="0 = Unlimited during the round"
                  min={0}
                  max={50}
                  allowDecimal={false}
                  value={settings.maxDropsPerUserPerSession}
                  onChange={(v) =>
                    typeof v === 'number' &&
                    onChange({ maxDropsPerUserPerSession: v } as Partial<T>)
                  }
                />
                )}
              </SimpleGrid>
            </>
          )}
        </Stack>
      </Paper>

      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <div>
            <Text fw={700} size="sm">Overlay Header &amp; Display Settings</Text>
            <Text size="xs" c="dimmed">
              Configure the appearance, position, and visibility of the round timer, counters, and free-play pills.
            </Text>
          </div>

          <Switch
            label="Show Overlay Header Banner"
            checked={settings.showHeaderBanner}
            onChange={(e) => onChange({ showHeaderBanner: e.currentTarget.checked } as Partial<T>)}
          />

          {showPlinkoExtras && (
            <Switch
              label="Auto-Avoid Overlap with Other Games (Stacks headers vertically when games run at the same time)"
              checked={autoAvoidOverlap}
              onChange={(e) =>
                onChange({ autoAvoidOverlap: e.currentTarget.checked } as unknown as Partial<T>)
              }
            />
          )}

          {(settings.showHeaderBanner || showPlinkoExtras) && (
            <>
              <SimpleGrid cols={{ base: 1, sm: showPlinkoExtras ? 3 : 2 }} spacing="sm">
                <Select
                  label="Header Banner Position"
                  data={HEADER_POSITIONS}
                  value={settings.headerPosition}
                  onChange={(v) => v && onChange({ headerPosition: v } as Partial<T>)}
                />
                <NumberInput
                  label="Header Y Offset (px)"
                  description="Default: 18 px"
                  min={0}
                  max={maxHeaderYOffset}
                  step={2}
                  allowDecimal={false}
                  value={settings.headerCustomYOffset}
                  onChange={(v) =>
                    typeof v === 'number' && onChange({ headerCustomYOffset: v } as Partial<T>)
                  }
                />
                {showPlinkoExtras && (
                  <NumberInput
                    label="Name Font Size (px)"
                    description="Default: 18 px (12 - 36 px)"
                    min={12}
                    max={36}
                    allowDecimal={false}
                    value={nameFontSize}
                    onChange={(v) =>
                      typeof v === 'number' &&
                      onChange({ nameFontSize: v } as unknown as Partial<T>)
                    }
                  />
                )}
              </SimpleGrid>

              <Divider label="Component Visibility" labelPosition="left" />
              <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                <Switch
                  label="Show Round Countdown Timer"
                  checked={settings.showTimer}
                  onChange={(e) => onChange({ showTimer: e.currentTarget.checked } as Partial<T>)}
                />
                <Switch
                  label={countLabel}
                  checked={countChecked}
                  onChange={(e) =>
                    onChange({ [countFieldKey]: e.currentTarget.checked } as unknown as Partial<T>)
                  }
                />
                {!roundOnly && (
                  <Switch
                    label="Show Free-Play Pill"
                    checked={settings.showFreePlayCounter}
                    onChange={(e) =>
                      onChange({ showFreePlayCounter: e.currentTarget.checked } as Partial<T>)
                    }
                  />
                )}
              </SimpleGrid>
            </>
          )}
        </Stack>
      </Paper>
    </Stack>
  );
}
