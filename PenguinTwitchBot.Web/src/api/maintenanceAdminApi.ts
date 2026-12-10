import { apiFetch } from './client';

export interface BackupFileDto {
  name: string;
  createdAtUtc: string;
  sizeBytes: number;
  formatVersion: number | null;
  latestMigrationId: string | null;
  tableCount: number | null;
  totalRows: number | null;
  canRestore: boolean;
}

export interface BackupListDto {
  backups: BackupFileDto[];
  isBusy: boolean;
}

export interface BackupRetentionDto {
  countToKeep: number;
  daysToKeep: number;
  chatHistoryMonths: number;
}

export const BACKUP_RETENTION_LIMITS = {
  countToKeep: { min: 1, max: 1000, defaultValue: 15 },
  daysToKeep: { min: 1, max: 3650, defaultValue: 15 },
  chatHistoryMonths: { min: 0, max: 120, defaultValue: 12 },
} as const;

export const BACKUP_MAX_UPLOAD_BYTES = 500 * 1024 * 1024;

const BACKUPS = '/api/v1/admin/backups';

export function fetchBackups(signal?: AbortSignal): Promise<BackupListDto> {
  return apiFetch<BackupListDto>(BACKUPS, { signal });
}

export function createBackup(): Promise<void> {
  return apiFetch<void>(BACKUPS, { method: 'POST' });
}

export function uploadBackup(file: File): Promise<BackupFileDto> {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<BackupFileDto>(`${BACKUPS}/upload`, { method: 'POST', body: form });
}

export function restoreBackup(name: string): Promise<void> {
  return apiFetch<void>(`${BACKUPS}/${encodeURIComponent(name)}/restore`, { method: 'POST' });
}

export function backupDownloadUrl(name: string): string {
  return `${BACKUPS}/${encodeURIComponent(name)}/download`;
}

export function fetchBackupRetention(signal?: AbortSignal): Promise<BackupRetentionDto> {
  return apiFetch<BackupRetentionDto>(`${BACKUPS}/retention`, { signal });
}

export function saveBackupRetention(request: BackupRetentionDto): Promise<BackupRetentionDto> {
  return apiFetch<BackupRetentionDto>(`${BACKUPS}/retention`, { method: 'PUT', body: JSON.stringify(request) });
}

export interface ReleaseDto {
  tagName: string;
  version: string;
  title: string;
  bodyHtml: string;
  publishedAt: string | null;
  htmlUrl: string | null;
  isPreRelease: boolean;
  isCurrent: boolean;
  isLatest: boolean;
}

export interface LogFileDto {
  name: string;
  sizeBytes: number;
  lastWriteUtc: string;
}

export interface UpdateStatusDto {
  currentVersion: string;
  currentRid: string | null;
  latestVersion: string | null;
  isUpToDate: boolean;
  canUserInitiateUpdate: boolean;
  updateBlockedReason: string | null;
  hasRecoveryBundle: boolean;
  latestRecoveryBundleName: string | null;
  includePreviewReleases: boolean;
  latestReleaseNotesHtml: string | null;
  releases: ReleaseDto[];
  latestLog: LogFileDto | null;
}

export interface ManualUpdateOutcome {
  started: boolean;
  message: string;
  completedAtUtc: string;
}

export interface UpdateProgressDto {
  isRunning: boolean;
  message: string | null;
  percent: number | null;
  lastOutcome: ManualUpdateOutcome | null;
}

const UPDATES = '/api/v1/admin/updates';

export const LATEST_LOG_DOWNLOAD_URL = `${UPDATES}/logs/latest`;

export function fetchUpdateStatus(signal?: AbortSignal): Promise<UpdateStatusDto> {
  return apiFetch<UpdateStatusDto>(UPDATES, { signal });
}

export function checkForUpdates(): Promise<UpdateStatusDto> {
  return apiFetch<UpdateStatusDto>(`${UPDATES}/check`, { method: 'POST' });
}

export function saveUpdateChannel(includePreviewReleases: boolean): Promise<UpdateStatusDto> {
  return apiFetch<UpdateStatusDto>(`${UPDATES}/channel`, {
    method: 'PUT',
    body: JSON.stringify({ includePreviewReleases }),
  });
}

export function fetchUpdateProgress(signal?: AbortSignal): Promise<UpdateProgressDto> {
  return apiFetch<UpdateProgressDto>(`${UPDATES}/progress`, { signal });
}

export function startUpdate(): Promise<UpdateProgressDto> {
  return apiFetch<UpdateProgressDto>(`${UPDATES}/start`, { method: 'POST' });
}

export function restoreLatestRecovery(): Promise<{ started: boolean; message: string }> {
  return apiFetch<{ started: boolean; message: string }>(`${UPDATES}/recovery/restore`, { method: 'POST' });
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  const units = ['KB', 'MB', 'GB', 'TB'];
  let value = bytes / 1024;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit += 1;
  }
  return `${value.toLocaleString(undefined, { maximumFractionDigits: 2 })} ${units[unit]}`;
}
