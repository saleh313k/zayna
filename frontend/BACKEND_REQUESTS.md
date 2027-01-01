# Backend changes the frontend needs

Checked against `agent/backend` at `c510d98`. Nothing below is faked in the UI.

## Connected (needs `agent/backend` merged and deployed, including the claims migration)
- Salon claims: `backend/SALON_CLAIMS_API.md` is authoritative.
- Rescheduling: `GET /api/booking/{id}/reschedule-slots`, `PUT /api/booking/{id}/reschedule`.

## Still needed
1. **Directory fields (high).** `PublicSalonDto` has no `nameAr`, `city`, `isActive`, `isClaimed` or bookable
   `salonId`. The profile asks `claim-status` per listing; list cards cannot, so they show no claim link until
   `isClaimed` is returned. Arabic names never appear and city filtering matches the address.
2. **Current session (medium).** `GET /api/auth/me` -> `{ userId, role, fullName, email, isEmailVerified }`.
   `customer/me` omits `isEmailVerified`, so verifying on another device leaves a stale banner until sign-in.
3. **Lost verification code (low).** The code is returned once. Today the claimant must cancel and resubmit; a
   `POST /api/claims/{id}/new-code` would be kinder.
4. **Claim admin names (low).** Claim responses have no claimant email, and history has only `actorUserId`.
5. **14-day trial (high before the first trial ends).** No trial dates or subscription are stored, so nothing starts,
   ends or enforces the trial the site promises. Needed: `trialStartedAt`, `trialEndsAt`, `status` on `owner/salon`,
   and the rule for what an expired salon may still do.
6. **Phone verification.** The OTP endpoints are disabled legacy routes. No screens until they are supported.
7. **Owner calendar range (medium).** `from` / `to` on `GET /api/owner/appointments`.
8. **Loyalty history (low).** Read from `GET /api/customer/me/export`; a small `GET /api/customer/me/loyalty` would do.
