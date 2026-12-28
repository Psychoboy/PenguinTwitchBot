import { AppShell, Divider, ScrollArea, Text } from '@mantine/core';
import { Fragment } from 'react';
import { NavItems } from './NavItems';
import { QuickJump } from './QuickJump';
import {
  ADMIN_SECTIONS,
  GETTING_STARTED_PAGE,
  HOME_PAGE,
  MODERATOR_GROUP,
  VIEWER_GROUP,
  visibleItems,
  type NavContext,
} from './navCatalog';

export function AppNavigation({ ctx }: { ctx: NavContext }) {
  if (!ctx.isEditorOrStreamer) {
    return (
      <AppShell.Section grow component={ScrollArea}>
        <NavItems items={[HOME_PAGE, ...VIEWER_GROUP.items]} ctx={ctx} />
        {ctx.isModeratorOrStreamer && (
          <>
            <Divider my="sm" color="var(--ptb-divider)" />
            <NavItems items={[MODERATOR_GROUP]} ctx={ctx} />
          </>
        )}
      </AppShell.Section>
    );
  }

  return (
    <>
      <AppShell.Section>
        <NavItems items={[HOME_PAGE, GETTING_STARTED_PAGE]} ctx={ctx} />
        <QuickJump ctx={ctx} />
      </AppShell.Section>
      <AppShell.Section grow component={ScrollArea}>
        {ADMIN_SECTIONS.filter((section) => visibleItems(section.groups, ctx).length > 0).map((section) => (
          <Fragment key={section.label}>
            <Text size="xs" tt="uppercase" fw={700} c="dimmed" px="sm" pt="xs" pb={2}>
              {section.label}
            </Text>
            <NavItems items={section.groups} ctx={ctx} />
          </Fragment>
        ))}
        <Divider my="xs" color="var(--ptb-divider)" />
        <NavItems items={[VIEWER_GROUP]} ctx={ctx} />
      </AppShell.Section>
    </>
  );
}
