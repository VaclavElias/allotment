# Now

The one page to open first. Section 0 is what waits on you, Section 1 is the roadmap by milestone, Section 2 is what is done, a line or two a day. Everything deeper is a link.

**Where it stands**, 2026-12-27, version 0.0.34.2: M0's steps 1 to 3, M1's steps 1 to 8, M2's steps 1 to 6 and the round over the look are committed, and the plan of the round over the code, its questions answered, waits on your review. Allotment is hosted since 2026-12-27, with your records. `sql/` has the scripts `001` to `004`, and none waits to be run. Validated with 0.0.34.1: the build has no warnings and 563 tests pass, in the session's own run.

> **Reprioritised by Vaclav:** 2026-12-23: the import of bank statements, M2, comes before sharing and the demo's household, M1's steps 9 and 10, so the expenses the plan does not know yet can be seen and given to plots.

⬜ not started · 🟡 in progress · ⏸ waiting on a decision or on someone else · ✅ done · 💡 idea

## 0. Waiting on you

What I cannot move until you act, newest last. I keep the list current and drop a line as soon as it is answered.

- ⏸ **The plan of the round over the code, under your review** ([the plan](plans/code.md)): what a survey of every project found, nine steps, and nine questions, Q34 to Q42, which you answered as recommended on 2026-12-26. Three change the tables: a pool's owner becomes a member (Q34), the bank's account is `BankAccount` everywhere (Q35), and the rows a dialog saves get a `Version`, used from sharing on (Q36). Four of the steps move or rewrite many files and get the folder to themselves (Q41). Nothing is built until you say the review is done.
- ⏸ **Hosting is there (D21), and its workflow waits on your review**: since 2026-12-27 Allotment runs as the web app `allotment-app`, with a key vault of its own, on your database, which you moved to Azure SQL the day before. [allotment-app.yml](../.github/workflows/allotment-app.yml) deploys it when you run it by hand, on `main`: it is Mortar's, adapted, in place of the file the portal wrote, which deployed on every push and published the whole solution. It was not run yet: the first run is yours. The build on your machine uses the hosted database too, so there is one database with your records, and a script is run on it together with the deployment of the build that needs it. A Microsoft sign-in registration is not there yet.

## 1. Roadmap

The milestones in the order I think they should go, each with what is built in one line and what is open under it. The detail is in the milestone's plan.

