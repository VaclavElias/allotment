# The code

The second round over what is built, asked for by the maintainer on 2026-12-26 after [the look](visual.md): the code, the logic and the tables, made simpler to read and to change, with what [Mortar](https://github.com/VaclavElias/mortar) has gained since the copy. Breaking changes are welcome, in the code and in the tables. What the app does stays: the round adds no feature, and a step that changes what a page shows or a figure says so.

Nothing of this is built. The maintainer answered [the questions](#open-questions) as recommended on 2026-12-26 and is having the plan reviewed: building starts when the maintainer says so.

## What the survey found

Read on 2026-12-26, at version 0.0.34.1, beside Mortar as it is now: every file of the services, the code behind the components, the pure sums, the tests and the four scripts. Nothing was run for it; what is said of a fault below comes from reading, and is marked where no test or run stands behind it.

### The tables

They are in good shape, and the round changes little of them. Three things cost code:

- **A pool's owner is in one place and its members in another.** `Pools.OwnerId` beside `PoolMembers` makes `Access` say "the owner, or a member" in each of its rules, about twenty, gives a pool's place among the user's pools two homes (`Pools.Position` and `PoolMembers.Position`) and the role two sources.
- **"Account" means two things.** The table `Accounts` and the entity `Account` are an account at a bank; `AccountService` and the account page are the signed-in user's. `BankAccountService`, `AccountInput` and `AccountStanding` sit between the two.
- **No row says that it changed.** There is no `rowversion` and no lock: of two saves of one planned line the last wins and nobody is told. With one user it is two windows; with a shared pool, M1's step 9, it is two people.

### The services

- **A page is handed entities, and they are changed after loading.** `Pool.Role` is a property the database ignores; it is right when the pool comes through `PoolService`, `PlotService` or `ProjectionService`, and says "viewer" through four other services. A share's `Amount` is filled in and shares the user may not see are then taken out of the loaded list; `AllotmentRuleService` sets `rule.Pool` to null to hide a pool.
- **A change does not say how it ended.** 33 methods return nothing, so a refused change, a row that is gone and a change that was stored look alike. What is typed wrong is thrown as an `ArgumentException`, which six dialogs catch and whose text `RefusalText` trims of "(Parameter ...)". A second Needs rule that slips past its check meets the unique index as a raw database error.
- **A notice is a kind alone, and is raised when nothing changed.** `ChangeNotifier` says "Records" or "Plan", never which pool, so a change in one pool works out another pool's months again. Thirteen places notify without asking whether anything was written, and three name the wrong kind. One record explained makes the tabs load every rule and record of the pool; "Plan this" raises three notices and about 27 queries on the Records tab.
- **`RecordService` is five things in 554 lines**: the list with its search, the counts, the offers, the records typed by hand, and explaining. `ProjectionService`, `RecordedService` and `ComparisonService` only read, and `RecordedService` is one letter from `RecordService`.
- **The signed-in user is asked for on every call**, from the `AuthenticationStateProvider`, which makes every method wait and leaves an endpoint or a job with no way to say whom it works for. Mortar tells the services once, at the edge.
- **"Today" is two days.** The current month is UTC in `ProjectionService` and `RecordService`; `BankAccountService` and six components take the server's local day. On a server whose day is not UTC, **Planned** and **Real** can disagree about the month around midnight.
- **The same thing is written several times**: a share divided and hidden (lines and records), "every plot is one the user may change" (six places), a currency that is known (six), a record that is still open (twice in SQL beside `RecordExplaining.IsOpen`), the user's order of pools (three).
- **What belongs together is not one change.** "Plan this" is three calls from the dialog (the line, its records, the rule): a failure between them leaves a line without its records. Four deletes check and then delete outside one transaction. Two readings of one statement at the same moment would both add its rows, since a row's key is not unique by design (D42): not run.

### The pure sums

- **A share is divided in one way that six places keep by convention.** `Shares.Split` gives what the rounding left to the last part, so every caller sorts by the plot's id itself, and `Projection` carries the amounts as an array beside the shares.
- **The records' sums take loaded entities**, with "must be loaded with" in their comments, where `Projection` takes a `Plan` of its own. A record's currency, which is its account's, falls back in four ways where the account was not loaded: to the currency asked for, to the euro, to the pool's, to the line's. A forgotten `Include` gives a wrong sum and no error.
- **`Recorded...` and `Compared...` are two families of one shape**: three records of an id and an amount, five of a month and its sums, and grouping by id written five times.
- **`Projection` is sound.** Four things in it are hard to read (`plot.Pool.Pool.Currency`, two branches with the same line, a rule without its figure counted as nothing), and none needs a rewrite.

### The code behind the pages

- **A load has no guard that its answer is the latest.** Most components set their fields straight after an `await`; four have a guard of their own that compares what was asked. Stepping two years quickly on the Flow tab can leave the earlier year's months under the later year's name (`PoolFlow.LoadYearAsync`): not run.
- **The token of a component that is gone is given to 62 calls that change something.** Mortar gives it to what loads and to nothing that changes, and its base component drops the error of a query cancelled that way, which ended a circuit there; it was not seen here.
- **The address of a pool's page has no owner.** `tab`, `view`, `of`, `sort`, `in` and `find` are read in three places and written whole in one, `PoolDetails.Address`, with about 35 links built by hand beside it and the tabs' names as text.
- **Pairs repeat each other**: `PoolFlow` and `PoolRealFlow`, `PoolCompared` and `PlotCompared`, and the save of five dialogs.
- **What a component works out cannot be tested where it is.** The tests reference the services alone, so the map's layout (`PoolMap`, the largest block), the bands of the flow, the sums above the records and the texts of a rule and a schedule have no test.
- **The add box of the Plots tab** is replaced only after the pool is loaded again, so what is typed meanwhile goes with the old box, and Enter twice adds twice. Mortar's `boxes.js` is for this.

### The tests and the tools

- 563 tests, none of a change that meets another, none of a script run over data but script `004`'s own, and four classes read the real clock. A household is built by a copy of one helper in eight classes, a record and a commitment in three each.
- Of Mortar's tools Allotment has none yet: the NDepend project, `GlobalSuppression.cs`, the workflow that checks the stylesheet (M0's step 4), `notes/decisions.md`, a first script that holds the whole schema, and instructions with a table of where to look. The instructions are 65 KB against Mortar's 47.

### Faults seen on the way

Each gets a test with its mending, in the step that owns it.

| Fault | Weight | Step |
|---|---|---|
| A record typed by hand that pays a commitment keeps that line when its amount is turned from money out to money in (`RecordService.UpdateAsync`). Read, not run | Low | 5 |
| "Plan this" can leave a line without its records | Low | 6 |
| "Today" is local in seven places and UTC in two | Low on the maintainer's machine, medium once hosted | 2 |
| The earlier year under the later year's name on the Flow tab. Not run | Low | 7 |
| The add box of the Plots tab loses what is typed straight after Enter, and adds twice | Low | 7 |
| A Needs rule puts money by for a commitment of a pool that has not started, whose payments the projection then leaves out (`Projection.NeedOf` beside `PayCommitments`). Read, not run, and no test names it | To be found out | 4 |
| A commitment in another currency that is shared between plots is divided and then converted by the plan, converted and then divided by the records, so the two can differ by the smallest unit. Not run | Low | 4 |
| Two readings of one statement at once, and a second Needs rule at once | Low until a pool is shared | 6 |

## Decisions

They continue the numbers of the M2 plan, and stand as the questions were answered.

| # | Decision | Why |
|---|---|---|
| D50 | A fifth project, `Allotment.Core`, between the services and the domain, for what needs neither the database nor the host: the sums (`Planning`, `Records`), the value types but `Month`, the read models, what a dialog sends, how a change ended, `ChangeNotifier`, the address of a pool's page. `Allotment.Domain` keeps the entities, the enums and `Month`, which is a column's type. Core and the services are each one namespace over folders by area. It replaces the place D32 gave the projection, not its purity | Mortar's layering. A test can reach what a page works out, and an entity stops being the place for whatever has none |
| D51 | A page is handed a read model and never an entity: a summary of a pool with the user's role, of a plot, a line and a rule with their `Money`, of a bank account and a record with the shares the user sees, each made in one place, `Summaries`. The entities lose `Pool.Role`, `CanEdit` and a share's `Amount`. The records' sums take records of their own, as `Projection` takes a `Plan` | What the user may see is decided in the query and not by changing a loaded entity, and a sum cannot be wrong for a forgotten `Include` |
| D52 | A class that only reads is `...Queries` and one that changes is `...Service`, as in Mortar: `ProjectionQueries`, `RecordedQueries`, `ComparisonQueries`. `RecordService` becomes three: `RecordQueries` (the list, the counts, the offers, what repeats), `RecordService` (a record typed, noted, deleted) and `ExplainingService` (by hand, by a line, by a rule, and "Plan this") | Each is one thing, and the names stop sounding alike |
| D53 | Every change says how it ended, as a `ChangeResult`: stored, nothing to change, refused with the sentence for the user, no longer there, or read only; one that creates says what it made. What a dialog sends checks itself in Core, with tests and no database. A change that would change nothing is not written and tells nobody. `ArgumentException` goes back to meaning a mistake of the code, and `RefusalText` goes | A dialog reads one answer in place of catching an exception, and a page can say "it is gone" |
| D54 | One change is one notice: `ChangeNotice` with its kinds, as a set, and the pools it touched; a page asks `MayConcern(poolId)`, and whoever counts the unexplained is one component | A change in one pool leaves the other pools' pages alone, and "Plan this" loads once |
| D55 | What belongs together is one method of a service and one transaction: "Plan this", and explaining with a rule. A delete checks inside its transaction. Reading a statement locks its account's row first (`AllotmentDbContext.LockedBankAccount`, as Mortar's `LockedProject`), and a second Needs rule that meets the index is refused with a sentence | Half a change is never stored, and the two things that can meet today have a test that makes them meet |
| D56 | The services are told who they work for once, at the edge: `CurrentUser.Set`, by a circuit handler and by the middleware `UseCurrentUser`, as in Mortar. Asking is no longer awaited | The export of M2's step 8 is an endpoint and the rates are a job; neither has an `AuthenticationStateProvider` |
| D57 | One day: `Today` and the current month come from `TimeProvider` in one place, and no component asks the clock | See Q39 for which day |
| D58 | A load goes through `LatestRequest`: into locals, `IsLatest`, then the fields. `CancellableComponent` is Mortar's, with the error of a cancelled query dropped; the token goes to what loads and to nothing that changes; a component acts on what it shows, not on the parameter that is ahead of it | The race is closed in one way everywhere, and a change the user made is stored whatever page is shown by then |
| D59 | The address of a pool's page is `PoolAddress`, in Core: it reads the address and writes it, the tabs are an enum, and every link asks it | One place to change, with tests |
| D60 | What a component works out that is no drawing goes to Core with tests: the period shown and its steps, the bands of both flows, the map's layout, the sums above the records, the texts of a rule, a schedule and a rate. `PoolCompared` and `PlotCompared` share what they have in common, and the dialogs' save is one small class | The pairs stop drifting apart, and the largest untested block gets tests |
| D61 | A share is divided in one place: `Shares.Split` takes the plots with their parts, sorts them itself and gives each plot its amount. See Q40 for the order of dividing and converting | The convention becomes the code |
| D62 | The tests get Mortar's fixture: a clock that stands, a member of a pool, a change run just before another's write (`BeforeCommand`), a database at an earlier version, and the builders of a household in one place. Every script from `005` on is run by `UpgradeTests` over a database that holds made-up rows of every table | The round changes much that only tests can hold still |
| D63 | The tools of M0's step 4 come with the round: `Allotment.ndproj` with `GlobalSuppression.cs`, and the workflow that checks the stylesheet. The instructions are cut to Mortar's shape, with a table of where to look, and how a part works moves beside its code | Every session reads all of the instructions |
| D64 | Not brought from Mortar: the keys, the refresh button and the copy button. Allotment has no list that is worked through by keys and nothing that is copied out | They would be features, and nobody asked |

