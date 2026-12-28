# Now

The one page to open first: what waits on you, the roadmap, and what is done. What is decided and cannot be read from the code is in [decisions.md](decisions.md). Updated 2026-12-28, version 0.0.45.1.

Allotment is hosted since 2026-12-27, on an Azure web app with your records. You sign in with Google, keep pools with their plots, plan incomes and commitments, allot the income to the plots by rules, and see the months ahead of a pool, of a plot and of all pools together in a currency you pick. You read your banks' statement files into accounts, explain the records by hand, by a rule or from an offer, and set the plan beside what really happened. `sql/` has the scripts `001` to `005`, and you ran all of them on the hosted database.

> **Reprioritised by Vaclav:** 2026-12-23: the records, M2, came before sharing and the demo's household, M1's steps 9 and 10, which are next in line now.

⬜ not started · 🟡 in progress · ⏸ waiting on a decision or on someone else · ✅ done · 💡 idea

## 0. Waiting on you

What I cannot move until you act, newest last. I keep the list current and drop a line as soon as it is answered.

- ⏸ **A batch of small mends from the known gaps waits on your review**, version 0.0.45.1, with no script.
    - **An error after a notice is shown**: what an event from outside the renderer asks of a component, a notice of a change, a navigation, a refusal, goes through `CancellableComponent.InvokeFromOutside` in the eighteen components that started it as `_ = InvokeAsync(...)`. Nobody waited for that work, so its error was lost and the page stayed as it was; now it reaches the strip at the foot of the page, as the error of a click does. `OtherWindows` is a `CancellableComponent` for it.
    - **A row that was gone already**: a delete whose answer says gone brings no notice, so whoever asked reads again: the lines, the allotments, the record rules, the accounts, the records, the plots, the sidebar's pools, and the pages of a pool and of a plot, which then leave as after a delete of their own. `RuleDialog` and `LineChangeDialog` ask their list to read again, as the other dialogs do.
    - **The Months tab's sums** are `PoolMonthsTotals` in Core, with tests: the column of totals, the rows of what other pools were given and the first short month. The component keeps how a cell is written.
    - **Small ones**: the box of a planning rate starts with "0.9" and not "0.90000000" (`CurrencyRate.InUseTrimmed`); **Plan this** is disabled for a read-only user, in a record's menu and in the list of what repeats; a return address after sign-in is judged by the framework's own rule, `RedirectHttpResult.IsLocalUrl`, as in Mortar.
    - **Read first**: `CancellableComponent`, then `PoolMonthsTotals` with `PoolMonths`.
    - **Validated**: the build has no warnings and 871 tests pass, 16 more than before; NDepend's check is clean but for ND1407. In a browser, on a build of my own with made-up rows in a throwaway database, which is dropped again: a plot that is added shows, here and in a second window; with a table renamed away so that only the tab bar's count after the notice fails, the plot is stored and the strip says that something went wrong, and the app's log shows that the error came through `CancellableComponent`; a plot, a record and a pool in the sidebar that were deleted behind the app's back leave their lists when the app is asked to delete them, and the page of a pool that was gone leaves for the overview; an allotment's dialog says that the rule is no longer there and the list behind has lost it; the Months tab's totals of two pools, in the pool's currency and in another, add up by hand; the rate box opens with "0.83718" and, after a planning rate of 0.9 is set, with "0.9".
    - **Not checked**: **Plan this** as a read-only user, since the demo has no records; `LineChangeDialog` with a line that is gone, and a delete of a line, an allotment, a record rule and an account that were gone, which are written as the ones that were tried; an error after a navigation; the dark mode, a narrow screen, the hosted app.

## 1. Roadmap

What is in hand first, then what is next, in the order I think it should go. What is agreed for each is in [decisions.md](decisions.md#agreed-and-not-built).

- ⬜ **Sharing a pool** (M1's step 9) - members and invitations in Mortar's shape. Next in line by your order of 2026-12-23, unless you say otherwise. It starts with a plan.
- ⬜ **The demo's household** (M1's step 10) - after sharing, with records in it.
- ⬜ **The rates of past days** (M2's step 7) - for a record shared across currencies (D47).
- ⬜ **The user's data taken out as a file** (M2's step 8).
- ⬜ **The loan** - a milestone of its own (decided 2026-12-21): a mortgage or another loan with its balance, its rate and its rate periods, and overpayments. Its place among the others is open.
- ⬜ **M3, self-employment** - the tax year, what is set aside for tax, and the categories a tax return asks for.
- 💡 **Unscheduled** - ideas with no milestone, and what the round over the code left out: [decisions.md](decisions.md#agreed-and-not-built).

## 2. Done

Newest first, a line each. What a piece of work did is in its commit. Work that waits on your review is in Section 0, with what was checked; once it is committed it is a line here.

- 2026-12-28 - The round over the code, in eleven steps, with script `005`: the figures held still by tests, `Allotment.Core`, one user and one day, read models and queries, a `ChangeResult` and one notice for every change, `BankAccounts` and a `Version` on seven tables, one division of a share, a load that knows it is the latest, other windows, `PoolAddress`, what a component works out in Core, and at the end NDepend with what is accepted, the workflow that checks the stylesheet, the notes as one page of decisions and the instructions at half their length (0.0.35.0 to 0.0.45.0).
- 2026-12-27 - Allotment hosted (D21): a web app with a key vault of its own, your database in Azure SQL, and a workflow you run by hand (0.0.34.3).
- 2026-12-26 - M2's step 6, the plan against the records: what repeats offered, **Plan this**, "Start again" with what the accounts held; the reader of a credit card's file, the Map tab, the search's examples; and the round over the look (0.0.27.0 to 0.0.34.2).
- 2026-12-25 - The real flow and **Planned and real**, the Rules tab, a search by plot and by an amount's size, the seasonal park and the Sunlit A mark (0.0.20.1 to 0.0.26.0).
- 2026-12-24 - The search of the records and the records of every month (0.0.19.0 and 0.0.20.0).
- 2026-12-23 - M1's step 8, the overview across pools; the M2 plan and its steps 1 to 5: the readers of two banks' files, accounts and records, reading a statement, explaining (scripts `003` and `004`, 0.0.10.1 to 0.0.18.0).
- 2026-12-22 - M1's step 7, the months ahead on the pages, with "Start again from this month" (0.0.9.1 and 0.0.10.0).
- 2026-12-21 - M0's step 3, the about and account pages; the M1 plan and its steps 1 to 6: the sums as pure code, pools and plots, planned lines, allotment rules and rates (script `002`); and the guide (0.0.2.0 to 0.0.9.0).
- 2026-12-18 - The name, and M0's steps 1 and 2: the app that runs, copied from Mortar and adapted (script `001`, 0.0.1.0).