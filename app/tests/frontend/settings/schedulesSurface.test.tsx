// @vitest-environment jsdom
import { expect, it } from 'vitest';
import { SchedulesSurface } from '../../../src/frontend/src/surfaces/schedules/SchedulesSurface';
import { click, fakeServices, fire, flush, ok, render, type } from '../shell/helpers';

it('creates a project schedule with recurrence and shows catch-up history', async () => {
  const schedule = {
    id: '3', projectId: '1', configurationId: '2', name: 'Nightly', recurrence: 'calendar:02:30',
    enabled: true, nextDueAt: '2026-12-23T02:30:00Z', lastRunAt: null, completionActions: [],
    createdAt: '2026-12-22T00:00:00Z', updatedAt: '2026-12-22T00:00:00Z'
  };
  let saved = false;
  const { services, calls } = fakeServices({
    '/api/projects/1/schedules': call => {
      if (call.method === 'POST') {
        saved = true;
        return ok(schedule);
      }
      return ok(saved ? [schedule] : [], { offset: 0, limit: 25, total: saved ? 1 : 0 });
    },
    '/api/schedules/3/disable': () => {
      schedule.enabled = false;
      return ok({ scheduleId: '3', enabled: false, nextDueAt: null });
    },
    '/api/schedules/3/runs': () => ok([{
      id: '4', scheduleId: '3', auditId: '7', triggerType: 'catch-up',
      startedAt: '2026-12-23T02:30:01Z', completedAt: null, outcome: 'completed', completionActionResults: []
    }], { offset: 0, limit: 25, total: 1 })
  });
  const { container, unmount } = await render(
    <SchedulesSurface api={services.api!} projectId="1" configurations={[{ id: '2', name: 'Default' }]} />
  );
  try {
    expect(container.textContent).toContain('No schedules yet.');
    type(container.querySelector<HTMLInputElement>('input[name=name]')!, 'Nightly');
    type(container.querySelector<HTMLInputElement>('input[name=recurrence]')!, 'calendar:02:30');
    fire(container.querySelector('form')!, 'submit');
    await flush();
    const post = calls.find(call => call.method === 'POST');
    expect(JSON.parse(post?.body ?? 'null')).toEqual({ name: 'Nightly', configurationId: '2', recurrence: 'calendar:02:30', enabled: true });
    expect(container.textContent).toContain('calendar:02:30');
    const button = (label: string) => [...container.querySelectorAll('button')].find(node => node.textContent === label)!;
    click(button('Disable Nightly'));
    await flush();
    expect(calls.some(call => call.method === 'POST' && new URL(call.url).pathname === '/api/schedules/3/disable')).toBe(true);
    expect(button('Enable Nightly')).toBeDefined();
    click(button('History for Nightly'));
    await flush();
    expect(container.textContent).toContain('catch-up');
  } finally {
    unmount();
  }
});
