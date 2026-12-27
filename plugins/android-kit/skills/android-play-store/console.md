# Play Console: app, testing, products, forms, listing, production

The owner does each step; Claude prepares every value to paste. The 2026 console has no Settings item for account-wide things: they are under **Manage account** in the left menu, above the app.

## Create the app

All apps > **Create app**: name, default language, **App** or **Game**, **Free** or Paid, tick the declarations.

- The form asks for the **package name** up front (Check availability). It can never change.
- A free app gets "automatic protection" (Google adds an installer check that sends sideloaded copies to Play). Leaving it on is fine.

## Internal testing

1. Testing > **Internal testing** > Create new release. Accept **Play App Signing**.
2. Upload the `.aab`. Release name `<version> (<code>)`. Release notes in the `<en-US>…</en-US>` form.
3. Testers: create `<testers list>` with each tester's Google account. Each opens the opt-in link on an Android phone and installs from Play.

In-app products need this upload first: Play refuses them until a build with the billing permission exists.

## One-time products

Monetize with Play > Products > **One-time products** ("In-app products" in older consoles) > Create product. Product ids should match iOS. Two pages:

**Product details**
- Product ID, name, description. **Description: 50 to 200 characters**, longer than iOS allows for, so write Play ones.
- Tags: leave empty. Icon: 512 x 512 PNG.
- Tax category: Digital app sales (default). Payment location restriction: unrestricted.
- Age rating: the all-ages option (shown only in some US states).

**Purchase option**
- ID such as `buy` (**no periods** here, unlike the product id). Type **Buy**. No tags.
- Advanced: leave "more than one in a single transaction" unticked unless the app buys quantities; classification **Digital content**. (No Backwards compatible box for a product with one option.)

**Availability and pricing**
- All regions. **Set prices** > **Bulk edit pricing**: keep every country ticked (header box) > **Continue** > enter the USD price; Play converts to local prices.
- **Save**, then **Activate**.

## License testing

An account setting, not part of the app. **Manage account** > expand **Play apps settings** > **License testing**. Tick `<testers list>` (one list serves both internal testing and license testing), add the Google account of every tester's phone, License response **RESPOND_NORMALLY**, **Save changes**. Their purchases use a test card; nobody is charged.

## App content

Monitor and improve > Policy and programs > **App content**. Easiest: Dashboard > Set up your app > **View tasks** lists all the tasks in order and links to each.

| Form | Notes |
|---|---|
| Privacy policy | A live URL. The page must mention Android before review |
| App access | "All functionality available without special access" if there is no login |
| Ads | Whether the app shows ads |
| Content rating (IARC) | Category, then violence, sex, language, drugs, gambling. Timed play with no wagering or prizes is not gambling. Digital purchases: Yes, tick only "Purchases of digital goods". Random items (loot boxes): No if each pack has a fixed count. Note user interaction, sharing between players, player trading |
| Target audience | Picking "13 and over" keeps an app not designed for children outside the Families policy |
| Data safety | List what the app and its SDKs collect. A Unity game with Unity Analytics/IAP: Purchase history, Device or other IDs, App info and performance > Diagnostics; all for Analytics; processed by Unity as a service provider, so **not shared**; encrypted in transit. No account: answer "No" to the deletion request option unless the website offers one |
| Government apps, Financial features, Health | Usually No / none |
| Trader status (EU) | A company selling in-app purchases is a trader. Play shows the trader's address, phone and email to EU users: `<public email>` and a business phone only |

Terms of Service URL (Store settings) is optional; leave it empty if there's no terms page.

## Store listing

- Short description: **80 characters max**. Full description: 4000 max; the iOS one usually works.
- App icon 512 x 512, 32-bit PNG.
- Feature graphic 1024 x 500.
- Phone screenshots: **16:9 or 9:16 only**, 2 to 8 of them, each side 320 to 3840 px; 4 or more at 1080 px or more for promotion. Capture at 1080 x 1920 if you can (Unity: the Game view at that custom resolution). To widen 1080 x 2160 captures to 9:16 without cropping, smear the side margins:
  `ffmpeg -i in.png -vf "pad=1215:2160:67:0,fillborders=left=67:right=68:mode=smear" out.png`
- **AI asset declaration** (appears after the listing assets): choose **Don't label assets** unless an image, video or audio generator made any of them. Art drawn in code and real captures don't count. Check how each shipped asset was made before answering.
- Store settings (Grow users > Store presence > Store settings): App or game, category, **tags** (up to 5, genres only, from [play-store-tags.md](play-store-tags.md)), contact email `<public email>`, optional business phone, website.

## Production

Skip closed testing if the account is an organization: the dashboard suggests it, but the 12-testers-for-14-days rule is for new personal accounts.

**Before you start**
- Dashboard: every "Set up your app" task has a green tick.
- Every one-time product is **Active**.
- The version code passed the phone check on internal testing.
- **Managed publishing** (dropdown at the top of **Publishing overview**) matches the owner's release standard. Off: live as soon as Google approves. On: approval waits for **Publish changes**.

**The release**
1. Test and release > **Production** > **Create new release** > **Add from library** (or upload the `.aab`). Check the version name and code it shows.
2. Release name `<version> (<code>)`; release notes in the `<en-US>…</en-US>` form > **Next**. Clear errors; read warnings, most can stay.
3. **Countries / regions** tab > **Add countries / regions** > tick the header box for all, or match iOS > **Save**.
4. Back on the release > **Save**.
5. **Publishing overview**: read the list of changes and let the quick checks finish > **Submit N changes for review**. Nothing is in review until this click.

First review: usually a few days, sometimes longer; don't promise a launch date. Google emails when it's done.

**Expected notices on a first release**
- "App signing key choice will be fixed once you publish to an open track": fine with Play App Signing.
- Missing deobfuscation file: ignore it if the app doesn't use R8/ProGuard.
- "Closed testing - Alpha" changes in the list: left by opening that page. Harmless; **Save for later** leaves them out.
- Geo-blocking: information about EU rules; **Dismiss**.
- "Catalog access preferences": since 2026-07-22 Google shares listings (name, icon, text, screenshots, video) with enrolled third-party US Android stores; installs and purchases still go through Play. Default is included. Ask the owner; [how to opt out](https://support.google.com/googleplay/android-developer/answer/17117200).

## After approval

1. Open `https://play.google.com/store/apps/details?id=<package name>`. The app can take a few hours to show up in Play search.
2. Install the public version on a phone and repeat the short check.
3. Update the app's website in one pass:
   - Google's own badge, unaltered ([PNG](https://play.google.com/intl/en_us/badges/static/images/badges/en_badge_web_generic.png)), linked to the listing. The file has clear space built in, so at the same height it looks smaller than Apple's.
   - The line "Google Play and the Google Play logo are trademarks of Google LLC."
   - Every "coming soon" or "iPhone only" wording, the page description and the share image.
   - Support: Google Play receipts beside Apple's, and [Google Play's refund steps](https://support.google.com/googleplay/answer/2479637).
4. Record the date and version code in the wiki.
