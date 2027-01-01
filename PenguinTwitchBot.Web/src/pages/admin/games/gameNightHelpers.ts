export function parsePlacePoints(text: string): number[] | null {
  const parts = text.split(',').map((x) => x.trim()).filter(Boolean);
  if (parts.length === 0 || parts.length > 20 || parts.some((x) => !/^\d{1,4}$/.test(x))) return null;
  const points = parts.map(Number);
  return points.every((x) => x <= 1000) ? points : null;
}
