# Salon claim API

A signed-in **customer with a verified email** asks to own a **directory listing** (`PublicSalon`). An admin verifies the
person and approves. Approval creates the salon (with a default branch), makes the claimant its owner and changes
their role to `Salon`.

All bodies are JSON. Send `Authorization: Bearer <token>` unless marked anonymous. Send `Accept-Language: ar` for
Arabic messages. Errors are `{ "success": false, "code", "message", "traceId" }`; switch on `code`.
401 and 403 from role checks have no body.

## Claimant

| Method and path | Request | Success |
|---|---|---|
| `GET /api/publicsalons/{listingId}/claim-status` (anonymous) | | `{success, claimed, pending, claimable}` |
| `POST /api/publicsalons/{listingId}/claims` (Customer) | `{name, phone, businessName, city?, note?}` | 201 `{success, claimId, status:"Pending", verificationCode, expiresAt, message}` |
| `GET /api/claims/mine` | | `{success, claims:[Claim]}` |
| `POST /api/claims/{claimId}/cancel` | | `{success, message}` |

Limits: `name` 2-100, `businessName` 2-200, `phone` 6-20 digits/spaces/`+()-`, `city` 100, `note` 1000.
`verificationCode` is shown **once**: tell the claimant to keep it and have it at the salon's published phone.

Submit errors: `VALIDATION_FAILED` 400, `EMAIL_NOT_VERIFIED` 403, `CLAIM_NOT_ALLOWED` 403, `LISTING_NOT_FOUND` 404,
`LISTING_ALREADY_CLAIMED`, `CLAIM_ALREADY_ACTIVE`, `YOU_HAVE_ACTIVE_CLAIM`, `SALON_EXISTS`, `CLAIM_COOLDOWN` (all 409),
429 after 10 sign-in/claim requests per minute from one address.

## Admin (role `Admin`)

| Method and path | Request | Success |
|---|---|---|
| `GET /api/admin/claims?status=&page=&pageSize=` | | `{success, claims:[Claim], total, page, pageSize}` |
| `GET /api/admin/claims/{id}` | | `{success, claim, verificationAttempts, history:[{action, actorUserId, details, createdAt}]}` |
| `POST /api/admin/claims/{id}/verify` | `{method:"BusinessPhoneCall", code}` or `{method:"Documents"\|"InPerson", note}` | `{success, message}` |
| `POST /api/admin/claims/{id}/approve` | `{reason?}` | `{success, salonId, message}` |
| `POST /api/admin/claims/{id}/reject` | `{reason}` | `{success, message}` |

`Claim`: `{id, publicSalonId, listingName, listingPhone, listingAddress, claimantName, claimantPhone, businessName,
city, note, status, verificationStatus, verificationMethod, decisionReason, salonId, createdAt, expiresAt, decidedAt}`.
`status`: `Pending | Approved | Rejected | Cancelled | Expired`.

Admin errors: `CODE_INVALID` 400, `NOTE_REQUIRED` 400, `REASON_REQUIRED` 400, `CLAIM_NOT_FOUND` 404,
`CLAIM_NOT_PENDING`, `CLAIM_NOT_VERIFIED`, `CODE_ATTEMPTS_EXCEEDED` (after 5), `CLAIM_CONFLICT`, `SALON_EXISTS` (409).

Phone verification: call the **listing's published number**, not the claimant's, and ask for the code.

## Rules
- One pending claim per listing and per user. Pending claims expire after `Claims:ExpiryDays` (14).
- After a rejection the same user waits 30 days before claiming that listing again.

## Frontend changes needed (`/claim/:salonId`)
1. Require sign-in first (`/login?redirect=/claim/:salonId`). Anonymous claims are not accepted, so this differs from
   `BACKEND_REQUESTS.md` section 4: a claim grants ownership and must belong to an account.
2. Replace the local-only submit with the POST above and show `verificationCode`.
3. After approval the old token returns 401: send the user to sign in again; they then have role `Salon` (1).
4. Send `Accept-Language` from the UI language.
5. Add an admin review screen for the endpoints above (list, detail, verify, approve, reject).
