# Backend changes the frontend needs

Verified against the backend code at `28fa3d5` and `agent/backend` at `28a1286`. Nothing below is faked in the UI.

## 1. Public directory fields (high)
`GET /api/publicsalons` and `GET /api/publicsalons/{id}` (`PublicSalonDto`) do not return `city`, `nameAr`,
`isActive` or a link to a registered salon. So every directory entry shows "Call to book", Arabic names never
appear, and city filtering falls back to matching the address.
Needed: `{ ..., city, cityAr, nameAr, isActive, salonId }` (`salonId`: the bookable salon, or null).

## 2. Salon claim requests (medium)
No endpoint exists; the page hands off to WhatsApp.
`POST /api/publicsalons/{id}/claims` (anonymous, rate limited)
Request: `{ "name": "", "phone": "", "businessName": "", "city": "" }`
Response: `201 { "success": true, "claimId": "guid" }`; `404` unknown listing; `429` rate limit.
Also an admin list/approve endpoint.

## 3. Current session (medium)
`GET /api/auth/me` -> `{ userId, role, fullName, email, isEmailVerified }`.
Today `isEmailVerified` is cached at sign-in, so verifying on another device leaves the banner until the next sign-in.

## 4. Reschedule a booking (high: blocks the frontend feature)
`PUT /api/booking/{id}/reschedule`, roles: the booking's customer, or the owner of its salon.
Request: `{ "bookingDate": "yyyy-MM-dd", "startTime": "HH:mm:ss", "stylistId": "guid (optional)" }`
Response: `200 { success, booking }` (same shape as `GET /api/booking/{id}`).
Errors: `409 SLOT_UNAVAILABLE`, `409 CONCURRENT_UPDATE`, `400 BOOKING_NOT_CANCELLABLE`, `400 CANCELLATION_TOO_LATE`.
Also needed: `canReschedule` on the booking DTO, and `GET /api/booking/available-slots` must accept
`excludeBookingId` so the booking's own slot does not block the new time.

## 5. Owner calendar range (medium)
`GET /api/owner/appointments` needs `from` / `to` (yyyy-MM-dd). The calendar currently pages through
`scope=all` (50 per request) until it is past the displayed week, which gets slower as history grows.

## 6. Loyalty (low)
No history or redemption endpoints; the UI shows the balance only.

## 7. 14-day trial (business decision)
The site and sign-up now say salons get a 14-day free trial. The backend stores no trial dates or subscription,
so nothing starts, ends or enforces it. Needed before the first trial can expire:
`trialEndsAt` on `GET /api/owner/salon`.

