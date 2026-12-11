import type { components } from './schema';

export type ApiSchemas = components['schemas'];
export type ApiSchema<K extends keyof ApiSchemas> = ApiSchemas[K];

// Narrows generated fields (for example a C# string that only ever holds a few values) without losing the rest of the schema.
export type ApiSchemaWith<K extends keyof ApiSchemas, O extends Partial<Record<keyof ApiSchemas[K], unknown>>> = Omit<
  ApiSchemas[K],
  keyof O
> &
  O;
