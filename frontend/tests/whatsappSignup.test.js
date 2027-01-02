import test from 'node:test';
import assert from 'node:assert/strict';
import { readSignupMessage } from '../src/components/whatsapp/signup.js';

const data = JSON.stringify({ type: 'WA_EMBEDDED_SIGNUP', event: 'FINISH', data: { waba_id: '1', phone_number_id: '2' } });

test('accepts a finished signup from Meta', () => {
  assert.deepEqual(readSignupMessage({ origin: 'https://www.facebook.com', data }), { wabaId: '1', phoneNumberId: '2' });
});

test('rejects look-alike origins, cancellations and noise', () => {
  assert.equal(readSignupMessage({ origin: 'https://evilfacebook.com', data }), null);
  assert.equal(readSignupMessage({ origin: 'https://www.facebook.com', data: 'cb=123' }), null);
  assert.equal(readSignupMessage({ origin: 'https://www.facebook.com', data: data.replace('FINISH', 'CANCEL') }), null);
});
