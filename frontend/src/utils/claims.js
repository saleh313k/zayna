// Pure helpers for the salon-claim screens. The server is the only source of a claim's status.
export const CLAIM_STATUSES = ['pending', 'approved', 'rejected', 'cancelled', 'expired'];

// Anything unrecognised is 'unknown', never 'approved'.
export const claimStatus = (value) => {
  const text = String(value || '').toLowerCase();
  return CLAIM_STATUSES.includes(text) ? text : 'unknown';
};

// A bare 404/405 (no error code in the body) means this API has no claim endpoints yet.
export const isMissingEndpoint = (error) =>
  [404, 405].includes(error?.response?.status) && !error.response.data?.code;

// Newest claim this account made for the listing.
export const latestClaimFor = (claims, publicSalonId) =>
  claims
    .filter((c) => String(c.publicSalonId).toLowerCase() === String(publicSalonId).toLowerCase())
    .sort((a, b) => String(b.createdAt).localeCompare(String(a.createdAt)))[0] || null;
