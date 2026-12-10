import { Button, Group, Modal, Stack, Text } from '@mantine/core';

interface ConfirmResetDefaultsModalProps {
  opened: boolean;
  title: string;
  message: string;
  loading?: boolean;
  onCancel: () => void;
  onConfirm: () => void;
}

export function ConfirmResetDefaultsModal({
  opened,
  title,
  message,
  loading = false,
  onCancel,
  onConfirm,
}: ConfirmResetDefaultsModalProps) {
  return (
    <Modal
      opened={opened}
      onClose={loading ? () => {} : onCancel}
      closeOnClickOutside={!loading}
      closeOnEscape={!loading}
      withCloseButton={!loading}
      title={title}
      centered
      size="sm"
    >
      <Stack gap="md">
        <Text size="sm">{message}</Text>
        <Group justify="flex-end" gap="xs">
          <Button variant="default" onClick={onCancel} disabled={loading}>
            Cancel
          </Button>
          <Button color="ptbWarning" loading={loading} onClick={onConfirm}>
            Reset to Defaults
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
