import type { ActionsWorkspaceBootstrapDto } from '../../../../api/actionsAdminApi';

export interface SummaryLookups {
  actionNames: Map<string, string>;
  timerGroupNames: Map<string, string>;
}

export function buildSummaryLookups(boot: ActionsWorkspaceBootstrapDto | undefined): SummaryLookups {
  return {
    actionNames: new Map((boot?.actions ?? []).map((a) => [a.id, a.name])),
    timerGroupNames: new Map((boot?.timerGroups ?? []).map((t) => [t.id, t.name])),
  };
}

type Values = Record<string, unknown>;

const MAX_TEXT = 60;

function str(v: Values, key: string): string {
  const raw = v[key];
  if (typeof raw === 'string') return raw.trim();
  if (typeof raw === 'number' || typeof raw === 'boolean') return String(raw);
  return '';
}

function num(v: Values, key: string): number | null {
  const raw = v[key];
  if (typeof raw === 'number' && Number.isFinite(raw)) return raw;
  if (typeof raw === 'string' && raw.trim() !== '' && Number.isFinite(Number(raw))) return Number(raw);
  return null;
}

function bool(v: Values, key: string): boolean | null {
  const raw = v[key];
  if (typeof raw === 'boolean') return raw;
  if (raw === 'true' || raw === 'True') return true;
  if (raw === 'false' || raw === 'False') return false;
  return null;
}

function list(v: Values, key: string): string[] {
  const raw = v[key];
  return Array.isArray(raw) ? raw.map((x) => String(x).trim()).filter(Boolean) : [];
}

function quote(text: string): string {
  const single = text.replace(/\s+/g, ' ');
  return `"${single.length > MAX_TEXT ? `${single.slice(0, MAX_TEXT - 3)}...` : single}"`;
}

function range(min: number | null, max: number | null, unit: string): string | null {
  const suffix = unit ? ` ${unit}` : '';
  if (min != null && max != null) return min === max ? `${min}${suffix}` : `${min} to ${max}${suffix}`;
  if (min != null) return `${min}+${suffix}`;
  if (max != null) return `up to ${max}${suffix}`;
  return null;
}

function join(parts: Array<string | null | false | undefined>, sep = ', '): string {
  return parts.filter((p): p is string => Boolean(p)).join(sep);
}

function humanize(name: string): string {
  return name
    .replace(/[._]/g, ' ')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/\s+/g, ' ')
    .trim();
}

function plural(n: number, word: string): string {
  return `${n} ${word}${n === 1 ? '' : 's'}`;
}

function parseConfig(raw: string | null | undefined): Values {
  if (!raw) return {};
  try {
    const parsed: unknown = JSON.parse(raw);
    return parsed && typeof parsed === 'object' && !Array.isArray(parsed) ? (parsed as Values) : {};
  } catch {
    return {};
  }
}

const TIER_LABELS: Record<string, string> = { '1000': 'Tier 1', '2000': 'Tier 2', '3000': 'Tier 3' };

const TWITCH_EVENT_LABELS: Record<string, string> = {
  ChannelFollow: 'Follow',
  ChannelCheer: 'Cheer',
  ChannelRaid: 'Raid',
  ChannelSubscribe: 'Sub',
  ChannelSubscriptionMessage: 'Resub message',
  ChannelSubscriptionGift: 'Gift sub',
  ChannelPointsCustomRewardRedemptionAdd: 'Channel point redemption',
  ChannelAdBreakBegin: 'Ad break',
  ChannelPollBegin: 'Poll started',
  ChannelPollEndingSoon: 'Poll ending soon',
  ChannelPollLeadChanged: 'Poll lead changed',
  ChannelPollEnd: 'Poll ended',
  ChannelPredictionBegin: 'Prediction started',
  ChannelPredictionEndingSoon: 'Prediction ending soon',
  ChannelPredictionLeadChanged: 'Prediction lead changed',
  ChannelPredictionLock: 'Prediction locked',
  ChannelPredictionEnd: 'Prediction ended',
  ChannelBitsUse: 'Bits use',
  ChannelCustomPowerUpRedemptionAdd: 'Custom Power-up',
  ChannelChatNotification: 'Chat notification',
  StreamOnline: 'Stream online',
  StreamOffline: 'Stream offline',
};

