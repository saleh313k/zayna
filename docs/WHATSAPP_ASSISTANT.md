# WhatsApp AI booking assistant

## Status: not production ready
| Check | Result |
|---|---|
| `dotnet build`, `dotnet test`, `dotnet ef` (where this was written) | **failed to start**: NuGet unreachable (NU1301), so nothing compiled |
| Backend sources against ASP.NET Core 8 with **stand-ins for EF Core and SqlClient** | compile (not `Model.cs`, `ApplicationDbContext.cs`, `Program.cs`, migrations) |
| `WhatsAppTests.cs` and `WhatsAppFlowTests.cs` against those stand-ins | 34/34 passed. **Not** evidence about SQL Server, EF or locking |
| `WhatsAppMigrationTests.cs` | never run |
| Migration columns and nullability against entities (static script) | match |
| `vite build`, `signup.test.js` | passed, 2/2 |
| Real SQL Server, Meta, AI provider, browser | **never run** |

## First: get real build and test results
Open a pull request for this branch (do not merge). CI then starts a throwaway SQL Server, builds, runs all tests
including the SQL ones, and checks the migrations against the model. Locally, with a disposable SQL Server:
```
export ZAYNA_TEST_SQL="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True"
dotnet build backend/ZAYNA.sln
dotnet test backend/ZAYNA.sln
cd backend && dotnet tool restore
dotnet ef migrations has-pending-model-changes -p ZAYNA.API -s ZAYNA.API
```
The last command needs the API's required settings (connection string, JWT secret, Google client id, CORS origin)
in the environment; `ci.yml` shows placeholder values.

## Database migrations
- `20261231000000_WhatsAppAssistant`: three new tables. `20261231010000_WhatsAppTokenHealth`: one nullable column
  on one of them. Neither alters or drops an existing object. Both were written by hand.
- Apply: back up the database, then `dotnet ZAYNA.API.dll --migrate` (see `DEPLOYMENT.md`).
- Roll back: `dotnet ef database update 20261230074754_NotificationUserIndex -p ZAYNA.API -s ZAYNA.API`.
  This **deletes all WhatsApp connections and chats** (not bookings). Usually it is enough to leave the tables and
  redeploy the previous release.
- Not rolled back by either: guest customer rows and bookings created through WhatsApp.

## Configuration
| Key (.env name in compose) | Value |
|---|---|
| `WhatsApp:AppId` (`WHATSAPP_APP_ID`) | Meta app id |
| `WhatsApp:AppSecret` (`WHATSAPP_APP_SECRET`) | Meta app secret (also verifies webhooks) |
| `WhatsApp:EmbeddedSignupConfigId` (`WHATSAPP_CONFIG_ID`) | Facebook Login for Business configuration, Embedded Signup v4 |
| `WhatsApp:VerifyToken` (`WHATSAPP_VERIFY_TOKEN`) | any long random string |
| `WhatsApp:TokenEncryptionKey` (`WHATSAPP_TOKEN_KEY`) | `openssl rand -base64 32`; back it up, losing it means every salon reconnects |
| `WhatsApp:GraphVersion` | optional, default `v27.0` |
| `WhatsApp:RetentionDays` (`WHATSAPP_RETENTION_DAYS`) | chat retention, default 90, minimum 30 |
| `Ai:Provider` / `Ai:ApiKey` / `Ai:Model` / `Ai:BaseUrl` | `anthropic` (default) or `openai` (any compatible endpoint); model is required |

In .NET environment variables, `:` is written `__` (for example `Ai__ApiKey`). Never commit real values.

## What you need to provide
`WHATSAPP_APP_ID`, `WHATSAPP_APP_SECRET`, `WHATSAPP_CONFIG_ID`, `WHATSAPP_VERIFY_TOKEN` (you invent it),
`WHATSAPP_TOKEN_KEY` (you generate it), `AI_PROVIDER`, `AI_API_KEY`, `AI_MODEL`, a public HTTPS domain, and for
testing a phone number that can be registered. Per-salon tokens are obtained by Embedded Signup; do not collect them.

## Meta checklist
Confirm each step in Meta's current documentation; the requirements change.
- [ ] Meta business portfolio with **business verification** completed
- [ ] Business-type app with the WhatsApp use case and Facebook Login for Business
- [ ] **Tech Provider onboarding** started in the app dashboard
- [ ] App settings: privacy policy URL, terms URL, data deletion instructions, icon, category
- [ ] **App Review**: advanced access for `whatsapp_business_management` and `whatsapp_business_messaging`
      (screen recordings of connecting a number and of messaging)
