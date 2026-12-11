import { Button, Fieldset, Group, Modal, Stack, Text, Tooltip, type ModalProps } from '@mantine/core';
import type { ReactNode } from 'react';

interface EditorModalProps {
  opened: boolean;
  title: ReactNode;
  pending: boolean;
  submitLabel: string;
  submitLeftSection?: ReactNode;
  validationError?: string | null;
  size?: ModalProps['size'];
  onClose: () => void;
  onSubmit: () => void;
  children: ReactNode;
}

export function EditorModal({
  opened,
  title,
  pending,
  submitLabel,
  submitLeftSection,
  validationError,
  size = 'lg',
  onClose,
  onSubmit,
  children,
}: EditorModalProps) {
  return (
    <Modal
      opened={opened}
      onClose={() => !pending && onClose()}
      title={title}
      size={size}
      centered
      closeOnClickOutside={!pending}
      closeOnEscape={!pending}
      withCloseButton={!pending}
    >
      <Stack gap="sm">
        <Fieldset variant="unstyled" disabled={pending} p={0} m={0}>
          <Stack gap="sm">{children}</Stack>
        </Fieldset>
        <Group justify="space-between" mt="xs" wrap="nowrap" gap="sm">
          <Text size="xs" c="dimmed" role={validationError ? 'status' : undefined}>
            {validationError}
          </Text>
          <Group gap="sm" wrap="nowrap">
            <Button variant="default" disabled={pending} onClick={onClose}>
              Cancel
            </Button>
            <Tooltip label={validationError ?? ''} disabled={!validationError}>
              <Button leftSection={submitLeftSection} loading={pending} disabled={Boolean(validationError)} onClick={onSubmit}>
                {submitLabel}
              </Button>
            </Tooltip>
          </Group>
        </Group>
      </Stack>
    </Modal>
  );
}