- 🟡 **M0, the ground** - Mortar's foundation, copied and adapted ([what comes from Mortar](plans/foundation.md#what-comes-from-mortar)). Built, steps 1 to 3: the solution and the instructions, the app that builds, signs in and shows its shell with the theme and the park, the about and account pages, and the demo's mechanism with nothing in it.
    - ⬜ Step 4, NDepend, the workflow that checks the styles, and the tests that came with the copy all passing. The round over the code takes it, as [its last step](plans/code.md#steps).
- 🟡 **M1, the plan** - what the app is for: income allotted to plots, and the months ahead ([the M1 plan](plans/m1.md#steps)). Built, steps 1 to 8 and the guide: the sums as pure code, pools and plots, planned incomes and commitments, the four kinds of allotment, the rates, the months ahead of a pool and of a plot, and the overview across pools in the summary currency.
    - ⬜ Step 9, sharing a pool: its members and its invitations. Next in line by the order of 2026-12-23, now that the records are read and explained, unless you say otherwise.
    - ⬜ Step 10, the demo's household. After step 9.
- 🟡 **M2, the records** - what really happened, set against the plan ([the M2 plan](plans/m2.md#steps)). Built, steps 1 to 6: the readers of two banks' files and of a credit card's, accounts and records, reading a statement, explaining by hand, by a rule or from an offered line, and the plan against the records: the real flow, **Planned and real** by plot and by month, **Plan this**, what repeats offered, and "Start again" with what the accounts held. Also the search of the records and the map of a pool.
    - ⬜ Step 7, the rates of past days, for a record shared across currencies.
    - ⬜ Step 8, the user's data taken out as a file, and the guide, the about page and the README brought up to date.
    - 💡 Small things the built steps left, an offer turned down for good among them: [Still open](plans/m2.md#still-open).
- ⬜ **The loan** - a milestone of its own after M1 (decided 2026-12-21, from Q4 and Q10): a mortgage or another loan with its balance, its rate and its rate periods, so a fixed rate that ends or a remortgage stays one mortgage, and the projection runs to the end of its term and shows it being paid off. Overpayments belong to it too, each month or once, with what they do to the balance and the term (asked about on 2026-12-23); until then one is a commitment of its own out of the mortgage's plot. Its number and its place among M2 and M3 are open.
- ⬜ **M3, self-employment** - the tax year, what is set aside for tax, and the categories a tax return asks for. Its shape depends on Q6.
- 💡 **Unscheduled** - ideas with no milestone yet:
    - A feed from the bank through an Open Banking provider, in place of the statement file.
    - What if: two plans side by side, such as a refurbishment a year earlier.
    - More statement formats; a mapping of columns for a bank that has no reader.
    - Who paid and who owes whom among the members of a pool (Q5).
    - Artwork of Allotment's own for the seasons (Q9).
    - A library shared with Mortar, once both are stable (D2).
- 🟡 **The look, and then the code** - two rounds over what is built, asked for on 2026-12-26. The first, how the app looks beside Mortar, is built and committed ([as built](plans/visual.md#as-built)), with [five small things left](plans/visual.md#still-open).
    - ⏸ The second round: the code, the logic and the tables, with what Mortar has gained since the copy. [The plan](plans/code.md) is written, in nine steps; its questions, Q34 to Q42, are answered as recommended, and it waits on your review.

## 2. Done

Newest first, a line or two for each day. A piece of work that waits on review has a line of its own above the days, with what was validated; once it is committed it is folded into its day, since the commit and its plan's "As built" hold the rest.

- 2026-12-27: the workflow that deploys (waits on review), with no version and no script: [allotment-app.yml](../.github/workflows/allotment-app.yml), Mortar's adapted and run by hand, in place of the file the portal wrote. Validated: its six actions are at the versions of Mortar's workflow, which were the latest major versions on the day; the workflow was not run.
- 2026-12-26: a record that pays a line is told from one given to a plot (waits on review), version 0.0.34.2, with no script, asked for by the maintainer: a commitment and its plot often have one name, and the two rows read alike. In `RecordRow` a line's name has the two arrows of a schedule before it, and a plot's link says in its title that the record pays no commitment; the guide says so. Validated: the build has no warnings. Not run in the browser, and the tests were not run again.
- 2026-12-26: the plan of the round over the code (its questions answered as recommended, under review), with no version and no script: [code.md](plans/code.md). Validated: nothing was built or run for it; the services, the code behind the components, the sums, the tests and the scripts were read beside Mortar, and the main findings checked against the code. No fault it names was reproduced.
- **2026-12-26**, versions 0.0.27.0 to 0.0.34.1: M2's step 6 finished: what repeats with no planned line offered as a commitment or an income, **Plan this**, the plan beside the records on a plot's page, and "Start again" with what the accounts held. Also the reader of Lloyds Bank's credit card file, the records of one account and of a year or a month in the search, examples under the search, the Map tab, **Sort** and each income in Planned and real, and the pool's tabs above a plot, with its pool marked in the sidebar, and a note under the parts of plots that says what the numbers do, and a plot's records a click away from the Plots tab and from its page. And the round over the look ([as built](plans/visual.md#as-built)): the tabs as pills in the header's row and one bar of controls, a width for a page, one header for a section, rows alike with one menu and an `Amount`, the records ticked with one tick, the tables lit under the pointer, the overview as cards, and the flow drawing from the top; and three small things after it, the tick above the records as large as the rows' ticks, no folder in a pool's header, and the currency after the tabs.
- **2026-12-25**, versions 0.0.20.1 to 0.0.26.0: the first parts of M2's step 6, the real flow on the Flow tab and **Planned and real** on the Months tab, with a row for what a pool gives to another. Also several phrases in one record rule with the ties named, the Rules tab, a search by plot and by the size of an amount, a note for the ticked records, `ListRow` and the rows that follow the Rows setting, the seasonal park and the Sunlit A mark.
- **2026-12-24**, versions 0.0.19.0 and 0.0.20.0: the search of the records, the records of every month, links under a record and an **Explain** that stands out; a rule's words changed in place and found with or without accents.
- **2026-12-23**, versions 0.0.10.1 to 0.0.18.0: M1's step 8, the overview across pools in the summary currency, and before it the Total column, the second currency of an allotment between pools and the Flow tab. The M2 plan, and M2's steps 1 to 5: the readers of Lloyds Bank's and Slovenská sporiteľňa's files, the schema (scripts `003` and `004`), accounts and records typed in by hand, reading a statement, and explaining.
- **2026-12-22**, versions 0.0.9.1 and 0.0.10.0: M1's step 7, the projection on the pages, with "Start again from this month"; a commitment's row shows its plots' colours.
- **2026-12-21**, versions 0.0.2.0 to 0.0.9.0: M0's step 3, the about and account pages and the demo's mechanism. The M1 plan, and M1's steps 1 to 6: the sums as pure code, the schema (script `002`), pools and plots, planned lines, allotment rules and rates; and the guide.
- **2026-12-18**, version 0.0.1.0: the name chosen, the foundation plan written, and M0's steps 1 and 2: the repository's files with the instructions, and the app that runs, copied from Mortar and adapted (script `001`).