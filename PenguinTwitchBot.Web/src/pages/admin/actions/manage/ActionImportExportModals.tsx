import {
  Alert,
  Autocomplete,
  Badge,
  Button,
  Divider,
  FileButton,
  Group,
  Modal,
  Paper,
  Radio,
  ScrollArea,
  Select,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Download, FolderOpen, RotateCcw, Upload } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  executeActionsImport,
  exportActionsPackage,
  previewActionsImport,
  type ActionDetailDto,
  type ImportExecuteResponse,
  type ImportPreviewResponse,
  type ImportResourceDecisionDto,
} from '../../../../api/actionsAdminApi';
import { EditorModal } from '../../../../components/EditorModal';

interface ExportModalProps {
  opened: boolean;
  actions: ActionDetailDto[];
  selectedAction?: ActionDetailDto | null;
  selectedGroup?: string | null;
  onClose: () => void;
}

const UNGROUPED_SENTINEL = '__UNGROUPED__';

export function ExportActionsModal({
  opened,
  actions,
  selectedAction,
  selectedGroup,
  onClose,
}: ExportModalProps) {
  const isUngrouped =
    selectedGroup === UNGROUPED_SENTINEL ||
    (!selectedGroup && selectedAction != null && !(selectedAction.group ?? '').trim());
  const effectiveGroup = isUngrouped
    ? UNGROUPED_SENTINEL
    : (selectedGroup?.trim() || selectedAction?.group?.trim() || '');
  const groupDisplayLabel = isUngrouped ? 'Ungrouped' : effectiveGroup;

  const defaultScope: 'SelectedAction' | 'SelectedGroup' | 'AllActions' = selectedAction
    ? 'SelectedAction'
    : effectiveGroup
      ? 'SelectedGroup'
      : 'AllActions';

  const [scopeOverride, setScopeOverride] = useState<'SelectedAction' | 'SelectedGroup' | 'AllActions' | null>(null);
  const [includeTriggers, setIncludeTriggers] = useState(true);
  const [includeQueueName, setIncludeQueueName] = useState(true);
  const [includeGroup, setIncludeGroup] = useState(true);

  const handleClose = () => {
    setScopeOverride(null);
    onClose();
  };

  const scope = scopeOverride ?? defaultScope;
  const effectiveScope =
    scope === 'SelectedAction' && !selectedAction
      ? 'AllActions'
      : scope === 'SelectedGroup' && !effectiveGroup
        ? 'AllActions'
        : scope;

  const groupCount = effectiveGroup
    ? isUngrouped
      ? actions.filter((a) => !(a.group ?? '').trim()).length
      : actions.filter((a) => (a.group ?? '').trim().toLowerCase() === effectiveGroup.toLowerCase()).length
    : 0;

  const actionCount =
    effectiveScope === 'SelectedAction'
      ? selectedAction
        ? 1
        : 0
      : effectiveScope === 'SelectedGroup'
        ? groupCount
        : actions.length;

  const exportMutation = useMutation({
    mutationFn: () =>
      exportActionsPackage({
        scope: effectiveScope,
        selectedActionId: selectedAction?.id ?? null,
        selectedGroup: effectiveScope === 'SelectedGroup' ? effectiveGroup : null,
        includeTriggers,
        includeQueueName,
        includeGroup,
      }),
    onSuccess: (res) => {
      const blob = new Blob([res.json], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = res.fileName;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      URL.revokeObjectURL(url);
      notifications.show({
        title: 'Exported',
        message: `Exported ${res.actionCount} action(s) to ${res.fileName}.`,
        color: 'ptbSuccess',
      });
      handleClose();
    },
    onError: (err) =>
      notifications.show({
        title: 'Export Failed',
        message: err instanceof Error ? err.message : 'Failed to export actions.',
        color: 'ptbError',
      }),
  });

  const scopeOptions: Array<{ value: string; label: string }> = [
    ...(selectedAction ? [{ value: 'SelectedAction', label: `Selected Action: "${selectedAction.name}"` }] : []),
    ...(effectiveGroup ? [{ value: 'SelectedGroup', label: `Group: "${groupDisplayLabel}" (${groupCount} actions)` }] : []),
    { value: 'AllActions', label: `All Actions (${actions.length})` },
  ];

  return (
    <EditorModal
      opened={opened}
      title="Export Actions"
      size="md"
      pending={exportMutation.isPending}
      submitLabel="Export"
      submitLeftSection={<Download size={14} />}
      validationError={actionCount === 0 ? 'There are no actions to export for this selection.' : null}
      onClose={handleClose}
      onSubmit={() => exportMutation.mutate()}
    >
      <Stack gap="md">
        <Select
          label="Export Scope"
          data={scopeOptions}
          value={effectiveScope}
          onChange={(v) => {
            if (v === 'SelectedAction' || v === 'SelectedGroup' || v === 'AllActions') {
              setScopeOverride(v);
            }
          }}
          allowDeselect={false}
        />

        <Divider />

        <Stack gap="xs">
          <Text size="sm" fw={600}>Include in Export</Text>
          <Switch label="Triggers" checked={includeTriggers} onChange={(e) => setIncludeTriggers(e.currentTarget.checked)} />
          {includeTriggers && (
            <Alert color="ptbInfo" variant="light" py="xs">
              Export includes portable trigger definitions for commands, keywords, timer groups, and default-command events so imports can recreate or remap them safely.
            </Alert>
          )}
          <Switch label="Queue Name" checked={includeQueueName} onChange={(e) => setIncludeQueueName(e.currentTarget.checked)} />
          <Switch label="Group" checked={includeGroup} onChange={(e) => setIncludeGroup(e.currentTarget.checked)} />
        </Stack>

        <Alert color="ptbInfo" variant="light" py="xs">
          {actionCount} action(s) will be exported.
        </Alert>
      </Stack>
    </EditorModal>
  );
}

interface ImportModalProps {
  opened: boolean;
  availableQueues: string[];
  groups: string[];
  onClose: () => void;
  onImported: () => void;
}

export function ImportActionsModal({
  opened,
  availableQueues,
  groups,
  onClose,
  onImported,
}: ImportModalProps) {
  const resetFileRef = useRef<() => void>(null);
  const previewSessionRef = useRef(0);
  const [rawJson, setRawJson] = useState('');
  const [sourceLabel, setSourceLabel] = useState('');
  const [parseError, setParseError] = useState<string | null>(null);
  const [preview, setPreview] = useState<ImportPreviewResponse | null>(null);

  const [importTriggers, setImportTriggers] = useState(true);
  const [decisions, setDecisions] = useState<Record<string, { resolution: 'UseExisting' | 'CreateNew'; targetName: string }>>({});
  const [useFileQueueName, setUseFileQueueName] = useState(true);
  const [overrideQueueName, setOverrideQueueName] = useState(
    availableQueues.find((q) => q.toLowerCase() === 'default') ?? availableQueues[0] ?? 'Default',
  );
  const [useFileGroup, setUseFileGroup] = useState(true);
  const [overrideGroup, setOverrideGroup] = useState('');
  const [result, setResult] = useState<ImportExecuteResponse | null>(null);

  const resetAll = () => {
    previewSessionRef.current += 1;
    resetFileRef.current?.();
    setRawJson('');
    setSourceLabel('');
    setParseError(null);
    setPreview(null);
    setDecisions({});
    setResult(null);
  };

  const previewMutation = useMutation({
    mutationFn: (vars: { json: string; session: number }) => previewActionsImport(vars.json),
    onSuccess: (res, vars) => {
      if (previewSessionRef.current !== vars.session) return;
      setParseError(null);
      setPreview(res);
      setImportTriggers(res.fileHasTriggers);
      setUseFileQueueName(res.fileHasQueueNames);
      setUseFileGroup(res.fileHasGroups);
      setResult(null);

      const initialDecisions: Record<string, { resolution: 'UseExisting' | 'CreateNew'; targetName: string }> = {};
      for (const plan of res.resourcePlans) {
        initialDecisions[plan.key] = {
          resolution: plan.defaultResolution === 'CreateNew' ? 'CreateNew' : 'UseExisting',
          targetName: plan.suggestedTargetName,
        };
      }
      setDecisions(initialDecisions);
    },
    onError: (err, vars) => {
      if (previewSessionRef.current !== vars.session) return;
      setPreview(null);
      setParseError(err instanceof Error ? err.message : 'Failed to parse actions package.');
    },
  });

  const handleFilePicked = async (file: File | null) => {
    if (!file) return;
    const session = ++previewSessionRef.current;
    try {
      const text = await file.text();
      if (previewSessionRef.current !== session) return;
      setRawJson(text);
      setSourceLabel(file.name);
      previewMutation.mutate({ json: text, session });
    } catch (err) {
      if (previewSessionRef.current !== session) return;
      setParseError(err instanceof Error ? err.message : `Error reading file '${file.name}'.`);
    }
  };

  const blockingIssues = useMemo(() => {
    if (!preview || !importTriggers) return [];
    const issues: string[] = [];
    for (const plan of preview.resourcePlans) {
      const dec = decisions[plan.key];
      const resolution = dec?.resolution ?? (plan.defaultResolution === 'CreateNew' ? 'CreateNew' : 'UseExisting');
      const targetName = (dec?.targetName ?? plan.suggestedTargetName).trim();
      if (!plan.canCreate && !plan.hasExisting) {
        issues.push(plan.missingMessage);
      } else if (plan.canCreate && (resolution === 'CreateNew' || !plan.hasExisting) && !targetName) {
        issues.push(`${plan.displayTypeLabel} '${plan.sourceName}' needs a name before it can be created.`);
      }
    }
    return issues;
  }, [preview, importTriggers, decisions]);

  const executeMutation = useMutation({
    mutationFn: () => {
      const decisionList: ImportResourceDecisionDto[] = (preview?.resourcePlans ?? []).map((plan) => {
        const dec = decisions[plan.key];
        return {
          resourceType: plan.resourceType,
          sourceName: plan.sourceName,
          resolution: dec?.resolution ?? (plan.defaultResolution === 'CreateNew' ? 'CreateNew' : 'UseExisting'),
          targetName: dec?.targetName?.trim() || plan.suggestedTargetName,
        };
      });
      return executeActionsImport({
        json: rawJson,
        importTriggers,
        useFileQueueName,
        overrideQueueName,
        useFileGroup,
        overrideGroup,
        decisions: decisionList,
      });
    },
    onSuccess: (res) => {
      setResult(res);
      if (res.importedCount > 0) {
        onImported();
      }
    },
    onError: (err) =>
      notifications.show({
        title: 'Import Failed',
        message: err instanceof Error ? err.message : 'Failed to import actions.',
        color: 'ptbError',
      }),
  });

  const queueOptions = Array.from(
    new Set([...(availableQueues.length > 0 ? availableQueues : ['Default']), overrideQueueName]),
  );

  return (
    <Modal
      closeOnClickOutside={!executeMutation.isPending}
      closeOnEscape={!executeMutation.isPending}
      withCloseButton={!executeMutation.isPending}
      opened={opened}
      onClose={() => {
        resetAll();
        onClose();
      }}
      title="Import Actions"
      centered
      size="lg"
    >
      <ScrollArea.Autosize mah="75vh" pr="xs">
        <Stack gap="md">
          {!preview ? (
            <Stack gap="sm">
              <Text size="sm">
                Choose a JSON action export. The wizard will walk through trigger conflicts before anything is imported.
              </Text>
              <Group>
                <FileButton resetRef={resetFileRef} accept=".json" onChange={(f) => void handleFilePicked(f)}>
                  {(props) => (
                    <Button {...props} variant="outline" leftSection={<FolderOpen size={15} />} loading={previewMutation.isPending}>
                      Select File
                    </Button>
                  )}
                </FileButton>
              </Group>
              {parseError && <Alert color="ptbError" variant="light">{parseError}</Alert>}
            </Stack>
          ) : (
            <Stack gap="md">
              <Alert color="ptbInfo" variant="light" py="xs">
                Loaded <strong>{preview.actionCount}</strong> action(s) from <strong>{sourceLabel || 'package'}</strong>, exported on{' '}
                {new Date(preview.exportedAtUtc).toLocaleString()}.
              </Alert>

              {/* Step 1: Review Triggers */}
              <Paper withBorder p="sm" radius="sm">
                <Stack gap="sm">
                  <Text size="sm" fw={700}>Step 1: Review Triggers</Text>
                  {preview.fileHasTriggers ? (
                    <>
                      <Switch
                        label="Import triggers from this package"
                        checked={importTriggers}
                        onChange={(e) => setImportTriggers(e.currentTarget.checked)}
                      />
                      {importTriggers && (
                        preview.resourcePlans.length === 0 ? (
                          <Alert color="ptbSuccess" variant="light" py="xs">
                            All trigger types in this package are portable without extra decisions.
                          </Alert>
                        ) : (
                          <Stack gap="xs">
                            <Text size="xs" c="dimmed">
                              Resolve matching commands, keywords, timer groups, and default commands before import.
                            </Text>
                            {preview.resourcePlans.map((plan) => {
                              const dec = decisions[plan.key] ?? {
                                resolution: plan.defaultResolution === 'CreateNew' ? 'CreateNew' : 'UseExisting',
                                targetName: plan.suggestedTargetName,
                              };
                              const needsAttention = !plan.canCreate && !plan.hasExisting;
                              const usingExisting = plan.hasExisting && dec.resolution === 'UseExisting';
                              return (
                                <Paper key={plan.key} withBorder p="xs" radius="xs">
                                  <Stack gap="xs">
                                    <Group justify="space-between" wrap="wrap">
                                      <div>
                                        <Text size="sm" fw={600}>{plan.sourceName}</Text>
                                        <Text size="xs" c="dimmed">
                                          {plan.displayTypeLabel} used by {plan.usageCount} trigger(s)
                                        </Text>
                                      </div>
                                      <Badge size="sm" color={needsAttention ? 'ptbError' : usingExisting ? 'ptbSuccess' : 'ptbInfo'}>
                                        {needsAttention ? 'Needs attention' : usingExisting ? 'Using existing' : 'Will create'}
                                      </Badge>
                                    </Group>

                                    {plan.hasExisting && plan.canCreate ? (
                                      <>
                                        <Radio.Group
                                          value={dec.resolution}
                                          onChange={(val) =>
                                            setDecisions((prev) => ({
                                              ...prev,
                                              [plan.key]: {
                                                resolution: val === 'CreateNew' ? 'CreateNew' : 'UseExisting',
                                                targetName: dec.targetName || plan.suggestedTargetName,
                                              },
                                            }))
                                          }
                                        >
                                          <Stack gap={4}>
                                            <Radio value="UseExisting" size="xs" label={`Use existing ${plan.displayTypeLabel.toLowerCase()} '${plan.sourceName}'`} />
                                            <Radio value="CreateNew" size="xs" label="Create imported copy" />
                                          </Stack>
                                        </Radio.Group>
                                        {dec.resolution === 'CreateNew' && (
                                          <TextInput
                                            size="xs"
                                            label="New name"
                                            value={dec.targetName}
                                            onChange={(e) => {
                                              const val = e.currentTarget.value;
                                              setDecisions((prev) => ({
                                                ...prev,
                                                [plan.key]: { ...dec, targetName: val },
                                              }));
                                            }}
                                          />
                                        )}
                                      </>
                                    ) : plan.canCreate ? (
                                      <Alert color="ptbInfo" variant="light" py="xs">
                                        This {plan.displayTypeLabel.toLowerCase()} will be created as &apos;{dec.targetName}&apos;.
                                      </Alert>
                                    ) : plan.hasExisting ? (
                                      <Alert color="ptbSuccess" variant="light" py="xs">
                                        This package will use the existing {plan.displayTypeLabel.toLowerCase()} &apos;{plan.sourceName}&apos;.
                                      </Alert>
                                    ) : (
                                      <Alert color="ptbError" variant="light" py="xs">{plan.missingMessage}</Alert>
                                    )}
                                  </Stack>
                                </Paper>
                              );
                            })}
                          </Stack>
                        )
                      )}
                    </>
                  ) : (
                    <Alert color="ptbInfo" variant="light" py="xs">This package does not contain triggers.</Alert>
                  )}
                </Stack>
              </Paper>

              {/* Step 2: Queue & Group Defaults */}
              <Paper withBorder p="sm" radius="sm">
                <Stack gap="sm">
                  <Text size="sm" fw={700}>Step 2: Choose Queue and Group Defaults</Text>

                  <Stack gap="xs">
                    <Text size="xs" fw={600} c="dimmed">Queue Name</Text>
                    {preview.fileHasQueueNames ? (
                      <Radio.Group value={useFileQueueName ? 'file' : 'override'} onChange={(v) => setUseFileQueueName(v === 'file')}>
                        <Stack gap={4}>
                          <Radio value="file" size="xs" label="Use queue name from package" />
                          <Radio value="override" size="xs" label="Override all with:" />
                        </Stack>
                      </Radio.Group>
                    ) : (
                      <Text size="xs" c="dimmed">Package does not include queue names. Select a queue for all imported actions.</Text>
                    )}
                    {(!useFileQueueName || !preview.fileHasQueueNames) && (
                      <Select size="xs" label="Queue Name" data={queueOptions} value={overrideQueueName} onChange={(v) => v && setOverrideQueueName(v)} />
                    )}
                  </Stack>

                  <Divider />

                  <Stack gap="xs">
                    <Text size="xs" fw={600} c="dimmed">Group</Text>
                    {preview.fileHasGroups ? (
                      <Radio.Group value={useFileGroup ? 'file' : 'override'} onChange={(v) => setUseFileGroup(v === 'file')}>
                        <Stack gap={4}>
                          <Radio value="file" size="xs" label="Use group from package" />
                          <Radio value="override" size="xs" label="Override all with:" />
                        </Stack>
                      </Radio.Group>
                    ) : (
                      <Text size="xs" c="dimmed">Package does not include groups. Optionally assign a group to all imported actions.</Text>
                    )}
                    {(!useFileGroup || !preview.fileHasGroups) && (
                      <Autocomplete size="xs" label="Group (optional)" data={groups} value={overrideGroup} onChange={setOverrideGroup} />
                    )}
                  </Stack>
                </Stack>
              </Paper>

              {/* Step 3: Import */}
              <Paper withBorder p="sm" radius="sm">
                <Stack gap="xs">
                  <Text size="sm" fw={700}>Step 3: Import</Text>
                  {blockingIssues.length > 0 && (
                    <Alert color="ptbError" variant="light" py="xs">
                      {blockingIssues.map((issue, i) => <div key={i}>{issue}</div>)}
                    </Alert>
                  )}
                  {result && result.errors.length > 0 && (
                    <Alert color="ptbError" variant="light" py="xs">
                      {result.errors.map((err, i) => <div key={i}>{err}</div>)}
                    </Alert>
                  )}
                  {result && result.importedCount > 0 && (
                    <Alert color="ptbSuccess" variant="light" py="xs">
                      {result.importedCount} action(s) imported successfully.
                      {result.relinkCount > 0 ? ` ${result.relinkCount} Execute Action link(s) resolved automatically by name.` : ''}
                    </Alert>
                  )}
                  {!result && (
                    <Group>
                      <Button size="xs" variant="subtle" leftSection={<RotateCcw size={13} />} onClick={resetAll}>
                        Choose Different Source
                      </Button>
                    </Group>
                  )}
                </Stack>
              </Paper>
            </Stack>
          )}

          <Group justify="flex-end" pt="xs">
            <Button variant="default" disabled={executeMutation.isPending} onClick={() => { resetAll(); onClose(); }}>
              Cancel
            </Button>
            {preview && (!result || result.importedCount === 0) && (
              <Button
                leftSection={<Upload size={14} />}
                loading={executeMutation.isPending}
                disabled={blockingIssues.length > 0}
                onClick={() => executeMutation.mutate()}
              >
                Import
              </Button>
            )}
            {result && result.importedCount > 0 && (
              <Button color="ptbSuccess" onClick={() => { resetAll(); onClose(); }}>
                Done
              </Button>
            )}
          </Group>
        </Stack>
      </ScrollArea.Autosize>
    </Modal>
  );
}
