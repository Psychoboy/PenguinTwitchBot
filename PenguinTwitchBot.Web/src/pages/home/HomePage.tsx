import { Button, Container, Group, Skeleton, Stack } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { fetchHomepageLayout, HOMEPAGE_LAYOUT_KEY, WIDGET_TYPES, type HomepageWidgetDto } from '../../api/homepageApi';
import { QueryErrorAlert } from '../../components/QueryErrorAlert';
import { useAppBootstrap } from '../../hooks/useAppBootstrap';
import { GettingStartedCard } from './GettingStartedCard';
import { HomepageLayoutEditor } from './HomepageLayoutEditor';
import { HomepageWidget } from './HomepageWidget';
import { MasonryGrid } from './MasonryGrid';

export function HomePage() {
  const { bootstrap, isStreamer } = useAppBootstrap();
  const [editing, setEditing] = useState(false);

  const layoutQuery = useQuery({
    queryKey: HOMEPAGE_LAYOUT_KEY,
    queryFn: ({ signal }) => fetchHomepageLayout(signal),
  });

  const features = bootstrap?.features ?? {};
  const isFeatureEnabled = (key: string): boolean => {
    if (!bootstrap) return false;
    const entry = Object.entries(features).find(([k]) => k.toLowerCase() === key.toLowerCase());
    return entry ? entry[1] : true;
  };

  const shouldRender = (widget: HomepageWidgetDto): boolean => {
    switch (widget.type) {
      case WIDGET_TYPES.streamerTools:
        return isStreamer;
      case WIDGET_TYPES.giveaway:
        return isFeatureEnabled('BonusTickets') || isFeatureEnabled('GiveawayFeature');
      case WIDGET_TYPES.liveGames:
        return isFeatureEnabled('Fishing') || isFeatureEnabled('DropGames');
      default:
        return true;
    }
  };

  if (layoutQuery.isError && !layoutQuery.data) {
    return (
      <Container fluid py="sm">
        <QueryErrorAlert title="Could not load the homepage" error={layoutQuery.error} onRetry={() => void layoutQuery.refetch()} />
      </Container>
    );
  }

  if (layoutQuery.isLoading || !layoutQuery.data) {
    return (
      <Container fluid py="sm">
        <Skeleton height={260} />
      </Container>
    );
  }

  const layout = layoutQuery.data;
  const visible = layout.widgets.filter(shouldRender);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        {layoutQuery.isError && (
          <QueryErrorAlert title="Could not refresh the homepage" error={layoutQuery.error} onRetry={() => void layoutQuery.refetch()} />
        )}
        {isStreamer && <GettingStartedCard />}
        {isStreamer &&
          (editing ? (
            <HomepageLayoutEditor layout={layout} onDone={() => setEditing(false)} />
          ) : (
            <Group justify="flex-end">
              <Button variant="outline" onClick={() => setEditing(true)}>
                Edit Homepage Layout
              </Button>
            </Group>
          ))}
        <MasonryGrid
          items={visible.map((widget) => ({
            key: widget.id,
            node: <HomepageWidget widget={widget} isStreamer={isStreamer} />,
          }))}
        />
      </Stack>
    </Container>
  );
}
