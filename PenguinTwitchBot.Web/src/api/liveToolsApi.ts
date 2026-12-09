import { apiFetch } from './client';

export interface MarkdownPreviewResponse {
  html: string;
}

export interface MediaFileDto {
  fileName: string;
  baseName: string;
  relativeUrl: string;
  sizeBytes: number;
  lastModifiedUtc: string;
  extension: string;
  isImage: boolean;
  isVideo: boolean;
  isAudio: boolean;
}

export interface MediaUploadResponseDto {
  baseName: string;
  fileName: string;
  relativeUrl: string;
}

export interface StreamTimerItemDto {
  name: string;
  isRunning: boolean;
  direction: 'up' | 'down' | string;
  currentSeconds: number;
  formattedTime: string;
}

export interface StreamTimersStateDto {
  timerNames: string[];
  selected: StreamTimerItemDto;
}

export interface FireworksQueueJobDto {
  jobId: string;
  pendingBursts: number;
}

export interface FireworksQueueRowDto {
  widgetId: string;
  layoutName: string;
  isEnabled: boolean;
  isConnected: boolean;
  pendingBursts: number;
  maxQueuedBursts: number;
  minLaunchGapMs: number;
  rejectedBurstCount: number;
  jobs: FireworksQueueJobDto[];
}

export interface FireworksQueueStateDto {
  globalMaxQueuedBursts: number;
  standaloneUrl: string;
  queues: FireworksQueueRowDto[];
}

export interface GiveawayWinnerAdminDto {
  id: string;
  username: string;
  winningDateUtc: string;
  prize: string;
  prizeTier: string;
  isFollowing: boolean;
  email: string;
  claimedBy: string;
}

export interface GiveawayDrawStateDto {
  prize: string;
  imageUrl?: string | null;
  pointTypeName?: string | null;
  pastWinners: GiveawayWinnerAdminDto[];
}

export interface GiveawayPointTypeOptionDto {
  id: string;
  name: string;
}

export interface GiveawayFairnessRowDto {
  username: string;
  tickets: number;
  expectedPercent: number;
  observedPercent: number;
  absoluteDeltaPercent: number;
}

export interface GiveawayFairnessReportDto {
  generatedAtUtc: string;
  iterations: number;
  totalTickets: number;
  maxAbsoluteDeltaPercent: number;
  results: GiveawayFairnessRowDto[];
}

export interface GiveawaySettingsAdminDto {
  prize: string;
  imageUrl?: string | null;
  prizeTier?: string | null;
  prizeAdditionalDetails?: string | null;
  rules: string;
  cooldowns: string;
  terms: string;
  passiveEarnings: string;
  monteCarloEnabled: boolean;
  pointsPerEntry: number;
  selectedPointTypeId?: string | null;
  availablePointTypes: GiveawayPointTypeOptionDto[];
  monteCarloReports: GiveawayFairnessReportDto[];
}

export interface GiveawayExclusionDto {
  id: string;
  username: string;
  expireDateTimeUtc?: string | null;
  reason?: string | null;
}

export interface WheelSliceDto {
  id: string;
  label: string;
  weight: number;
}

export interface WheelDto {
  id: string;
  name: string;
  winningMessage: string;
  properties: WheelSliceDto[];
}

export interface WheelsStateDto {
  featureEnabled: boolean;
  overlayUrl: string;
  wheels: WheelDto[];
}

export interface SaveWheelSlicePayload {
  id?: string | null;
  label: string;
  weight: number;
}

export interface SaveWheelPayload {
  name: string;
  winningMessage: string;
  properties: SaveWheelSlicePayload[];
}

// Markdown & Media
export function previewMarkdown(
  markdown: string,
  options?: { safe?: boolean; pointTypeId?: string | null; pointsPerEntry?: number }
): Promise<MarkdownPreviewResponse> {
  return apiFetch<MarkdownPreviewResponse>('/api/v1/markdown/preview', {
    method: 'POST',
    body: JSON.stringify({
      markdown,
      safe: options?.safe ?? false,
      pointTypeId: options?.pointTypeId ?? null,
      pointsPerEntry: options?.pointsPerEntry ?? null,
    }),
  });
}

export function fetchMediaFiles(
  kind?: 'image' | 'video' | 'audio' | 'image-video',
  signal?: AbortSignal,
): Promise<MediaFileDto[]> {
  const qs = kind ? `?kind=${encodeURIComponent(kind)}` : '';
  return apiFetch<MediaFileDto[]>(`/api/v1/media${qs}`, { signal });
}

