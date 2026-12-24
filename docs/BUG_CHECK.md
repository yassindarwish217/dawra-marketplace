# Dawra bug checks

The whole project was checked twice, on 22 and 24 December 2026. The main steps were tested in Safari and every page was also tested by script, on separate `DawraQA_` databases. The demo database was not used.

| | 22 December | 24 December |
| --- | --- | --- |
| Bugs found | 29 (3 high, 9 medium, 17 low) | 6 (1 medium, 5 low) |
| Bugs fixed | 29 | 6 |
| Tests after the fixes | 98 of 98 passed | 144 of 144 passed |

Twelve points are still open because they need a decision or a new feature. They are listed under [Still open](#still-open).

High means private data is exposed or people cannot use their account. Medium means a normal task fails. Low means a wrong text or a display problem.

## High

1. **The admin log stored password hashes, emails, phones and birth dates.**
   Repeat: create an admin, then open **Admin → Reports → Admin activity**. The new admin's password hash and contact details were in the Details column.
   Fixed: these values are never logged. Migration `004-private-admin-log.sql` cleans the old rows and keeps the rest of each row.
   Tests: `TheAdminLogNeverHoldsPasswordsOrContactDetails`, `TheMigrationCleansOldLogRowsAndKeepsTheRest`.
2. **Arabic text in usernames, emails, plates and promo codes was saved as question marks.**
   Repeat: register with an Arabic username: the site answered with an error page. Register two riders with different Arabic plates: the second was refused as "already registered".
   Fixed: migration `005-unicode-accounts.sql` changes the columns to Unicode and keeps existing data. Text that was already saved as `????` cannot be recovered.
   Test: `ArabicUsernamesEmailsPlatesAndCodesAreKeptAndStayDistinct`.
3. **A zone admin could read the log of every admin.**
   Repeat: sign in as a zone admin and open **Reports**.
   Fixed: a zone admin sees only their own actions. A super admin still sees everyone's.
   Test: `AZoneAdminOnlySeesTheirOwnActions`.

## Medium

4. **A new rider was online at once** and could be given a job before their first sign-in.
   Repeat: register a rider, then have a store in that zone accept an order.
   Fixed: a new rider starts offline.
5. **Blank error pages.** Repeat: open the checkout review and switch the language or theme, or open `/shop/checkout/place` directly.
   Fixed: form addresses go to their own page, and every error has a normal page. Tests: `OpeningAFormAddressGoesToItsPage`, `ErrorPagesAreRealPagesInArabicToo`.
6. **Reorder refused after emptying the cart.** Repeat: add an item, remove it, then press **Order again** on an old order.
   Fixed: an empty cart is reused. Test: `ReorderUsesAnEmptiedCartButNotAFullOne`.
7. **A quantity could not be lowered when stock was short.** Repeat: have 5 in the cart, let stock drop to 2, press minus.
   Fixed. Test: `AQuantityCanGoDownWhileStockIsShort`.
8. **The background order worker could stop the whole site** on an unexpected error. Found by reading the code.
   Fixed: it logs the error and tries again next round. Test: `TheOrderWorkerSurvivesAnyDatabaseFailure`.
9. **A username pasted with an invisible character** crashed registration, or made an account that could never sign in.
   Fixed: these characters are removed. Test: `UsernamesWithInvisibleCharactersCanSignIn`.
10. **Sending a placed order again said "Something in your cart changed"**, although the order was placed. Only one order was ever created.
    Fixed: it now says the order was placed. Test: `SendingTheSameOrderTwicePlacesItOnceAndSaysSo`.
11. **Pages failed when many people acted at the same moment.** Repeat: accept, pick up and deliver several orders at once. The rider page sometimes showed "This record changed".
    Fixed: a read that loses a database conflict is retried, as writes already were.
12. **Live updates could stop until the page was reloaded** after the server restarted or answered with an error.
    Fixed: the page connects again by itself.

## Low

13. An expired or changed checkout review showed its message in green, like a success. Now red, with the 10-minute limit explained.
14. "Too many attempts" was a plain text page. Now a normal page. Test: `TooManyAttemptsShowsAPage`.
15. English text on Arabic pages: the live update message, error pages, "Only 4 left", order status, cancel question and empty lists. Now Arabic. Test: `TheseTextsAreTranslated`.
16. On the Arabic zone map, a zone added by an admin had no name, and extra zones could fall outside the map.
17. A 12.5% voucher was not translated correctly.
18. A new product with wrong text in Units was saved with 0 units. Now refused. Test: `AProductWithBadUnitsIsNotSaved`.
19. The cart did not say which item was blocking checkout. Each item now shows its own problem.
20. The message for a refused voucher named the wrong reason. Test: `VoucherRefusalsSayWhy`.
21. On Arabic phones, the log out button covered the logo.
22. Registration lost everything typed after one mistake. It now keeps all fields except the password. Test: `RegistrationKeepsWhatWasTypedExceptThePassword`.
23. Success messages appeared again after a reload.
24. **Start shopping** on the homepage forgot the page the visitor came from.
25. "1 riders" on the zone map.
26. The homepage heading ran over the picture on a laptop screen.
27. A cancelled order said its voucher was back, even when that voucher had expired.
28. In the dark theme on a phone, **Remove from favorites** could not be read.
29. Very long names made phone pages wider than the screen.

## Second check, 24 December

This check followed the new design, the photo upload and the new **Reject** button for partners.

30. **Medium: some customers got an error page when many bought the same dish together.** Repeat: 50 customers place an order for the last 10 portions at the same moment.
    Fixed: checkouts in one area take turns. 10 customers get the dish and 40 read that the stock changed. Tests: `CheckoutRushTests`.
31. A cash order said "Refunded" for a cancelled part, although nobody had paid yet. It now shows what is still to pay in cash, and the rider sees the same amount. Test: `TheStoreRejectsAndTheCustomerReadsWhy`.
32. A closed store stopped the order only after **Place order**, without saying which store it was. The cart now names it before the review. Test: `AClosedStoreIsNamedInTheCartBeforeTheReview`.
33. The product form and the new business form lost everything after one mistake. They now keep what was typed. Tests: `ABadPhotoOrDiscountIsExplained`, `ABusinessApplicationKeepsWhatWasTyped`.
34. Partner and rider reports showed an error page for a period of thousands of years. Test: `APeriodOfManyYearsStartsAtTheFirstSale`.
35. The average order in the admin zone report counted parts that were cancelled.

Bugs without a named test were checked by hand in the app or by script after the fix.

## Checked and working

- **Rejecting:** only the store itself can reject, and only while its part is new. Rejecting and cancelling at the same moment refunds once. With a voucher over two stores, the customer and the rider see the same amount left to pay. Tests: `RejectTests`, `RejectPageTests`.
- **Orders:** double click on checkout gives one order. Two customers buying the last item: one wins. Price, stock, fee or store changes during checkout are refused with a message. An expired review orders nothing. Double accept, pickup and delivery count once. Three-store orders arrive in parts.
- **Money:** worked out by hand for a three-store order: 205.00 products + 60.00 delivery − 68.33 voucher = 196.67. Cancelling two parts refunded 136.67, and the last part 60.00. Order totals and payments match.
- **Timing:** orders no store accepts are cancelled and refunded after 20 minutes. Orders wait when no rider is free. A rider never gets more than three jobs. A forced restart in the middle of an order kept sign-ins and the order.
- **Security:** orders, addresses, cards, vouchers and deliveries of other people are refused, and so are pages of other roles. Scripts are shown as text. Search input cannot change the database query. Repeated wrong passwords are limited. Links that lead to other websites after sign-in are ignored. 179 tries to open or change a page of another role were all refused, and so was every form sent without its security key. After fix 34, about 600 requests with wrong or very long values in the forms and links caused no server error. No package has a known security problem.
- **Display:** English and Arabic, light and dark, phone and desktop, empty lists. Keyboard: every control can be reached in order, and focus has a visible outline in the styles. The outline itself was not looked at on screen.
- **Setup:** the README steps work from a clean clone with Docker, and an older database upgrades without losing orders.

## Still open

These need a decision, a bigger redesign or a new feature, so they were not built.

Before going online:

1. The demo accounts, including the super admin, share a public password. Remove them or change it.
2. There is no HTTPS setup. The app needs HTTPS, secure-only cookies and the settings for running behind a proxy.
3. Sign-in limits are per network address (12 tries a minute). There is no lock per account, and behind a proxy all visitors would share one limit.
4. Logging out does not cancel a copied session cookie. It works until it expires or the password changes.
5. Card and wallet payments are simulated.

Features and decisions:

6. A job stays with its rider if they go offline or never pick it up. Nobody can move it to another rider.
7. An accepted order with no free rider waits without a limit.
8. Zone admins see reports for the whole platform. Should they see only their zone?
9. Customers cannot delete a saved card.
10. After a store is reinstated, its products must be switched on again one by one. The README describes this as intended.
11. The user directory has no pages, so it will be slow with many users.
12. Each open tab keeps a live connection. A browser allows about six, so a seventh tab can hang.