## The tables after the round

Script `005`, in one piece, converting what is there; what does not change is left out here. It depends on Q34 to Q36.

```text
Pools             OwnerId and Position go                              the owner is a member
PoolMembers       Role (Owner, Editor, Viewer), Position               one Owner for a pool, by a unique index; the place among a user's pools is here alone
BankAccounts      was Accounts
StatementImports  BankAccountId, was AccountId
Records           BankAccountId, was AccountId
Pools, Plots, PlannedLines, AllotmentRules, BankAccounts, Records, RecordRules   + Version (rowversion)
```

- `Access` then says one thing: a member, or a member who is no viewer. "Only the owner" is a member whose role is Owner.
- A pool still does not go with its owner in the database: `UserData` deletes the pools a user owns before the user, as it does now.
- `Version` is mapped as a value the database makes and not as EF Core's concurrency token, as Mortar's `Items.Version` is: explaining a hundred records must not be refused because one of them was noted meanwhile. Only a save that depends on what it read names the version.
- The maintainer's own database holds real records, so the script converts in place and loses nothing; a copy of the database before it is run costs a minute. Since 2026-12-27 that database is the hosted one, in Azure SQL, and the build on the maintainer's machine uses it as well: the script is run on it together with the deployment of step 3's build, since the build before it does not know the new tables.