export function fetchMediaEmotes(signal?: AbortSignal): Promise<Record<string, string>> {
  return apiFetch<Record<string, string>>('/api/v1/media/emotes', { signal });
}

export function uploadMediaFile(file: File): Promise<MediaUploadResponseDto> {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<MediaUploadResponseDto>('/api/v1/media', {
    method: 'POST',
    body: form,
  });
}

export function deleteMediaFile(fileName: string): Promise<void> {
  return apiFetch<void>(`/api/v1/media/${encodeURIComponent(fileName)}`, { method: 'DELETE' });
}

// Stream Timer
export function fetchStreamTimersState(name?: string, signal?: AbortSignal): Promise<StreamTimersStateDto> {
  const qs = name ? `?name=${encodeURIComponent(name)}` : '';
  return apiFetch<StreamTimersStateDto>(`/api/v1/overlay/timers${qs}`, { signal });
}

export function createStreamTimer(name: string): Promise<StreamTimersStateDto> {
  return apiFetch<StreamTimersStateDto>('/api/v1/overlay/timers', {
    method: 'POST',
    body: JSON.stringify({ name }),
  });
}

export function deleteStreamTimer(name: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/timers/${encodeURIComponent(name)}`, { method: 'DELETE' });
}

export function configureStreamTimer(name: string, direction: string, startingTime: string): Promise<StreamTimerItemDto> {
  return apiFetch<StreamTimerItemDto>(`/api/v1/overlay/timers/${encodeURIComponent(name)}/configure`, {
    method: 'PUT',
    body: JSON.stringify({ direction, startingTime }),
  });
}

export function startStreamTimer(name: string, direction: string): Promise<StreamTimerItemDto> {
  return apiFetch<StreamTimerItemDto>(`/api/v1/overlay/timers/${encodeURIComponent(name)}/start`, {
    method: 'POST',
    body: JSON.stringify({ direction }),
  });
}

export function stopStreamTimer(name: string): Promise<StreamTimerItemDto> {
  return apiFetch<StreamTimerItemDto>(`/api/v1/overlay/timers/${encodeURIComponent(name)}/stop`, { method: 'POST' });
}

export function resetStreamTimer(name: string): Promise<StreamTimerItemDto> {
  return apiFetch<StreamTimerItemDto>(`/api/v1/overlay/timers/${encodeURIComponent(name)}/reset`, { method: 'POST' });
}

export function adjustStreamTimer(
  name: string,
  action: 'add' | 'remove' | 'set',
  payload: { amount?: string; seconds?: number }
): Promise<StreamTimerItemDto> {
  return apiFetch<StreamTimerItemDto>(`/api/v1/overlay/timers/${encodeURIComponent(name)}/${action}`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

// Fireworks Queue
export function fetchFireworksQueueState(signal?: AbortSignal): Promise<FireworksQueueStateDto> {
  return apiFetch<FireworksQueueStateDto>('/api/v1/overlay/fireworks-queue', { signal });
}

export function updateFireworksGlobalCap(globalMaxQueuedBursts: number): Promise<FireworksQueueStateDto> {
  return apiFetch<FireworksQueueStateDto>('/api/v1/overlay/fireworks-queue/global-cap', {
    method: 'PUT',
    body: JSON.stringify({ globalMaxQueuedBursts }),
  });
}

export function clearAllFireworksPending(): Promise<void> {
  return apiFetch<void>('/api/v1/overlay/fireworks-queue/clear-all', { method: 'POST' });
}

export function clearWidgetFireworksPending(widgetId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/fireworks-queue/widgets/${encodeURIComponent(widgetId)}/clear`, {
    method: 'POST',
  });
}

export function cancelFireworksJob(widgetId: string, jobId: string): Promise<void> {
  return apiFetch<void>(
    `/api/v1/overlay/fireworks-queue/widgets/${encodeURIComponent(widgetId)}/jobs/${encodeURIComponent(jobId)}/cancel`,
    { method: 'POST' }
  );
}

// Giveaway Admin
export function fetchGiveawayDrawState(signal?: AbortSignal): Promise<GiveawayDrawStateDto> {
  return apiFetch<GiveawayDrawStateDto>('/api/v1/giveaway/admin/draw', { signal });
}

export function drawGiveawayWinner(): Promise<GiveawayDrawStateDto> {
  return apiFetch<GiveawayDrawStateDto>('/api/v1/giveaway/admin/draw', { method: 'POST' });
}

export function closeGiveaway(): Promise<void> {
  return apiFetch<void>('/api/v1/giveaway/admin/close', { method: 'POST' });
}

