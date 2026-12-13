/**
 * RobotsPolicyConfigConformanceTests (WP-12-20 contract test).
 *
 * Real producer → real consumer: the UI-04 robots-policy selector (real form
 * model) emits the locked `robotsPolicy` token through the real configuration
 * write payload builder and the real typed loopback client; the real read path
 * maps the Api DTO back. The token is the shared behaviour-document member
 * (`robotsPolicy`) persisted into crawl_configurations.scope_rules_json
 * (WP-12-A1) and read by the robots cache policy (§4.4.1). Only the network
 * transport is faked.
 */

import { describe, expect, it } from 'vitest';
import {
  ROBOTS_POLICY_OPTIONS,
  configurationFromWire,
  configurationToUpdateRequest,
  robotsPolicyFromWire,
  type ConfigurationWireDto
} from '../../../src/frontend/src/surfaces/project/configurationModel';
import {
  ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES,
  isRobotsUnreachablePolicyWire
} from '../../../src/frontend/src/contracts/api/vocabulary';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import { fakeFetch } from './helpers';

/** AuditConfigurationWire JSON as the Api serializes it (ProjectWireMapper.ToConfiguration). */
function producerConfiguration(robotsPolicy: string | null): ConfigurationWireDto {
  return JSON.parse(`{
    "id": "7",
    "projectId": "3",
    "name": "Robots-resilient crawl",
    "description": null,
    "createdAt": "2026-12-13T09:00:00Z",
    "updatedAt": "2026-12-13T09:30:00Z",
    "startUrls": ["http://127.0.0.1:47311/"],
    "limits": { "maxUrls": null, "maxDepth": null, "maxDurationSeconds": null, "maxResponseBytes": null },
    "aimd": { "initialRateR0": 2.0, "alpha": 0.5, "beta": 0.5, "kappa": 4, "ewmaTtfbWeight": 0.2 },
    "rendering": { "enabled": false, "deviceProfile": null, "infiniteScroll": false, "captureConsole": false },
    "respectRobotsTxt": true,
    "virtualRobotsTxt": null,
    "robotsPolicy": ${JSON.stringify(robotsPolicy)},
    "sitemapSeeds": null
  }`) as ConfigurationWireDto;
}

describe('RobotsPolicyConfigConformanceTests', () => {
  it('locks the two wire tokens to the vocabulary mirror', () => {
    expect(ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES).toEqual(['crawl-and-flag', 'skip-host']);
    for (const token of ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES) {
      expect(isRobotsUnreachablePolicyWire(token)).toBe(true);
    }
    expect(ROBOTS_POLICY_OPTIONS.map((option) => option.value)).toEqual([...ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES]);
    expect(isRobotsUnreachablePolicyWire('crawlandflag')).toBe(false);
  });

  it('round-trips every token and preserves null/unknown as the default', () => {
    for (const token of ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES) {
      const form = configurationFromWire(producerConfiguration(token));
      expect(form.robotsPolicy).toBe(token);
      expect(JSON.parse(JSON.stringify(configurationToUpdateRequest(form))).robotsPolicy).toBe(token);
    }
    expect(robotsPolicyFromWire(null)).toBeNull();
    expect(robotsPolicyFromWire(undefined)).toBeNull();
    expect(robotsPolicyFromWire('allow-everything')).toBeNull();
    expect(robotsPolicyFromWire('SKIP-HOST')).toBeNull();
    expect(configurationFromWire(producerConfiguration(null)).robotsPolicy).toBeNull();
  });

  it('serializes the token onto PUT /api/configurations/{id} through the real client', async () => {
    const { fetchLike, calls } = fakeFetch({ '/configurations': () => ({ data: { id: '7' } }) });
    const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:5000', fetch: fetchLike });
    const form = configurationFromWire(producerConfiguration('skip-host'));
    await api.request('configurations.update', { params: { id: '7' }, body: configurationToUpdateRequest(form) });
    expect(calls).toHaveLength(1);
    expect(JSON.parse(calls[0].body ?? '{}').robotsPolicy).toBe('skip-host');
  });
});
