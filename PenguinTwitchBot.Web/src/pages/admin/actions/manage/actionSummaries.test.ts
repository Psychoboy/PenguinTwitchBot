import { describe, expect, it } from 'vitest';
import { summarizeSubAction, summarizeTrigger, triggerDisplayName, triggerTypeLabel, type SummaryLookups } from './actionSummaries';

const twitch = (config: Record<string, unknown>) =>
  summarizeTrigger({ type: 'TwitchEvent', name: String(config.EventName), configuration: JSON.stringify(config) });

const lookups: SummaryLookups = {
  actionNames: new Map([['a1', 'Shoutout']]),
  timerGroupNames: new Map([['t1', 'Socials']]),
};

describe('summarizeTrigger', () => {
  it('describes twitch event filters', () => {
    expect(twitch({ EventName: 'ChannelCheer', MinAmount: 100, MaxAmount: 500 })).toBe('Cheer of 100 to 500 bits');
    expect(twitch({ EventName: 'ChannelCheer' })).toBe('Any cheer');
    expect(twitch({ EventName: 'ChannelRaid', MinViewers: 10 })).toBe('Raid with 10+ viewers');
    expect(twitch({ EventName: 'ChannelPointsCustomRewardRedemptionAdd', RewardTitles: ['Hydrate', 'Stretch'] })).toBe(
      'Redeem "Hydrate" or "Stretch"',
    );
    expect(twitch({ EventName: 'ChannelSubscribe', SubscriptionTiers: ['2000'], ExcludeGiftedSubs: true })).toBe('New sub: Tier 2, not gifted');
    expect(twitch({ EventName: 'ChannelSubscriptionGift', MaxGiftAmount: 5 })).toBe('Gift subs: up to 5 gifts');
    expect(twitch({ EventName: 'ChannelPollEndingSoon' })).toBe('Poll ending soon: 30 seconds left');
    expect(twitch({ EventName: 'ChannelPredictionEnd', EndStatuses: ['canceled'] })).toBe('Prediction ended: cancelled');
    expect(twitch({ EventName: 'ChannelPredictionLock' })).toBe('Prediction locked');
    expect(twitch({ EventName: 'ChannelAdBreakBegin', IsAutomatic: false, MinAdDuration: 60 })).toBe('Ad break: manual, 60+ seconds');
    expect(twitch({ EventName: 'ChannelCustomPowerUpRedemptionAdd', CustomPowerUpTitles: ['Confetti'] })).toBe('Custom Power-up: "Confetti"');
    expect(twitch({ EventName: 'ChannelCustomPowerUpRedemptionAdd', CustomPowerUpRewardIds: ['a', 'b'] })).toBe('Custom Power-up: 2 chosen Power-ups');
    expect(twitch({ EventName: 'ChannelFollow' })).toBe('Any follow');
  });

  it('describes fishing, timer, credits and default command triggers', () => {
    expect(summarizeTrigger({ type: 'FishCatch', name: 'Fishing.FishCaught', configuration: '{"Rarities":["Legendary"],"MinStars":3}' })).toBe(
      'Catch: Legendary, 3+ stars',
    );
    expect(summarizeTrigger({ type: 'FishCatch', name: 'Fishing.FishCaught', configuration: '{"LuckyCasts":["DoubleCatch","Predator"]}' })).toBe(
      'Catch: Double Catch or Predator',
    );
    expect(summarizeTrigger({ type: 'FishCatch', name: 'Fishing.FishCaught', configuration: '{}' })).toBe('Any fish caught');
    expect(summarizeTrigger({ type: 'FishingAccident', name: 'Fishing.Accident', configuration: '{"AccidentTypes":[1,3]}' })).toBe(
      'Accident: line snapped or reel jammed',
    );
    expect(summarizeTrigger({ type: 'StreamTimerZero', name: 'StreamTimer.Zero.Break', configuration: '' })).toBe('When timer "Break" reaches zero');
    expect(summarizeTrigger({ type: 'CreditsCompleted', name: 'Credits.Completed.*', configuration: '' })).toBe('When any credits roll finishes');
    expect(summarizeTrigger({ type: 'DefaultCommand', name: 'race - Racing.Win', configuration: '{"Placements":[1,2],"MinKnockouts":2}' })).toBe(
      'place 1, 2, 2+ knockouts',
    );
    expect(summarizeTrigger({ type: 'Command', name: 'hello', configuration: '' })).toBeNull();
  });

  it('ignores invalid configuration JSON', () => {
    expect(summarizeTrigger({ type: 'FishCatch', name: 'x', configuration: '{bad' })).toBe('Any fish caught');
  });
});

describe('summarizeSubAction', () => {
  const sub = (subActionType: string, properties: Record<string, unknown>, text = '') => summarizeSubAction({ subActionType, text, properties }, lookups);

  it('summarizes common sub-actions', () => {
    expect(sub('SendMessage', { Text: 'Thanks %user%!', StreamOnly: true })).toBe('"Thanks %user%!"');
    expect(sub('PlaySound', { File: 'airhorn.mp3' })).toBe('airhorn.mp3');
    expect(sub('Delay', { Duration: '1500' })).toBe('Wait 1.5s');
    expect(sub('Delay', { Duration: '250' })).toBe('Wait 250 ms');
    expect(sub('Alert', { Text: 'New follower', Duration: 6 })).toBe('"New follower" for 6s');
    expect(sub('MultiCounter', { Name: 'deaths', Operation: 'Increment', Value: '' })).toBe('Add 1 to deaths');
    expect(sub('ExecuteAction', { ActionId: 'a1', ElevatedCommand: true, RankToExecuteAs: 'Moderator' })).toBe('Run Shoutout as Moderator');
    expect(sub('TimerGroupSetEnabledState', { TimerGroupId: 't1', IsEnabled: false })).toBe('Disable timer group Socials');
    expect(sub('ObsSetSourceVisibility', { SceneName: 'Main', SourceName: 'Cam', Visible: false })).toBe('Hide Cam in Main');
    expect(sub('LogicIfElse', { LeftValue: '%count%', Operator: 'GreaterThan', RightValue: '5' })).toBe('If %count% greater than 5');
    expect(sub('FishingFrenzy', { Mode: 'Stop' })).toBe('Stop the frenzy');
    expect(sub('ManagePoints', { Operation: 'Add', Amount: '100', PointTypeName: 'Gold', TargetUser: '%user%' })).toBe('Add 100 Gold for %user%');
    expect(sub('PlatformJoin', { Username: '%user%', Input: '%Args%' })).toBe('For %user%');
    expect(sub('PlatformStartSession', { DurationSeconds: '90' })).toBe('90s session');
    expect(sub('PlatformStopSession', { ClearQueue: true })).toBe('clears the queue');
  });

  it('truncates long text and falls back to text for unknown types', () => {
    const long = 'x'.repeat(100);
    expect(sub('SendMessage', { Text: long })).toBe(`"${'x'.repeat(57)}..."`);
    expect(sub('Uptime', {}, 'Live for %uptime%')).toBe('"Live for %uptime%"');
    expect(sub('Break', {})).toBeNull();
  });
});

describe('triggerDisplayName', () => {
  it('uses friendly labels for Twitch events and keeps other names', () => {
    expect(triggerDisplayName({ type: 'TwitchEvent', name: 'ChannelPointsCustomRewardRedemptionAdd' })).toBe('Channel point redemption');
    expect(triggerDisplayName({ type: 'Command', name: '!toss' })).toBe('!toss');
    expect(triggerTypeLabel('TwitchEvent')).toBe('Twitch Event');
  });
});