export function openGiveaway(): Promise<void> {
  return apiFetch<void>('/api/v1/giveaway/admin/open', { method: 'POST' });
}

export function resetGiveaway(backup = false): Promise<void> {
  return apiFetch<void>(`/api/v1/giveaway/admin/reset?backup=${backup}`, { method: 'POST' });
}

export function fetchGiveawayAdminSettings(signal?: AbortSignal): Promise<GiveawaySettingsAdminDto> {
  return apiFetch<GiveawaySettingsAdminDto>('/api/v1/giveaway/admin/settings', { signal });
}

export function saveGiveawayPrize(payload: {
  prize: string;
  imageUrl?: string | null;
  prizeTier?: string | null;
  prizeAdditionalDetails?: string | null;
}): Promise<void> {
  return apiFetch<void>('/api/v1/giveaway/admin/settings/prize', {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function saveGiveawayEntrySettings(payload: {
  pointsPerEntry: number;
  pointTypeId?: string | null;
}): Promise<void> {
  return apiFetch<void>('/api/v1/giveaway/admin/settings/entry', {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function saveGiveawayMarkdownSection(
  section: 'rules' | 'cooldowns' | 'terms' | 'passive-earnings',
  content: string
): Promise<void> {
  return apiFetch<void>(`/api/v1/giveaway/admin/settings/${section}`, {
    method: 'PUT',
    body: JSON.stringify({ content }),
  });
}

export function saveGiveawayMonteCarlo(enabled: boolean): Promise<{ enabled: boolean }> {
  return apiFetch<{ enabled: boolean }>('/api/v1/giveaway/admin/settings/monte-carlo', {
    method: 'PUT',
    body: JSON.stringify({ enabled }),
  });
}

export function runGiveawayFairnessReport(iterations: number): Promise<GiveawayFairnessReportDto> {
  return apiFetch<GiveawayFairnessReportDto>('/api/v1/giveaway/admin/fairness/run', {
    method: 'POST',
    body: JSON.stringify({ iterations }),
  });
}

export function fetchGiveawayWinnersAdmin(signal?: AbortSignal): Promise<GiveawayWinnerAdminDto[]> {
  return apiFetch<GiveawayWinnerAdminDto[]>('/api/v1/giveaway/admin/winners', { signal });
}

export function updateGiveawayWinner(
  id: string,
  payload: { prize: string; prizeTier: string; email: string; claimedBy: string }
): Promise<GiveawayWinnerAdminDto> {
  return apiFetch<GiveawayWinnerAdminDto>(`/api/v1/giveaway/admin/winners/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function fetchGiveawayExclusions(signal?: AbortSignal): Promise<GiveawayExclusionDto[]> {
  return apiFetch<GiveawayExclusionDto[]>('/api/v1/giveaway/admin/exclusions', { signal });
}

export function addGiveawayExclusion(payload: {
  username: string;
  expireDateTimeUtc?: string | null;
  reason?: string | null;
}): Promise<GiveawayExclusionDto> {
  return apiFetch<GiveawayExclusionDto>('/api/v1/giveaway/admin/exclusions', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function deleteGiveawayExclusion(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/giveaway/admin/exclusions/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

// Wheel Spin
export function fetchWheelsState(signal?: AbortSignal): Promise<WheelsStateDto> {
  return apiFetch<WheelsStateDto>('/api/v1/wheels', { signal });
}

export function createWheel(payload: SaveWheelPayload): Promise<WheelDto> {
  return apiFetch<WheelDto>('/api/v1/wheels', { method: 'POST', body: JSON.stringify(payload) });
}

export function updateWheel(id: string, payload: SaveWheelPayload): Promise<WheelDto> {
  return apiFetch<WheelDto>(`/api/v1/wheels/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function deleteWheel(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/wheels/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function showSavedWheel(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/wheels/${encodeURIComponent(id)}/show`, { method: 'POST' });
}

export function showPreviewWheel(payload: SaveWheelPayload): Promise<void> {
  return apiFetch<void>('/api/v1/wheels/show-preview', { method: 'POST', body: JSON.stringify(payload) });
}

export function spinOverlayWheel(): Promise<void> {
  return apiFetch<void>('/api/v1/wheels/spin', { method: 'POST' });
}

export function hideOverlayWheel(): Promise<void> {
  return apiFetch<void>('/api/v1/wheels/hide', { method: 'POST' });
}

export function triggerViewerWheelAction(action: 'open' | 'show' | 'spin' | 'close'): Promise<void> {
  return apiFetch<void>(`/api/v1/wheels/viewer/${action}`, { method: 'POST' });
}
