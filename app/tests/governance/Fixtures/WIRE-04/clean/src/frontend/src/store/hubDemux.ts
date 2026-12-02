export type HubDemuxHandlers = Record<string, () => void>;

export function createHubDemux() {
  const handlers: HubDemuxHandlers = {
    'produced-event': () => {},
    'unproduced-event': () => {}
  };
  return handlers;
}
