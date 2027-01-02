# WhatsApp AI booking assistant

## Status: not yet production ready
Real Meta, a real AI model and SQL Server Express have never been used.

| Check | Result |
|---|---|
| CI run 53106234197 (PR #14, commit `2e6f369`): NuGet build, migration/model check, all tests against SQL Server 2022, frontend build, Docker images | **passed** |
| Changes after `2e6f369` on SQL Server, including the new tests and the API smoke test | **not yet run** (push and read CI) |
| Those changes against EF Core built from source: compile, model differ | succeeded, 0 pending changes |
| Those changes on the in-memory provider | 1 test cannot run there (reads a raw column) |
| Dashboard in Chromium with a **mocked** API, EN/AR, desktop and phone | 8/8 passed |

## Scenario coverage
Tests are in `WhatsAppFlowTests.cs`. The AI model and Meta are scripted; database and booking engine are real in CI.
"Passed" means at commit `2e6f369`.

| Scenario | SQL Server evidence |
|---|---|
| Services, free times, existing booking, other-salon isolation | new test, not yet run |
| Book, change, cancel (Arabic and English) | passed |
| Unavailable time refused | new test, not yet run |
| Two customers, one slot | passed (six-customer version not yet run) |
| Ambiguous request | **not testable without a real model**; prompt asks it to clarify |
| Booking saved but response lost | passed (failure before saving: not yet run) |
| Duplicate webhooks | passed |
| Webhook storage failure returns 500 so Meta retries | no automated test |
| AI unavailable or timing out | passed (90 s overall deadline: not yet run) |
| Customer asks for a person; assistant switched off | new tests, not yet run |
| Staff takeover during a model call; unverified salon | passed |

## Verify on SQL Server Express (Windows, PowerShell)
Tests create and drop only databases named `zayna_test_<random>`; `ZaynaDB` is not touched.
```
$env:ZAYNA_TEST_SQL = "Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True"
$env:ZAYNA_REQUIRE_SQL_TESTS = "true"
dotnet test backend/ZAYNA.sln
dotnet tool restore
dotnet ef migrations has-pending-model-changes --project backend/ZAYNA.API --startup-project backend/ZAYNA.API
```
To rehearse the upgrade on your data, restore a backup under a **new name** and update that copy only:
```
dotnet ef database update --project backend/ZAYNA.API --startup-project backend/ZAYNA.API --connection "Server=.\SQLEXPRESS;Database=ZaynaDB_rehearsal;Integrated Security=True;TrustServerCertificate=True"
```
The application needs its usual settings in the environment to run these (`ci.yml` shows which).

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
| `WhatsApp:PreviousTokenEncryptionKey` (`WHATSAPP_PREVIOUS_TOKEN_KEY`) | only during key rotation |
| `WhatsApp:GraphVersion` | optional, default `v27.0` |
| `WhatsApp:RetentionDays` (`WHATSAPP_RETENTION_DAYS`) | chat retention, default 90, minimum 30 |
| `Ai:Provider` / `Ai:ApiKey` / `Ai:Model` / `Ai:BaseUrl` | `anthropic` (default) or `openai` (any compatible endpoint); model is required |

In .NET environment variables, `:` is written `__` (for example `Ai__ApiKey`). Never commit real values.

### Rotating the token key
Back up the database. Set `WHATSAPP_PREVIOUS_TOKEN_KEY` to the current key and `WHATSAPP_TOKEN_KEY` to a new one,
restart, check the log for `token key rotation: N token(s) re-encrypted` with N equal to the connected salons, then
clear the previous key. Old backups still need the old key.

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
- [ ] Webhook `https://<domain>/api/webhooks/whatsapp` with your verify token, subscribed to `messages` **and `account_update`**
- [ ] Token lifetime: check the Embedded Signup configuration. Meta offers a template with 60-day tokens; prefer a
      non-expiring one, otherwise each salon must press Reconnect when its token lapses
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

## Merging
`feature/whatsapp-integration` is `integration` with this feature merged and its conflicts resolved
(`NotificationType`, bell, sidebar, `en.json`, `ar.json`). Nothing was merged into `integration` or `main`.
If PR #14 merges to `main` first, the same conflicts appear when `main` reaches `integration`; resolve them as there.

## Subscriptions (proposal, nothing is enforced)
No plan or entitlement system exists. When it does, check it where verification is checked today: the salon query
in `ConversationProcessor.HandleAsync` and `RequireVerifiedAsync` in the owner controller.

| Capability | Suggested tier |
|---|---|
| Connect a number, inbox, manual replies, history | basic |
| AI replies, booking and rescheduling by chat | paid, with a monthly conversation allowance (AI has a per-use cost) |
| Longer retention, usage reports | higher tier |

Human handoff and chat deletion should stay in every tier.

## Known limits
- One API instance only (same as the reminder scheduler; the locks are in-process).
- App removal (`account_update`) shows as "reconnect"; other account events are ignored.
- Messages are claimed before processing: a crash mid-reply can lose that reply, but cannot double book.
- Send failures are shown in the inbox and not retried.
- Text and button replies only; no voice or images. No template messages, so no WhatsApp reminders.
- BSUID change events (`user_id_update`) are not handled: such a customer starts a new conversation, and
  without a shared phone number cannot manage earlier bookings there.
- Rescheduling keeps the same service, staff member and branch.
- Up to 8 conversations are processed at a time and a cycle waits for the slowest, so a slow AI provider delays others.
- Publish the privacy additions (`WHATSAPP_PRIVACY_ADDENDUM.md`) after legal review.
