import { useDebouncedValue } from '@mantine/hooks';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import {
  previewSubAction,
  type AvailableVariableDto,
  type SubActionPreviewRequest,
  type SubActionUIFieldDto,
} from '../../../../../api/actionsAdminApi';

const MAX_PREVIEW_VALUES = 30;
const MAX_PREVIEW_TEXT = 4000;

export function hasDynamicContent(value: string): boolean {
  return value.includes('%') || value.includes('$');
}

export function referencedVariables(...texts: string[]): string[] {
  const found = new Set<string>();
  for (const t of texts) {
    for (const m of t.matchAll(/%([A-Za-z0-9_.]+)%/g)) {
      found.add(m[1]);
    }
  }
  return [...found];
}

export function sampleVariables(variables: AvailableVariableDto[]): Record<string, string> {
  const sample: Record<string, string> = {};
  for (const v of variables) {
    if (!v.name.startsWith('$') && v.exampleValue) {
      sample[v.name] = v.exampleValue;
    }
  }
  return sample;
}

interface PreviewInput {
  enabled: boolean;
  values: Record<string, string>;
  variables: Record<string, string>;
  condition?: { left: string; operator: string; right: string } | null;
}

export function useSubActionPreview({ enabled, values, variables, condition }: PreviewInput) {
  const request = useMemo<SubActionPreviewRequest | null>(() => {
    const dynamic = Object.entries(values)
      .filter(([, v]) => v.length <= MAX_PREVIEW_TEXT && hasDynamicContent(v))
      .slice(0, MAX_PREVIEW_VALUES);
    const cond =
      condition && condition.operator && condition.left.length <= MAX_PREVIEW_TEXT && condition.right.length <= MAX_PREVIEW_TEXT
        ? { left: condition.left, operator: condition.operator, right: condition.right }
        : null;
    if (dynamic.length === 0 && !cond) return null;
    return { values: Object.fromEntries(dynamic), variables, condition: cond };
  }, [condition, values, variables]);

  const signature = request ? JSON.stringify(request) : '';
  const [debounced] = useDebouncedValue(signature, 400);

  // No AbortSignal: POST bodies must not be aborted mid-flight.
  return useQuery({
    queryKey: ['admin-subaction-preview', debounced],
    queryFn: () => previewSubAction(JSON.parse(debounced) as SubActionPreviewRequest),
    enabled: enabled && debounced !== '',
    placeholderData: keepPreviousData,
    staleTime: 30_000,
    retry: false,
  });
}

export const IF_ELSE_PROPS = new Set(['LeftValue', 'Operator', 'RightValue']);

interface EditorPreviewInput {
  enabled: boolean;
  fields: SubActionUIFieldDto[];
  values: Record<string, unknown>;
  variables: AvailableVariableDto[];
  isIfElse: boolean;
  conditionTestValues: Record<string, string>;
}

export function useEditorPreview({ enabled, fields, values, variables, isIfElse, conditionTestValues }: EditorPreviewInput) {
  const textValues = useMemo(() => {
    const out: Record<string, string> = {};
    for (const f of fields) {
      if ((f.fieldType === 'Text' || f.fieldType === 'TextArea') && !(isIfElse && IF_ELSE_PROPS.has(f.propertyName))) {
        const v = values[f.propertyName];
        if (typeof v === 'string') out[f.propertyName] = v;
      }
    }
    return out;
  }, [fields, isIfElse, values]);

  const conditionLeft = String(values.LeftValue ?? '');
  const conditionRight = String(values.RightValue ?? '');
  const conditionOperator = String(values.Operator ?? 'Equals');

  const conditionVariables = useMemo(
    () => (isIfElse ? referencedVariables(conditionLeft, conditionRight) : []),
    [conditionLeft, conditionRight, isIfElse],
  );

  const previewVariables = useMemo(() => {
    const sample = sampleVariables(variables);
    for (const name of conditionVariables) {
      const override = conditionTestValues[name];
      if (override) sample[name] = override;
    }
    return sample;
  }, [conditionTestValues, conditionVariables, variables]);

  const previewCondition = useMemo(
    () =>
      isIfElse && (conditionLeft.trim() || conditionRight.trim())
        ? { left: conditionLeft, operator: conditionOperator, right: conditionRight }
        : null,
    [conditionLeft, conditionOperator, conditionRight, isIfElse],
  );

  const previewQuery = useSubActionPreview({ enabled, values: textValues, variables: previewVariables, condition: previewCondition });

  return { textValues, conditionLeft, conditionRight, conditionOperator, conditionVariables, previewCondition, previewQuery };
}
