// Only same-site paths are accepted as a post-login destination (no open redirects).
export const safePath = (value) => {
  if (typeof value !== 'string') return null;
  let v = value.trim();
  if (!v) return null;
  if (!v.startsWith('/')) v = `/${v}`;
  if (v.startsWith('//') || v.includes('\\') || /^\/[a-z][a-z0-9+.-]*:/i.test(v)) return null;
  return v;
};
