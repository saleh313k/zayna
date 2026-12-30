# ZAYNA - Project Status

*Single source of truth for resuming work. Update at the end of every session.*
*Last updated: 2026-11-17 (Session 2 - recovery audit, email, password recovery, real profile, reviews, JWT hardening, repo hygiene, docs). Branch: `chore/recover-and-stabilize`.*

**Evidence labels used below**
- **VERIFIED** = I executed or directly inspected it in this session.
- **UNVERIFIED** = written/claimed but not compiled or run (see "Environment limits").
- **CLAIMED** = stated in docs/commits/roadmap only; not independently confirmed.

---

## 1. Environment limits of the last session (read first)

| Capability | Result |
|---|---|
| `git clone` of the repo | Works (repo is **public**) |
| .NET 8 SDK | Installed via apt (8.0.134) |
| `dotnet restore` / build / test | **Impossible here**: `api.nuget.org` is blocked by the sandbox (NU1301). **No backend build or test was run.** |
| `npm install` + `vite build` | **VERIFIED**: exit code 0 (after conflict fixes too) |
| SQL Server / Docker | Not available. No migration, DB or runtime test was executed. |

**Owner-run, 2026-11-17 (on `19b3484`, pushed to GitHub as `chore/recover-and-stabilize`):** `dotnet build` succeeded with 10 warnings (6x CS8618 nullable DTO properties in `BookingDtos.cs`, 2x CS8981 migration class named `init`, NU1902 on MailKit). **So all backend code up to `19b3484` compiles** (including the email, password, review and profile work). **But `dotnet test` ran ZERO tests:** `ZAYNA.Tests` was not part of `ZAYNA.sln`, so it was never built, and CI's "Test" step has been green while running nothing. Fixed on 2026-11-17 (test project added to the solution + two compile errors fixed in test files, see 5.1 item 7). `dotnet test` has therefore still never run a real test: first real run pending.

Consequence: backend changes made after `fe13d30` are **UNVERIFIED by a compiler**. Run `dotnet build` and `dotnet test` locally before trusting it (commands in section 7).

## 2. Repository state

- `main` = `e507d8f` ("production readiness"). It is **behind** `chore/stage0-stabilize` by 3 commits.
- **Unmerged work**: `chore/stage0-stabilize` (`7f9b938` Stage 0 stabilization + roadmap, `37cb180` salon list, `cb95f8c` gitignore). All other remote branches (`feature/mvp-google-auth`, `fix/*`, `test/backend-otp-tests`) have **0 commits ahead of main** (already merged; safe to delete).
- This session's work is on `chore/recover-and-stabilize`, cut from `chore/stage0-stabilize`. **Not pushed** (no credentials). Merge order: this branch -> main.
- 83 commits total. Authors: `saleh313k` (manual) and earlier Claude sessions.

## 3. Architecture (VERIFIED by inspection)

- Backend: .NET 8 solution, 5 projects: `ZAYNA.API` (controllers, startup, EF migrations), `ZAYNA.Core` (entities, DTOs, interfaces), `ZAYNA.Infrastructure` (EF context, services), `ZAYNA.Application` (nearly empty), `ZAYNA.Tests` (xUnit + Moq).
- Frontend: React 18 + Vite 5 + Tailwind 3, react-router, i18next (EN/AR), axios, `@react-oauth/google`.
- DB: SQL Server via EF Core 8; migrations in `ZAYNA.API/Migrations`; `DbInitializer` applies them (dev) and seeds demo salon + 2 stylists (dev only). Production: `Database:AutoMigrate=false`, use `dotnet ZAYNA.API.dll --pending|--migrate`.
- Auth: Google ID token + email/password; JWT with per-request "user still active" check; admin bootstrapped from `Admin:Email`.
- Infra: Docker compose (dev + prod), Caddy, backup/restore/deploy scripts, GitHub Actions CI (`.github/workflows/ci.yml`: dotnet restore/build/test, npm build, docker builds). **CLAIMED**: never run on a server.

## 4. Feature status (verified against code, not docs)

