# WhatsApp AI booking assistant

## Status: not yet production ready
| Check | Result |
|---|---|
| CI run 12 (commit `b1a8621`) | backend build **failed** (missing `using` in two Designer files; fixed since); frontend job passed |
| WhatsApp code, all migrations and test sources compiled against **EF Core 8.0.11 built from source**, type-only `SqlClient` | succeeded. Not the NuGet packages; `Program.cs` and unrelated services not included |
| Real EF model differ (pending model changes) | 0, also with `agent/backend` (`6ed355e`) merged in a throwaway tree |
| Generated SQL Server migration script | only creates the WhatsApp objects; rollback drops only those |
| WhatsApp tests needing no database (incl. committed-secrets) | passed |
| Booking-flow tests on real EF **in-memory** provider, SQL lock disabled, AI and Meta faked | passed |
| Dashboard production build in Chromium, **mocked API**, EN/AR, desktop and phone | no page errors; one phone overflow found and fixed |
| `dotnet test` on SQL Server (incl. migration test and double-booking), Docker, real Meta, real AI | **not run** |

## First: get real build and test results
Push the branch. CI (now also on `feature/**`) builds with real packages, runs every test against a temporary SQL
Server, checks that migrations match the model, and builds the Docker setup. Locally:
```
export ZAYNA_TEST_SQL="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True"   # disposable server
dotnet test backend/ZAYNA.sln
```
Booking-flow, webhook, takeover and migration tests are in `ZAYNA.Tests/WhatsApp*Tests.cs` and share the
`TestDatabase` fixture. The AI model and Meta are scripted there; only the end-to-end plan below covers them.

## Who the assistant answers
Only a salon that is **verified** and whose owner account is **active**. Otherwise messages are stored for the inbox
and nothing is sent automatically; connecting and enabling are refused for unverified salons. Management endpoints
require the `Salon` (owner) role: stylist accounts have no access. ZAYNA has no subscription or plan concept yet, so
none is enforced.

## Operations
- **Configuration check:** a half-configured server logs `WhatsApp configuration: ...` errors at startup, naming
  each missing or invalid setting (never its value). The site still starts.
- **Health:** `/health/whatsapp` is unhealthy if message processing has not cycled for 10 minutes. Point an uptime
  monitor at it. It is deliberately not part of `/health/ready`.
- **Logs:** the platform's JSON console logs. Alert on errors containing `WhatsApp`, `Webhook storage failed`,
  `Assistant failed` or `Confirmation failed`. No external error-tracking service is integrated.
- **Crash recovery:** messages claimed but not finished are handed to staff on the next cycle and never re-run.
- **Backups:** `deploy/scripts/backup.sh` (see `DEPLOYMENT.md`) covers the new tables. Store `WHATSAPP_TOKEN_KEY` separately from the
  backups; restoring without it means every salon reconnects. Restored backups bring back purged chats until the
  next purge.

## Database migrations
- `20261231000000_WhatsAppAssistant`: three new tables. `20261231010000_WhatsAppTokenHealth`: one nullable column
  on one of them. Neither alters or drops an existing object. Both were written by hand.
- Apply: back up the database, then `dotnet ZAYNA.API.dll --migrate` (see `DEPLOYMENT.md`).
- Roll back: `dotnet ef database update 20261231000000_EmailOutbox -p ZAYNA.API -s ZAYNA.API`.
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
**None of these has been run.** Automated tests cover the server side of 3, 5-10, 14 with fakes. Use a verified test
salon and record the result of each.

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

## Integration with the rest of ZAYNA
Uses the platform's `IBookingService` (including `RescheduleBookingAsync` with `byCustomer: true`),
`INotificationService`, health checks, SQL test fixture and translation files. Shared edits: three `DbSet`s and the
model call, service and health registration in `Program.cs`, one route, one sidebar item, the notification bell
target, a `whatsapp` block in `en.json`/`ar.json`, the model snapshot, and `feature/**` in `ci.yml`.
WhatsApp customers are `User` rows with role Customer and no email or phone, so they appear in admin user lists.

## Merging with the agent branches
`agent/backend` (salon claims, unmerged) merges without conflicts and keeps the model in sync. `agent/frontend`
conflicts in `NotificationBell.jsx`, `Sidebar.jsx`, `en.json`, `ar.json`: keep both sides (our WhatsApp sidebar item,
the `whatsapp` translation block, and the bell target for booking-less salon notifications).

## Known limits
- One API instance only (same as the reminder scheduler; the locks are in-process).
- Meta `account_update` events (for example, app removed) are not handled; a dead token shows on the next send.
- No rotation for the token encryption key; changing it requires every salon to reconnect.
- Messages are claimed before processing: a crash mid-reply can lose that reply, but cannot double book.
- Send failures are shown in the inbox and not retried.
- Text and button replies only; no voice or images. No template messages, so no WhatsApp reminders.
- BSUID change events (`user_id_update`) are not handled: such a customer starts a new conversation, and
  without a shared phone number cannot manage earlier bookings there.
- Rescheduling keeps the same service, staff member and branch.
- Up to 8 conversations are processed at a time and a cycle waits for the slowest, so a slow AI provider delays others.
- Publish the privacy additions (`WHATSAPP_PRIVACY_ADDENDUM.md`) after legal review.
