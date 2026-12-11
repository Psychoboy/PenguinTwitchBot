import {
  Alert,
  Anchor,
  Autocomplete,
  Group,
  MultiSelect,
  NumberInput,
  Select,
  Skeleton,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import {
  fetchRecipeChannelPointRewards,
  fetchSubActionSchema,
  type ActionRecipeDto,
  type RecipeWizardContextDto,
} from '../../../../../api/actionsAdminApi';
import { MediaUrlPicker } from '../../../../../components/MediaUrlPicker';
import { QueryErrorAlert } from '../../../../../components/QueryErrorAlert';
import { AlertSubActionEditor } from '../AlertSubActionEditor';
import {
  isCreatingReward,
  isTwitchAlertEnabled,
  parseCommandList,
  POINTS_OPERATIONS,
  type RecipeDraft,
} from './recipeWizardModel';

interface FieldsProps {
  recipe: ActionRecipeDto;
  draft: RecipeDraft;
  context: RecipeWizardContextDto;
  onChange: (patch: Partial<RecipeDraft>) => void;
}

const toNumber = (v: string | number, fallback: number) => (typeof v === 'number' ? v : fallback);

export function RecipeSpecificFields({ recipe, draft, context, onChange }: FieldsProps) {
  const p = draft.params;
  const setParam = (key: string, value: string) => onChange({ params: { ...draft.params, [key]: value } });
  const setParams = (patch: Record<string, string>) => onChange({ params: { ...draft.params, ...patch } });
  const numberParam = (key: string, fallback: number) => {
    const n = Number(p[key]);
    return Number.isFinite(n) && (p[key] ?? '') !== '' ? n : fallback;
  };
  const optionalCommand = (helperText: string) => (
    <TextInput
      label="Chat command (optional)"
      description={helperText}
      leftSection="!"
      value={p.CommandName ?? ''}
      onChange={(e) => setParam('CommandName', e.currentTarget.value)}
    />
  );
  const alertEditor = <AlertSubActionEditor values={draft.alert} onChange={(patch) => onChange({ alert: { ...draft.alert, ...patch } })} />;
  const fishingCategories = context.fishingCategories;

  if (recipe.id === 'alert') {
    return (
      <Stack gap="sm">
        {optionalCommand('Enter a command without !, or leave blank to use another trigger.')}
        {alertEditor}
      </Stack>
    );
  }

  if (recipe.id === 'sound-command') {
    return (
      <MediaUrlPicker label="Audio file" required kind="audio" showPreview={false} value={p.File ?? ''} onChange={(v) => setParam('File', v)} />
    );
  }

  if (recipe.id === 'obs-source-visibility') {
    return (
      <Stack gap="sm">
        {optionalCommand('Enter a command without !, or leave blank to use another trigger.')}
        <ObsSourceFields draft={draft} onParams={setParams} />
        <NumberInput
          label="Visible for (seconds)"
          min={1}
          max={3600}
          allowDecimal={false}
          required
          value={numberParam('DurationSeconds', 10)}
          onChange={(v) => setParam('DurationSeconds', String(toNumber(v, 10)))}
        />
      </Stack>
    );
  }

  if (recipe.kind === 'ChannelPoint' || recipe.kind === 'TwitchResponse') {
    const fireworks = numberParam('FireworksCount', 0);
    return (
      <Stack gap="sm">
        {recipe.kind === 'ChannelPoint' && <ChannelPointRewardFields draft={draft} onParams={setParams} />}
        <Textarea
          label="Chat message"
          required
          autosize
          minRows={3}
          description={recipe.kind === 'ChannelPoint'
            ? 'Use redemption variables such as %user%, %RewardName%, and %UserInput%.'
            : 'Use event variables such as %user%, %amount%, or %numberofviewers%.'}
          value={p.MessageText ?? ''}
          onChange={(e) => setParam('MessageText', e.currentTarget.value)}
        />
        <Switch
          label="Add an overlay alert"
          checked={isTwitchAlertEnabled(draft)}
          onChange={(e) => setParam('AlertEnabled', String(e.currentTarget.checked))}
        />
        {isTwitchAlertEnabled(draft) && alertEditor}
        <MediaUrlPicker
          label="Additional sound"
          helperText="Optional sound to play with the response."
          kind="audio"
          showPreview={false}
          value={p.SoundFile ?? ''}
          onChange={(v) => setParam('SoundFile', v)}
        />
        <NumberInput
          label="Fireworks bursts"
          description="Set to 0 for none. A Fireworks overlay widget is required."
          min={0}
          max={100}
          allowDecimal={false}
          value={fireworks}
          onChange={(v) => setParam('FireworksCount', String(toNumber(v, 0)))}
        />
        {fireworks > 0 && !context.fireworksWidgetPresent && <FireworksWidgetWarning />}
      </Stack>
    );
  }

  if (recipe.id === 'points-reward-command') {
    const addActive = (p.Operation ?? '').toLowerCase() === 'addactive';
    return (
      <Stack gap="sm">
        {optionalCommand('Leave blank to add an event trigger instead.')}
        <Select
          label="Point type"
          required
          data={context.pointTypes.map((t) => t.name)}
          value={p.PointTypeName || null}
          onChange={(v) => setParam('PointTypeName', v ?? '')}
        />
        <Select label="Operation" data={[...POINTS_OPERATIONS]} value={p.Operation || null} onChange={(v) => v && setParam('Operation', v)} />
        <TextInput
          label="Amount or formula"
          required
          description="Examples: 10, %Score%, $math(%Score% * 2)$"
          value={p.Amount ?? ''}
          onChange={(e) => setParam('Amount', e.currentTarget.value)}
        />
        {!addActive && (
          <TextInput label="Target user" description="Defaults to %user%." value={p.TargetUser ?? ''} onChange={(e) => setParam('TargetUser', e.currentTarget.value)} />
        )}
        <Textarea label="Chat message (optional)" autosize minRows={3} value={p.MessageText ?? ''} onChange={(e) => setParam('MessageText', e.currentTarget.value)} />
        {context.pointTypes.length === 0 && (
          <Alert color="ptbWarning" variant="light">
            No point types exist yet. Create one in <Anchor component={Link} to="/settings/points">Point Settings</Anchor> first.
          </Alert>
        )}
      </Stack>
    );
  }

  if (recipe.id === 'keyword-reaction') {
    return (
      <Stack gap="sm">
        <Textarea label="Chat message" required autosize minRows={3} description="Use variables such as %user%." value={p.MessageText ?? ''} onChange={(e) => setParam('MessageText', e.currentTarget.value)} />
        <MediaUrlPicker label="Sound file (optional)" kind="audio" showPreview={false} value={p.SoundFile ?? ''} onChange={(v) => setParam('SoundFile', v)} />
      </Stack>
    );
  }

  if (recipe.id === 'command-alias') {
    const enabled = context.commands.filter((c) => c.enabled);
    return (
      <Stack gap="sm">
        <Select
          label="Command to run"
          required
          searchable
          data={enabled.map((c) => ({ value: c.name, label: `!${c.name}` }))}
          value={p.TargetCommand || null}
          onChange={(v) => setParam('TargetCommand', v ?? '')}
        />
        {enabled.length === 0 && <Alert color="ptbWarning" variant="light">No enabled custom commands are available to alias.</Alert>}
        <TextInput
          label="Arguments to pass"
          description="Defaults to %message% so arguments after the alias are forwarded."
          value={p.Arguments ?? ''}
          onChange={(e) => setParam('Arguments', e.currentTarget.value)}
        />
      </Stack>
    );
  }

  if (recipe.id === 'command-group-toggle') {
    return (
      <Stack gap="sm">
        <MultiSelect
          label="Commands"
          required
          searchable
          data={context.commands.map((c) => ({ value: c.name, label: `!${c.name}` }))}
          value={parseCommandList(p.CommandNamesJson)}
          onChange={(v) => setParam('CommandNamesJson', JSON.stringify(v))}
        />
        <Select
          label="Change"
          data={[
            { value: 'Disable', label: 'Disable selected commands' },
            { value: 'Enable', label: 'Enable selected commands' },
          ]}
          value={p.Operation || null}
          onChange={(v) => v && setParam('Operation', v)}
        />
      </Stack>
    );
  }

  if (recipe.id === 'counter-command') {
    return (
      <Stack gap="sm">
        <Select label="Counter" required searchable data={context.counterNames} value={p.CounterName || null} onChange={(v) => setParam('CounterName', v ?? '')} />
        <NumberInput label="Increment amount" required min={1} allowDecimal={false} value={numberParam('Step', 1)} onChange={(v) => setParam('Step', String(toNumber(v, 1)))} />
        <Textarea
          label="Display message"
          autosize
          minRows={3}
          description="Available variables: %counter_display_name%, %counter_value%, %counter_old_value%."
          value={p.ResponseMessage ?? ''}
          onChange={(e) => setParam('ResponseMessage', e.currentTarget.value)}
        />
        {context.counterNames.length === 0 && (
          <Alert color="ptbWarning" variant="light">
            Create a counter in <Anchor component={Link} to="/actions/counters">Counters</Anchor> before adding its command.
          </Alert>
        )}
      </Stack>
    );
  }

  if (recipe.id === 'timed-announcements') {
    return (
      <Stack gap="sm">
        <TextInput label="Timer name" required value={p.TimerName ?? ''} onChange={(e) => setParam('TimerName', e.currentTarget.value)} />
        <Group grow>
          <NumberInput label="Interval (seconds)" min={30} max={86400} allowDecimal={false} value={numberParam('IntervalSeconds', 300)} onChange={(v) => setParam('IntervalSeconds', String(toNumber(v, 300)))} />
          <NumberInput label="Minimum chat messages" min={0} max={10000} allowDecimal={false} value={numberParam('MinimumMessages', 15)} onChange={(v) => setParam('MinimumMessages', String(toNumber(v, 15)))} />
        </Group>
        {[1, 2, 3, 4, 5].map((i) => (
          <Textarea
            key={i}
            label={`Announcement ${i}`}
            required={i === 1}
            autosize
            minRows={2}
            value={p[`Message${i}`] ?? ''}
            onChange={(e) => setParam(`Message${i}`, e.currentTarget.value)}
          />
        ))}
      </Stack>
    );
  }

  if (recipe.id === 'timed-raffle') {
    const randomAward = (p.UseRandomTotalAward ?? '').toLowerCase() === 'true';
    return (
      <Stack gap="sm">
        <Group grow>
          <TextInput label="Raffle name" required value={p.RaffleName ?? ''} onChange={(e) => setParam('RaffleName', e.currentTarget.value)} />
          <TextInput label="Raffle key" required value={p.RaffleKey ?? ''} onChange={(e) => setParam('RaffleKey', e.currentTarget.value)} />
        </Group>
        <Group grow>
          <TextInput label="Join command" required value={p.JoinCommandName ?? ''} onChange={(e) => setParam('JoinCommandName', e.currentTarget.value)} />
          <TextInput label="Start command" required value={p.StartCommandName ?? ''} onChange={(e) => setParam('StartCommandName', e.currentTarget.value)} />
          <TextInput label="End command" required value={p.EndCommandName ?? ''} onChange={(e) => setParam('EndCommandName', e.currentTarget.value)} />
        </Group>
        <Select
          label="Award point type"
          data={[{ value: '', label: 'Default point type' }, ...context.pointTypes.map((t) => ({ value: t.id, label: t.name }))]}
          value={p.PointTypeId ?? ''}
          onChange={(v) => setParam('PointTypeId', v ?? '')}
        />
        {context.pointTypes.length === 0 && <Alert color="ptbInfo" variant="light">No point types found. The raffle will use the default point type.</Alert>}
        <Group grow>
          <NumberInput label="Duration (seconds)" min={60} max={86400} allowDecimal={false} value={numberParam('DurationSeconds', 600)} onChange={(v) => setParam('DurationSeconds', String(toNumber(v, 600)))} />
          <NumberInput label="Announcement cadence (seconds)" min={30} max={3600} allowDecimal={false} value={numberParam('AnnouncementIntervalSeconds', 120)} onChange={(v) => setParam('AnnouncementIntervalSeconds', String(toNumber(v, 120)))} />
        </Group>
        <Group grow align="flex-end">
          <NumberInput label="Winner count" min={1} max={100} allowDecimal={false} value={numberParam('WinnerCount', 1)} onChange={(v) => setParam('WinnerCount', String(toNumber(v, 1)))} />
          <Switch label="Randomize total award" checked={randomAward} onChange={(e) => setParam('UseRandomTotalAward', String(e.currentTarget.checked))} />
        </Group>
        {randomAward ? (
          <>
            <Group grow>
              <NumberInput label="Inclusive award minimum" min={0} max={1000000} allowDecimal={false} value={numberParam('RandomTotalAwardMinimum', 1)} onChange={(v) => setParam('RandomTotalAwardMinimum', String(toNumber(v, 1)))} />
              <NumberInput label="Inclusive award maximum" min={1} max={1000000} allowDecimal={false} value={numberParam('RandomTotalAwardMaximum', 100)} onChange={(v) => setParam('RandomTotalAwardMaximum', String(toNumber(v, 100)))} />
            </Group>
            <Text size="xs" c="dimmed">One total award is rolled when the raffle starts and split among winners.</Text>
          </>
        ) : (
          <NumberInput label="Total award" min={0} allowDecimal={false} value={numberParam('TotalAward', 0)} onChange={(v) => setParam('TotalAward', String(toNumber(v, 0)))} />
        )}
        {[1, 2, 3].map((i) => (
          <Textarea
            key={i}
            label={`Periodic announcement ${i}`}
            required={i === 1}
            autosize
            minRows={2}
            value={p[`Announcement${i}`] ?? ''}
            onChange={(e) => setParam(`Announcement${i}`, e.currentTarget.value)}
          />
        ))}
        <Alert color="ptbInfo" variant="light">
          The host start action uses the Raffles queue until the raffle closes. Viewer joins stay on Default so entries remain responsive.
        </Alert>
        <Switch
          label="Include raffle chat messages"
          checked={(p.IncludeStarterMessages ?? '').toLowerCase() === 'true'}
          onChange={(e) => setParam('IncludeStarterMessages', String(e.currentTarget.checked))}
        />
      </Stack>
    );
  }

  if (recipe.id === 'fishing-quick-tournament') {
    return (
      <Stack gap="sm">
        <Select
          label="Fish Category / Pool"
          description="Choose Random, All Fish, or one of your configured fish categories."
          data={[
            { value: 'Random', label: 'Random (All Fish or Random Category)' },
            { value: 'AllFish', label: 'All Fish' },
            ...fishingCategories.map((c) => ({ value: c, label: c })),
          ]}
          value={p.Theme || null}
          onChange={(v) => v && setParam('Theme', v)}
        />
        <Select
          label="Scoring Mode"
          description="How tournament winners are scored."
          data={[
            { value: 'Random', label: 'Random Scoring Mode' },
            { value: 'Largest', label: 'Largest Weight' },
            { value: 'Smallest', label: 'Smallest Weight' },
            { value: 'MostValuable', label: 'Most Valuable (Gold)' },
            { value: 'MostCatches', label: 'Most Catches' },
            { value: 'TotalWeight', label: 'Total Weight' },
            { value: 'Average', label: 'Best Average' },
          ]}
          value={p.ScoreCategory || null}
          onChange={(v) => v && setParam('ScoreCategory', v)}
        />
        <TextInput label="Duration (minutes)" required description="Short downtime blitz duration (e.g. 5, 10, 15)." value={p.DurationMinutes ?? ''} onChange={(e) => setParam('DurationMinutes', e.currentTarget.value)} />
        {optionalCommand('Enter a command without ! (e.g. blitz), or leave blank for a channel point redeem.')}
      </Stack>
    );
  }

  if (recipe.id === 'fishing-frenzy') {
    return (
      <Stack gap="sm">
        <TextInput label="Event name" required description="Banner title shown on overlay & chat." value={p.FrenzyName ?? ''} onChange={(e) => setParam('FrenzyName', e.currentTarget.value)} />
        <Select
          label="Target Category"
          description="Choose None (All Fish) or a specific fish category for a Category Hotspot."
          data={[{ value: '', label: 'None (All Fish)' }, ...fishingCategories.map((c) => ({ value: c, label: c }))]}
          value={p.TargetCategory ?? ''}
          onChange={(v) => setParam('TargetCategory', v ?? '')}
        />
        <Group grow>
          <TextInput label="Duration (minutes)" required description="Length of the Frenzy event (1-180)." value={p.DurationMinutes ?? ''} onChange={(e) => setParam('DurationMinutes', e.currentTarget.value)} />
          <TextInput label="Rarity multiplier" required description="Multiplier applied to non-Common rarities (e.g. 2.0)." value={p.RarityMultiplier ?? ''} onChange={(e) => setParam('RarityMultiplier', e.currentTarget.value)} />
        </Group>
        {optionalCommand('Optional command without !, or attach a channel point redeem / cheer trigger.')}
      </Stack>
    );
  }

  return (
    <Stack gap="sm">
      {recipe.parameters.map((param) =>
        param.type === 'Multiline' ? (
          <Textarea
            key={param.key}
            label={param.label}
            description={param.helperText || undefined}
            required={param.required}
            autosize
            minRows={3}
            value={p[param.key] ?? ''}
            onChange={(e) => setParam(param.key, e.currentTarget.value)}
          />
        ) : (
          <TextInput
            key={param.key}
            label={param.label}
            description={param.helperText || undefined}
            required={param.required}
            value={p[param.key] ?? ''}
            onChange={(e) => setParam(param.key, e.currentTarget.value)}
          />
        ),
      )}
      {recipe.id === 'fireworks-show' && !context.fireworksWidgetPresent && <FireworksWidgetWarning />}
    </Stack>
  );
}

function FireworksWidgetWarning() {
  return (
    <Alert color="ptbWarning" variant="light">
      No enabled Fireworks widget is configured in an overlay layout. Add one in the{' '}
      <Anchor component={Link} to="/overlay/editor">Overlay Editor</Anchor> or set bursts to 0.
    </Alert>
  );
}

function ChannelPointRewardFields({ draft, onParams }: { draft: RecipeDraft; onParams: (patch: Record<string, string>) => void }) {
  const rewardsQuery = useQuery({ queryKey: ['admin-recipe-channel-point-rewards'], queryFn: ({ signal }) => fetchRecipeChannelPointRewards(signal) });
  const p = draft.params;
  const creating = isCreatingReward(draft);
  const titles = (rewardsQuery.data ?? []).map((r) => r.title);

  if (rewardsQuery.isLoading) return <Skeleton height={60} />;
  if (rewardsQuery.isError) {
    return <QueryErrorAlert title="Failed to load channel point rewards" error={rewardsQuery.error} onRetry={() => void rewardsQuery.refetch()} />;
  }

  return (
    <Stack gap="sm">
      <Select
        label="Reward setup"
        data={[
          { value: 'Existing', label: 'Use existing reward' },
          { value: 'CreateNew', label: 'Create new reward' },
        ]}
        value={creating ? 'CreateNew' : 'Existing'}
        onChange={(v) => onParams({ RewardMode: v ?? 'Existing', ...(v !== 'CreateNew' && !titles.includes(p.RewardTitle ?? '') && titles[0] ? { RewardTitle: titles[0] } : {}) })}
      />
      {creating ? (
        <>
          <TextInput label="New reward title" required maxLength={45} value={p.NewRewardTitle ?? ''} onChange={(e) => onParams({ NewRewardTitle: e.currentTarget.value })} />
          <NumberInput
            label="Cost"
            required
            min={1}
            allowDecimal={false}
            value={Number(p.RewardCost) || 100}
            onChange={(v) => onParams({ RewardCost: String(toNumber(v, 100)) })}
          />
          <TextInput label="Prompt (optional)" maxLength={200} value={p.RewardPrompt ?? ''} onChange={(e) => onParams({ RewardPrompt: e.currentTarget.value })} />
          <Switch
            label="Require viewer input"
            checked={(p.RewardRequiresInput ?? '').toLowerCase() === 'true'}
            onChange={(e) => onParams({ RewardRequiresInput: String(e.currentTarget.checked) })}
          />
          <Switch
            label="Skip Queue"
            checked={(p.RewardSkipQueue ?? '').toLowerCase() === 'true'}
            onChange={(e) => onParams({ RewardSkipQueue: String(e.currentTarget.checked) })}
          />
          <Text size="xs" c="dimmed">
            Skip Queue is a Twitch reward setting; Twitch handles fulfillment when redemptions bypass its request queue.
          </Text>
        </>
      ) : (
        <>
          <Select
            label="Existing channel point reward"
            required
            searchable
            data={titles}
            value={p.RewardTitle || null}
            onChange={(v) => onParams({ RewardTitle: v ?? '' })}
          />
          {titles.length === 0 && (
            <Alert color="ptbWarning" variant="light">
              No manageable rewards found. Choose Create new reward or add one in{' '}
              <Anchor component={Link} to="/settings/channel-points">Channel Points</Anchor>.
            </Alert>
          )}
        </>
      )}
    </Stack>
  );
}

function ObsSourceFields({ draft, onParams }: { draft: RecipeDraft; onParams: (patch: Record<string, string>) => void }) {
  const p = draft.params;
  const values = { OBSConnectionId: p.OBSConnectionId || null, SceneName: p.SceneName ?? '', SourceName: p.SourceName ?? '' };
  const schemaQuery = useQuery({
    queryKey: ['admin-recipe-obs-options', values.OBSConnectionId, values.SceneName],
    queryFn: ({ signal }) => fetchSubActionSchema('ObsSetSourceVisibility', values, signal),
  });
  const options = (property: string) =>
    (schemaQuery.data?.fields.find((f) => f.propertyName === property)?.selectOptions ?? []).map((o) => ({ value: o.value || o.name, label: o.name }));
  const connections = options('OBSConnectionId');
  const scenes = options('SceneName');
  const sources = options('SourceName').map((o) => o.value);

  if (schemaQuery.isError) {
    return <QueryErrorAlert title="Failed to load OBS options" error={schemaQuery.error} onRetry={() => void schemaQuery.refetch()} />;
  }

  return (
    <Stack gap="sm">
      <Select
        label="OBS connection"
        required
        data={connections}
        value={p.OBSConnectionId || null}
        onChange={(v) => onParams({ OBSConnectionId: v ?? '', SceneName: '', SourceName: '' })}
      />
      <Select
        label="Scene"
        required
        searchable
        disabled={!p.OBSConnectionId}
        data={scenes}
        value={p.SceneName || null}
        onChange={(v) => onParams({ SceneName: v ?? '', SourceName: '' })}
      />
      <Autocomplete
        label="Source"
        required
        disabled={!p.SceneName}
        description="Choose a source reported by OBS, or enter its exact name."
        data={sources}
        value={p.SourceName ?? ''}
        onChange={(v) => onParams({ SourceName: v })}
      />
      {!schemaQuery.isLoading && connections.length === 0 && (
        <Alert color="ptbWarning" variant="light">
          No OBS connections are configured. Add and connect one in{' '}
          <Anchor component={Link} to="/obs/connections">OBS Connections</Anchor>, then reopen this recipe.
        </Alert>
      )}
    </Stack>
  );
}