- [ ] Embedded Signup **v4** configuration; HTTPS domain added to allowed domains; JavaScript SDK login enabled
- [ ] Webhook `https://<domain>/api/webhooks/whatsapp` with your verify token, subscribed to `messages`
- [ ] App switched to Live
- [ ] Each salon: connects under **WhatsApp assistant > Connection**, adds a payment method in WhatsApp Manager
- [ ] Policy: the assistant must stay a salon booking bot (Meta bars general-purpose AI assistants), and the AI
      provider must not train on WhatsApp data

## End-to-end tests with real credentials
Use a test salon and record the result of each.

| # | Action | Expected |
|---|---|---|
| 1 | Save the webhook in Meta | verification succeeds |
| 2 | Connect a number with Embedded Signup | Connected, correct number and name; token column starts `v1.` |
| 3 | Send "Hi" then "ما هي خدماتكم؟" | reply in the same language, real services and prices |
| 4 | Ask for "an appointment tomorrow" without a service | one clarifying question |
| 5 | Book in Arabic and tap تأكيد | booking in the salon calendar; number matches the message |
| 6 | Repeat in English, answer "yes" | same |
| 7 | Move, then cancel that booking | calendar follows |
| 8 | Take the slot on the web before confirming on WhatsApp | "could not be completed", no booking |
| 9 | Take over, send a customer message, release | silent while taken over, resumes after |
| 10 | Set a wrong `Ai__ApiKey` | handoff message, salon notification |
| 11 | Revoke the app's access in Meta, then reply from the inbox | "reconnect" shown |
| 12 | Stop the API, send a message, start it | message arrives after Meta's redelivery, once |
| 13 | Message from a user whose number is hidden (username) | conversation works, replies arrive |
| 14 | Delete the chat | chat gone, booking record remains |
| 15 | Search server logs for the token, phone number and message text | no matches |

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
| `DELETE /conversations/{id}` | erase chat, anonymise the customer |
| `GET /stats` | last 30 days |

Public: `GET|POST /api/webhooks/whatsapp` (verify token / `X-Hub-Signature-256`).

## How bookings stay truthful
The model can only *prepare* a create, cancel or reschedule. The server sends a summary built from database
values with Confirm / No buttons. Only a plain yes, or that button, executes it, through `IBookingService`,
which re-checks availability under a lock. The success message is fixed text containing the real booking number.
Free-form replies are screened for claimed actions and for times no tool, customer or owner text contained. That is a
heuristic: wrong prices, names or dates, and unusual phrasings, can get through.

## Reliability, takeover and privacy
- Rate limits (codes 4, 80007, 130429, 131056) get two retries. Timeouts are not retried. Code 190 marks the
  connection "reconnect". The AI provider gets one retry on 429/5xx, then the chat goes to staff and stays there
  until released (during an outage, expect many).
- Takeover is stored on the conversation. A per-conversation lock makes takeover and the assistant's send exclusive.
- The AI provider receives: the system prompt with salon name and owner texts, up to 20 messages from 24 hours
  (emails and long numbers masked), and tool results. It does not receive the customer's WhatsApp name, id or
  stored phone number. Names typed in messages are sent.
- Message text is stored unencrypted in the database. Chats are purged after the retention period.
- New WhatsApp code logs ids and error types, not tokens or message text. Verify with test 15.

## For the other agents
- **Backend:** handoffs add a `General` notification; `ZAYNA.Tests` now references `ZAYNA.API`; `ci.yml` has a SQL
  Server service. `IBookingService.RescheduleBookingAsync` is new; `BookingService` slot logic can now ignore one
  booking. Other shared edits: three `DbSet`s and one call in `ApplicationDbContext`, one registration line in
  `Program.cs`, the model snapshot. If another migration lands first, regenerate this one.
- WhatsApp customers are `User` rows with role Customer and **no email or phone** (no account matching, no
  sign-in). Admin user lists will show them; the salon sees the phone in the booking notes.
- **Frontend:** the bell opens the WhatsApp page for salon notifications without a booking. One import and route in `App.jsx`, one item in `Sidebar.jsx`. Strings live in
  `components/whatsapp/strings.js`.

## Known limits
- One API instance only (same as the reminder scheduler; the locks are in-process).
- Meta `account_update` events (for example, app removed) are not handled; a dead token shows on the next send.
- No rotation for the token encryption key; changing it requires every salon to reconnect.
- Messages are claimed before processing: a crash mid-reply can lose that reply, but cannot double book.
- Send failures are shown in the inbox and not retried.
- Text and button replies only; no voice or images. No template messages, so no WhatsApp reminders.
- BSUID change events (`user_id_update`) are not handled: such a customer starts a new conversation, and
  without a shared phone number cannot manage earlier bookings there.
- Rescheduling keeps the same service and staff member.
- Publish the privacy additions (`WHATSAPP_PRIVACY_ADDENDUM.md`) after legal review.
