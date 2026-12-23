/**
 * Sample report plugin entry (local, sandboxed, zero network).
 *
 * Uses only the host-exposed capability surface (FS-CRAWL-002 §6.4):
 * registerTab, subscribe and the lifecycle hook dispatcher. The host renders
 * this file inside a sandbox="allow-scripts" frame; nothing here reaches the
 * backend, the filesystem or another plugin.
 */
(function () {
  'use strict';

  var state = { completed: [], lastSummary: null };
  window.__sampleReport = state;

  window.cf.onHook(function (hook, context) {
    if (hook === 'onLoad') {
      window.cf.registerTab('sample-report-tab');
      window.cf.subscribe();
      return;
    }
    if (hook === 'onTabActivate') {
      document.body.textContent = state.lastSummary
        ? 'Last completed audit: ' + state.lastSummary
        : 'No audit completed yet' + (context && context.activeAuditId ? ' (active: ' + context.activeAuditId + ')' : '');
      return;
    }
    if (hook === 'onCrawlComplete' && context) {
      var summary = {
        auditId: context.auditId,
        counters: context.finalCounters,
        reportReady: context.reportReady
      };
      state.completed.push(summary);
      state.lastSummary = context.auditId;
      document.body.textContent = 'Crawl complete: ' + context.auditId + ' (report ready: ' + context.reportReady + ')';
    }
  });
})();
