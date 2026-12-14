// @vitest-environment jsdom
/**
 * VisualizationWorkbench component proofs (WP-12-15, UI-14):
 *  - whole-graph aggregates render above the views;
 *  - link / relationship / taxonomy / sections / health tabs mount their
 *    real surfaces through injected renderer, worker and chart ports;
 *  - a node click drills to URL detail through onNodeSelect;
 *  - switching tabs disposes the previous graph renderer;
 *  - empty states for taxonomy, sections and health.
 */

import { afterEach, describe, expect, it, vi } from 'vitest';
import { act } from 'react';
import {
  byTestId,
  click,
  clustersFixture,
  createFakeWorkerFactory,
  createMockChartFactory,
  createMockGraphFactory,
  flush,
  graphDataFixture,
  opportunitiesFixture,
  render,
  urlFixtures
} from './helpers';
import { VisualizationWorkbench } from '../../../src/frontend/src/graphs/VisualizationWorkbench';

afterEach(() => {
  document.body.innerHTML = '';
});

const healthTrend = [
  { label: 'audit-1', value: 61 },
  { label: 'audit-2', value: 70 },
  { label: 'audit-3', value: 78 }
] as const;

async function mountWorkbench(props: Record<string, unknown> = {}) {
  const graphs = createMockGraphFactory();
  const workers = createFakeWorkerFactory();
  const charts = createMockChartFactory();
  const onNodeSelect = vi.fn();
  const view = await render(
    <VisualizationWorkbench
      data={graphDataFixture}
      clusters={clustersFixture}
      opportunities={opportunitiesFixture}
      urls={urlFixtures}
      healthTrend={healthTrend}
      rendererFactory={graphs.factory}
      workerFactory={workers.factory}
      chartFactory={charts.factory}
      onNodeSelect={onNodeSelect}
      {...props}
    />
  );
  await flush(100);
  return { view, graphs, workers, charts, onNodeSelect };
}

describe('VisualizationWorkbench — views (UI-14)', () => {
  it('renders whole-graph aggregates for the bounded payload', async () => {
    const { view } = await mountWorkbench();

    expect(byTestId(view.container, 'cf-viz-aggregates')).not.toBeNull();
    expect(byTestId(view.container, 'cf-viz-agg-nodes')?.textContent).toContain('5 nodes');
    expect(byTestId(view.container, 'cf-viz-agg-edges')?.textContent).toContain('5 edges');
    expect(byTestId(view.container, 'cf-viz-agg-components')).not.toBeNull();
    expect(byTestId(view.container, 'cf-viz-agg-density')).not.toBeNull();
    view.unmount();
  });

  it('mounts the link graph by default and drills a node click to URL detail', async () => {
    const { view, graphs, onNodeSelect } = await mountWorkbench();

    expect(byTestId(view.container, 'cf-viz-view-link')).not.toBeNull();
    expect(byTestId(view.container, 'cf-linkgraph')).not.toBeNull();
    expect(graphs.instances.length).toBeGreaterThanOrEqual(1);

    act(() => graphs.instances[0].emitClick('u1'));

    expect(onNodeSelect).toHaveBeenCalledWith('u1', 'https://example.com/');
    expect(byTestId(view.container, 'cf-linkgraph-selected')?.textContent).toContain('https://example.com/');
    view.unmount();
  });

  it('switches to the relationship graph and disposes the previous renderer', async () => {
    const { view, graphs } = await mountWorkbench();
    const first = graphs.instances[0];

    click(byTestId(view.container, 'cf-viz-tab-relationship')!);
    await flush(100);

    expect(byTestId(view.container, 'cf-viz-view-relationship')).not.toBeNull();
    expect(byTestId(view.container, 'cf-relgraph')).not.toBeNull();
    expect(byTestId(view.container, 'cf-relgraph-legend')?.textContent).toContain('entities');
    expect(byTestId(view.container, 'cf-relgraph-legend')?.textContent).toContain('templates');
    expect(first.killCount).toBe(1);
    view.unmount();
  });

  it('renders the taxonomy tree and treemap', async () => {
    const { view, charts } = await mountWorkbench();
    click(byTestId(view.container, 'cf-viz-tab-taxonomy')!);
    await flush(50);

    expect(byTestId(view.container, 'cf-viz-taxonomy-rows')?.textContent).toContain('/pages');
    expect(byTestId(view.container, 'cf-viz-taxonomy-/pages')?.textContent).toContain('2 URLs');
    expect(charts.instances.some((instance) => instance.options.length > 0)).toBe(true);
    view.unmount();
  });

  it('renders the primary content sections table', async () => {
    const { view } = await mountWorkbench();
    click(byTestId(view.container, 'cf-viz-tab-sections')!);
    await flush(50);

    expect(byTestId(view.container, 'cf-viz-section-pages')?.textContent).toContain('/pages');
    expect(byTestId(view.container, 'cf-viz-section-pages')?.textContent).toContain('2');
    view.unmount();
  });

  it('renders the health trend chart', async () => {
    const { view } = await mountWorkbench();
    click(byTestId(view.container, 'cf-viz-tab-health')!);
    await flush(50);

    expect(byTestId(view.container, 'cf-viz-view-health')).not.toBeNull();
    expect(byTestId(view.container, 'cf-viz-health-empty')).toBeNull();
    view.unmount();
  });
});

describe('VisualizationWorkbench — empty states', () => {
  it('shows honest empty states without URLs or health history', async () => {
    const { view } = await mountWorkbench({ urls: [], healthTrend: [] });

    click(byTestId(view.container, 'cf-viz-tab-taxonomy')!);
    await flush(20);
    expect(byTestId(view.container, 'cf-viz-taxonomy-empty')).not.toBeNull();

    click(byTestId(view.container, 'cf-viz-tab-sections')!);
    await flush(20);
    expect(byTestId(view.container, 'cf-viz-sections-empty')).not.toBeNull();

    click(byTestId(view.container, 'cf-viz-tab-health')!);
    await flush(20);
    expect(byTestId(view.container, 'cf-viz-health-empty')).not.toBeNull();
    view.unmount();
  });

  it('shows the link-graph empty state without a payload', async () => {
    const { view } = await mountWorkbench({ data: null });
    expect(byTestId(view.container, 'cf-linkgraph-empty')).not.toBeNull();
    view.unmount();
  });
});
