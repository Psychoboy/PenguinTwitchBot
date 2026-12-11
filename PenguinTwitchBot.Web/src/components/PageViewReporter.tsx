import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { normalizePageRoute, recordPageView } from '../api/analyticsAdminApi';

export function PageViewReporter() {
  const { pathname } = useLocation();

  useEffect(() => {
    recordPageView(normalizePageRoute(pathname)).catch(() => undefined);
  }, [pathname]);

  return null;
}
