import type { CSSProperties } from 'react';

interface MarkdownContentProps {
  html: string;
  className?: string;
  style?: CSSProperties;
}

export function MarkdownContent({ html, className, style }: MarkdownContentProps) {
  if (!html) {
    return null;
  }

  return (
    <div
      className={className ? `github-markdown ${className}` : 'github-markdown'}
      style={{ minWidth: 0, overflowWrap: 'anywhere', ...style }}
      dangerouslySetInnerHTML={{ __html: html }}
    />
  );
}
