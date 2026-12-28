---
name: ui-cleanup
description: Strip clutter and generic AI styling from existing screens without losing features. Use when the user says a page or app looks cluttered, busy, confusing, dated or like AI slop, or asks to simplify, declutter, tidy or clean up its look. Not for a single style fix, a broken layout, or designing a new page.
argument-hint: "[app, page or folder]"
---

Remove the UI slop from this: $ARGUMENTS

If this session is the chief of staff, don't do this yourself: brief one `dotnet-kit:implementer` with the pages and the path to this file.

First look at every screen in a browser, at 1440 and 390 pixels wide, and name the one thing each screen is for. If you can't open a browser, say so and go by the markup.

For every element, ask what the user would lose if it disappeared. Remove whatever has no good answer: filler text, slogans, repeated headings, nested boxes, decorative color and motion, numbers nobody acts on, internal terms.

Then put each screen's main job first, with one primary action. Name buttons after what they do, use one word per concept, and use one style per kind of control.

Keep everything the app can do, the brand color, keyboard focus, error messages, and any text about money, legal duties, privacy or losing data. Don't undo a design decision recorded in the project's wiki or design docs; list it instead.

Fix shared styles at the source and delete code nothing uses. Then use every control and look at each screen again at both widths.

Report what you removed, what you checked, any cut you were unsure about, and problems you noticed but left alone.
