# Now

The one page to open first. Section 0 is what waits on you, Section 1 is the roadmap by milestone, Section 2 is what is done. Everything deeper is a link. Written 2026-12-18: the name is chosen, the repository exists, the foundation plan is written, M0's step 1 is committed, and M0's step 2, an app that builds, signs in and shows its shell, waits on review.

> **Reprioritised by Vaclav:** (nothing yet - write a line here when you reorder, and I follow it)

⬜ not started · 🟡 in progress · ⏸ waiting on a decision or on someone else · ✅ done · 💡 idea

## 0. Waiting on you

What I cannot move until you act, newest last. I keep the list current and drop a line as soon as it is answered.

- ⏸ **Review the [foundation plan](plans/foundation.md).** Its decisions D1 to D21 hold what you answered on 2026-12-18 and what I proposed beside it; its questions Q1 to Q10 each have a proposal, which stands where you say nothing. M0 needs none of the answers; the M1 plan needs them all.
- ⏸ **Hosting is yours (D21)**, and not needed to start: the development sign-in works without it. When Allotment goes online it needs a web app, a database, a key vault, and a Google and a Microsoft sign-in registration of its own.
- ⏸ **Review M0's step 2, file by file, and commit what you approve.** New: `Allotment.slnx`, `sql/001-initial.sql`, `src/` and `tests/`; changed: `README.md`, `.github/copilot-instructions.md` and this page. What was left out of the copy, and why, is in its line under Done.
- ⏸ **The mark.** `favicon.svg` and `favicon.png` are Mortar's Sunlit M, standing in. Allotment needs a mark of its own before it goes online.
- ⏸ **Where a signed-in user starts.** I named it the overview, at `/overview`, after D6; it is an empty page until M1. Say so if it should be called something else.
- ⏸ **`.claude/launch.json`** starts the app for an AI session's preview. Commit it, or add it to `.gitignore`.

## 1. Roadmap

The milestone in hand first, then the next ones in the order I think they should go. The detail of each is in [plans/foundation.md](plans/foundation.md) until it has a plan of its own.

- 🟡 **M0, the ground** - Mortar's foundation, copied and adapted: an app that builds, signs in and shows its shell in Mortar's theme, with nothing of money in it yet:
    - ✅ Step 1, the repository's files, the instructions for AI assistants rewritten for Allotment, the commit rules and the README.
    - ⏸ Step 2, the solution in four projects and a test project, the first SQL script (users, logins, settings, the keys), authentication with the development sign-in, and the shell with the theme, the colours, light and dark, the density and the park. Built 2026-12-18 with the welcome, error, not-found and theme pages, which the app cannot run or show its colours without; waits on review.
    - ⬜ Step 3, the about and account pages with the deletion of a user's data, the demo's mechanism with nothing in it yet (the bar, the refusal message, the endpoint, the service), and the shared components not yet copied: `ModalDialog`, `ConfirmDelete`, `NameBox`, `ChoiceChip`, `BreakpointWatcher`.
    - ⬜ Step 4, NDepend, the workflow that checks the styles, and the tests that came with the copy all passing.
- ⬜ **M1, the plan** - what the app is for: income allotted to plots, and the months ahead:
    - ⬜ The M1 plan, with Q1 to Q10 settled.
    - ⬜ Money, currencies and exchange rates.
    - ⬜ Pools and plots, in the sidebar and on pages of their own.
    - ⬜ Planned incomes and commitments, with their schedules.
    - ⬜ A commitment shared between plots, of other pools too.
    - ⬜ Allotments: what a plot needs, a fixed amount, a percentage, a target by a date.
    - ⬜ The projection: the months across, the plots down, the balances and the remainder, with a chart.
    - ⬜ The overview across pools, in the currency the user picks.
    - ⬜ Sharing a pool: its members and its invitations.
    - ⬜ The demo's household.
- ⬜ **M2, the records** - what really happened, set against the plan:
    - ⬜ Accounts, and records typed in by hand.
    - ⬜ Records read from a Lloyds Bank statement file, with a row read before left out.
    - ⬜ A record's shares, and rules that remember where a description goes.
    - ⬜ The plan against the records, by plot and by month.
    - ⬜ The user's data taken out as a file.
