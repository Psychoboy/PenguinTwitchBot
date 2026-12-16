import type { GettingStartedDto } from '../../../api/gettingStartedApi';

export const REQUIRED_STEPS = 5;

export const finishedSteps = (status: GettingStartedDto) =>
  [status.streamerConnected, status.botTested, status.botIsModerator, status.hasAction, status.overlayConnected].filter(Boolean).length;
