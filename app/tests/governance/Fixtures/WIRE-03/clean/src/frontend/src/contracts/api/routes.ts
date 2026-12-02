export const API_ROUTES = {
  'demo.ping': { method: 'GET', path: '/api/demo/ping', group: 'demo', additive: false, enveloped: true },
} as const satisfies Record<string, ApiRouteDefinition>;
