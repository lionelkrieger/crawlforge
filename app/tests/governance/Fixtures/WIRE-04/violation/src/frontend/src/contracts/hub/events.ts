export const HUB_SERVER_EVENT_NAMES = [
  'produced-event',
  'unproduced-event',
  'client-only-event'
] as const satisfies readonly HubServerEventName[];
