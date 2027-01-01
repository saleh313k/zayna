// Proposed launch prices. `available` means the screen exists in this repository; nothing is billed or enforced yet.
export const PLANS = [
  { id: 'essential', price: 9 },
  { id: 'growth', price: 19, recommended: true },
  { id: 'studio', price: 39 },
];

// from: index of the cheapest plan that includes the feature.
export const FEATURES = [
  ['profile', 0, true], ['booking', 0, true], ['services', 0, true], ['staff', 0, true], ['calendar', 0, true],
  ['customers', 0, false], ['reports', 1, false], ['crm', 1, false], ['reminders', 1, false], ['loyalty', 1, false],
  ['twoBranches', 1, true], ['allBranches', 2, true], ['analytics', 2, false], ['access', 2, false], ['support', 2, false],
].map(([id, from, available]) => ({ id, from, available }));
