import { Alert, Card } from '@mantine/core';
import { WIDGET_TYPES, type HomepageWidgetDto, type SubscriberMetricMode } from '../../api/homepageApi';
import { LiveGamesPanel } from '../viewer/LiveGamesPage';
import { TopSubscribersCard } from '../viewer/LeaderboardsPage';
import { CountersWidget } from './widgets/CountersWidget';
import { GiveawayWidget } from './widgets/GiveawayWidget';
import { SongRequestsWidget, TopRequestedSongsWidget } from './widgets/SongWidgets';
import { StreamerToolsWidget } from './widgets/StreamerToolsWidget';
import { StreamScheduleWidget } from './widgets/StreamScheduleWidget';

function subscriberMode(value: string | null): SubscriberMetricMode {
  return value === 'total' || value === 'consecutive' ? value : 'toggle';
}

export function HomepageWidget({ widget, isStreamer }: { widget: HomepageWidgetDto; isStreamer: boolean }) {
  switch (widget.type) {
    case WIDGET_TYPES.giveaway:
      return <GiveawayWidget />;
    case WIDGET_TYPES.streamerTools:
      return isStreamer ? <StreamerToolsWidget /> : null;
    case WIDGET_TYPES.streamSchedule:
      return <StreamScheduleWidget />;
    case WIDGET_TYPES.songRequests:
      return <SongRequestsWidget title={widget.title} songLimit={widget.songLimit} />;
    case WIDGET_TYPES.topRequestedSongs:
      return <TopRequestedSongsWidget title={widget.title} months={widget.months} />;
    case WIDGET_TYPES.counters:
      return <CountersWidget widgetId={widget.id} title={widget.title} isStreamer={isStreamer} />;
    case WIDGET_TYPES.topSubscribers:
      return (
        <TopSubscribersCard
          title={widget.title?.trim() || 'Top Subscribers'}
          mode={subscriberMode(widget.subscriberMetricMode)}
          showViewAllLink
        />
      );
    case WIDGET_TYPES.liveGames:
      return <LiveGamesPanel compact title={widget.title} />;
    default:
      return (
        <Card withBorder className="ptb-surface" padding="md">
          <Alert color="ptbWarning">Unknown widget type: {widget.type}</Alert>
        </Card>
      );
  }
}
