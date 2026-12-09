import { Group, Pagination, Select, Text } from '@mantine/core';

const DEFAULT_PAGE_SIZE_OPTIONS = ['10', '25', '50', '100'];

interface TablePaginationFooterProps {
  page: number;
  pageSize: number;
  displayedPageSize?: number;
  totalCount: number;
  onPageChange: (nextPage: number) => void;
  onPageSizeChange: (nextPageSize: number) => void;
  compact?: boolean;
  labelPrefix?: string;
}

export function TablePaginationFooter({
  page,
  pageSize,
  displayedPageSize,
  totalCount,
  onPageChange,
  onPageSizeChange,
  compact = false,
  labelPrefix,
}: TablePaginationFooterProps) {
  if (totalCount <= 0) {
    return null;
  }

  const effectivePageSize = Math.max(1, displayedPageSize ?? pageSize);
  const totalPages = Math.max(1, Math.ceil(totalCount / effectivePageSize));
  const displayPage = Math.min(page, totalPages);
  const rangeStart = (displayPage - 1) * effectivePageSize + 1;
  const rangeEnd = Math.min(displayPage * effectivePageSize, totalCount);
  const textSize = compact ? 'xs' : 'sm';

  return (
    <Group justify="space-between" align="center" mt={compact ? 'sm' : 'md'} gap={compact ? 'xs' : 'sm'} wrap="wrap">
      <Group gap={compact ? 6 : 'xs'} align="center">
        <Text size={textSize} c="dimmed">
          {compact ? 'Rows:' : 'Rows per page:'}
        </Text>
        <Select
          size="xs"
          w={compact ? 72 : 80}
          allowDeselect={false}
          data={DEFAULT_PAGE_SIZE_OPTIONS}
          value={String(pageSize)}
          onChange={(val) => {
            if (val) {
              onPageSizeChange(Number(val));
            }
          }}
          aria-label={labelPrefix ? `Rows per page for ${labelPrefix}` : 'Rows per page'}
        />
        <Text size={textSize} c="dimmed">
          {rangeStart}-{rangeEnd} of {totalCount}
        </Text>
      </Group>
      {totalPages > 1 && (
        <Pagination value={displayPage} onChange={onPageChange} total={totalPages} size={compact ? 'xs' : 'sm'} />
      )}
    </Group>
  );
}
