/**
 * SitemapSeedsWireConformanceTests (WP-12-20 contract test).
 *
 * Real producer → real consumer: the UI-04 Directives seed editor (real form
 * model) emits the top-level `sitemapSeeds` wire member through the real
 * configuration write payload builder and the real typed loopback client
 * (frozen route catalog + JSON serializer); the real read path maps the Api
 * DTO back into the form. `sitemapSeeds` is the shared behaviour-document
 * member the backend persists into crawl_configurations.scope_rules_json
 * (WP-12-A1) and the sitemap ingestor consumes as ConfiguredSitemapSeeds.
 * Only the network transport is faked.
 */

import { describe, expect, it } from 'vitest';
import {
  addSitemapSeed,
  configurationFormErrors,
  configurationFromWire,
  configurationToCreateRequest,
  configurationToUpdateRequest,
  defaultConfigurationForm,
  removeSitemapSeed,
  sitemapSeedErrors,
  updateSitemapSeed,
  validateSitemapSeed,
  type ConfigurationFormValue,
  type ConfigurationWireDto
} from '../../../src/frontend/src/surfaces/project/configurationModel';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import { fakeFetch } from './helpers';

/**
 * GET /api/configurations/{id} response `data` (AuditConfigurationWire,
 * camelCase, nulls preserved) for a configuration whose behaviour document
 * stores both WP-12-A1 members. Shapes match ProjectWireMapper.ToConfiguration.
 */
const PRODUCER_CONFIGURATION_JSON = `{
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
  "contentScope": null,
  "rewrite": null,
  "consent": null,
  "zoneWeights": null,
  "robotsPolicy": "skip-host",
  "sitemapSeeds": ["http://127.0.0.1:47311/sitemap.xml", "http://127.0.0.1:47311/sitemap-pages.xml"]
}`;

function producerConfiguration(): ConfigurationWireDto {
  return JSON.parse(PRODUCER_CONFIGURATION_JSON) as ConfigurationWireDto;
}

describe('SitemapSeedsWireConformanceTests', () => {
  describe('producer → consumer wire mapping', () => {
    it('reads the Api member into the form and emits it back top-level', () => {
      const form = configurationFromWire(producerConfiguration());
      expect(form.sitemapSeeds).toEqual([
        'http://127.0.0.1:47311/sitemap.xml',
        'http://127.0.0.1:47311/sitemap-pages.xml'
      ]);

      const payload = configurationToUpdateRequest(form);
      const json = JSON.parse(JSON.stringify(payload)) as Record<string, unknown>;
      expect(json.sitemapSeeds).toEqual([
        'http://127.0.0.1:47311/sitemap.xml',
        'http://127.0.0.1:47311/sitemap-pages.xml'
      ]);
      // Behaviour-document members travel as TOP-LEVEL request fields; the
      // backend merges them into scope_rules_json (never a nested duplicate).
      expect(json.scopeRules as Record<string, unknown>).not.toHaveProperty('sitemapSeeds');
    });

    it('round-trips through the real read path', () => {
      const emitted = JSON.parse(JSON.stringify(configurationToUpdateRequest(configurationFromWire(producerConfiguration())))) as ConfigurationWireDto;
      const reread = configurationFromWire(emitted);
      expect(reread.sitemapSeeds).toEqual(configurationFromWire(producerConfiguration()).sitemapSeeds);
    });

    it('null preserves the stored member while [] clears it', () => {
      const untouched = defaultConfigurationForm('http://127.0.0.1:47311/');
      expect(untouched.sitemapSeeds).toBeNull();
      expect(JSON.parse(JSON.stringify(configurationToUpdateRequest(untouched))).sitemapSeeds).toBeNull();

      const cleared: ConfigurationFormValue = { ...untouched, sitemapSeeds: [] };
      expect(JSON.parse(JSON.stringify(configurationToUpdateRequest(cleared))).sitemapSeeds).toEqual([]);
      expect(JSON.parse(JSON.stringify(configurationToCreateRequest(cleared))).sitemapSeeds).toEqual([]);
    });
  });

  describe('seed editor model (add / edit / remove)', () => {
    it('adds, edits and removes rows immutably', () => {
      const added = addSitemapSeed(null);
      expect(added).toEqual(['']);
      const edited = updateSitemapSeed(added, 0, 'https://example.com/sitemap.xml');
      expect(edited).toEqual(['https://example.com/sitemap.xml']);
      const appended = addSitemapSeed(edited, 'https://example.com/news.xml');
      expect(appended).toEqual(['https://example.com/sitemap.xml', 'https://example.com/news.xml']);
      expect(removeSitemapSeed(appended, 0)).toEqual(['https://example.com/news.xml']);
      // Removing the last row is an explicit clear, never "untouched".
      expect(removeSitemapSeed(['https://example.com/news.xml'], 0)).toEqual([]);
      expect(appended).toEqual(['https://example.com/sitemap.xml', 'https://example.com/news.xml']);
    });

    it('validates absolute http(s) URLs exactly like the backend rule', () => {
      expect(validateSitemapSeed('http://127.0.0.1:47311/sitemap.xml')).toBeNull();
      expect(validateSitemapSeed('https://example.com/sitemap.xml')).toBeNull();
      expect(validateSitemapSeed('')).toMatch(/Enter a sitemap URL/);
      expect(validateSitemapSeed('example.com/sitemap.xml')).toMatch(/absolute http or https/);
      expect(validateSitemapSeed('ftp://example.com/sitemap.xml')).toMatch(/absolute http or https/);
      expect(sitemapSeedErrors(['https://example.com/sitemap.xml', 'nope'])).toEqual([null, 'Must be an absolute http or https URL.']);
      const errors = configurationFormErrors({ ...defaultConfigurationForm('http://127.0.0.1:47311/'), sitemapSeeds: ['nope'] });
      expect(errors['sitemapSeeds[0]']).toMatch(/absolute http or https/);
    });
  });

  describe('real typed client (route catalog + serializer)', () => {
    it('serializes the member onto PUT /api/configurations/{id}', async () => {
      const { fetchLike, calls } = fakeFetch({ '/configurations': () => ({ data: { id: '7' } }) });
      const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:5000', fetch: fetchLike });
      const form = configurationFromWire(producerConfiguration());
      const payload = configurationToUpdateRequest(form);
      await api.request('configurations.update', { params: { id: '7' }, body: payload });

      expect(calls).toHaveLength(1);
      expect(calls[0].method).toBe('PUT');
      expect(calls[0].url).toBe('http://127.0.0.1:5000/api/configurations/7');
      const sent = JSON.parse(calls[0].body ?? '{}') as Record<string, unknown>;
      expect(sent.sitemapSeeds).toEqual(form.sitemapSeeds);
    });
  });
});