## Steps

Each is left for review on its own, keeps the build without warnings and the tests passing, and raises the version's third number. A round is no milestone, so the second number stays.

1. **The ground.** `Allotment.Core`, and the files moved to where D50 puts them, with the folders by area and the tests' folders to match; the fixture's clock and the builders in one place. Nothing behaves differently. It moves about 150 files, which is Q41.
2. **Who and when.** `CurrentUser` told at the edge (D56) and one day (D57).
3. **The tables.** Script `005`, the entities, the context, `Access`, `UserData`, `SchemaMappingTests`, and `UpgradeTests` with their rows. The maintainer runs `005`.
4. **What a page is handed: the plan's side.** Summaries of pools, plots, lines and rules, `ProjectionQueries`, `Shares.Split` (D61), `Projection` made easier to read, and the two faults of the sums found out by tests.
5. **What a page is handed: the records' side.** Summaries of bank accounts, records, record rules and imports; the three classes of D52; the records' sums on records of their own, with one place that says what a record is; `Recorded...` and `Compared...` made one family.
6. **How a change ends.** `ChangeResult` and the checks in Core (D53), `ChangeNotice` (D54), the transactions and the lock (D55) with tests where two changes meet, and the dialogs' save.
7. **Pages that follow.** `LatestRequest` and the base component (D58), the notices asked by pool, other windows (Q38), and `boxes.js` for the add box.
8. **The address and what a component works out.** `PoolAddress` (D59) and the moves of D60.
9. **The tools, the notes and a look at the whole.** D63, the notes as Q42 settles them, the scripts as Q37 settles them, the guide and the README read against what changed, and what the look at the whole finds, mended or listed.