| Feature | Status | Evidence |
|---|---|---|
| Google sign-in, email register/login, salon registration wizard | Implemented | `AuthController`, `EmailAuthForm`, `WizardRegistration`; frontend calls match backend routes |
| Admin: dashboard, users, bookings, salon approvals | Implemented (real API) | `AdminController` 6 endpoints; admin components call `adminService` |
| Admin: **Reports** | **Real (2026-11-17); backend not yet built by owner** | `AdminReportsController`: `GET /api/admin/reports/summary` (totals by status, revenue of COMPLETED bookings, top 5 salons/services, per-day counts, new customers/salons) and `GET /api/admin/reports/bookings.csv` (no customer personal data; formula-injection safe; UTF-8 BOM for Arabic; capped at 50k rows, range max 366 days). Page `/admin/reports` + sidebar entry. Revenue = expected revenue (customers pay at the salon). The old page was six fake buttons. |
| Admin: Settings | Not built; hidden | The sidebar entry was replaced by Reports. The `/admin/settings` route still shows 'Coming soon' if opened by URL. |
| Booking journey (catalog, slots, atomic booking, cancel) | Implemented in code | `CatalogController`, `BookingService`, `BookingFlow.jsx`; **double-booking DB backstop was missing - see 5.1** |
| Salon-owner area (dashboard, appointments, services, stylists, branches/hours, settings) | Implemented | `OwnerController` (13 endpoints) + `components/salon/*` |
| Public salon pages (`/salons/:city/:slug`) | Implemented (basic) | `SalonDetail.jsx`, `PublicSalonsController` |
| **Claim salon** (`/claim/:salonId`) | **Stub** | `ClaimSalon.jsx`: all API logic commented out; no backend endpoint |
| Reviews | **Implemented end to end; backend UNVERIFIED** | Rewritten `ReviewController` (rating 1-5 validated, comment <= 1000, one review per booking enforced by a UNIQUE index + 409, ratings recalculated AFTER save, page size capped to 50, masked public names "Aisha B."). UI: `ReviewForm` on completed bookings, `SalonReviews` (average, star distribution, paged list) + ratings on salon cards/header in the booking flow. Catalog now returns `rating`/`totalReviews`. |
| Loyalty points | Partial (by design) | 10 points per completed booking; balance shown on Profile. **No redemption** (owner decision: no budget for rewards). Points are NOT used to weight ratings. |
| Review credibility | Implemented (badge only) | Every review is a *verified visit* (own, completed booking). Reviewer tier from completed-visit count: 1-2 verified, 3-9 regular, 10+ trusted (`ReviewerCredibility`, executed 15/15). NOT used to re-weight the star average. |
| Review moderation (admin) | **Implemented; compiles only by Roslyn syntax check, not yet built by owner** | `AdminReviewController` (`/api/admin/reviews`): list with filters + paging, **remove comment** (rating stays), **delete review** (ratings recalculated via shared `ReviewRatings`). Admin page `/admin/reviews` + sidebar entry. Actions are written to the app log with the admin id (no DB audit table yet). No schema change. |
| Account export / deletion (customers) | **Implemented; not yet built by owner** | `GET /api/customer/me/export` (JSON download) and `POST /api/customer/me/delete` (anonymise: needs password, or typed email for Google-only accounts; refuses while upcoming Pending/Confirmed/InProgress bookings exist; rate-limited; one DB transaction). Removes name/email/phone/password/Google link/notifications/loyalty history/OTP records/booking notes/review text; keeps booking rows and star ratings anonymously. UI: Profile -> "Your data". Rule `ActiveBookingRule` executed 13/13. Policy text updated to match. Salon owners / admins have no self-service deletion yet. |
| Email notifications (SMTP) | **Implemented, UNVERIFIED** | `SmtpEmailService` (MailKit), bilingual EN/AR `EmailTemplates`, confirmation + cancellation + reminder emails via `NotificationService`. Needs real SMTP settings and a first end-to-end test. |
| Booking reminders | **Implemented, UNVERIFIED** | `NotificationScheduler` rewritten (salon-local time, 5-min cycle, dedupe via saved Notification, no busy-loop) and now registered in `Program.cs`. Pure timing rule in `ReminderPolicy`. |
| Password recovery (forgot / reset / change) | **Implemented; token logic executed, rest UNVERIFIED** | Stateless signed token (no new table): `PasswordResetTokens`, `PasswordService`; `POST /api/auth/{forgot-password,reset-password,change-password}`; pages `/forgot-password`, `/reset-password`, `/account/password` (customers; linked from Profile). Link on the login form. |
| Salon-owner emails | **Implemented; owner build + 107 tests passed** | The salon owner (`Salon.UserId`) gets an email for every NEW booking (asks to confirm when Pending) and when the CUSTOMER cancels (with reason). Best-effort (never fails a booking). **Sent only to an active owner with a VERIFIED email** (these emails carry the customer's phone and notes; an unverified/mistyped address must never receive them). These are the only emails with the customer's phone and notes (customer emails never contain them: tested). |
| Email verification | **Implemented 2026-11-17; not yet built by owner** | Registration with email sends a verification link (stateless signed token bound to the address, 48 h, `/verify-email#token=`); `POST /api/auth/verify-email`, `POST /api/auth/resend-verification` (3/hour/user); banner with "send again" for unverified users; `isEmailVerified` now in every auth response. **Booking requires a verified email** (`Auth:RequireVerifiedEmailToBook`, default true; Google accounts and phone-only legacy accounts are exempt; error code `EMAIL_NOT_VERIFIED`). A successful password reset also marks the email verified (the link proves inbox access). Google sign-in already refused to merge into an unverified email account (it claims it and discards the old password): re-read and confirmed. Executed here: 29/29 checks on the tokens (incl. verification and reset tokens are not interchangeable) + shared `PublicUrl`. |
| Session security (password change ends old sessions) | **Implemented 2026-11-17; not yet built by owner** | Each login token carries `pv` = a short one-way fingerprint of the user's password hash (`SessionBinding`); the API compares it with the database on every request. A password reset, a password change, or Google claiming an unverified email account changes the hash and therefore signs out every older session (e.g. a stolen one). `change-password` returns a fresh token so the person changing their password stays signed in. Google/OTP accounts (no hash) keep a constant fingerprint. **Tokens issued before this change are rejected: everyone signs in once more.** Executed here: 15/15 checks. |
| Notification centre (in-app) | **Implemented 2026-11-17** | Bell with unread badge in the navbar for signed-in users (polls only the unread count every 60 s while the tab is visible), dropdown with the latest 10, mark one / all as read, click opens the booking (customers `/booking/:id`) or `/salon/appointments` (owners). `NotificationController` (`/api/notifications`, `/unread-count`, `/{id}/read`, `/read-all`): every query is filtered by the caller's user id (someone else's notification does not exist for you; the old `MarkAsReadAsync(id)` had no ownership check and is NOT exposed). Salon owners now also get an IN-APP notice (new booking / customer cancellation; types `SalonNewBooking=6`, `SalonBookingCancelled=7`, int column so no migration) even if their email is unverified (only the signed-in owner can read it; no phone/notes in the text); their EMAIL still requires a verified address. |
| SMS (Twilio) | Dormant |
 Keys are placeholders; code path skips quietly. Optional/last per roadmap. |
| Online payments (Thawani) | **Not implemented** | 3 methods in `ThawaniPaymentService` throw `NotImplementedException`; `Payments:OnlineEnabled=false` |
| Phone/OTP login | Legacy, unused by UI | Endpoints exist; frontend does not call them |
| Customer profile page | **Real data now (UNVERIFIED backend)** | New `CustomerController`: `GET /api/customer/me` (name, email, phone, member-since, loyalty balance, booking counts, favourite salon) and `PUT /api/customer/me` (display name only; email/phone are sign-in identifiers and need verification before they can be editable). `Profile.jsx` rewritten to use it; the invented rewards/stats, inert Redeem button and fake notification toggles were removed. |