function twitchEventLabel(eventName: string): string {
  return TWITCH_EVENT_LABELS[eventName] ?? humanize(eventName.replace(/^Channel/, ''));
}

const END_STATUS_LABELS: Record<string, string> = {
  completed: 'ran to the end',
  terminated: 'ended early',
  resolved: 'winner chosen',
  canceled: 'cancelled',
};

function countPowerUps(ids: string[]): string | null {
  if (ids.length === 0) return null;
  return ids.length === 1 ? '1 chosen Power-up' : `${ids.length} chosen Power-ups`;
}

function summarizeTwitchEvent(c: Values): string | null {
  const eventName = str(c, 'EventName');
  if (!eventName) return null;
  const label = twitchEventLabel(eventName);
  const tiers = [...list(c, 'SubscriptionTiers'), ...list(c, 'SubTiers')].map((t) => TIER_LABELS[t] ?? t);
  const isAutomatic = bool(c, 'IsAutomatic');

  if (eventName === 'ChannelCheer') {
    const bits = range(num(c, 'MinAmount'), num(c, 'MaxAmount'), 'bits');
    return bits ? `Cheer of ${bits}` : 'Any cheer';
  }
  if (eventName === 'ChannelRaid') {
    const viewers = range(num(c, 'MinViewers'), num(c, 'MaxViewers'), 'viewers');
    return viewers ? `Raid with ${viewers}` : 'Any raid';
  }
  if (eventName === 'ChannelPointsCustomRewardRedemptionAdd') {
    const rewards = list(c, 'RewardTitles');
    return rewards.length > 0 ? `Redeem ${rewards.map(quote).join(' or ')}` : 'Any channel point reward';
  }
  if (eventName === 'ChannelSubscriptionGift') {
    const gifts = range(num(c, 'MinGiftAmount'), num(c, 'MaxGiftAmount'), 'gifts');
    const detail = join([gifts, tiers.length > 0 && tiers.join(' or ')]);
    return detail ? `Gift subs: ${detail}` : 'Any gift subs';
  }
  if (eventName === 'ChannelSubscribe') {
    const detail = join([tiers.length > 0 && tiers.join(' or '), bool(c, 'ExcludeGiftedSubs') && 'not gifted']);
    return detail ? `New sub: ${detail}` : 'Any new sub';
  }

  if (eventName.endsWith('EndingSoon')) return `${label}: ${num(c, 'SecondsRemaining') ?? 30} seconds left`;
  if (/^Channel(Poll|Prediction)/.test(eventName)) {
    const ended = list(c, 'EndStatuses').map((s) => END_STATUS_LABELS[s] ?? s).join(' or ');
    return ended ? `${label}: ${ended}` : label;
  }

  const parts = join([
    range(num(c, 'MinAmount'), num(c, 'MaxAmount'), 'bits'),
    range(num(c, 'MinViewers'), num(c, 'MaxViewers'), 'viewers'),
    tiers.length > 0 && tiers.join(' or '),
    bool(c, 'ExcludeGiftedSubs') && 'not gifted',
    range(num(c, 'MinGiftAmount'), num(c, 'MaxGiftAmount'), 'gifts'),
    isAutomatic === true && 'automatic',
    isAutomatic === false && 'manual',
    range(num(c, 'MinAdDuration'), num(c, 'MaxAdDuration'), 'seconds'),
    list(c, 'BitsTypes').map(humanize).join(' or '),
    list(c, 'PowerUpTypes').map(humanize).join(' or '),
    list(c, 'CustomPowerUpTitles').map(quote).join(' or '),
    countPowerUps(list(c, 'CustomPowerUpRewardIds')),
    list(c, 'NoticeTypes').map(humanize).join(' or '),
    range(num(c, 'MinWatchStreak'), num(c, 'MaxWatchStreak'), 'stream watch streak'),
    range(num(c, 'MinRaidViewers'), num(c, 'MaxRaidViewers'), 'raid viewers'),
    range(num(c, 'MinCumulativeMonths'), num(c, 'MaxCumulativeMonths'), 'months'),
    range(num(c, 'MinCommunityGiftCount'), num(c, 'MaxCommunityGiftCount'), 'community gifts'),
    range(num(c, 'MinCharityAmount'), num(c, 'MaxCharityAmount'), 'charity amount'),
    range(num(c, 'MinBitsBadgeTier'), num(c, 'MaxBitsBadgeTier'), 'bits badge tier'),
    list(c, 'AnnouncementColors').length > 0 && `${list(c, 'AnnouncementColors').join(' or ')} announcements`,
  ]);
  return parts ? `${label}: ${parts}` : `Any ${label.toLowerCase()}`;
}

