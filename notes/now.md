# Now

The one page to open first: what waits on you, the roadmap, and what is done. What is decided and cannot be read from the code is in [decisions.md](decisions.md). Updated 2026-12-28, version 0.0.45.0.

Allotment is hosted since 2026-12-27, on an Azure web app with your records. You sign in with Google, keep pools with their plots, plan incomes and commitments, allot the income to the plots by rules, and see the months ahead of a pool, of a plot and of all pools together in a currency you pick. You read your banks' statement files into accounts, explain the records by hand, by a rule or from an offer, and set the plan beside what really happened. `sql/` has the scripts `001` to `005`, and you ran all of them on the hosted database.

> **Reprioritised by Vaclav:** 2026-12-23: the records, M2, came before sharing and the demo's household, M1's steps 9 and 10, which are next in line now.

⬜ not started · 🟡 in progress · ⏸ waiting on a decision or on someone else · ✅ done · 💡 idea

## 0. Waiting on you

What I cannot move until you act, newest last. I keep the list current and drop a line as soon as it is answered.

- ⏸ **Step 11 of the round over the code, the last, waits on your review**, version 0.0.45.0, with no script: the tools, the notes and a look at the whole.
    - **The tools** (D63): `Allotment.ndproj`, Mortar's, with `src/Allotment.Web/GlobalSuppression.cs` for what is accepted, each with its reason, and `.github/workflows/styles.yml`, which checks the compiled stylesheet. NDepend's issue check reported 127 issues at first and reports one now, the one Mortar accepts too: ND1407 on `Allotment.Domain`.
    - **What NDepend asked for**: the Records tab is three components, `PoolRecords` over `PoolBankAccounts` and `RecordList`, with what the list is asked for as one value, `RecordListView`, and the planning of what repeats as `RepeatPlanning`, both in Core with tests; a pool's page keeps what its tabs showed in `PoolTabsShown` and its months in `PoolMonthsAhead`, in Core with tests too. A few members were renamed, and the longer methods say their steps in comments.
    - **The look at the whole**, by two reviews of every project: mended are a search word that is no number, which found a record of nothing by its amount; a return address with a control character in it; the ticks, which explaining one record from its own menu no longer clears, and a note's box and its red line, which **Clear** takes away; a year of the Flow tab that was out of date after a change made while a month was shown; the tabs' counts of the pool before; a pool's page that could load without end where its months did not come; a loading line on the Flow and Months tabs; the file box while a statement is read; and the guide and the about page, which said that the plan beside the records was not built. What was not mended is listed, each with where it is: [Known gaps](decisions.md#known-gaps).
    - **The notes**: [decisions.md](decisions.md) is new and holds the decisions D1 to D67 with the answers the code cites, what is agreed and not built, and the known gaps. The plans of the foundation, M1, M2, the look and the round are deleted, and with them, at your word of 2026-12-28, the two reviews of the round's plan by another model; the instructions are cut to Mortar's shape, from 86 KB to 48 KB, with a table of where to look, and how a part works is said beside its code, where about thirty summaries gained a sentence.
    - **Read first**: `RecordList` and `PoolRecords`, then `PoolDetails` with `PoolTabsShown`, `GlobalSuppression.cs`, and the instructions, which every session reads whole.
    - **Validated**: the build has no warnings and 855 tests pass, 22 more than before; NDepend's check is clean but for ND1407; `npm run css:check` passes. On a build of the session's own, with made-up rows in a database of its own that is dropped again: the Records tab with its accounts, the search while typing, an account's records, a plot's records by a link, the ticks with **Explain** from a row and from the bar, the note's box and **Clear**; the Flow tab's link that keeps "Real" from tab to tab and forgets it in another pool; the Months tab of a second pool; a pool and a plot that are not there; and one plot's page after another's.
    - **Not checked**: a statement read in a browser, the dialogs other than **Explain**, another currency, a member and a read-only user, the dark mode, a narrow screen, two windows, and the hosted app. The workflow has not run on GitHub.

## 1. Roadmap

What is in hand first, then what is next, in the order I think it should go. What is agreed for each is in [decisions.md](decisions.md#agreed-and-not-built).

- 🟡 **The round over the code** - eleven steps over the code, the logic and the tables, with what Mortar had gained since the copy. Steps 1 to 10 are committed, and step 11, the last, waits on your review.
- ⬜ **Sharing a pool** (M1's step 9) - members and invitations in Mortar's shape. Next in line by your order of 2026-12-23, unless you say otherwise. It starts with a plan.
- ⬜ **The demo's household** (M1's step 10) - after sharing, with records in it.
- ⬜ **The rates of past days** (M2's step 7) - for a record shared across currencies (D47).
- ⬜ **The user's data taken out as a file** (M2's step 8).
- ⬜ **The loan** - a milestone of its own (decided 2026-12-21): a mortgage or another loan with its balance, its rate and its rate periods, and overpayments. Its place among the others is open.
- ⬜ **M3, self-employment** - the tax year, what is set aside for tax, and the categories a tax return asks for.
- 💡 **Unscheduled** - ideas with no milestone, and what the round over the code left out: [decisions.md](decisions.md#agreed-and-not-built).

## 2. Done

Newest first, a line each. What a piece of work did is in its commit. Work that waits on your review is in Section 0, with what was checked; once it is committed it is a line here.

- 2026-12-27 - The round over the code, steps 1 to 10, with script `005`: the figures held still by tests, `Allotment.Core`, one user and one day, read models and queries, a `ChangeResult` and one notice for every change, `BankAccounts` and a `Version` on seven tables, one division of a share, a load that knows it is the latest, other windows, `PoolAddress`, and what a component works out in Core (0.0.35.0 to 0.0.44.0).
- 2026-12-27 - Allotment hosted (D21): a web app with a key vault of its own, your database in Azure SQL, and a workflow you run by hand (0.0.34.3).
- 2026-12-26 - M2's step 6, the plan against the records: what repeats offered, **Plan this**, "Start again" with what the accounts held; the reader of a credit card's file, the Map tab, the search's examples; and the round over the look (0.0.27.0 to 0.0.34.2).
- 2026-12-25 - The real flow and **Planned and real**, the Rules tab, a search by plot and by an amount's size, the seasonal park and the Sunlit A mark (0.0.20.1 to 0.0.26.0).
- 2026-12-24 - The search of the records and the records of every month (0.0.19.0 and 0.0.20.0).
- 2026-12-23 - M1's step 8, the overview across pools; the M2 plan and its steps 1 to 5: the readers of two banks' files, accounts and records, reading a statement, explaining (scripts `003` and `004`, 0.0.10.1 to 0.0.18.0).
- 2026-12-22 - M1's step 7, the months ahead on the pages, with "Start again from this month" (0.0.9.1 and 0.0.10.0).
- 2026-12-21 - M0's step 3, the about and account pages; the M1 plan and its steps 1 to 6: the sums as pure code, pools and plots, planned lines, allotment rules and rates (script `002`); and the guide (0.0.2.0 to 0.0.9.0).
- 2026-12-18 - The name, and M0's steps 1 and 2: the app that runs, copied from Mortar and adapted (script `001`, 0.0.1.0).