## 5. Bugs and technical issues

### 5.1 FIXED this session (UNVERIFIED unless stated)
1. **Schema drift - double-booking backstop missing (HIGH).** The booking-journey commit changed `ApplicationDbContext` (unique filtered index on `StylistId, BookingDate, StartTime WHERE Status<>4`, unique `BookingNumber`, `decimal(18,3)` money, `TotalAmount` ignored) with **no migration**. Added hand-written migration `20261114000000_BookingModelSync` + updated snapshot + Designer. **Must verify**: `dotnet ef migrations add Check` should yield an empty migration (then `migrations remove`). Check for duplicate live slots before applying to existing data (query is in the migration's header comment). Also narrows `BookingNumber` to `nvarchar(450)` (SQL Server cannot index `nvarchar(max)`).
2. **16 files with unresolved merge markers (VERIFIED fixed).** Every file was one whole-file block whose two sides were byte-identical (a botched merge that duplicated content). Resolved by keeping one side plus any shared prefix/suffix. Files: `Readme.md`, `FILE_STRUCTURE.md`, `database/schema.sql`, `database/seed-data.sql`, `setup.ps1`, `project structure`, `frontend/.eslintrc.{cjs,json}`, `.prettierrc`, `public/{manifest.json,robots.txt}`, `ErrorBoundary.jsx`, `Modal.jsx`, `Pagination.jsx`, `hooks/useLocalStorage.js`, `docs/archive/...OLD-with-merge-conflict.md`. JSON/CJS/JSX parse OK; `vite build` exit 0. Note: the four JS/JSX files are **not imported anywhere** (dead code), and `ErrorBoundary` is not mounted.
3. **Unthrottled legacy auth endpoints (MEDIUM).** `send-otp` (anonymous, sends paid SMS = SMS-pumping/cost abuse), `verify-otp`, `register`, `login` now carry `[EnableRateLimiting("auth")]` (10/min/IP). Trivial attribute; **UNVERIFIED compile**.

4. **Email & reminders (ROADMAP S1, part 1) - compiles (owner build), not yet run.** New: `SmtpEmailService`, `NoopEmailService` (used when no provider is configured), `EmailTemplates`, `ReminderPolicy`; rewritten `NotificationService` (adds `BookingId` to notifications, email for confirm/cancel/remind, all channels best-effort) and `NotificationScheduler`. `BookingController` now sends the cancellation notice on both cancel paths (`/cancel` and `/status` -> Cancelled); previously nothing called `SendBookingCancellationAsync`. Fixed old scheduler bugs: enum-vs-string query (would fail at runtime) and the catch block that skipped the delay (busy loop). Added `MailKit` (now 4.16.0, see 5.1 item 8). Provider selection in `Program.cs`: `Email:Provider=SendGrid` -> SendGrid; else SMTP if `Smtp:Host` set; else no-op. Config keys: `Smtp:*`, `Notifications:RemindersEnabled`, `Notifications:ReminderLeadMinutes` (default 120); mirrored in `docker-compose.prod.yml` and `.env.production.example` (`SMTP_*`). 11 new unit tests in `ZAYNA.Tests/NotificationTests.cs` (not run). Known limits: single API instance only; failed reminder emails are not retried; salon owners ARE now emailed about new/cancelled bookings (see features).
6. **Password recovery (ROADMAP S1, part 2).** Design: token = `userId.expiry.HMAC-SHA256(derivedKey, userId|expiry|CURRENT passwordHash)`; unforgeable, expires (`Auth:ResetTokenMinutes`, default 60, clamp 10-1440), and **single-use** because a password change alters the hash. Key is derived (domain-separated) from `JwtSettings:SecretKey` - **rotating the JWT secret invalidates outstanding reset links** (harmless). Link is `{App:PublicUrl or first Cors origin}/reset-password#token=...` (URL *fragment*: never sent to servers/Referer; the page strips it from the address bar). Anti-enumeration: `forgot-password` always returns the same 200 message; the email is sent on a background task so timing does not leak; max 3 requests/hour/email. Google-only and Admin accounts get a "you use Google sign-in" email instead of a link and cannot reset/change a password. A reset clears the sign-in lockout; reset/change send a "password changed" email. Change-password verifies the current password (5 failures -> 15 min lock). All three endpoints are `[EnableRateLimiting("auth")]`. In Development the reset link is written to the API log (so you can test without SMTP). **Executed here:** a standalone harness compiled the real `PasswordResetTokens.cs` and ran 20 checks (expiry, single-use, wrong key, tampering, malformed/oversized input, URL-safe format): all passed. **Not executed:** the xunit tests (`PasswordResetTokenTests.cs`), `PasswordService`, controllers, templates (no NuGet). Frontend `vite build` exit 0 and EN/AR i18n key parity verified. Known limits: ~~existing JWTs stay valid after a password change~~ FIXED 2026-11-17 (see 'Session security'); change-password page is customer-only (salon owners have no account page yet); email *verification* is not done.
12. **Notification centre: MODEL CHANGE needing a migration (owner to generate).** `ApplicationDbContext` declares `HasIndex(n => new { n.UserId, n.CreatedAt })` on Notifications (the hot queries: my notifications newest first, unread count). Until the migration exists the app runs fine (an index is optional). Generate it: `dotnet ef migrations add NotificationUserIndex --project ZAYNA.API --startup-project ZAYNA.API`; `Up` must contain ONLY `CreateIndex` `IX_Notifications_UserId_CreatedAt`. Then run the `Check` migration to prove nothing else is pending (empty `Up`/`Down`), and remove it.
11. **Email verification (ROADMAP S1).**
 No schema change (`User.IsEmailVerified` already existed). Users registered by email BEFORE this change are unverified: they must click a link (banner -> "Send the link again") before they can book; set `Auth:RequireVerifiedEmailToBook=false` to switch the gate off. Dev: the link is written to the API log. Also a privacy rule: salon-owner notification emails are sent only to verified owner addresses (see the Salon-owner emails row).
10. **`Check` migration result (owner, 2026-11-17): NOT empty, exactly one difference.** `Up` only dropped `IX_Bookings_StylistId` (Bookings): my hand-written snapshot for `BookingModelSync` kept the plain `StylistId` index while adding the composite unique one, and EF considers the plain index redundant. Everything else I wrote by hand (`BookingModelSync`, `ReviewIntegrity`) matched the model exactly. Decision: KEEP the plain index (the composite one is filtered, `Status <> 4`, so it cannot serve queries that include cancelled bookings) by declaring `entity.HasIndex(e => e.StylistId)` explicitly. The owner's first `FixStylistBranchRelationship` migration (generated before this) wrongly contained that DropIndex: remove it (`dotnet ef migrations remove`) and regenerate; `Up` must then contain exactly DropForeignKey `FK_Stylists_Branches_BranchId1`, DropIndex `IX_Stylists_BranchId1`, DropColumn `BranchId1`.
9. **Model bug found by `dotnet ef` warnings (owner run, 2026-11-17):** `Stylist -> Branch` was configured `.WithMany()`, so EF also created a second, always-NULL foreign key `Stylist.BranchId1` (column + index + FK, present since the `init` migration) for the unused `Branch.Stylists` collection. Verified: nothing in the code uses `Branch.Stylists`, so it was dormant. Model fixed (`.WithMany(b => b.Stylists)`); **the column will be dropped by the next migration the OWNER generates**: run `dotnet ef migrations add FixStylistBranchRelationship --project ZAYNA.API --startup-project ZAYNA.API` and check that `Up` contains ONLY `DropForeignKey`/`DropIndex`/`DropColumn` for `BranchId1` (back up the DB first). Until then the old column is harmless (nullable, unused). Also set `Salon.Rating` and `Stylist.Rating` explicitly to `decimal(18,2)` (identical to the existing column type; silences the warning, no schema change).
7. **Tests were not in the solution (HIGH).** `backend/ZAYNA.sln` listed API, Core, Infrastructure and Application only. `dotnet build`/`dotnet test` and CI (`dotnet test backend/ZAYNA.sln`) therefore compiled and ran **no tests at all**; nobody noticed that two test files no longer compiled. Fixed: `dotnet sln add ZAYNA.Tests` (14 changed lines). Compile errors found by reading the tests against the code: `OtpServiceTests` used `ISmsService` (namespace `Zayna.Core.Interfaces`) with only `using ZAYNA.Core.Interfaces` - added the missing using; my `LoyaltyServiceTests` imported the wrong casing for `IRepository<T>` (it lives in `ZAYNA.Core.Interfaces`) - fixed. NOTE: this repo has BOTH `Zayna.Core.*` and `ZAYNA.Core.*` namespaces (different types in each, no duplicates): check the casing when adding a `using`. **Bit again 2026-11-17:** `AuthService.cs` is in `Zayna.Infrastructure.Services`, my new `SessionBinding` in `ZAYNA.Infrastructure.Services` -> owner build error CS0103; fixed by fully qualifying the reference. A Roslyn syntax-only check cannot see cross-file name resolution, so only the owner's `dotnet build` counts. A heuristic scan of all 101 backend files for types used without a visible namespace found no other case. RULE for new code: before referencing a type, check its `namespace` line (Zayna vs ZAYNA) and the referencing file's.
8. **MailKit 4.8.0 -> 4.16.0** (owner's build warned NU1902; CVE-2026-41319 / GHSA-9j88-vvj5-vhgr: STARTTLS response injection enabling SASL downgrade; affected < 4.16.0). STARTTLS on port 587 is our default, so this mattered. Package API unchanged for our usage; confirm with `dotnet build`. Using `Smtp__Security=SslOnConnect` (port 465) avoids STARTTLS entirely.
5. `saleh.bak` removed from the working tree at the owner's request. **It remains in git history** of the public repo (history rewrite not done).

### 5.2 OPEN - security (do these first)
1. **JWT signing key - HARDENED, rotation still required.** The key that was committed to this public repo is removed from the working tree and **refused by the API at startup in every environment** (only its SHA-256 fingerprint is stored in `Program.cs`). `appsettings.json` now has an empty key (must come from `JWT_SECRET_KEY` / user-secrets); `appsettings.Development.json` has a new `DEV-ONLY-...` key, which the API refuses outside Development. The old key remains in git history, so tokens signed with it must be considered forgeable: never use it again. Generate a production secret (>= 32 random chars) before deploying. Existing local login sessions are invalidated once (new dev key).
2. **`saleh.bak`** (5.2 MB SQL Server backup, possibly scraped `PublicSalons` data - see ROADMAP S10) was deleted from the tree but is **still downloadable from git history**. If the contents are sensitive or legally risky, rewrite history (git filter-repo) and force-push.
3. Google OAuth client id in `appsettings.json` is public by design (fine).
4. Twilio/SendGrid/Thawani values are placeholders (checked by pattern, values not printed).

### 5.3 OPEN - correctness / quality
- `NotificationScheduler` unregistered and timezone-buggy (also in ROADMAP S0/S1).
- No integration tests against SQL Server; concurrency/unique-booking behavior untested. Tests present: 18 (`BookingRulesTests` 11 Fact + 2 Theory, `OtpServiceTests` 5 Fact) - **never run by me**.
- ~~3 duplicate repository implementations~~ **Fixed 2026-11-17:** the two unused `Repository<T>` copies were deleted (zero references; the registered `GenericRepository<>` stays).
- `ZAYNA.Infrastructure.csproj` references `Microsoft.Extensions.*` **10.0.1** on a `net8.0` target (version mismatch risk).
- ~~`frontend/package.json` listed `node` as a runtime dependency~~ **Fixed 2026-11-17** (`npm uninstall node`; lockfile diff = only that package).
- ~~Duplicate `Footer.jsx` / `Footer.tsx`~~ **Fixed 2026-11-17.** NOTE: `Footer.tsx` is the live one (imported by `App.jsx`, 329 lines: bug-report form + WhatsApp); the deleted `Footer.jsx` was an unused 34-line stub. `vite-env.d.ts` remains (harmless). Owner decision: `Footer.tsx` still ships fallback defaults for EmailJS and a WhatsApp number (`VITE_*` can override them).
- ~~Two committed patch files in repo root~~ **Removed 2026-11-17** (still in git history).
- i18n: EN 476 keys vs AR 477; `home.footerColumns` is a string in EN but an object in AR (and `home.dir` missing in AR) - possible footer rendering bug.
- ~~`.env.example` omitted the footer's EmailJS/WhatsApp variables~~ **Fixed 2026-11-17**, and they now also reach production builds (Dockerfile `ARG`s + compose build args; before, production silently used the hard-coded defaults). Footer fallbacks changed from `??` to `||` so empty build args fall back instead of breaking the form.
- Bundle is 925 KB (single chunk); no code splitting.
- ~~Customer `Profile.jsx` showed invented data~~ **Fixed (see 4)**. It had hard-coded loyalty points, fake rewards/stats, an inert Redeem button, fake notification toggles and a Save that never called an API. `CustomerController.cs` was a 0-byte file. Still open on this page: loyalty *redemption* does not exist (backend has `CanRedeem/Deduct` but no endpoint/UI/reward catalogue); no per-user notification preferences.
- **Fixed: `LoyaltyService.GetCustomerPointsAsync` returned the number of history rows (always 0, collection not loaded) instead of `LoyaltyPointsBalance`.** 5 new unit tests (`LoyaltyServiceTests.cs`, not run).
- Loyalty double-award: **checked and closed**. Completed is a final state in `AllowedTransitions`, so a repeat Completed request gets 409 before points are awarded. Residual (low): two simultaneous Completed requests could both pass the check; the award is not in the same transaction as the status change.
- `SalonDetail.jsx` (`/salons/:city/:slug`) shows the SCRAPED public directory, not registered salons. Reviews/ratings of bookable salons appear in the booking flow (`/book?salonId=...`).
- Reviews still lack: salon-owner replies, a report button, editing/deleting one's own review, a DB audit trail of moderation actions (today: application log only). Admin moderation exists (remove comment / delete). Stylist ratings default to 5.0 with 0 reviews in the database; the UI must not show a stylist rating when `TotalReviews = 0` (it does not show stylist ratings at all today).
- **ESLint is not usable**: `.eslintrc.cjs` and `.eslintrc.json` both exist, but there is no `lint` script and no `eslint` dependency in `package.json`. Add a flat `eslint.config.js` + devDependencies if linting is wanted.
- `salonService.js:43` calls `/booking/salon/${id}/` with trailing slash (works in ASP.NET, cosmetic).
- 21 backend routes are not called by the frontend (OTP auth, reviews, branch/nearby, publicsalons search, salon branch/stylist POST/PUT, service CRUD). Some are superseded by `/api/owner/*`; candidates for removal/auditing (attack surface).

### 5.4 Docs vs implementation
| Docs say | Reality |
|---|---|
| Payments via **Stripe** (README) | Code is **Thawani** (and not implemented) |
| **OTP/SMS** is the primary auth (README, demo credentials table) | Primary auth is Google + email/password; OTP is legacy/unused |
| SMS+email **reminders 2h before** | Scheduler not registered; not working |
| Set up DB with `sqlcmd ... Database/schema.sql` + `seed-data.sql` | App uses **EF migrations**; `schema.sql` is a stale hand-written 13-table script (EF model has 17 tables) and the path is `database/` (lowercase) |
| "A complete ... booking system" | MVP incomplete: see section 4 |
| `docs/ROADMAP.md`: backend compiles (0 errors/58 warnings) | **CLAIMED** (user-confirmed, before Stage 0 edits); not re-verified |

**2026-11-17:** `Readme.md` was rewritten to match the code (no more Stripe / OTP / `sqlcmd` setup); `FILE_STRUCTURE.md` is now generated from `git ls-files` (`python3 docs/gen_file_structure.py`) so it cannot drift. Still outdated / not re-audited: `database/*.sql` (legacy reference), `docs/ARCHITECTURE.md`, `docs/TESTING_DEPLOYMENT.md`.

### 5.4c RESOLVED: `dotnet ef` works (owner, 2026-11-17)
Root cause was the **global `dotnet-ef` being 10.x**; `dotnet tool uninstall --global dotnet-ef` + `dotnet tool install --global dotnet-ef --version 8.0.11` fixed it (so the `Microsoft.Extensions.* 10.0.1` suspicion (2) was not needed for this). `dotnet ef migrations add Check ...` then ran and created a `Check` migration; **its contents are still unreported**: open the newest `Migrations\*_Check.cs`: if `Up` and `Down` are empty, the two hand-written migrations match the model exactly; otherwise paste it. Then `dotnet ef migrations remove --project ZAYNA.API --startup-project ZAYNA.API`. The repo has `.config/dotnet-tools.json` pinning 8.0.11 (`dotnet tool restore`) once the pin patch is applied.

### 5.4b (superseded, kept for history) `dotnet ef` fails: `Could not load file or assembly 'System.Runtime, Version=10.0.0.0'` (OPEN, owner 2026-11-17)
`dotnet ef migrations add Check --project ZAYNA.API --startup-project ZAYNA.API` builds, then crashes in the tool host. Not a migration problem. Suspects, in order: (1) the **global `dotnet-ef` is 10.x** while the projects use EF Core **8.0.0** (fix: pinned `dotnet-ef 8.0.11` in `.config/dotnet-tools.json`; run `dotnet tool restore`, then retry); (2) `ZAYNA.Infrastructure` references `Microsoft.Extensions.Hosting / DependencyInjection.Abstractions / Http` **10.0.1** on a `net8.0` target - if the API itself fails to start with the same error, align them to 8.0.x (change only with `dotnet restore` available; watch for NU1605 downgrade errors from `Microsoft.Data.SqlClient 6.1.3`/`Azure.Identity`). Evidence wanted: `dotnet ef --version`, `dotnet --list-runtimes`, and whether `dotnet run --project ZAYNA.API` starts.

### 5.5 Scripts (fixed 2026-11-17, `bash -n` executed on all 7: OK)
All shell scripts were committed non-executable (mode 100644; `./deploy/scripts/deploy.sh` would fail on Linux), `setup.sh` had no shebang, `dev.sh` / `test-api.sh` had `#!/bin/bash` on line 5 (ignored), and the dev scripts used the obsolete `docker-compose` v1 command. Now: mode 100755, `#!/usr/bin/env bash` on line 1, `docker compose`. Line endings were already protected by `.gitattributes`.

### 5.6 Privacy & legal facts (verified from the code 2026-11-17; the policy text is derived from these)
- Oman PDPL = Royal Decree 6/2022 (in force 13 Feb 2023; executive regulation: Ministerial Decision 34/2024; authority: MTCIT). Consent is the primary lawful basis; data-subject rights and cross-border-transfer rules apply. Law-firm sources disagree on enforcement details: have a lawyer confirm obligations (consent wording, breach notification timelines, transfers, any registration duty).
- Data held: name, email, optional phone, bcrypt password hash, Google subject id/email/name, bookings (+ free-text notes, cancellation reason), reviews (public, name masked "Aisha B."), loyalty points, notification records, OTP records (phone, legacy), salon business data.
- Browser storage only: `token` (JWT, 24 h), `user`, `language`. No cookies set by the app, no analytics.
- Third parties: Google Sign-In; **Google Fonts** (the visitor's IP is sent to Google - self-host the fonts to avoid this); SMTP provider (emails); EmailJS (footer bug-report form); hosting provider; WhatsApp link (user-initiated).
- ~~GAP: no account deletion/export~~ **Implemented 2026-11-17 (customers)**, see the feature table; still open: salon owners/admins cannot self-delete, no automatic retention/deletion of inactive accounts, no cookie banner needed today (none set) but revisit if analytics are added.
- Dead UI text found: `home.footerColumns` (and `home.dir`) in the i18n files are not used by any component.

### 5.7 Deployment audit (2026-11-17; files read against the code, scripts executed against a simulated database)
- **Verified correct by reading:** `curl` exists in the API runtime image; the API runs as non-root; `ForwardedHeaders` run
  BEFORE the rate limiter with `KnownNetworks/KnownProxies` cleared (each real client gets its own login-attempt limit behind
  Caddy); `JwtSettings__ExpiryHours` matches the code; Caddy routes `/health/*` and `/api/*` to the API (so `deploy.sh`'s
  final health check is real); the app's DB login is `db_owner` on `ZaynaDB` only (never `sa`); production refuses to start
  on pending migrations (so `--migrate` is a mandatory deploy step); deploy and backup scripts pass `shellcheck`.
- **Fixed:** (1) `restore.sh` on a NEW server left the app's DB user orphaned -> re-linked (see `restore-fix.md`);
  (2) a failed `RESTORE` left the database in SINGLE_USER mode with the app stopped and no guidance -> now restores
  MULTI_USER, keeps the app stopped and prints what to do; (3) `test-api.sh` was two legacy scripts glued together: its
  second half built images and pushed them to a non-existent `registry.zayna.om` (it ran after the tests), it used
  `cd Backend`/`cd Frontend` (fails on Linux), its tests passed on ANY response and it called `send-otp` (a real SMS if
  Twilio is configured) -> rewritten as a strict, read-only smoke test.
- **Added:** `deploy/scripts/verify-backup.sh`: non-destructive restore test (restores into `ZaynaDB_verify`,
  `DBCC CHECKDB`, row counts vs live, always drops the temp DB, exit 0 only if consistent). **Never run against a real SQL
  Server**: the first real run on the server IS the rehearsal.
- **Still stale / open:** `setup.sh` (hard-coded `YourStrong@Passw0rd`, old `/opt/mssql-tools` path) and `dev.sh` are
  legacy dev helpers not used by docs or CI (prefer `docker compose up --build`); no Content-Security-Policy header in
  `deploy/Caddyfile` (Google sign-in needs a tested policy); the off-server backup destination is the owner's choice;
  Docker images have never been built.

## 6. Remaining MVP work (priority order)

0. **Gate: run backend build + tests locally** and fix anything my unverified edits broke.
1. Security: rotate JWT secret; decide on `saleh.bak`.
2. Verify migration `BookingModelSync` (empty-diff check + apply on a copy of real data).
3. **Local end-to-end smoke test** (register salon -> admin approves -> set hours/services/stylist -> customer books -> owner completes). Never done; fix findings.
4. SQL Server integration tests (Testcontainers) for slot concurrency / unique booking numbers / cancel frees slot (ROADMAP S0).
5. **Verify email**: set `Smtp__*`, create a booking, cancel it, check both emails (and spam folder; configure SPF/DKIM for the From domain). Then test reminders (set `Notifications:ReminderLeadMinutes` high and book a slot a few hours out).
5b. **Verify password recovery**: request a reset from `/forgot-password` (Development: copy the link from the API log; production: from the email), set a new password, confirm the old link no longer works, sign in. Then rest of ROADMAP S1: **email verification** (affects login gating; needs a design decision and probably a migration), in-app notification bell UI (backend `GetUserNotificationsAsync` exists; no controller/UI yet), welcome email, salon-approved/rejected emails, email the salon owner on new bookings.
6. Replace stubs: admin Reports (real queries + CSV), admin Settings, or hide their routes/menu entries until built. Decide Claim-salon fate (ROADMAP S10 legal question first).
7. Reviews UI + loyalty UI (ROADMAP S3).
8. Payments (Thawani) - only after merchant sandbox keys exist.
9. Clean-up: remove dead repos/files/patch files, fix csproj version mismatch, rewrite README/FILE_STRUCTURE/schema docs to match reality, delete merged remote branches.

## 6b. Production-readiness checklist (honest status)

Nothing below may be called done until it has been *executed*. "Written" is not "verified".

**P0 - blockers (do before any real user)**
| # | Item | Status |
|---|---|---|
| 1 | Backend compiles and ALL tests pass (`dotnet build` + `dotnet test`) | Build: **verified by owner** at `19b3484`. Tests: **never run** (they were outside the solution). Next: `dotnet test` on the commit that adds them. Executed here via harness against the real source: OTP, loyalty, booking policy, salon clock, `AppException`, booking state machine (44 checks, all pass); plus token/credibility/reminder logic (earlier harnesses). |
| 2 | Migrations verified: `Check` migration must be EMPTY after `BookingModelSync` + `ReviewIntegrity` (both hand-written); then run the `FixStylistBranchRelationship` migration (5.1 item 9) on a COPY of real data; duplicate pre-flight queries run (in each migration's header) | `dotnet ef` now works; `Check` was generated, **contents not yet reported** |
| 3 | Production JWT secret generated and set; old key never reused | Enforced by startup; secret not yet set |
| 4 | Full smoke test: salon registers -> admin approves -> owner sets hours/services/stylist -> customer books -> owner completes -> customer reviews -> emails arrive | Never run |
| 5 | Real SMTP configured, SPF/DKIM/DMARC on the sender domain, test emails not in spam | Not done |
| 6 | Staging deployment via `docker-compose.prod.yml` + Caddy (HTTPS), backup + RESTORE rehearsal (`deploy/` scripts) | Never run |
| 7 | Legal pages (Terms, Privacy / Oman PDPL) | **Draft written and wired (2026-11-17), NOT launch-ready:** `/terms` and `/privacy` (EN+AR), footer links, consent notice on Login and on the registration wizard's Google button, **required consent checkbox** on email registration. **A qualified Omani lawyer must review the text** (`components/legal/legalContent.js`) before launch. Still open: account deletion/export (see 5.6), operator legal name/address/contact, the 'Salon agreement' referenced by old UI text, decision on the scraped `PublicSalons` data (ROADMAP S10). |
| 8 | Repo hygiene | **Mostly done (2026-11-17):** removed the 2 committed `.patch` files, 2 unused `Repository<T>` classes, the unused `Footer.jsx` stub (the live footer is `Footer.tsx`), the stray `node` npm dependency, a stale `project structure` file; stale hand-over note archived. **Still open:** `Microsoft.Extensions.* 10.0.1` packages on a `net8.0` target (change to 8.0.x only when you can run `dotnet restore`). |

**P1 - needed for a trustworthy launch**
- Review moderation: **admin remove-comment / delete done**; still: owner reply, report button, audit table.
- ~~Email verification~~ **Done 2026-11-17**; ~~JWT revocation after password change~~ **Done 2026-11-17** (session fingerprint); still: SAFE email/phone CHANGE (needs verification of the new address), disabling a user already ends sessions (checked per request).
- ~~Salon-owner notifications (new booking / cancellation)~~ **Done 2026-11-17**; still: ~~notification centre~~ done (see features); welcome email, salon-approved/rejected emails, email verification.
- ~~Admin Reports + Settings~~ **Reports done; Settings hidden** (build a real settings page only when there is a setting to change).
- Observability: `/health/live` and `/health/ready` exist (verified in `Program.cs`) and non-Development logging is JSON. Still missing: error tracking, alerting, uptime monitoring.
- Integration tests on real SQL Server (Testcontainers) for slot concurrency, unique booking number/review, cancellation freeing a slot.
- CI green on every PR; ESLint flat config; frontend tests for critical flows (login, booking, review).
- Accessibility pass (keyboard, contrast, RTL) and mobile QA; bundle splitting (925 KB single chunk).

**P2 - later**: online payments (Thawani, needs merchant keys), SMS (Twilio), loyalty redemption (needs a reward decision), Claim-salon flow.

## 7. How to resume

```bash
git fetch --all
git checkout chore/recover-and-stabilize
# Backend (not run by the last session!)
cd backend && dotnet restore ZAYNA.sln && dotnet build ZAYNA.sln -c Release && dotnet test ZAYNA.sln   # tests are now part of the solution
dotnet ef migrations add Check --project ZAYNA.API --startup-project ZAYNA.API   # must be EMPTY; then: dotnet ef migrations remove --project ZAYNA.API --startup-project ZAYNA.API
# Frontend (verified working)
cd ../frontend && npm install && npm run build
```
Required config to start the API: `ConnectionStrings:DefaultConnection`, `JwtSettings:*` (new secret, >= 32 chars), `GoogleSettings:ClientId`, `Cors:AllowedOrigins`, optional `Admin:Email`.

If sharing build output with a new session: paste `dotnet build` errors/warnings and `dotnet test` summary so work can proceed against compiler-verified state.

## 8. Session log

| Date | Session | Summary |
|---|---|---|
| 2026-11-17 | 2o (notification centre) | Built the in-app notification centre (controller, bell, owner in-app notices). New xunit tests: 4 (in `SalonNotificationTests`) -> expected total **145**. Model change pending a migration (see 5.1 item 12). Gaps: no "view all" page (dropdown shows the latest 10), notifications are never purged. Re-delivered as a script package after a sandbox reset. |
| 2026-11-17 | 2n (build fix) |
 Owner's build of the session-security patch failed: CS0103 `SessionBinding` in `AuthService.cs` (namespace casing: `Zayna` vs `ZAYNA`). Fixed by qualifying; scanned the whole backend for the same mistake (none; the scanner was self-tested by re-introducing the bug). Also: `dotnet build` must be run in `backend/`, not the repo root. |
| 2026-11-17 | 2m (session security) | Owner tested email verification and pushed. Password change/reset now ends all older sessions (token fingerprint, no schema change). Executed here: `SessionBinding` 15/15. New xunit tests: 8 (`SessionBindingTests`) -> expected total **141**. Everyone signs in once after deploying this. `vite build` exit 0. |
| 2026-11-17 | 2l (email verification) | Owner: **107/107 tests pass**, changes pushed, repo now private (so the sandbox can no longer clone it; patches are verified against their build base only). Built email verification end to end (tokens, service, endpoints, banner, verify page, booking gate) and a privacy rule for owner emails. Executed here: tokens + PublicUrl 29/29; notification service 31/31 (incl. unverified-owner case). New xunit tests: 26 (`EmailVerificationTests` 25 + 1 in `SalonNotificationTests`) -> expected total **133**. `vite build` exit 0; i18n parity. |
| 2026-11-17 | 2k (salon emails + reports) | Owner: all working (migrations applied, API healthy). Built salon-owner emails (new booking / customer cancel) and real admin Reports + CSV. Executed here: 30/30 (notification service + templates incl. privacy checks) and 21/21 (`ReportRange`, `CsvField`). New xunit tests: 25 (`SalonNotificationTests` 10, `ReportRangeTests` 4, `CsvFieldTests` 11) -> expected total **107**. `vite build` exit 0; i18n parity. |
| 2026-11-17 | 2j (migration check) | Owner results: build OK; **82/82 tests pass** (71 + 11 `ActiveBookingRuleTests`); `Check` migration revealed one snapshot difference (`IX_Bookings_StylistId`), fixed by an explicit model index; `FixStylistBranchRelationship` to be regenerated. |
| 2026-11-17 | 2i (moderation + deletion) | Owner fixed `dotnet ef` (global tool 8.0.11) and ran it: warnings revealed a duplicate FK (`Stylist.BranchId1`) and untyped `Rating` decimals -> model fixed (migration to be generated by owner). Built admin review moderation (remove comment / delete) and customer data export + account deletion (anonymise), shared `ReviewRatings`, `ActiveBookingRule` (executed 13/13), tests `ActiveBookingRuleTests`, EN/AR UI and policy text. `vite build` exit 0; Roslyn syntax-only clean; backend not yet compiled by owner. |
| 2026-11-17 | 2h (legal) | Tests: owner ran `dotnet test` on the solution: **71/71 passed** (22 old + 49 new; first real run). `dotnet ef` failed (`System.Runtime 10.0.0.0`): pinned `dotnet-ef 8.0.11`; owner evidence pending. Added draft Terms + Privacy (EN/AR), footer links, consent checkbox/notices. Verified by execution: legal content structure parity (node), consent notice rendered in EN and AR (links correct), `vite build` exit 0. |
| 2026-11-17 | 2g (tests found dead) | Owner pushed the branch and built it: compiles. Discovered tests were outside the solution (zero tests ever ran; CI green but empty). Added them, fixed 2 compile errors in test files, bumped MailKit to 4.16.0 (CVE). Executed 44 checks against the real OTP / loyalty / policy / clock / exception / state-machine code via a harness (all pass). xunit run itself still pending on the owner's machine. |
| 2026-11-17 | 2f (hygiene + docs) | Removed dead/duplicate files, fixed scripts (shebang, +x, compose v2), piped footer env vars into production builds, rewrote README, generated FILE_STRUCTURE.md, corrected dates. `vite build` exit 0, `bash -n` on all scripts OK, YAML valid. Docker/compose not runnable here. |
| 2026-11-17 | 2e (reviews + JWT) | Reviews end to end (bug fixes: ratings were always one review behind, unvalidated rating, duplicate race, unbounded paging, published full names; new UI + credibility badge), migration `ReviewIntegrity` (hand-written, unverified), JWT hardening (burned-key refusal, DEV-ONLY key). Executed: `ReviewerCredibility` harness 15/15; `vite build` exit 0; i18n parity. Roslyn syntax-only clean. Backend not compiled. |
| 2026-11-17 | 2d (profile) | Replaced the fake customer Profile with real data (new `CustomerController`, `AuthContext.updateUser`), fixed loyalty balance bug, 5 tests. `vite build` exit 0; i18n parity verified; Roslyn syntax-only check clean for new C#. Backend still not compiled by anyone after `fe13d30`. |
| 2026-11-17 | 2c (password recovery) | Forgot/reset/change password end to end (stateless token, no migration), EN/AR UI, 13 xunit tests written. Token logic executed via standalone harness (20/20 pass); `vite build` exit 0. Found: fake data on Profile page, unusable ESLint setup. Backend still not compiled by anyone after `fe13d30`. |
| 2026-11-17 | 2b (email) | Owner: build OK (10 warnings), will rotate JWT, `.bak` deletion approved, SMTP chosen. Added SMTP email + bilingual templates, rewrote/registered reminder scheduler, cancellation notices, config + tests. Roslyn syntax-only check clean; not compiled. |
| 2026-11-17 | 2 (recovery) | Full audit. Resolved 16 conflict-marker files (verified), rate-limited 4 legacy auth endpoints, added missing EF migration (unverified), created this file. Frontend build verified; backend could not be built (no NuGet access). Nothing pushed. |
| 2026-11-17 | 2p (deployment audit) | Read compose/Dockerfile/Caddy/scripts against the code; fixed restore on a new server and failed-restore handling; added `verify-backup.sh`; rewrote the legacy `test-api.sh`; updated the runbook. `shellcheck` clean; scripts exercised against a simulated database. The sandbox was reset before this could be committed, so it is delivered as files (no patch). No application code changed (tests stay 145). |