const ACCIDENT_LABELS: Record<string, string> = {
  '1': 'line snapped',
  '2': 'rod snapped',
  '3': 'reel jammed',
  '4': 'tackle box lost',
  '5': 'net broken',
};

function stripPrefix(name: string, prefix: string): string {
  if (name.toLowerCase().startsWith(prefix.toLowerCase())) return name.slice(prefix.length);
  const colon = `${prefix.replace(/\.$/, '')}:`;
  if (name.toLowerCase().startsWith(colon.toLowerCase())) return name.slice(colon.length);
  return name;
}

export function triggerDisplayName(trigger: { type: string; name: string }): string {
  return trigger.type === 'TwitchEvent' ? twitchEventLabel(trigger.name) : trigger.name;
}

export function triggerTypeLabel(type: string): string {
  return humanize(type);
}

export function summarizeTrigger(trigger: { type: string; name: string; configuration?: string | null }): string | null {
  const c = parseConfig(trigger.configuration);
  switch (trigger.type) {
    case 'TwitchEvent':
      return summarizeTwitchEvent(c);
    case 'DefaultCommand': {
      const placements = list(c, 'Placements');
      const knockouts = num(c, 'MinKnockouts');
      const outcome = str(c, 'RacingOutcomeFilter');
      const golf = str(c, 'GolfHoleInOneFilter');
      const detail = join([
        str(c, 'PrizeLabel') && `prize ${quote(str(c, 'PrizeLabel'))}`,
        placements.length > 0 && `place ${placements.join(', ')}`,
        range(num(c, 'MinPlacement'), num(c, 'MaxPlacement'), '') && `place ${range(num(c, 'MinPlacement'), num(c, 'MaxPlacement'), '')}`,
        list(c, 'RacingGameModes').map(humanize).join(' or '),
        outcome && outcome !== 'Any' && humanize(outcome).toLowerCase(),
        knockouts != null && `${knockouts}+ knockouts`,
        golf && golf !== 'Any' && humanize(golf).toLowerCase(),
      ]);
      return detail || null;
    }
    case 'FishCatch': {
      const fishCount = list(c, 'FishTypeIds').length;
      const minStars = num(c, 'MinStars');
      const minWeight = num(c, 'MinWeight');
      const minGold = num(c, 'MinGold');
      const detail = join([
        fishCount > 0 && plural(fishCount, 'fish type'),
        list(c, 'Categories').join(' or '),
        list(c, 'Rarities').join(' or '),
        list(c, 'LuckyCasts').map(humanize).join(' or '),
        minStars != null && minStars > 0 && `${minStars}+ stars`,
        minWeight != null && minWeight > 0 && `weight ${minWeight}+`,
        minGold != null && minGold > 0 && `${minGold}+ gold`,
        bool(c, 'RequireActiveTournament') && 'during a tournament',
      ]);
      return detail ? `Catch: ${detail}` : 'Any fish caught';
    }
    case 'FishingTournamentCatch': {
      const place = num(c, 'QualifyingPlacementOverride');
      const detail = join([
        bool(c, 'RequireEligibleTournamentFish') && 'eligible fish only',
        bool(c, 'RequireQualifyingPosition') && (place != null ? `top ${place} only` : 'qualifying position only'),
      ]);
      return detail || 'Any tournament catch';
    }
    case 'FishingItemBroken': {
      const items = list(c, 'ShopItemIds').length;
      const detail = join([list(c, 'EquipmentSlots').join(' or '), items > 0 && plural(items, 'specific item')]);
      return detail ? `Breaks: ${detail}` : 'Any item breaks';
    }
    case 'FishingAccident': {
      const accidents = list(c, 'AccidentTypes').map((a) => ACCIDENT_LABELS[a] ?? humanize(a).toLowerCase());
      return accidents.length > 0 ? `Accident: ${accidents.join(' or ')}` : 'Any accident';
    }
    case 'StreamTimerZero': {
      const timer = stripPrefix(trigger.name, 'StreamTimer.Zero.') || 'Default';
      return `When timer ${quote(timer)} reaches zero`;
    }
    case 'CreditsCompleted': {
      const profile = stripPrefix(trigger.name, 'Credits.Completed.');
      return !profile || profile === '*' ? 'When any credits roll finishes' : `When credits profile ${quote(profile)} finishes`;
    }
    default:
      return null;
  }
}

