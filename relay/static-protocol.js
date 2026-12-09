// Shared validation is deliberately independent of Cloudflare for deterministic tests.
export const PROTOCOL = 1;
export const MAX_MESSAGE = 65536;
export const tokenPattern = /^[a-f0-9]{64}$/;
export function validPlan(plan) {
  if (!plan || typeof plan !== 'object' || plan.protocol !== PROTOCOL || typeof plan.build !== 'string' || plan.build.length > 80) return false;
  if (!Array.isArray(plan.roles) || plan.roles.length > 8 || !plan.settings || typeof plan.settings !== 'object' || Array.isArray(plan.settings)) return false;
  const players = new Set(), roles = new Set();
  for (const p of plan.roles) {
    if (!p || !tokenPattern.test(p.player) || !Number.isInteger(p.role) || p.role < 0 || p.role > 7 || players.has(p.player) || roles.has(p.role)) return false;
    players.add(p.player); roles.add(p.role);
  }
  return Object.keys(plan.settings).length <= 128 && JSON.stringify(plan).length <= 48000;
}
export function canPublish(peers, now) {
  return !peers.some(p => p.combat && now - p.seen < 45000);
}
