import { NavLink } from '@mantine/core';
import { useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { isActive, isNavGroup, visibleItems, type NavContext, type NavGroup, type NavItem, type NavPage } from './navCatalog';

function PageLink({ page }: { page: NavPage }) {
  const { pathname, search } = useLocation();
  const Icon = page.icon;
  const newTabProps = page.newTab ? { target: '_blank', rel: 'noreferrer' } : {};
  return (
    <NavLink
      component={Link}
      to={page.href}
      {...newTabProps}
      label={page.label}
      leftSection={<Icon size={16} />}
      active={isActive(page, pathname, search)}
      className="ptb-nav-link"
    />
  );
}

function GroupLink({ group }: { group: NavGroup }) {
  const { pathname, search } = useLocation();
  const active = isActive(group, pathname, search);
  const location = `${pathname}${search}`;
  const [opened, setOpened] = useState(active);
  const [lastLocation, setLastLocation] = useState(location);
  const Icon = group.icon;

  if (location !== lastLocation) {
    setLastLocation(location);
    if (active) setOpened(true);
  }

  return (
    <NavLink
      component="button"
      type="button"
      label={group.label}
      leftSection={<Icon size={16} />}
      opened={opened}
      onChange={setOpened}
      className="ptb-nav-link"
    >
      {group.items.map((item) => (
        <NavItemLink key={item.label} item={item} />
      ))}
    </NavLink>
  );
}

function NavItemLink({ item }: { item: NavItem }) {
  return isNavGroup(item) ? <GroupLink group={item} /> : <PageLink page={item} />;
}

export function NavItems({ items, ctx }: { items: NavItem[]; ctx: NavContext }) {
  return visibleItems(items, ctx).map((item) => <NavItemLink key={item.label} item={item} />);
}
