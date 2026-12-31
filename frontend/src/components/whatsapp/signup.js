// Meta Embedded Signup (v4). Pure helpers first so they can be tested with `node --test`.

/** Returns { wabaId, phoneNumberId } from a WA_EMBEDDED_SIGNUP message, or null. Only Meta's origins count. */
export function readSignupMessage(event) {
  let host;
  try { host = new URL(event.origin).hostname; } catch { return null; }
  if (host !== 'facebook.com' && !host.endsWith('.facebook.com')) return null;
  try {
    const data = typeof event.data === 'string' ? JSON.parse(event.data) : event.data;
    if (data?.type !== 'WA_EMBEDDED_SIGNUP' || !String(data.event).startsWith('FINISH')) return null;
    const { waba_id: wabaId, phone_number_id: phoneNumberId } = data.data || {};
    return wabaId && phoneNumberId ? { wabaId, phoneNumberId } : null;
  } catch { return null; }
}

export function loadFacebookSdk({ appId, graphVersion }) {
  if (window.FB) return Promise.resolve(window.FB);
  return new Promise((resolve, reject) => {
    window.fbAsyncInit = () => {
      window.FB.init({ appId, autoLogAppEvents: true, xfbml: false, version: graphVersion });
      resolve(window.FB);
    };
    const script = document.createElement('script');
    script.src = 'https://connect.facebook.net/en_US/sdk.js';
    script.async = true;
    script.onerror = () => { script.remove(); reject(new Error('sdk')); };
    document.body.appendChild(script);
  });
}

/** Opens Meta's popup. Call it directly from a click, after the SDK has loaded, or the browser blocks it. */
export function runSignup(FB, configId) {
  return new Promise((resolve, reject) => {
    let ids = null;
    let code = null;
    let timer = null;
    const finish = (error) => {
      window.removeEventListener('message', onMessage);
      clearTimeout(timer);
      if (error) reject(error); else resolve({ code, ...ids });
    };
    const onMessage = (event) => {
      ids = readSignupMessage(event) || ids;
      if (ids && code) finish();
    };
    window.addEventListener('message', onMessage);
    FB.login((response) => {
      code = response.authResponse?.code;
      if (!code) finish(new Error('cancelled'));
      else if (ids) finish();
      else timer = setTimeout(() => finish(new Error('incomplete')), 10000); // the code is only valid for 30s
    }, { config_id: configId, response_type: 'code', override_default_response_type: true, extras: { setup: {} } });
  });
}
