# Dawra v2 master goal

Turn Dawra from a working demo into something that feels like a real Cairo delivery app: fix every known bug,
rebuild the backend so orders never get stuck, and give every role a redesigned, bilingual (English and Arabic) interface.

The original version is kept as the Git tag `v1-original` (commit 090de03). All v2 work happens on the
`dev/dawra-v2` branch, one commit per milestone, and every bug fix ships with a test that fails before the fix.

## Milestones

1. **Foundation.** One `docker compose up` runs SQL Server and the app on any OS. The app creates, seeds and
   upgrades its own database through versioned migrations (`database/migrations`). Settings in `appsettings.json`
   and user secrets. SQL tests skip cleanly without a database. CI runs on Linux against SQL Server.
2. **Critical bugs.**
   1. Arabic text is saved as "?" (`VARCHAR`): move text to `NVARCHAR` and send `NVarChar`.
   2. A zone stops selling when no rider is online: checkout no longer needs a rider, partners accept into
      "Ready for rider", and dispatch assigns a rider as soon as one is available.
   3. Full card numbers are stored: keep only brand, last four digits and a fake token.
   4. Error codes outside -1..-9 (such as the -11 payment limit) are never shown.
3. **Remaining bugs.**
   5. Deadlocks surface as error pages: retry once and lighten isolation.
   6. Refund logic is duplicated: one cancellation procedure for customer cancel, suspension and blacklist.
   7. No quantity control in the cart.
   8. Login ignores `ReturnUrl`.
   9. Partners cannot remove phones or clear their website.
   10. Web server and SQL Server clocks are mixed: use the database clock (Cairo time) everywhere.
4. **Backend.** Typed service layer (Ordering, Catalog, Dispatch, Payments, Accounts), order event log,
   background dispatcher with rider load cap, auto-cancel and refund of unaccepted parts after 20 minutes,
   live updates with SignalR, `/api/v1` JSON endpoints, `/health`, rate limits on checkout and reviews,
   password change, admin audit log, HTTP-level tests for every role.
5. **Design system and Arabic.** "A Cairo street at dusk": night blue, lantern amber, Nile teal, terracotta;
   Cairo and Noto Sans Arabic fonts (self-hosted); light and dark themes; English/Arabic switch with
   right-to-left layout and Arabic numerals option; redesigned customer pages (home, store, cart drawer,
   live tracking).
6. **Role redesigns.** Partner kitchen-ticket board, rider phone screen, admin zone health map and charts,
   accessibility pass (keyboard, WCAG AA contrast, labels in both languages).

## Rules

- Commits use the owner's identity and carry no AI credit lines.
- Nothing is pushed to GitHub until the owner says so. `main` and `v1-original` stay untouched.
- Each milestone ends with the app running (`docker compose up --build`) and all tests green.
