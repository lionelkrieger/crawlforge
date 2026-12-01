# WP-11-04 → WP-11-05 mounting hand-off (wave 11B → 11C)

Builder `cf-wp-11-04` (D-028 R7 editor + explorer seam owner). Everything here codes
against the **locked** WP-11-A1/A2 frontend contracts; no `src/contracts/` shape was
edited. WP-11-05 owns `App.tsx` / `store/` / `shell/` mounting and the click-discovery
producer dispatch (`Host/Execution/`). This note is the precise wiring contract.

## 1. What is already live (no WP-11-05 mount needed)

| Surface | Component | Existing mount | Status |
|---|---|---|---|
| UI-04 "Click discovery and site types" tab | `ClickDiscoveryPanel` (`surfaces/project/editorPanels.tsx`) | `ConfigurationEditor` → `shell/HubDashboard.tsx` (create-project modal) + `surfaces/project/ConfigurationsList.tsx` (open/new config) | **Live** — the CR-022 placeholder was replaced in-place; the 13 verbatim tab labels and `config-panel-*` testids are unchanged. |
| UI-04 "Consent states" tab | `ConsentPanel` (`surfaces/project/editorPanels.tsx`) | same | **Live** — detection bools + state definitions + platform selectors + sampling. |
| UI-13 per-page non-crawlable navigation | `NavigationInventorySection` mounted inside `surfaces/explorers/urls/UrlDetailPanel.tsx` | `UrlExplorer` (existing report-window URL drill-down) | **Live** — fetches `audits.getNavigationInventory` through the panel's resolved client, filters to `detail.canonicalUrl`. Degrades honestly when no client. |
| UI-13 "discovered by click" badge | `UrlDetailPanel` header | same | **Live** — shows when `detail.discoverySource === 'click'`. |

The form round-trip flows through the **existing** `configurationFromWire` /
`configurationToCreateRequest` / `configurationToUpdateRequest`
(`surfaces/project/configurationModel.ts`), which now carry `hashRouteMode`,
`clickDiscovery` and `consent.consentStates`. The shell already calls these on
open/create/update, so the carriers persist with no new store action.

### Carrier semantics WP-11-05 must preserve
- `hashRouteMode` (bool|null): null/absent = **off** (spec baseline). The editor emits the effective boolean.
- `clickDiscovery` {enabled, perPageClickBudget, safetyExclusions}: a fully-default group emits **null** → PRESERVES the stored behavior document (D-028 R4). `safetyExclusions` is the user **extension** list; the built-in destructive floor (`BUILT_IN_SAFETY_EXCLUSIONS`, 30 patterns) always applies and is never removable. `[]` clears stored extensions.
- `consent.consentStates` {states, platformSelectors, sampleSize, sampleEveryUrl}: absent/null **PRESERVES** the stored `consent_states_json` (D-029 — differs from `beaconPatterns` null-clears). The editor merges the normalized states group back under `consent`, preserving the two detection bools + `beaconPatterns`.

## 2. What WP-11-05 must mount (new standalone specialist views)

Per D-028 R11 these mount **standalone** — no `ExplorerId` union change, no
`explorers/index.ts` edit required (import from the `surfaces/sitetypes` barrel).

### 2a. UI-12 — audit-wide non-crawlable navigation (CAP-A-X17)
```tsx
import { NavigationInventoryPanel, loadNavigationInventory } from '../surfaces/sitetypes';
// in a report-window specialist view / issue-explorer tab:
const rows = await loadNavigationInventory(useShell().services.api, auditId); // null = unavailable
<NavigationInventoryPanel rows={rows ?? []} showPage title="Non-crawlable navigation" />
```
- Props: `rows: readonly NavigationInventoryRow[]`, `loading?`, `error?`, `showPage?` (true for audit-wide), `title?`, `emptyMessage?`, `testId?` (default `navigation-inventory`).
- Data: `loadNavigationInventory(api, auditId, signal?)` pages the locked route to the server total; returns `null` on first-page failure. Bind it to a store action or call directly; **no new hub event**.
- Rows carry producer reasons (postback / click-only / discovered-by-click / never-triggered destructive); badges are classified by `classifyNavigationReason`.
- Suggested testid for the walker: `navigation-inventory` (root), `navigation-inventory-row`.

