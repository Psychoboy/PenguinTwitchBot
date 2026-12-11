import { apiFetch } from './client';

export interface HelpTabDto {
  title: string;
  icon: string;
  html: string;
}

export interface HelpTopicDto {
  id: string;
  title: string;
  icon: string;
  tabs: HelpTabDto[];
}

export interface MarkdownGuideExampleDto {
  title: string;
  description: string | null;
  markdown: string;
  html: string;
}

export interface MarkdownGuideSectionDto {
  title: string;
  icon: string;
  intro: string;
  examples: MarkdownGuideExampleDto[];
}

export interface MarkdownGuideDto {
  title: string;
  icon: string;
  sections: MarkdownGuideSectionDto[];
}

export const helpTopicKey = (topic: string) => ['help-topic', topic];
export const MARKDOWN_GUIDE_KEY = ['help-markdown-guide'];

export function fetchHelpTopic(topic: string, signal?: AbortSignal): Promise<HelpTopicDto> {
  return apiFetch<HelpTopicDto>(`/api/v1/help/${encodeURIComponent(topic)}`, { signal });
}

export function fetchMarkdownGuide(signal?: AbortSignal): Promise<MarkdownGuideDto> {
  return apiFetch<MarkdownGuideDto>('/api/v1/help/markdown-guide', { signal });
}
