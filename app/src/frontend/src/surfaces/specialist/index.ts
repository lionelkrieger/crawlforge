/**
 * Specialist surface barrel (UI-16; WP-12-17 slice-V1 wiring).
 *
 * Single mount point for the specialist report surfaces. Slice V1 mounts the
 * Accessibility and Performance / Core Web Vitals surfaces here; later slices
 * extend it (the WAF specialist entry arrives with WP-12-18 in slice V2).
 *
 * @module surfaces/specialist
 */

export * from './accessibility';
export * from './performance';
// WP-12-18 (WP-12-07 §4.4): extraction/search/snippet specialists (UI-16) and
// the UI-19 selector rule builder.
export * from './extraction';
