Find the tests in this repo that aren't worth keeping.

For each candidate, name a realistic code change that would make it fail. If there isn't one, or another test already fails for the same change, it can go. Name that other test.

Keep any test tied to a bug that really happened, and any that guards access, money, privacy or data loss, unless you can name its exact duplicate.

Separately, find where the suite's time goes. Fewer tests may not make it faster.

I don't have a number in mind. "Almost nothing should go" is a fine answer. Don't delete anything yet.