function onOff(value: boolean | null, on: string, off: string): string {
  return value === false ? off : on;
}

function obsTarget(v: Values, key: string): string {
  return str(v, key) || '(no source)';
}

function seconds(v: Values, key: string): string | null {
  const n = num(v, key);
  return n != null && n > 0 ? `${n}s` : null;
}

function dropSession(v: Values): string | null {
  return join([seconds(v, 'DurationSeconds') && `${seconds(v, 'DurationSeconds')} session`]) || null;
}

function stopSession(v: Values): string | null {
  return bool(v, 'ClearQueue') ? 'clears the queue' : null;
}

function viewerTarget(v: Values, key: string): string | null {
  const user = str(v, key);
  return user ? `for ${user}` : null;
}

export function summarizeSubAction(
  subAction: { subActionType: string; text?: string | null; properties?: Record<string, unknown> | null },
  lookups?: SummaryLookups,
): string | null {
  const v: Values = { ...(subAction.properties ?? {}) };
  if (!('Text' in v) && subAction.text) v.Text = subAction.text;
  const text = str(v, 'Text');
  const quoted = text ? quote(text) : null;
  const actionName = (id: string) => lookups?.actionNames.get(id) ?? (id ? 'an action' : '(no action)');
  const elevated = bool(v, 'ElevatedCommand') && str(v, 'RankToExecuteAs') ? ` as ${str(v, 'RankToExecuteAs')}` : '';

  switch (subAction.subActionType) {
    case 'SendMessage':
    case 'ReplyToMessage':
      return quoted;
    case 'Alert':
      return join([quoted ?? (str(v, 'File') || null), seconds(v, 'Duration') && `for ${seconds(v, 'Duration')}`], ' ') || null;
    case 'PlaySound':
      return str(v, 'File') || null;
    case 'Tts':
      return join([quoted, str(v, 'Name') && `in ${str(v, 'Name')}'s voice`], ' ') || null;
    case 'WriteFile':
      return str(v, 'File') ? `${bool(v, 'Append') ? 'Append' : 'Write'} ${quoted ?? 'text'} to ${str(v, 'File')}` : null;
    case 'Delay': {
      const ms = num(v, 'Duration');
      if (ms == null) return str(v, 'Duration') ? `Wait ${str(v, 'Duration')} ms` : null;
      return ms >= 1000 && ms % 100 === 0 ? `Wait ${ms / 1000}s` : `Wait ${ms} ms`;
    }
    case 'RandomInt':
      return `Random number from ${str(v, 'Min') || '?'} to ${str(v, 'Max') || '?'}`;
    case 'MultiCounter': {
      const name = str(v, 'Name') || '(no counter)';
      const value = str(v, 'Value');
      switch (str(v, 'Operation')) {
        case 'Increment': return `Add ${value || '1'} to ${name}`;
        case 'Decrement': return `Subtract ${value || '1'} from ${name}`;
        case 'Reset': return `Reset ${name}`;
        case 'Set': return `Set ${name} to ${value || '?'}`;
        case 'Get': return `Read ${name}`;
        default: return `Update ${name} from command arguments`;
      }
    }
    case 'ExternalApi':
      return text ? `${str(v, 'HttpMethod') || 'GET'} ${text}` : null;
    case 'ExecuteCommand':
    case 'ExecuteDefaultCommand': {
      const command = str(v, 'CommandName').replace(/^!/, '');
      return command ? `!${command}${text ? ` ${text}` : ''}${elevated}` : null;
    }
    case 'ExecutePointCommand': {
      const command = text.replace(/^!/, '');
      return command ? `!${command}${str(v, 'Arguments') ? ` ${str(v, 'Arguments')}` : ''}${elevated}` : null;
    }
    case 'ExecuteAction':
      return `Run ${actionName(str(v, 'ActionId'))}${elevated}`;
    case 'ForEachViewer':
      return `Run ${actionName(str(v, 'ActionId'))} for ${humanize(str(v, 'ViewerScope') || 'each viewer').toLowerCase()}`;
    case 'GiftPoints':
      return join([str(v, 'Amount') && `${str(v, 'Amount')} ${text || 'points'}`, str(v, 'FromUsername') && `from ${str(v, 'FromUsername')}`, str(v, 'TargetName') && `to ${str(v, 'TargetName')}`], ' ') || null;
    case 'CheckPoints':
      return join([str(v, 'PointTypeName') || 'Points', viewerTarget(v, 'TargetUser')], ' ');
    case 'ManagePoints':
      return join([str(v, 'Operation') || 'Add', str(v, 'Amount'), str(v, 'PointTypeName'), viewerTarget(v, 'TargetUser')], ' ');
    case 'ChannelPointSetEnabledState':
      return text ? `${onOff(bool(v, 'EnablePoint'), 'Enable', 'Disable')} ${quoted}` : null;
    case 'ChannelPointSetPausedState':
      return text ? `${bool(v, 'IsPaused') ? 'Pause' : 'Unpause'} ${quoted}` : null;
    case 'TimerGroupSetEnabledState': {
      const id = str(v, 'TimerGroupId');
      return `${onOff(bool(v, 'IsEnabled'), 'Enable', 'Disable')} timer group ${lookups?.timerGroupNames.get(id) ?? (id ? '' : '(none)')}`.trim();
    }
    case 'ToggleCommandDisabledState': {
      const command = str(v, 'CommandName').replace(/^!/, '');
      return command ? `${bool(v, 'IsDisabled') ? 'Disable' : 'Enable'} !${command}` : null;
    }
    case 'ResetCooldowns': {
      const command = str(v, 'CommandName').replace(/^!/, '');
      const which = join([bool(v, 'ResetUserCooldown') && 'user', bool(v, 'ResetGlobalCooldown') && 'global'], ' and ');
      return command ? join([`Reset ${which || 'no'} cooldowns on !${command}`, viewerTarget(v, 'UserName')], ' ') : null;
    }
    case 'LogicIfElse':
      return `If ${str(v, 'LeftValue') || '?'} ${humanize(str(v, 'Operator') || 'Equals').toLowerCase()} ${str(v, 'RightValue') || '?'}`;
    case 'SetVariable':
    case 'SetGlobalVariable':
      return text ? `${text} = ${str(v, 'Value') || '(empty)'}` : null;
    case 'GetGlobalVariable':
      return text ? `${text} into ${str(v, 'TargetVariableName') || '?'}` : null;
    case 'ObsSetScene':
      return str(v, 'SceneName') ? `Switch to ${str(v, 'SceneName')}` : null;
    case 'ObsSetSceneFilterState':
      return `${onOff(bool(v, 'FilterEnabled'), 'Enable', 'Disable')} ${str(v, 'FilterName') || 'filter'} on ${obsTarget(v, 'SceneName')}`;
    case 'ObsSetSourceFilterState':
      return `${onOff(bool(v, 'FilterEnabled'), 'Enable', 'Disable')} ${str(v, 'FilterName') || 'filter'} on ${obsTarget(v, 'SourceName')}`;
    case 'ObsSetSourceVisibility':
      return `${onOff(bool(v, 'Visible'), 'Show', 'Hide')} ${obsTarget(v, 'SourceName')}${str(v, 'SceneName') ? ` in ${str(v, 'SceneName')}` : ''}`;
    case 'ObsSetSourceMuteState':
      return `${bool(v, 'Muted') ? 'Mute' : 'Unmute'} ${obsTarget(v, 'InputName')}`;
    case 'ObsSetText':
      return `Set ${obsTarget(v, 'InputName')} to ${quote(str(v, 'TextContent'))}`;
    case 'ObsSetBrowserSourceUrl':
      return `Set ${obsTarget(v, 'InputName')} to ${str(v, 'Url') || '(no URL)'}`;
    case 'ObsSetColorSourceColor':
      return `Set ${obsTarget(v, 'InputName')} to ${str(v, 'Color') || '(no color)'}`;
    case 'ObsSetImageSourceFile':
    case 'ObsSetMediaSourceFile':
      return `Set ${obsTarget(v, 'InputName')} to ${str(v, 'FilePath') || '(no file)'}`;
    case 'ObsSetMediaState':
      return `${humanize(str(v, 'MediaAction') || 'Play')} ${obsTarget(v, 'InputName')}`;
    case 'ObsSetSourceAudioTrackState':
      return `${onOff(bool(v, 'TrackEnabled'), 'Enable', 'Disable')} track ${str(v, 'TrackNumber') || '?'} on ${obsTarget(v, 'InputName')}`;
    case 'ObsTriggerHotkey':
      return str(v, 'HotkeyName') ? `Press ${str(v, 'HotkeyName')}` : null;
    case 'RaffleStart':
      return join([str(v, 'RaffleName') || str(v, 'RaffleKey'), str(v, 'JoinCommand') && `join with !${str(v, 'JoinCommand').replace(/^!/, '')}`]) || null;
    case 'RaffleEnter':
    case 'RaffleEnd':
    case 'RaffleGetEntryCount':
      return str(v, 'RaffleKey') || null;
    case 'RaffleSetWinnerCount':
      return join([str(v, 'RaffleKey'), str(v, 'WinnerCount') && `${str(v, 'WinnerCount')} winners`]) || null;
    case 'RaffleSetTotalAward':
      return join([str(v, 'RaffleKey'), str(v, 'TotalAward') && `award ${str(v, 'TotalAward')}`]) || null;
    case 'OverlayTimerStart':
      return join([str(v, 'TimerName') || 'Default', str(v, 'Direction') && humanize(str(v, 'Direction')).toLowerCase(), str(v, 'StartTime') && `from ${str(v, 'StartTime')}`, bool(v, 'ResetOnStart') && 'reset first']);
    case 'OverlayTimerStop':
      return join([str(v, 'TimerName') || 'Default', bool(v, 'ResetOnStop') && 'reset']);
    case 'OverlayTimerAddTime':
      return `Add ${str(v, 'Amount') || '?'} to ${str(v, 'TimerName') || 'Default'}`;
    case 'OverlayTimerRemoveTime':
      return `Remove ${str(v, 'Amount') || '?'} from ${str(v, 'TimerName') || 'Default'}`;
    case 'OverlayTimerVisibility':
      return `${humanize(str(v, 'Visibility') || 'Toggle')} ${str(v, 'TimerName') || 'Default'}`;
    case 'CreditsPlay':
    case 'CreditsStop':
    case 'CreditsMarkStart':
      return join([str(v, 'ProfileName') || 'Default profile', str(v, 'Label') && quote(str(v, 'Label'))], ' ');
    case 'CreditsPauseResume':
      return join([humanize(str(v, 'ActionMode') || 'Toggle'), str(v, 'ProfileName') || 'Default profile'], ' ');
    case 'CreditsAddEntry':
      return join([str(v, 'DisplayName') || str(v, 'Username'), str(v, 'SectionTag') && `in ${str(v, 'SectionTag')}`], ' ') || null;
    case 'ParachuteStartSession':
    case 'PlinkoStartSession':
    case 'BalloonStartSession':
    case 'GolfStartSession':
    case 'PlatformStartSession':
      return dropSession(v);
    case 'ParachuteStopSession':
    case 'PlinkoStopSession':
    case 'BalloonStopSession':
    case 'GolfStopSession':
    case 'RacingStopSession':
    case 'PlatformStopSession':
      return stopSession(v);
    case 'RacingStartSession':
      return join([str(v, 'GameMode') && humanize(str(v, 'GameMode')), str(v, 'TrackType') && humanize(str(v, 'TrackType')).toLowerCase(), num(v, 'TotalLaps') != null && plural(num(v, 'TotalLaps')!, 'lap'), dropSession(v)]) || null;
    case 'StartDropGameSession':
      return join([str(v, 'GameType'), dropSession(v)]) || null;
    case 'StopDropGameSession':
      return str(v, 'GameType') || null;
    case 'ParachuteDrop':
    case 'PlinkoDrop':
    case 'BalloonAscent':
    case 'GolfPutt':
    case 'RacingJoin':
    case 'PlatformJoin':
      return str(v, 'Username') ? `For ${str(v, 'Username')}` : null;
    case 'ParachuteDroplets':
      return num(v, 'Count') != null ? plural(num(v, 'Count')!, 'droplet') : null;
    case 'ParachuteRockets':
      return join([num(v, 'Count') != null && plural(num(v, 'Count')!, 'rocket'), str(v, 'TargetUser') && `at ${str(v, 'TargetUser')}`], ' ') || null;
    case 'BalloonHazards':
      return join([num(v, 'Count') != null && String(num(v, 'Count')), str(v, 'HazardType') && humanize(str(v, 'HazardType')).toLowerCase(), str(v, 'TargetUser') && `at ${str(v, 'TargetUser')}`], ' ') || null;
    case 'Fireworks':
      return num(v, 'Count') != null ? join([plural(num(v, 'Count')!, 'burst'), str(v, 'Shell') && humanize(str(v, 'Shell')).toLowerCase()]) : null;
    case 'EmoteEffect':
      return join([
        humanize(str(v, 'Effect') || 'rain'),
        str(v, 'Effect') === 'spell' && str(v, 'SpellText') && `"${str(v, 'SpellText')}"`,
        str(v, 'Emotes') && str(v, 'Emotes').split(',').slice(0, 3).map((e) => e.trim()).join(' '),
        str(v, 'Count') && `x${str(v, 'Count')}`,
      ]);
    case 'FishingFrenzy':
      if (str(v, 'Mode') === 'Stop') return 'Stop the frenzy';
      return join([str(v, 'FrenzyName') || 'Frenzy', num(v, 'DurationMinutes') != null && `${num(v, 'DurationMinutes')} min`, str(v, 'RarityMultiplier') && `x${str(v, 'RarityMultiplier')} rarity`, str(v, 'TargetCategory')]);
    case 'FishingQuickTournament':
      return join([str(v, 'CustomName') || humanize(str(v, 'Theme')) || 'Tournament', num(v, 'DurationMinutes') != null && `${num(v, 'DurationMinutes')} min`, bool(v, 'PairWithFrenzy') && 'with frenzy']);
    case 'FishingGiveItemToPlayer':
      return str(v, 'ShopItemName') ? join([str(v, 'ShopItemName'), str(v, 'TargetName') && `to ${str(v, 'TargetName')}`], ' ') : null;
    case 'SelectRandomViewers': {
      const count = num(v, 'ViewerCount') ?? 1;
      return join([`Pick ${plural(count, 'viewer')}`, bool(v, 'ActiveOnly') && 'active only']);
    }
    case 'OpenAi':
      return join([quoted, str(v, 'ResponseVariableName') && `into ${str(v, 'ResponseVariableName')}`], ' ') || null;
    case 'StarshipStartExpedition':
      return num(v, 'LegCount') != null ? plural(num(v, 'LegCount')!, 'leg') : null;
    case 'StarshipShowStatus':
    case 'StarshipShowEvent':
      return seconds(v, 'DurationSeconds') ? `Show for ${seconds(v, 'DurationSeconds')}` : null;
    case 'UfoClawControl':
      return join([humanize(str(v, 'Operation')), str(v, 'Mode') && humanize(str(v, 'Mode')).toLowerCase()]) || null;
    case 'FishingTournamentEligibleCatch': {
      const place = num(v, 'QualifyingPlacementOverride');
      return bool(v, 'RequireQualifyingPosition') ? (place != null ? `Top ${place} only` : 'Qualifying position only') : null;
    }
    default:
      return quoted;
  }
}
