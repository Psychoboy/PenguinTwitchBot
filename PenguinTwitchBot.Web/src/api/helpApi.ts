import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type HelpTabDto = ApiSchema<'HelpTabDto'>;

export type HelpTopicDto = ApiSchema<'HelpTopicDto'>;

export type MarkdownGuideExampleDto = ApiSchema<'MarkdownGuideExampleDto'>;

export type MarkdownGuideSectionDto = ApiSchema<'MarkdownGuideSectionDto'>;

export type MarkdownGuideDto = ApiSchema<'MarkdownGuideDto'>;

export const helpTopicKey = (topic: string) => ['help-topic', topic];
export const MARKDOWN_GUIDE_KEY = ['help-markdown-guide'];

export function fetchHelpTopic(topic: string, signal?: AbortSignal): Promise<HelpTopicDto> {
  return apiFetch<HelpTopicDto>(`/api/v1/help/${encodeURIComponent(topic)}`, { signal });
}

export function fetchMarkdownGuide(signal?: AbortSignal): Promise<MarkdownGuideDto> {
  return apiFetch<MarkdownGuideDto>('/api/v1/help/markdown-guide', { signal });
}
