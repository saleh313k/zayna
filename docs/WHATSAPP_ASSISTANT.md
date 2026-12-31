# WhatsApp AI booking assistant

## Status
| Check | Result |
|---|---|
| `vite build` | passed |
| `node --test src/components/whatsapp/signup.test.js` | 2/2 passed |
| Backend compile against ASP.NET Core 8 with **stand-ins for EF Core and SqlClient** | passed (`Model.cs`, `ApplicationDbContext.cs`, `Program.cs`, migration files not included) |
| `WhatsAppTests.cs` run through a small xUnit shim | 13/13 cases passed |
| Scripted conversation scenario (in-memory data, scripted model, fake Meta) | 17/17 checks passed (harness not committed) |
| `dotnet build` / `dotnet test` with real packages | **not run** (NuGet unreachable) |
| SQL Server, migration, real Meta account, real AI provider, browser rendering | **not run** |

## Verify first
```
dotnet build backend/ZAYNA.sln
dotnet test backend/ZAYNA.sln
cd backend
dotnet ef migrations add Check -p ZAYNA.API -s ZAYNA.API   # must be empty
dotnet ef migrations remove -p ZAYNA.API -s ZAYNA.API
```
Migration `20261231000000_WhatsAppAssistant` was written by hand and only adds three tables.
Apply it the usual way (`dotnet ZAYNA.API.dll --migrate` in production).

## Configuration
| Key (.env name in compose) | Value |
|---|---|
| `WhatsApp:AppId` (`WHATSAPP_APP_ID`) | Meta app id |
| `WhatsApp:AppSecret` (`WHATSAPP_APP_SECRET`) | Meta app secret (also verifies webhooks) |
| `WhatsApp:EmbeddedSignupConfigId` (`WHATSAPP_CONFIG_ID`) | Facebook Login for Business configuration, Embedded Signup v4 |
| `WhatsApp:VerifyToken` (`WHATSAPP_VERIFY_TOKEN`) | any long random string |
| `WhatsApp:TokenEncryptionKey` (`WHATSAPP_TOKEN_KEY`) | `openssl rand -base64 32`; back it up, losing it means every salon reconnects |
| `WhatsApp:GraphVersion` | optional, default `v27.0` |
| `Ai:Provider` / `Ai:ApiKey` / `Ai:Model` / `Ai:BaseUrl` | `anthropic` (default) or `openai` (any compatible endpoint); model is required |

## Meta setup
1. Create a Business app, add WhatsApp and Facebook Login for Business.
2. Complete business verification and become a Tech Provider; request advanced access to
   `whatsapp_business_management` and `whatsapp_business_messaging` (needed to onboard other businesses).
3. Create an Embedded Signup v4 configuration. Add your HTTPS domain to the allowed domains and enable
   login with the JavaScript SDK.
4. Webhook: callback `https://<domain>/api/webhooks/whatsapp`, your verify token, subscribe to `messages`.
5. Each salon opens **WhatsApp assistant > Connection**, connects, then enables the assistant.
   Confirm the current requirements in Meta's documentation; each salon may also need a payment method in Meta.

## API (role `Salon`, own salon only; base `/api/owner/whatsapp`)
| Method and path | Purpose |
|---|---|
| `GET /` | connection, settings, signup parameters (never the token) |
| `POST /connect` `{code,wabaId,phoneNumberId,state,pin?}` | finish Embedded Signup |
| `POST /disconnect` | remove token, stop assistant |
| `PUT /settings` | `{assistantEnabled,language,customInstructions,businessInfo,allowBooking,allowCancel,allowReschedule}` |
| `GET /conversations?waiting&page` | inbox |
| `GET /conversations/{id}/messages` | latest 200, marks read |
| `POST /conversations/{id}/takeover`, `/release` | human handoff |
| `POST /conversations/{id}/reply` `{text}` | staff reply (24-hour window; takes over) |
| `GET /stats` | last 30 days |

Public: `GET|POST /api/webhooks/whatsapp` (verify token / `X-Hub-Signature-256`).

## How bookings stay truthful
The model can only *prepare* a create, cancel or reschedule. The server sends a summary built from database
values with Confirm / No buttons. Only a plain yes, or that button, executes it, through `IBookingService`,
which re-checks availability under a lock. The success message is fixed text containing the real booking number.
Free-form model replies (answers to questions) are constrained by prompt and tools but are not machine-verified.

## For the other agents
- **Backend:** `IBookingService.RescheduleBookingAsync` is new; `BookingService` slot logic can now ignore one
  booking. Other shared edits: three `DbSet`s and one call in `ApplicationDbContext`, one registration line in
  `Program.cs`, the model snapshot. If another migration lands first, regenerate this one.
- WhatsApp customers are `User` rows with role Customer and **no email or phone** (no account matching, no
  sign-in). Admin user lists will show them; the salon sees the phone in the booking notes.
- **Frontend:** one import and route in `App.jsx`, one item in `Sidebar.jsx`. Strings live in
  `components/whatsapp/strings.js`.

## Known limits
- One API instance only (same as the reminder scheduler).
- Messages are claimed before processing: a crash mid-reply can lose that reply, but cannot double book.
- Send failures are shown in the inbox and not retried.
- Text and button replies only; no voice or images. No template messages, so no WhatsApp reminders.
- BSUID change events (`user_id_update`) are not handled: such a customer starts a new conversation, and
  without a shared phone number cannot manage earlier bookings there.
- Rescheduling keeps the same service and staff member.
- No retention or erasure tool for conversations yet. Update the privacy policy before launch: message
  content is stored and sent to the configured AI provider.
