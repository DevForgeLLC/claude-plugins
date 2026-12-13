# App Store Connect, TestFlight, App Review

The app's own answers file holds the values to type (a worked example in the local values file shows the shape: `docs/app-store/ios-submission-answers.md`). This file holds what surprised us on the pages themselves.

## Forms

- **Version number:** see SKILL.md step 4 (a new record says 1.0).
- **Pricing and Availability:** "iPhone and iPad Apps on Apple Silicon Macs" and "Apple Vision Pro" both default to **ticked**. Untick both for an iPhone-only app that was never run there; they can be ticked later without a new build.
- **Business > EU trader status (Digital Services Act):** every account must declare trader or non-trader before it can submit apps or updates, even one that doesn't sell in the EU. A company is a trader. A trader's phone, email and address are shown publicly on EU store pages, so use a dedicated public phone and email, never personal ones; ask the owner which. Apple verifies them, which can take days or longer, and until then the app isn't available in the EU, so start early.
- **Product Page > Header and Search Results:** optional marketing artwork (5244 × 2950 or 3840 × 1646). Leave it empty unless the owner has art.
- **Screenshots:** only **iPhone with Dynamic Island (medium display)** is required, 1206 × 2622 (or 1179 × 2556); Apple scales it down for smaller phones. Larger sizes and iPhone Duo live under "View All Sizes in Media Manager" and are optional. Leave the iPad and Apple Watch tabs empty for an iPhone-only app. Screenshots never show the Dynamic Island; it is a hardware cutout. One set per size, up to 10: pick one theme, and use real photos where the app shows photos, not drawn sample art.
- **Keywords:** no trademarks of other companies or apps (guideline 2.3.7).
- **App name taken:** App Store Connect says so only at New App. A short variant that matches the website domain works; the home-screen name may stay shorter if similar (guideline 2.3.8).
- **Paid app or in-app purchases:** Business > Agreements, Tax, and Banking: the Paid Apps agreement must be Active (bank, tax form) before release; start it early, it does not block upload, TestFlight or review.
- **The icon in App Store Connect** stays a placeholder until review/approval; there is nothing to upload. Check the build instead: `CFBundleIcons` in the .ipa's Info.plist and `assetutil --info Assets.car` showing the 1024 rendition `Opaque: true`.
- **App Review Information > Notes:** write it to answer the six points under "App Review" below, up front. Say where any in-app purchase is bought in the app.

## First in-app purchases

The version page no longer has an "In-App Purchases and Subscriptions" section. First IAPs go in the same draft submission as a version, **version first**:

1. Each IAP needs its review screenshot and must read **Ready to Submit**.
2. Version page > **Save** > **Add for Review**. This makes a draft holding the version. Do not submit it yet.
3. Each IAP (Monetization > In-App Purchases > item) > **Add for Review**. It joins that draft.
4. Open the draft (it lists the version and "In-App Purchases (n)") > **Submit for Review**.

Adding an IAP before the version gives "Your first consumable in-app purchase must be submitted with a new app version". If an approved version went out without its IAPs, they need a new version and build. Until the IAPs are approved the live app's store returns no products.

## TestFlight

1. TestFlight tab > the build shows **Ready to Test**/**Ready to Submit**. "Missing Compliance": answer None of the algorithms (avoided entirely by `ITSAppUsesNonExemptEncryption` false).
2. **Internal Testing** > + > a group > add testers and the build. Internal testers must be App Store Connect users.
3. TestFlight on the phone uses the Apple Account signed into the phone's App Store, often the owner's **personal** account rather than the company one. Make that account a team member: Users and Access > + > its email, role **Developer**, the app > Invite; the owner accepts from that email; then add it to the internal group. Avoid switching the phone's Media & Purchases account. **Every later app:** an account invited with access to one app is missing from a new app's tester list: Users and Access > the account > Apps > Edit > tick the new app (or All Apps).
4. Installing from TestFlight replaces a runner-installed build with the same bundle id and keeps its data. If it refuses, back up in the app first, then delete and install.
5. How long to test: the store build's own risks (signing, extensions, trimming, purchases) show in one session. Submit with "Manually release" and keep using the TestFlight build during review; anything found then means don't release, upload a new build, swap it in.

## App Review

**Guideline 2.1 – Information Needed** is not a defect finding; Apple sends it to new apps from new accounts. Answer in the Notes field (≤ 4000 bytes) and resubmit, same build:

1. A **screen recording on a physical device**, latest iOS, starting with launching the app and showing the typical flow (plus any login, account deletion, user-generated-content reporting, paid content). The Notes field is text only: attach the video to the reply in App Review (the message thread), and say so in the notes. For a clean first launch: back up in the app, delete it, reinstall from TestFlight, record, then restore. Control Center > Screen Recording; the video lands in Photos.
2. Purpose, target audience, the problem it solves.
3. How to set up and reach the main features, including credentials or sample files (or "no account").
4. External services (data, auth, payments, AI), or "none" with what the app uses from iOS.
5. Regional differences, or confirm it works the same everywhere.
6. Regulated industry or third-party material, or "not applicable".

Keep the app's version of these notes in its answers file, and prepared answers to other likely rejections in its release guide.
