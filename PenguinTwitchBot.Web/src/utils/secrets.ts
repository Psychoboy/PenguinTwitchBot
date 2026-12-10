export const SAVED_SECRET_PLACEHOLDER = '••••••••••••';

export function savedSecretPlaceholder(hasSaved: boolean): string | undefined {
  return hasSaved ? SAVED_SECRET_PLACEHOLDER : undefined;
}