A page has no test, so every step that touches one is looked at on a build of the session's own, with made-up data in a database of its own, and the handoff says what was looked at and what was not.

## Open questions

They continue the numbers of the look. The maintainer answered all nine as recommended on 2026-12-26, so the right-hand column is what is decided.

| # | Question | What I would do |
|---|---|---|
| Q34 | Does the owner become a member, with `Pools.OwnerId` gone? | Yes. `Access` halves, a pool's place has one home, and sharing, which is next, is built on it while there are no members to convert. The cost: that a pool has an owner is kept by the code and by an index that allows one, where today the column cannot be empty; and Mortar keeps `OwnerId`, so the two apps differ here until Mortar follows or a shared library settles it |
| Q35 | Is the bank's account `BankAccount` everywhere: the table, the entity, `BankAccountId`? | Yes. "Account" alone stays the signed-in user's, as in Mortar. The pages go on saying "account" |
| Q36 | A `Version` on the rows a dialog saves whole, and a save that says "this was changed meanwhile"? | The columns now, since the script is being written; the check with sharing, M1's step 9, where two people give it a use and it can be tried. Until then the last save wins, as today |
| Q37 | Are the scripts made into one, as Mortar's were, once `005` has been run? | Yes, as the round's last step: `001-initial.sql` holds the whole schema as it then stands, and `UpgradeTests` start from it. It is your decision, as it was in Mortar, and it needs every database that exists to be at version 5 first: yours and, since Allotment is being hosted, the hosted one |
| Q38 | Is a change heard in the user's other windows (`ChangeRelay`) in this round? | Yes, in step 7. It is small once a notice names its pools, you work in several windows, and a shared pool needs it to be of use |
| Q39 | Which day is today: the server's local day, or UTC? | The server's local day, everywhere. On your machine it is your day; once hosted, the web app's time zone setting says which. A time zone of the user's own is an idea for when members live in two |
| Q40 | One order for a share in another currency: divided in the line's own currency and then converted, as the plan does (D26)? | Yes. A figure of the past on **Planned and real** can then move by the smallest unit for a shared commitment in another currency. I will say in step 4 whether any test or made-up case moved |
| Q41 | The other session works in the same folder. May steps 1, 3, 4 and 5, which move or rewrite many files, have the tree to themselves? | Yes: what the other session has is committed first, and it waits until the step is reviewed and committed. Steps 2 and 6 to 9 can share the tree if the two keep to their own files. The version stands at 0.0.34.2, which is the other session's, so step 1 would be 0.0.35.0 |
| Q42 | Do the decisions move to `notes/decisions.md`, as in Mortar, with the plans of finished work deleted? | Yes, in step 9: what is decided and cannot be read from the code, with the numbers the code cites (30 files name a D or a Q) kept or the citation replaced by its reason. `foundation.md` and the built parts of `m1.md` and `m2.md` go; their open steps stay as short plans |

## What it prepares, and what it leaves out

- **Sharing** (M1's step 9) gets the owner as a member, the versions, a notice that names its pools, the other windows, and a member in the tests' fixture.
- **The export** (M2's step 8) gets services an endpoint can use.
- **The demo's household** (M1's step 10) writes through what a dialog sends, checked in one place.
- Left out: every feature; the keys and the buttons of D64; the narrow screen; the five small things [the look left](visual.md#still-open); a library shared with Mortar (D2), which the round brings nearer and does not start.

## Checked, and not

Three reviews read the services, the code behind the components, and the sums with the tests, each beside Mortar; I read the scripts, the context and `Access`, and checked the reviews' main claims against the code: the two days, the record that turns, the token given to changes, the three calls of "Plan this", the add box, the year's load, the currency's four fallbacks, the shares' order, and what the tests reference. The counts (33 methods, 62 calls, 35 links, 27 queries) are the reviews' or a search's and are near, not exact. Nothing was built or run for the plan, and no fault above was reproduced.