### 2b. UI-16 — Analytics and tagging: site-type & consent findings (CAP-A-X19 / CAP-H-X06; also CAP-B-X03 / CAP-A-X18)
```tsx
import { SiteTypeFindingsPanel } from '../surfaces/sitetypes';
// findings already fetched by the issue explorer / report store:
<SiteTypeFindingsPanel findings={findings} onOpenUrl={(urlId) => navigation.openUrl(auditId, urlId)} />
```
- Props: `findings: readonly Finding[]`, `filterToSiteTypes?` (default true → keeps `spa.hash-route`, `redirect.client-side`, `navigation.postback`, `performance.viewstate-weight`, `render.service-worker-registered`, `indexability.soft-404`, `analytics.consent-mode-missing`), `title?`, `onOpenUrl?(urlId)`, `testId?` (default `site-type-findings`).
- For the **Analytics and tagging** consent view, pass `title="Consent & tagging"` and either pre-filter `findings` to `analytics.consent-mode-missing` or rely on the default site-type filter.
- The generic `IssueExplorer` (UI-12) already lists these findings once the backend emits them; this panel is the focused, evidence-rich view (snippet / selector / details + affected-URL drill-down).
- Suggested testid: `site-type-findings` (root), `site-type-findings-finding`, `site-type-findings-open-url`.

## 3. Producer dependency (WP-11-05)
The read route `audits.getNavigationInventory` (WP-11-A1) projects stored
`ContentArtifactKind.NavigationInventory` artifacts. Those artifacts are persisted by
the click-discovery producer (`ClickDiscoveryEngine`, WP-11-02) dispatched at the engine
call site (WP-11-05 `Host/Execution/`) and the postback detector (WP-11-01). Until WP-11-05
wires the dispatch + artifact persistence, the inventory views render their honest empty
state. The frontend is ready; no frontend change is needed when the producer lands.

## 4. Testid catalog (UI walker)
- UI-04 click tab: `config-panel-click-discovery`, `config-click-discovery-enabled`, `config-click-budget`, `config-safety-builtin` (+`-chip`), `config-safety-exclusions`, `config-hash-route-mode`, `config-site-type-rules` (+`config-site-type-rule` rows), `config-viewstate-threshold` (disabled, phase 12).
- UI-04 consent tab: `config-panel-consent`, `config-consent-mode-v2`, `config-beacon-detection`, `config-consent-states` (+`config-consent-state-none|accepted|rejected`), `config-consent-platforms` (+`-add`, `-name-{i}`, `-accept-{i}`, `-reject-{i}`, `-remove-{i}`), `config-consent-sample-every`, `config-consent-sample-size`.
- UI-13: `url-detail-navigation` (+`-row`, `-control`, `-reason`), `url-detail-navigation-unavailable`, `url-detail-discovery-click`.
- UI-12/16: `navigation-inventory`, `site-type-findings` (see §2).

## 5. Notes / discoveries
- **D-033 (Tier-2, ruled):** the locked A1 wire carries only `hashRouteMode` as a site-type toggle. The other §7.19 rules are always-on detections shown read-only; the ViewState threshold stays a CR-022 disabled-with-note control (phase-12 Thresholds). No wire shape was invented.
- **Path correction:** the ledger/owned_path listed `explorers/UrlDetailPanel.tsx`; the real file is `explorers/urls/UrlDetailPanel.tsx` (the only one). Lead corrected the ledger; that file is the seam edited here.
- No `App.tsx` / `store/` / `shell/` / `explorers/index.ts` / `ExplorerId` edits were made (WP-11-05 seam).