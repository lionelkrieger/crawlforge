import type { EntityId } from '../common/primitives';

/** Null or absent inherits client defaults; an empty list explicitly overrides them. */
export interface ClientContextValues {
  readonly ga4MeasurementIds?: readonly string[] | null;
  readonly gtmContainerIds?: readonly string[] | null;
  readonly consentPlatform?: string | null;
  readonly brandNameVariants?: readonly string[] | null;
  readonly targetLocale?: string | null;
  readonly targetLanguage?: string | null;
  readonly reportClientName?: string | null;
  readonly reportLogoFile?: string | null;
}

export interface ClientContextWriteRequest {
  readonly name: string;
  readonly defaults?: ClientContextValues | null;
}

export interface ClientContext {
  readonly id: EntityId;
  readonly name: string;
  readonly defaults: ClientContextValues;
}

export interface ProjectClientContextWriteRequest {
  readonly clientContextId?: EntityId | null;
  readonly overrides?: ClientContextValues | null;
}

export interface ProjectClientContext {
  readonly projectId: EntityId;
  readonly clientContextId?: EntityId | null;
  readonly overrides: ClientContextValues;
  readonly effective: ClientContextValues;
}
