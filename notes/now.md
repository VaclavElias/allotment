# Now

The one page to open first: what waits on you, the roadmap, and what is done. What is decided and cannot be read from the code is in [decisions.md](decisions.md). Updated 2026-12-28, version 0.0.47.0.

Allotment is hosted since 2026-12-27, on an Azure web app with your records. You sign in with Google, keep pools with their plots, plan incomes and commitments, allot the income to the plots by rules, and see the months ahead of a pool, of a plot and of all pools together in a currency you pick. You read your banks' statement files into accounts, explain the records by hand, by a rule or from an offer, and set the plan beside what really happened. `sql/` has the scripts `001` to `005`, and you ran all of them on the hosted database.

> **Reprioritised by Vaclav:** 2026-12-23: the records, M2, came before sharing and the demo's household, M1's steps 9 and 10, which are next in line now.

⬜ not started · 🟡 in progress · ⏸ waiting on a decision or on someone else · ✅ done · 💡 idea

## 0. Waiting on you

What I cannot move until you act, newest last. I keep the list current and drop a line as soon as it is answered.

- ⏸ **Your list of 2026-12-28, the part you decided, waits on your review**, version 0.0.47.0, with no script.
    - **A table's header stays under the top bar** while the page scrolls, and the table has no scrollbar down of its own. The overview's and a plot's table keep it with the stylesheet alone (`table-head-sticky`), from `md` up. The Months tab's two tables scroll sideways in their frame, and a header stays only within what scrolls, so there a small script, `wwwroot/tables.js`, moves the header down the frame (`table-frame`).
    - **The Months tab, the plan**: a last line at the foot, **In the plots**, is what the plots hold together at each month's end, beside what is not allotted.
    - **The Months tab, the plan beside the records**: **Transfers** opens into what they brought in and what they took out, and is there wherever a month has a transfer, also when the two come to nothing. This year's total of **Came in** and **Left** is red where the months that are over brought less than they planned (`PoolComparison.PlannedOver`); a month that is not over is still not marked.
    - **The records of one planned line**: the Records tab takes `line=` in its address, as it takes `plot=`, says so under the search and lets it go. The map's count of a line's records leads there.
    - **The real Flow**: where transfers went both ways in the month or the year, a drawing of their own stands above the money's, with each way; the money's still draws only what they moved taken together.
    - **The map** marks what is wrong and leaves the rest plain (`MapConcerns`): a plot that goes below nothing in the months ahead, in the colour of a shortfall, with the first month; a plot with no allotment and a commitment paid more than its plan in the month that ended last, in the colour of a notice. A commitment is compared only in a month the plan had it in.
    - **The guide in parts** is left until a page or a dialog needs a part: nothing is built.
    - **Validated**: the build has no warnings, 879 tests pass, and NDepend reports ND1407 on the domain alone. In a browser, on a build of my own with made-up rows in a throwaway database, which is dropped again: both tables of the Months tab keep their header under the top bar down to their last rows; In the plots; the transfers' two rows; the line's records with their note; the transfers' drawing; a plot below nothing and a plot with no allotment on the map.
    - **Not checked**: a commitment over its plan on the map, since the made-up plan starts this month, so it has its tests alone; the red total of Came in and Left, for the same reason; the overview's and a plot's header while scrolling, since the made-up pages end with their table, so only the style was read; the dark mode; a narrow screen; the last change, a plot's missing allotment said once on its box, was built and tested and not looked at.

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