import { test } from 'node:test';
import assert from 'node:assert/strict';
import { claimStatus, isMissingEndpoint, latestClaimFor } from '../src/utils/claims.js';

test('status is never assumed to be approved', () => {
  assert.equal(claimStatus('Approved'), 'approved');
  assert.equal(claimStatus('Cancelled'), 'cancelled');
  assert.equal(claimStatus('Expired'), 'expired');
  for (const odd of [undefined, null, '', 'ok', true, 7]) assert.equal(claimStatus(odd), 'unknown');
});

test('only a bare 404/405 means the claim API is absent', () => {
  assert.equal(isMissingEndpoint({ response: { status: 404, data: '' } }), true);
  assert.equal(isMissingEndpoint({ response: { status: 404, data: { code: 'NOT_FOUND' } } }), false);
  assert.equal(isMissingEndpoint({ response: { status: 500, data: '' } }), false);
  assert.equal(isMissingEndpoint({}), false);
});

test('the newest claim for this listing wins', () => {
  const claims = [
    { id: 1, publicSalonId: 'ABC', createdAt: '2026-01-01', status: 'Rejected' },
    { id: 2, publicSalonId: 'abc', createdAt: '2026-02-01', status: 'Pending' },
    { id: 3, publicSalonId: 'other', createdAt: '2026-03-01' },
  ];
  assert.equal(latestClaimFor(claims, 'abc').id, 2);
  assert.equal(latestClaimFor(claims, 'zzz'), null);
});