- ⬜ **M3, self-employment** - the tax year, what is set aside for tax, and the categories a tax return asks for. Its shape depends on Q6.
- 💡 **Unscheduled** - ideas with no milestone yet:
    - A feed from the bank through an Open Banking provider, in place of the statement file.
    - Exchange rates fetched every day.
    - A mortgage as a loan: its balance, its rate and the day the rate ends.
    - What if: two plans side by side, such as a refurbishment a year earlier.
    - More statement formats; a mapping of columns for a bank that has no reader.
    - Who paid and who owes whom among the members of a pool (Q5).
    - Artwork of Allotment's own for the seasons (Q9).
    - A library shared with Mortar, once both are stable (D2).

## 2. Done

Newest first, one dated line each. The line of what waits on review says what was validated; once a step is committed its line shrinks to what it was, since the commit holds the rest.

- 2026-12-18: M0's step 2, the app that runs (waits on review), version 0.0.1.0. Copied from Mortar as it was that day, with Allotment's name: the four projects and the test project, the styles with their build and the compiled stylesheet, Bootstrap's script, the park, the theme and sidebar scripts, the sign-in layout, the reconnect dialog, the footer, the welcome, error, not-found and theme pages, and the shared components the shell uses (`Icon`, `PageHeader`, `EmptyState`, `NotFoundState`, `Loading`, `MenuChoice`, `ColourPicker`, `SeasonPicker`, `SeasonArt`, `UserMenu`, `CancellableComponent`). Adapted: one SQL script in place of Mortar's seven, with users, logins, settings and the keys; the user, the settings, the context and the two user services without projects, items, cards and views; authentication without the demo's endpoint and with no client id, since Allotment has no registration yet; the shell without the search box and the "New item" button; the sidebar with the one link, Overview; the overview page, new and empty, where a signed-in user starts; the tests of what was copied. Left for later: the about and account pages and their links, the demo, `Access`, sharing, `ChangeNotifier` and `DataChange` (no kind of change exists yet), `Csv`, `GlobalSuppression.cs` with NDepend, and the Key Vault's address (`KeyVault:Enabled` is false everywhere). Kept as Mortar's and to be looked at with M1: `IconName` with icons Allotment has no use for yet, and the density rules of `app.css`, which name Mortar's rows (`item-row`, `card-item`). Validated: the build has no warnings; 48 tests pass against LocalDB; `npm ci` and `npm run css:check` say the compiled stylesheet and Bootstrap's script are what the sources give, and the stylesheet is the same as Mortar's byte for byte; a development database was made on LocalDB from the script; in the browser the welcome page shows the park, the development sign-in lands on the overview, the user's menu shows the colours, the season and the rows, the theme page shows in light and in dark, and an unknown address gives the not-found page with status 404; every new text file is CRLF and ends on its last character. Not checked: Google and Microsoft sign-in, which have no registration; the Key Vault; the error page, which shows outside Development only; a narrow screen and the drawer; the https profile; changing the main colour, the season and the density by hand in the browser, which the tests cover in the service only.
- 2026-12-18: M0's step 1, the repository's files and the instructions (committed): `.editorconfig`, `.gitattributes`, `global.json` and `Directory.Build.props` copied from Mortar as they are; `.gitignore` given the one thing Mortar's adds, NDepend's output; `.github/copilot-instructions.md` written from Mortar's, with its working norms, style and formatting rules kept, the overview and the structure rewritten, every part that is not built marked as planned and Mortar's own features left out; `.github/git-commit-instructions.md` with Allotment's scopes and examples; `CLAUDE.md` and `AGENTS.md` pointing to the instructions; the root `README.md` rewritten. No code, and nothing committed or staged. Validated: the four copied files are the same as Mortar's byte for byte; every file written or changed is CRLF, ends on its last character and has no doubled blank line, no trailing whitespace and no em dash; the relative links and the anchors of the Markdown files lead to files and headings that exist; the example subjects of the commit rules match the pattern and the 72 characters those rules ask for; a search for "Mortar" finds only meant mentions of the sibling project. Not checked: nothing builds, since there is no solution, so `global.json` and `Directory.Build.props` are not exercised yet; the pages were not looked at as GitHub draws them; the Bootstrap 6 table and its tips are Mortar's and were not checked again against Bootstrap's documentation.
- 2026-12-18: the name, the repository and the foundation plan (waits on review): Allotment chosen by the maintainer, the repository made by the maintainer, [plans/foundation.md](plans/foundation.md) written with the concept, the words, a sketch of the model, 21 decisions and 10 open questions. Validated: nothing, since nothing is built. The names of five candidates were searched on the web against existing finance apps; the domain, the trademark and the package names were not.