# End-to-end tests

These drive the real UI against a real ZAYNA API. They create accounts, a salon and bookings, so use a
**development database only**, never production.

1. Start the API in Development with no SMTP configured, so it writes verification links to its log, and save
   the log to a file: `dotnet run --project backend/ZAYNA.API | tee api.log`
2. Start the frontend: `cd frontend && npm run dev`
3. Sign in once as the admin (Google) and copy `localStorage.token` from the browser console.
4. Run:

```bash
cd frontend
npx playwright install chromium   # first time only
API_LOG=../api.log ADMIN_TOKEN=... API_URL=https://localhost:7001/api npm run test:e2e
```

The API rate limits sign-ups; if a run fails with "Too many attempts", wait and run one project at a time
(`npm run test:e2e -- --project=desktop`).

Not covered: Google sign-in; phone OTP (the frontend has no phone screens); "start", "complete", "no-show" and
reviews (the server only allows them at or after the appointment time).

## Claim tests

- `claim.ui.spec.js` and `booking-extras.ui.spec.js` need only the frontend. Their API responses are intercepted:
  they check screens, **not** integration.
- `claim.real.spec.js` needs a backend with the claim API (`backend/SALON_CLAIMS_API.md`), its migration applied, and at
  least one unclaimed directory listing (`LISTING_ID` picks a specific one):
  `API_LOG=... ADMIN_TOKEN=... API_URL=... npx playwright test claim.real --project=desktop`.
  Each run permanently claims one listing.

Real-API specs wait a minute before each test because of the sign-in rate limit.
