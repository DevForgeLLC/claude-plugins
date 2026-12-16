# Developer account and payments profile

Both are once per Play developer account, done by the owner in the browser.

## Sign-up

1. play.google.com/console/signup with the Google account that will own the apps. Pick **An organization** for a company, or **Yourself**.
2. Organization: a D-U-N-S number. Name and address must match the D-U-N-S record exactly. A company enrolled with Apple already has one (dnb.com lookup, or the Apple enrollment email; Apple's Membership page doesn't show it).
3. Pay the $25 fee.

Organization accounts skip the closed test (12 testers for 14 days) that new personal accounts need before production.

## What the sign-up is really like

- The **organization email and phone are public**: they show on the developer profile. Use `<public email>` and a business phone, never personal ones.
- The address Google uses to contact you is separate from the organization email. Use a different one; it stays private.
- Terms page: only Terms of Service and the Developer Distribution Agreement are required. Feedback and announcement boxes are optional.
- Paying does not finish the account. The home page then lists four **Action required** tasks:
  - **Verify your identity**: the person creating the account verifies themselves (driver's license, personal phone, personal email and more). Private to Google. Review can take a few days; the fee is not refunded if it fails.
  - **Declare your trader status**.
  - **Verify your organization's website**: see below.
  - **Verify your phone numbers**: waits on the identity and organization checks.
- Organization checks: the D-U-N-S number plus an official document (an IRS letter, a state letter with seal, or a credit report).
- The console works while verification runs; publishing waits for it.

### Website verification

1. Register the organization's main website in **Google Search Console** first (domain property, usually a DNS **TXT** record).
2. Enter that URL on Play Console > Account details.
3. Click **Verify website**: it sends a request to the Search Console owner. The site counts as verified once that owner approves.

## Payments profile

Needed before any in-app product can be created. Play asks for it the first time you open One-time products. Manage account > **Payments profile**:

- Public merchant profile: tick "Use legal business info"; the company website; sells "Computer Software".
- **Customer support email**: buyers see it. The form may fill in an older address, so check it.
- **Credit card statement name**: buyers see it on their card statement. Play rejects a dot (`Company.com` fails).

After submitting, two more tasks on the same page:

- **Add payment method** (how you get paid): the company bank account. Google sends a small test deposit; the owner confirms its amount (a few days). Payouts are monthly once earnings reach $1.
- **Enroll for the 15% service fee**: without it Google keeps 30% of each sale; with it, 15% on the first $1M a year. Click Manage account group, list every other Play developer account the owner has (or none), accept the terms.
