# Public salon data

Anonymous: `GET /api/publicSalons[?city=]` (array) and `GET /api/publicSalons/{id}` (object; 404 if unknown).

Claimed, bookable salon that published both numbers (illustrative values):

```json
{
  "id": "5b0c6a52-0d1e-4c57-9a55-6a4f0d5b1c11",
  "placeId": null,
  "name": "Rose Salon",
  "nameAr": "صالون روز",
  "city": "Seeb",
  "cityAr": null,
  "isClaimed": true,
  "isActive": true,
  "salonId": "9f2d7c1a-7a43-4a0e-8d5e-2c1b9f7a3e22",
  "categories": ["Hair", "Nails"],
  "whatsAppNumber": "+96890000000",
  "updatedAt": "2027-01-02T09:15:42.1234567Z",
  "address": "Main street, Seeb",
  "phone": "+968 9000 0000",
  "website": null,
  "rating": 4.6,
  "reviews": 31,
  "lat": 23.67,
  "lng": 58.18,
  "photoURL": null,
  "openingHours": null
}
```

Unclaimed, imported listing:

```json
{
  "id": "1a7e4b90-3c2f-4f6d-a1b8-0e9d6c5b4a33",
  "placeId": null,
  "name": "Listed Salon",
  "nameAr": null,
  "city": null,
  "cityAr": null,
  "isClaimed": false,
  "isActive": false,
  "salonId": null,
  "categories": [],
  "whatsAppNumber": null,
  "updatedAt": "2026-11-20T08:00:00Z",
  "address": "Main street, Muscat",
  "phone": null,
  "website": null,
  "rating": null,
  "reviews": null,
  "lat": null,
  "lng": null,
  "photoURL": null,
  "openingHours": null
}
```

## Rules
- `phone`: the claimed salon's contact phone, only if the salon is approved **and** its owner switched public display
  on. Otherwise null. The imported listing number is never returned.
- `whatsAppNumber`: only a number the owner confirmed, on an approved salon. International format.
- `categories`: distinct categories of the approved salon's active services, as the owner typed them. `[]` if unknown.
- `updatedAt`: UTC; the latest change to the listing or its salon, branches, services or stylists. Null if no date
  was ever recorded.
- `GET /api/catalog/salons/{id}/booking-options`: `salon.phone` follows the same phone rule.
- `GET /api/salon`, `/api/salon/{id}`: `phoneNumber` follows the rule; `email` is now always `""`.
- `GET /api/publicSalons/search` no longer matches phone numbers.

## Phone in booking responses
`booking.salon.phone` (create, reschedule, `GET /api/booking/{id}`, `my-bookings`, salon and owner lists) does **not**
depend on `showPhonePublicly`. It depends on who is asking and on the booking. The server applies this, so a client
never receives a number it should not show.

| Viewer | Booking | `salon.phone` |
|---|---|---|
| Customer who owns it | Active: `Pending`, `Confirmed` or `InProgress`, and the appointment has not ended | Salon's contact phone |
| Customer who owns it | `Cancelled`, `Completed`, `NoShow`, or the end time has passed | `null` |
| Another customer | Any | Booking not returned (404) |
| Not signed in | Any | 401 |
| Owning salon, the assigned stylist, admin | Any | Salon's contact phone |
| Another salon | Any | Booking not returned (404) |

- "Ended" means `bookingDate` + `endTime` is not later than the current salon-local time. A booking left `Confirmed`
  or `InProgress` after that time is treated as past.
- An active booking shows the phone even if the salon has since been suspended, so the customer can still reach it.
- `showPhonePublicly` governs only public data: directory, profile and booking-options. Do not tell owners that it
  hides their number from customers with an upcoming booking.
- Booking emails do not include the salon's phone.

## Owner settings
`GET /api/owner/salon` adds `salon.showPhonePublicly` and `salon.whatsAppNumber`.
`PUT /api/owner/salon` accepts three optional fields; leaving them out changes nothing:

| Field | Effect |
|---|---|
| `showPhonePublicly` | `true` publishes the contact phone, `false` withdraws it |
| `whatsAppNumber` | `"+968..."` sets it (needs the confirmation below), `""` removes it |
| `confirmWhatsAppNumber` | Must be `true` when the number is new or changed |

Errors are the usual 400 `VALIDATION_FAILED`.

## Frontend changes needed
1. Owner settings: a "show my phone publicly" switch, and a WhatsApp field with a confirmation checkbox.
2. Claim form and code screen print `listing.phone`, which is now null before a claim. Say "the salon's published
   number" instead.
3. Unclaimed listings have no "Call to book": hide the button, phone FAQ and structured-data `telephone` when null.
