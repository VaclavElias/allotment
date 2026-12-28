# Now

The one page to open first: what waits on you, the roadmap, and what is done. What is decided and cannot be read from the code is in [decisions.md](decisions.md). Updated 2026-12-28, version 0.0.46.0.

Allotment is hosted since 2026-12-27, on an Azure web app with your records. You sign in with Google, keep pools with their plots, plan incomes and commitments, allot the income to the plots by rules, and see the months ahead of a pool, of a plot and of all pools together in a currency you pick. You read your banks' statement files into accounts, explain the records by hand, by a rule or from an offer, and set the plan beside what really happened. `sql/` has the scripts `001` to `005`, and you ran all of them on the hosted database.

> **Reprioritised by Vaclav:** 2026-12-23: the records, M2, came before sharing and the demo's household, M1's steps 9 and 10, which are next in line now.

⬜ not started · 🟡 in progress · ⏸ waiting on a decision or on someone else · ✅ done · 💡 idea

## 0. Waiting on you

What I cannot move until you act, newest last. I keep the list current and drop a line as soon as it is answered.

- ⏸ **Your list of 2026-12-28, the part that needed no decision, waits on your review**, version 0.0.46.0, with no script.
    - **A table's header stays in view**: the tables of months (the Months tab's two, a plot's, the overview's) scroll in a frame of their own once they are taller than the window, under their header (`table-frame`, in `wwwroot/app.css`). A header can stay only in what scrolls, and these tables already scroll sideways in their frame, so the page cannot be the one; the sideways scrollbar is within reach at the frame's foot for it. Say if the frame within the page is not what you want.
    - **The explain dialog** lists the plots and the planned lines by their names; the lines were nearest in amount first.
    - **A rule's words** are changed in a box of three lines (`NameBox` with `Rows`): Enter starts a line, saved as a space, and Ctrl+Enter saves.
    - **Take back** is in the colour of a delete, and its question says that the statement's records are deleted and that it cannot be undone. The question was there before.
    - **Rows**: a row of any list lights up under the pointer, as in Mortar (`item-row`), and **Explain** keeps room under it whatever the Rows setting.
    - **The overview's months ahead**: the name of what a chart draws is bold and in the chart's colour, in every chart's caption, and so are the two in the explanation and the heads of their columns in the table (`chart-name`).
    - **The map**: a plot's count of records leads to those records on the Records tab (`MapBox.RecordsLeadTo`). A line's count is still text: the Records tab cannot be asked for one line yet.
    - **Validated**: the build has no warnings and 871 tests pass. In a browser, on a build of my own with made-up rows in a throwaway database, which is dropped again: the Months table's header stays while its rows scroll; the dialog's plots and lines are in the order of their names; the rule's box has three lines; a row lights up; Explain has room under it with the tightest rows; the overview's names have their charts' colours; the map's counts lead to `tab=records&plot=`.
    - **Not checked**: the take back question, since the made-up rows have no statement; the header of the other three tables; the dark mode; a narrow screen; NDepend; the last change, the space beside the map's dots, was built and not looked at.
- ⏸ **To decide, from the same list**; each has my suggestion in the handoff of 2026-12-28:
    - The Months tab's total column: a line of what the plots hold together, beside what is not allotted, and a row of transfers that opens.
    - The real Flow: transfers drawn apart from what came in and went out, and counted in neither.
    - The map: a box marked where something is wrong, and nothing where all is well.
    - The plan beside the records: this year's total and the month that is not over are not marked short, so **Left** is not red while **Went out** is.
    - The records of one planned line, as a list the map and the lines can lead to.
    - The guide in parts that a page or a dialog can show.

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