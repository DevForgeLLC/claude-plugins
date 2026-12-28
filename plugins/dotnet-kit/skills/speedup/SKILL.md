---
name: speedup
description: Make one slow thing in the app much faster, with measurements before and after. Use when the user says a page, query, endpoint, report, job, import or startup is slow, takes too long or times out, or asks to optimize or speed something up. Not for slow CI or a slow test suite (use tune-up), and not for how fast Claude works.
argument-hint: "[operation to speed up]"
---

Make this much faster: $ARGUMENTS

If this session is the chief of staff, don't do this yourself: brief one `dotnet-kit:implementer` with the operation and the path to this file.

Aim for 10x, but I don't know whether that is possible. "Nothing here is worth changing" is a good answer if you can show why.

Measure first with realistic data and show where the time goes. Fix structural causes first: repeated work, work that isn't needed, work done one at a time, too many round trips.

Keep the code about as simple as it is now. If a gain needs unsafe code, hardware-specific code, a cache or a lot more code, measure it and tell me about it, but leave it out.

Stop when the remaining gain isn't worth the added complexity. Report the before and after times, how you proved the output is unchanged, and what limits going further.
