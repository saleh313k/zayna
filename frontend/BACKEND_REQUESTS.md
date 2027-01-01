# Backend changes the frontend needs

Verified against the backend code at `28fa3d5` and `agent/backend` at `28a1286`. Nothing below is faked in the UI.

## 1. Public directory fields (high)
`GET /api/publicsalons` and `GET /api/publicsalons/{id}` (`PublicSalonDto`) do not return `city`, `nameAr`,
`isActive` or a link to a registered salon. So every directory entry shows "Call to book", Arabic names never
appear, and city filtering falls back to matching the address.
Needed: `{ ..., city, cityAr, nameAr, isActive, salonId }` (`salonId`: the bookable salon, or null).

## 2. Salon claims (P0: blocks the claim feature)
The frontend is built to this contract. Until the endpoints exist (bare 404) the claim page falls back to a
WhatsApp handoff. If the backend chooses something different, tell the frontend before shipping.

Claim object:
`{ id, publicSalonId, salonName, status: "Pending"|"Approved"|"Rejected", contactName, claimantEmail, contactPhone,
listedPhone, position: "Owner"|"Manager", commercialRegistration, note, rejectionReason, createdAt, reviewedAt }`

| Endpoint | Who | Request | Response |
|---|---|---|---|
| `GET /api/salon-claims/mine` | any signed-in user (401 if not) | | `{ success, claims: [] }` |
| `POST /api/salon-claims` | Customer, verified email | `{ publicSalonId, contactName, contactPhone, position, commercialRegistration, note }` | `201 { success, claim }` |
| `GET /api/admin/salon-claims?status=pending\|approved\|rejected&page&pageSize` | Admin | | `{ success, claims, total }` |
| `POST /api/admin/salon-claims/{id}/approve` | Admin | | `{ success }` |
| `POST /api/admin/salon-claims/{id}/reject` | Admin | `{ reason }` (required) | `{ success }` |

Errors as `{ success:false, code, message }`: `409 CLAIM_EXISTS` (same user and listing, pending),
`409 SALON_ALREADY_CLAIMED`, `409 SALON_EXISTS` (account already has a salon), `409 CLAIM_NOT_PENDING`,
`403 EMAIL_NOT_VERIFIED`, `404 SALON_NOT_FOUND`, `429`.

Verification is manual admin review (the admin calls the listed phone). No OTP screens are built; if the backend
wants an automated step, send its contract.

Approval must, in one transaction: create or link the salon to the claimant, change the role to Salon (which ends
old sessions; the UI asks for a new sign-in), and reject other pending claims for the listing. Rate limit the POST.
`PublicSalonDto` should return `isClaimed` so the claim button hides on claimed listings.

## 3. Current session (medium)
`GET /api/auth/me` -> `{ userId, role, fullName, email, isEmailVerified }`.
Today `isEmailVerified` is cached at sign-in, so verifying on another device leaves the banner until the next sign-in.

## 4. Reschedule
Done on `agent/backend` and connected. Needs that branch merged and deployed with the frontend.

## 5. Owner calendar range (medium)
`GET /api/owner/appointments` needs `from` / `to` (yyyy-MM-dd). The calendar currently pages through
`scope=all` (50 per request) until it is past the displayed week, which gets slower as history grows.

## 6. Loyalty history (low)
Shown using `GET /api/customer/me/export` (`loyaltyHistory`). A small `GET /api/customer/me/loyalty` would be lighter.

## 7. 14-day trial (business decision)
The site and sign-up now say salons get a 14-day free trial. The backend stores no trial dates or subscription,
so nothing starts, ends or enforces it. Needed before the first trial can expire:
`trialEndsAt` on `GET /api/owner/salon`.

