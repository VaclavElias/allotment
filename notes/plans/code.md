# The code

The second round over what is built, asked for by the maintainer on 2026-12-26 after [the look](visual.md): the code, the logic and the tables, made simpler to read and to change, with what [Mortar](https://github.com/VaclavElias/mortar) has gained since the copy. Breaking changes are welcome, in the code and in the tables. What the app does stays: the round adds no feature, and a step that changes what a page shows or a figure says so.

Nothing of this is built. The maintainer answered [the questions](#open-questions) as recommended on 2026-12-26 and had the plan reviewed by another model: [the review](code-review-v1.md). It was merged here on 2026-12-27, and [what became of each of its points](#the-review-and-what-it-changed) is at the end. It changed the order of the steps and my recommendation for four of the nine answers, and it brought three new questions: the maintainer accepted all seven on 2026-12-27, and agreed that the move to `Allotment.Core` stays as step 2. The reviewer reads the plan a second time, and building starts when the maintainer says so.

## What the survey found

Read on 2026-12-26, at version 0.0.34.1, beside Mortar as it is now: every file of the services, the code behind the components, the pure sums, the tests and the four scripts. Nothing was run for the survey; what the review added was checked on 2026-12-27, and [the table of faults](#faults-seen-on-the-way) says of each how it is known.

### The tables

They are in good shape, and the round changes little of them. Three things cost code:

- **A pool's owner is in one place and its members in another.** `Pools.OwnerId` beside `PoolMembers` makes `Access` say "the owner, or a member" in each of its rules, about twenty, gives a pool's place among the user's pools two homes (`Pools.Position` and `PoolMembers.Position`) and the role two sources. It is Mortar's shape, and the column is what makes the database refuse a pool with no owner.
- **"Account" means two things.** The table `Accounts` and the entity `Account` are an account at a bank; `AccountService` and the account page are the signed-in user's. `BankAccountService`, `AccountInput` and `AccountStanding` sit between the two.
- **No row says that it changed.** There is no `rowversion` and no lock: of two saves of one planned line the last wins and nobody is told. With one user it is two windows; with a shared pool, M1's step 9, it is two people.

### The services

- **A page is handed entities, and they are changed after loading.** `Pool.Role` is a property the database ignores; it is right when the pool comes through `PoolService`, `PlotService` or `ProjectionService`, and says "viewer" through four other services. A share's `Amount` is filled in and shares the user may not see are then taken out of the loaded list; `AllotmentRuleService` sets `rule.Pool` to null to hide a pool.
- **A change does not say how it ended.** 33 methods return nothing, so a refused change, a row that is gone and a change that was stored look alike. What is typed wrong is thrown as an `ArgumentException`, which six dialogs catch and whose text `RefusalText` trims of "(Parameter ...)". A second Needs rule that slips past its check meets the unique index as a raw database error.
- **A notice is a kind alone, and is raised when nothing changed.** `ChangeNotifier` says "Records" or "Plan", never which pool, so a change in one pool works out another pool's months again. Thirteen places notify without asking whether anything was written, and three name the wrong kind. One record explained makes the tabs load every rule and record of the pool; "Plan this" raises three notices and about 27 queries on the Records tab, an estimate until step 1 counts them.
- **`RecordService` is five things in 554 lines**: the list with its search, the counts, the offers, the records typed by hand, and explaining. `ProjectionService`, `RecordedService` and `ComparisonService` only read, and `RecordedService` is one letter from `RecordService`.
- **The signed-in user is asked for on every call**, from the `AuthenticationStateProvider`, which makes every method wait and leaves an endpoint or a job with no way to say whom it works for. Mortar tells the services once, at the edge.
- **"Today" is two days.** The current month is UTC in `ProjectionService` and `RecordService`; `BankAccountService` and six components take the server's local day. On a server whose day is not UTC, **Planned** and **Real** can disagree about the month around midnight.
- **The same thing is written several times**: a share divided and hidden (lines and records), "every plot is one the user may change" (six places), a currency that is known (six), a record that is still open (twice in SQL beside `RecordExplaining.IsOpen`), the user's order of pools (three).
- **What belongs together is not one change.** "Plan this" is three calls from the dialog (the line, its records, the rule): a failure between them leaves a line without its records. Four deletes check and then delete outside one transaction. Two readings of one statement at the same moment would both add its rows, since a row's key is not unique by design (D42): not run.

### The pure sums

- **A share is divided in one way that six places keep by convention.** `Shares.Split` gives what the rounding left to the last part, so every caller sorts by the plot's id itself, and `Projection` carries the amounts as an array beside the shares.
- **The records' sums take loaded entities**, with "must be loaded with" in their comments, where `Projection` takes a `Plan` of its own. A record's currency, which is its account's, falls back in four ways where the account was not loaded: to the currency asked for, to the euro, to the pool's, to the line's. A forgotten `Include` gives a wrong sum and no error.
- **`Recorded...` and `Compared...` are two families of one shape**: three records of an id and an amount, five of a month and its sums, and grouping by id written five times.
- **`Projection` is sound in its shape.** Four things in it are hard to read (`plot.Pool.Pool.Currency`, two branches with the same line, a rule without its figure counted as nothing), and none needs a rewrite. Three of its figures are wrong at the edges, which the review found by running them.

### The code behind the pages

- **A load has no guard that its answer is the latest.** Most components set their fields straight after an `await`; four have a guard of their own that compares what was asked. Stepping two years quickly on the Flow tab can leave the earlier year's months under the later year's name (`PoolFlow.LoadYearAsync`): not run.
- **The token of a component that is gone is given to 62 calls that change something.** Mortar gives it to what loads and to nothing that changes, and its base component drops the error of a query cancelled that way, which ended a circuit there; it was not seen here.
- **The address of a pool's page has no owner.** `tab`, `view`, `of`, `sort`, `in` and `find` are read in three places and written whole in one, `PoolDetails.Address`, with about 35 links built by hand beside it and the tabs' names as text.
- **Pairs repeat each other**: `PoolFlow` and `PoolRealFlow`, `PoolCompared` and `PlotCompared`, and the save of five dialogs.
- **What a component works out cannot be tested where it is.** The tests reference the services alone, so the map's layout (`PoolMap`, the largest block), the bands of the flow, the sums above the records and the texts of a rule and a schedule have no test.
- **The add box of the Plots tab** is replaced only after the pool is loaded again, so what is typed meanwhile goes with the old box, and Enter twice adds twice. Mortar's `boxes.js` is for this.
- **A pool's page loads the months ahead on every tab**, the Records and the Rules tabs too, which draw nothing of them; the unexplained records are counted by two components, and the Rules tab reads the rules three times.

### The tests and the tools

- 563 tests, none of a change that meets another, none of a script run over data but script `004`'s own, none of what a member is handed, and four classes read the real clock. A household is built by a copy of one helper in eight classes, a record and a commitment in three each.
- Of Mortar's tools Allotment has none yet: the NDepend project, `GlobalSuppression.cs`, the workflow that checks the stylesheet (M0's step 4), `notes/decisions.md`, a first script that holds the whole schema, and instructions with a table of where to look. The instructions are 65 KB against Mortar's 47.

### Faults seen on the way

Each gets a test with its mending, in the step that owns it. "Run" is a run of the pure sums with made-up figures on 2026-12-27, which gave what the review says; "read" is the code read, by me or, where it says so, by the review alone.

| Fault | Known by | Weight | Step |
|---|---|---|---|
| A Needs rule puts money by for a commitment of a pool that has not started, whose payment the projection then leaves out: the plot keeps one payment for good (`Projection.NeedOf` beside `PayCommitments`) | Run | Medium | 8 |
| A commitment in another currency that is shared between plots is divided and then converted by the plan, converted and then divided by the records. The plan's parts do not add up to the whole converted: 0.05 in five parts at 1.6 is 0.10 by the plan, and 0.08 by the records, which is the whole converted | Run | Low | 8 |
| What a Needs rule puts by for a commitment in another currency is converted step by step, so the steps do not add up to the payment and the plot is left a penny over or short | Run | Low | 8 |
| `Shares.Split` gives the last part the opposite sign where the parts before it were rounded up past the whole: 0.03 in five parts is 0.01 four times and -0.01, which the records' sums then count as money in | Run | Low | 8 |
| An address that names the year 9999 ends the circuit: the month after its December does not exist (`Period.Parse`) | Run | Low | 10 |
| A record of money in whose income line is deleted, and a refund whose last plot goes, are left "not explained" (`UserData`). Money in starts as income, so such a record is counted as unexplained and no rule or offer takes it | Read | Low | 5; script `005` mends the rows there are |
| A record typed by hand that pays a commitment keeps that line when its amount is turned from money out to money in (`RecordService.UpdateAsync`) | Read | Low | 5 |
| An offered line that is accepted late takes a record that was explained by hand meanwhile: `ExplainByLinesAsync` asks whether the line fits, not whether the record is still open | Read | Low | 5 |
| "Plan this" can leave a line without its records, and takes only the records that still fit without saying so | Read | Low | 5 |
| An editor's save of a record's plots takes away the parts in pools the editor does not see (`RecordService.Set`); a line's save keeps them | Read | None while no pool is shared, high once one is | 5 |
| A record rule that leads to a plot of another pool is handed to a member with that plot's and that pool's names (`GetPoolRulesAsync`); an allotment rule hides the pool and leaves the plot's name | Read | None while no pool is shared, high once one is | 4 and 7 |
| "Today" is local in seven places and UTC in two | Read | Medium, now that it is hosted | 3 |
| Two readings of one statement at once, and a second Needs rule at once; a typed record that changes between the reading and the import keeps its amount under the statement's key | Read, the last by the review alone | Low until a pool is shared | 5 and 9 |
| The earlier year under the later year's name on the Flow tab, and the real flow settles on an answer it dropped | Read, the second by the review alone | Low | 9 |
| The add box of the Plots tab loses what is typed straight after Enter, also when another window adds a plot, and adds twice | Read | Low | 9 |
| A records notice leaves the counts of the map and of the Plots tab as they were, since both ask whether the pool is the same object | Read by the review alone | Low | 9 |
| A link from a figure of **Planned and real** finds its records by the plot's name, which finds those of a plot with a like name too | Read by the review alone | Low | 10 |

## Decisions

They continue the numbers of the M2 plan. D50 to D64 stand as the questions were answered on 2026-12-26, made more exact by the review; D65 to D67 come from it.

| # | Decision | Why |
|---|---|---|
| D50 | A fifth project, `Allotment.Core`, between the services and the domain, for what needs neither the database nor the host: the sums (`Planning`, `Records`), the value types but `Month`, the read models, what a dialog sends, how a change ended, `ChangeNotifier`, the address of a pool's page. `Allotment.Domain` keeps the entities, the enums and `Month`, which is a column's type, and references nothing: `RecordRule.Pattern`, the one place an entity makes something of the sums, goes from the entity. The references are Mortar's: the services to Core and to the infrastructure, each of those to the domain, and the infrastructure to Core for what it implements, so the contract of a statement's reader (`IStatementReader`, `Statement`, `StatementRow`) is written in Core. Core and the services are each one namespace over folders by area. It replaces the place D32 gave the projection, not its purity | Mortar's layering, and one rule for where a type goes. A test can reach what a page works out, and an entity stops being the place for whatever has none |
| D51 | A page is handed a read model and never an entity: of a pool with the user's role, of a plot, a line and a rule with their `Money`, of a bank account and a record with the shares the user sees. The user's part, the role, what may be changed and which shares are seen, is said in one place, `Summaries`; a query projects the rest itself, to what its page needs, and no class knows every graph. The entities lose `Pool.Role`, `CanEdit` and a share's `Amount`. The records' sums take records of their own, as `Projection` takes a `Plan`; the plan that is not there, a planned nothing and a month with no record stay three things, and a refund stays less spent beside the plan and money in on the real flow | What the user may see is decided in the query and not by changing a loaded entity, and a sum cannot be wrong for a forgotten `Include` |
| D52 | A class that only reads is `...Queries` and one that changes is `...Service`, as in Mortar: `ProjectionQueries`, `RecordedQueries`, `ComparisonQueries`. `RecordService` becomes three: `RecordQueries` (the list, the counts, the offers, what repeats), `RecordService` (a record typed, noted, deleted) and `ExplainingService` (by hand, by a line, by a rule, and "Plan this") | Each is one thing, and the names stop sounding alike |
| D53 | Every change says how it ended, as a `ChangeResult`: stored, nothing to change, refused with the sentence for the user, changed meanwhile, no longer there, or read only; one that creates says what it made, and one over several rows says how many it changed and how many it left. What a dialog sends checks itself in Core, with tests and no database. A change that would change nothing is not written and tells nobody. `ArgumentException` goes back to meaning a mistake of the code, and `RefusalText` goes | A dialog reads one answer in place of catching an exception, and a page can say "it is gone" or "this was changed meanwhile" and keep what was typed |
| D54 | One change is one notice, after it is stored: `ChangeNotice` with its kinds, as a set, and the pools it touched. What is a pool's alone, its records, its counts and its rules, asks `MayConcern(poolId)`. What shows the months ahead reads again on any change of the plan, the rates, the members or the summary currency, whatever the pool: a commitment in one pool changes what a Needs rule of a second puts into a plot of a third. A count says what it depends on and does not ask whether the pool is the same object, and whoever counts the unexplained is one component | "Plan this" loads once and a page of records leaves the other pools alone, without a page of months that is silently out of date |
| D55 | What belongs together is one method of a service, one context and one transaction, which reads again what it decides on: "Plan this" makes the line, gives it all the records that were selected or refuses, joins and runs the rule, and tells once; a rule that is made and run is the same. A delete's own statement carries its condition, or reads its parent's row locked: a transaction alone does not hold a check. Reading a statement parses the file first, then locks its account's row (`AllotmentDbContext.LockedBankAccount`, as Mortar's `LockedProject`) and reads again the account, its currency, how many of each row it has, the typed records it would take and the day of the balance; two readings of one file that has two rows alike leave two. Only the index a second Needs rule meets becomes a refusal with a sentence | Half a change is never stored, and what can meet has a test that makes it meet |
| D56 | The services are told who they work for once, at the edge: `CurrentUser.Set`, by a circuit handler and by the middleware `UseCurrentUser`, as in Mortar. Asking is no longer awaited. Tested for nobody, a read-only user and an ordinary one, and the list of services in `ReadOnlyUserTests` is checked against what is registered | The export of M2's step 8 is an endpoint and the rates are a job; neither has an `AuthenticationStateProvider` |
| D57 | One day: `Today` and the current month come from `TimeProvider` in one place, once for each operation, and no component asks the clock. The zone is a setting, `App:TimeZone`, empty for the server's own. What says when a row was written stays UTC | See Q39 for which day. Tested at midnight over the year's end with a clock that is not UTC |
| D58 | A load goes through `LatestRequest`, one for each thing that is refreshed on its own: into locals, `IsLatest`, then the heading, the period, the currency and the figures together, and a second load that follows the first is under the same guard. `CancellableComponent` is Mortar's, with the error of a cancelled query dropped; the token goes to what loads and to nothing that changes; a component acts on the id it shows, not on the parameter that is ahead of it | The race is closed in one way everywhere, and a change the user made is stored whatever page is shown by then |
| D59 | The address of a pool's page is `PoolAddress`, in Core: it reads the address and writes it, the tabs are an enum, and every link asks it. A link from a figure to its records names the plot by its id, so the records are those the figure counted; a search that is typed stays by name, and an address written before is still read. A period is kept within years that have a next month before anything is asked for it | One place to change, with tests, and a link that keeps what it promises |
| D60 | What a component works out that is no drawing goes to Core with tests: the period shown and its steps, the amounts and destinations of both flows, the map's connections and places, the sums above the records, the texts of a rule, a schedule and a rate. Icons, addresses, themes and the paths of a drawing stay in the web project. `PoolCompared` and `PlotCompared` share the period's bar, the cells and the months, and keep their own rules; there is no one chart with a switch for every difference. The dialogs' save is one small class that sends once, shows the answer and closes on success | The pairs stop drifting apart, and the largest untested block gets tests |
| D61 | A share is divided in one place: `Shares.Split` takes the plots with their parts, sorts them by id itself and gives each plot its amount. Each part is rounded and is never more than what is left, and the last takes the rest: no part has the other sign, and an ordinary division is as D26 and the guide say. What is shown in one currency adds up: a whole is converted first and divided second, as the records do today, and the plan follows; where a commitment's plots are in pools of two currencies, it is divided between the currencies in its own, and each part is then converted and divided there. What a Needs rule puts by is stepped in the plot's currency, so the steps add up to the payment | The convention becomes the code, and the plan, the records and the bank say one total. See Q40 |
| D62 | The tests get Mortar's fixture: a clock that stands, a change run just before another's write (`BeforeCommand`), a wait for a change that is blocked, a database at an earlier version, how many commands a call sent, and the builders of a household in one place, with three people in it: the owner of two pools, an editor of one and a viewer of one. Every script from `005` on is run by `UpgradeTests` over a database that holds made-up rows of every table. What only a browser shows is a walk written down in this plan and followed on the session's own build (Q45) | The round changes much that only tests can hold still |
| D63 | The tools of M0's step 4 come with the round: `Allotment.ndproj` with `GlobalSuppression.cs`, and the workflow that checks the stylesheet. The instructions are cut to Mortar's shape, with a table of where to look, and how a part works moves beside its code | Every session reads all of the instructions |
| D64 | Not brought from Mortar: the keys, the refresh button and the copy button. Allotment has no list that is worked through by keys and nothing that is copied out | They would be features, and nobody asked |
| D65 | The figures are held still before the code that works them out is touched: a made-up household whose months ahead, flows and comparisons are written down as they are now, by pool and by plot, in the pool's currency and in another, and the faults of the sums written down as they are. A step that moves a figure changes its test and says which | It is a finance app: a step over the structure proves that it moved nothing, and a mended figure is seen in the test that changed |
| D66 | What a member sees and what a member replaces are decided on the server. A sum is worked out over everything it depends on, whoever asks; the page is handed what the user may see of it; a save says what it replaces. A part in a pool the user has no access to is kept by a save that changes the others, and a save that would drop one is refused. Of a place the user has no access to a page says "another pool", with no name and no link (Q43, Q44) | D13 and D33, said where the read models are made, before a pool has a second member |
| D67 | A record is open in one way. `RecordExplaining` says what a record starts as, and whatever takes an explanation away, a line or a plot that is deleted, a link that is taken off, an amount that changes its sign, puts the record back there by the sign of its amount. The queries and the code ask one definition, and a test sets the two side by side | Three paths write "not explained" for money in, which starts as income |

## The tables after the round

Script `005`, in one piece, converting what is there; what does not change is left out here. It is small, since the owner stays where it is (Q34):

```text
BankAccounts      was Accounts, with its keys and indexes renamed
StatementImports  BankAccountId, was AccountId
Records           BankAccountId, was AccountId
Pools, Plots, PlannedLines, AllotmentRules, BankAccounts, Records, RecordRules   + Version (rowversion)
Records           money in that is "not explained" becomes the income it starts as (D67)
```

- `Pools.OwnerId` and both `Position` columns stay (Q34). `Access` says "the owner, or a member" once, as the pools the user sees and those the user may change, and every other rule starts from those; a pool's place among the user's pools is read in one place.
- `Version` is mapped as a value the database makes and not as EF Core's concurrency token, as Mortar's `Items.Version` is: explaining a hundred records must not be refused because one of them was noted meanwhile. Only a save that depends on what it read names the version. In the round that is one save, the planned line with its parts (Q36): the dialog sends the version it was opened with, the line's row is written in the same transaction as its parts, also when only the parts changed, so the version moves, and a save that is late keeps the dialog open with what was typed. Every other save stays "the last one wins" until sharing: a pool, a plot with its opening, an allotment rule, a bank account, a record's note and its explanation, a record rule. "Start again" changes several plots at once, so it will need more than the pool's version.
- The scripts are not made into one in this round (Q37).

### How `005` reaches the hosted database

Since 2026-12-27 the maintainer's records are in one database, in Azure SQL: the hosted app and the build on the maintainer's machine both use it. The build before step 6 does not know `BankAccounts`, and the build from step 6 on does not know `Accounts`, so the script and the build go together:

1. The script is tried first: by `UpgradeTests` over made-up rows, and by the maintainer on a copy of the hosted database, which the portal makes.
2. The hosted app is stopped and no build runs on the maintainer's machine. The time is written down: Azure SQL restores a database to a point in time.
3. `005` is run and checked: `SchemaVersions` holds 5, and the tables hold as many rows as before.
4. Step 6's build is deployed and started, and the same build is run on the machine.
5. If a check fails, the database is restored to the time written down and the last good run of the workflow is run again, which deploys the build before.

## Steps

Each is left for review on its own, keeps the build without warnings and the tests passing, and raises the version's third number. A round is no milestone, so the second number stays. The order is the review's: tests first, then one page taken all the way, the Records tab, before the same is done to the others. Until step 6 every build runs on the tables as they are, and can be deployed.

1. **What must hold still.** Tests and the fixture alone (D62, D65): the made-up household with its figures written down, the faults of the sums as they are, three people and what each is handed today, how many commands the Records tab and the Rules tab send on entering, on a filter and on a save, and the walk through the Records tab written down. Nothing of the app changes.
2. **The ground.** `Allotment.Core` and the files moved to where D50 puts them, with the folders by area and the tests' folders to match. Nothing behaves differently, and nothing else is in the step. It has the tree to itself.
3. **Who and when.** `CurrentUser` told at the edge (D56) and one day (D57).
4. **The Records tab, read.** Its read models: bank accounts, records with the shares the user sees, record rules with where they lead and imports (D51); `RecordQueries` (D52); the unexplained counted once and the rules read once; the tab's loads through `LatestRequest` (D58); what a member is handed, mended (D66).
5. **The Records tab, changed.** `ChangeResult` (D53) and `ChangeNotice` (D54) with their first users: `RecordService` and `ExplainingService`, "Plan this" as one change, an offer that leaves a record that is no longer open, a record open in one way (D67), a save that keeps the parts its user does not see (D66), and the reading of a statement under its lock (D55), each with the test that makes two changes meet.
6. **The tables.** Script `005`, the entities, the context, `UserData`, `SchemaMappingTests`, and `UpgradeTests` with their rows; `Access` said once; the planned line's save as the first that names its version. It has the tree to itself, and the maintainer runs `005` [as above](#how-005-reaches-the-hosted-database).
7. **The plan's side and the sums, with no figure moved.** Read models of pools, plots, lines and rules; `ProjectionQueries`, `RecordedQueries` and `ComparisonQueries`; the records' sums on records of their own, with `Recorded...` and `Compared...` one family; `Projection` made easier to read; a member's months worked out over the whole plan (D66). The figures of step 1 do not change. It has the tree to itself.
8. **The figures.** One at a time, each saying which of step 1's figures it moved: `Shares.Split` (D61), the order of converting and dividing (Q40), a Needs rule's steps in the plot's currency, a Needs rule and a pool that has not started, and the notes that say a sum "can be 0.01 off", which say "can differ" after it. The guide is read against each.
9. **Every other change, and pages that follow.** `ChangeResult`, the notice and the transactions for the pools, plots, lines, rules, bank accounts and rates; the deletes and the second Needs rule (D55); `LatestRequest` and the base component everywhere (D58); a pool's page loading what its tab draws; other windows (Q38), which come after the first save that can say "changed meanwhile"; and the add box that stays, with `boxes.js` for its sending.
10. **The address and what a component works out.** `PoolAddress` with the links by id and the period within its bounds (D59), and the moves of D60.
11. **The tools, the notes and a look at the whole.** D63, the notes as Q42 settles them, the guide and the README read against what changed, and what the look at the whole finds, mended or listed.

A page has no test, so every step that touches one is looked at on a build of the session's own, with made-up data in a database of its own, and the handoff says what was looked at and what was not. The walk through the Records tab is the same at every step that touches it: open the records from a figure of **Planned and real**, select two rows, let a refresh finish, save once; the selection is still those rows, the badge and the list agree, and Back returns to the same year and order. Then the same with one of the rows changed in a second window.

## Open questions

They continue the numbers of the look. The maintainer answered Q34 to Q42 as recommended on 2026-12-26. The review made me change what I would do for four of them, and Q43 to Q45 are new; the maintainer accepted those seven on 2026-12-27, so the third column is what is decided.

| # | Question | What I would do | Where it stands |
|---|---|---|---|
| Q34 | Does the owner become a member, with `Pools.OwnerId` gone? | **No, changed.** The column is what makes the database refuse a pool with no owner and a user deleted with pools left behind: an index can say "one owner at most", not "one at least", and a member's row goes with its user. What I wanted from the change, `Access` halved and a pool's place in one home, is had by saying "the owner, or a member" once in `Access` and by the read models of D51. It also keeps Mortar's shape, so sharing, M1's step 9, starts from Mortar's `SharingService` and its tests | Changed, and accepted on 2026-12-27 |
| Q35 | Is the bank's account `BankAccount` everywhere: the table, the entity, `BankAccountId`? | Yes. "Account" alone stays the signed-in user's, as in Mortar. The pages go on saying "account" | Answered |
| Q36 | A `Version` on the rows a dialog saves whole, and a save that says "this was changed meanwhile"? | **The columns and the first check now, changed**: the planned line with its parts, in step 6. One save proves the column before the script is run on the hosted database: a change of the parts alone has to write the line's row, which a column added and left unused would not have shown. The other saves get their check with sharing | Changed, and accepted on 2026-12-27 |
| Q37 | Are the scripts made into one, as Mortar's were, once `005` has been run? | **Not in this round, changed.** Mortar's were made into one when its tables had settled; Allotment's have sharing and the rates of past days still to come, and a hosted database that would have to be told of the new first script | Changed, and accepted on 2026-12-27 |
| Q38 | Is a change heard in the user's other windows (`ChangeRelay`) in this round? | Yes, in step 9, after the planned line's save can say "changed meanwhile". It reaches the windows of one user in one process: another member, and a second server, are sharing's work | Answered; the order is the review's |
| Q39 | Which day is today: the server's local day, or UTC? | The server's local day, everywhere, and the zone is said outright: `App:TimeZone`, which the hosted app's configuration sets. A time zone of the user's own is an idea for when members live in two | Answered; the setting is the review's |
| Q40 | One order for a share in another currency? | **The other order, changed**: converted and then divided, as the records do, so the parts add up to what the bank says (D61). The figures of the past do not move. What the plan says of a commitment in another currency that is shared between plots, and what a Needs rule puts by for one, can move by a few of the smallest units; step 8 says which of step 1's figures did | Changed, and accepted on 2026-12-27 |
| Q41 | The other session works in the same folder. Which steps have the tree to themselves? | Steps 2, 6 and 7, which move or rewrite many files: what the other session has is committed first, and it waits until the step is reviewed and committed. The other steps share the tree if the two keep to their own files; the version and `notes/now.md` are both sessions', so each reads them again just before it leaves its work. The version stands at 0.0.34.2, so step 1 would be 0.0.35.0 | Answered; the steps are renumbered |
| Q42 | Do the decisions move to `notes/decisions.md`, as in Mortar, with the plans of finished work deleted? | Yes, in step 11: what is decided and cannot be read from the code, with the numbers the code cites (30 files name a D or a Q) kept or the citation replaced by its reason. `foundation.md` and the built parts of `m1.md` and `m2.md` go; their open steps and [what the look left](visual.md#still-open) stay, and every link is checked before a plan goes | Answered |
| Q43 | What does a page say of a place the user has no access to: the plot a rule leads to, the pool a commitment is of? | "Another pool", with no name and no link. Of a commitment of such a pool the user sees its name and the part of the user's own plots, as today, and not the whole | New, accepted on 2026-12-27 |
| Q44 | Are a member's months ahead worked out over the whole plan, so that a plot holds the same for a member as for its owner? | Yes: the sum takes everything it depends on, and the page is handed what the member may see. Today a rule whose pool the member does not see is left out, and the member's plot holds less than the owner's | New, accepted on 2026-12-27 |
| Q45 | A check in a browser that runs with the tests, by a package such as bUnit or Playwright? | Not in this round: the walk written under [the steps](#steps), followed by hand at each step that touches the tab. D60 moves what a component works out to where the tests are, and a package for the rest is the maintainer's to ask for | New, accepted on 2026-12-27 |

## The review, and what it changed

[The review](code-review-v1.md) is of 2026-12-26, by another model at the maintainer's request. I ran its four examples of the sums and its year 9999 against the code, with its made-up figures, and each gave what it says. I read the code behind its other main claims: the two orders of dividing, the three paths that write "not explained", the save that takes away what its user does not see, the rule handed with another pool's plot, the offer that asks only whether the line fits, the pool's page that loads the months on every tab, the two things outside the domain that use the sums, and the member's row that goes with its user. What the table of faults marks "by the review alone" I took as it stands.

| The review | Here | |
|---|---|---|
| Tests of the figures and of what a member is handed, before anything is changed | Taken | Step 1, D65 and D62 |
| One page first, the Records tab, through every layer | Taken | Steps 4 and 5, and the rest follows in 7 and 9 |
| Do not move 150 files first; leave the projection where it is | In part | The tests come first. The move stays, as step 2: it is mechanical and reviewed as "nothing behaves differently", the sums stop taking entities in this round, which makes Core their place by Mortar's own rule, and a read model made in step 4 lands where it stays. The two references the review found are settled in D50. The maintainer agreed on 2026-12-27 |
| Small projections for each query, not one `Summaries` | Taken | D51: `Summaries` says the user's part alone |
| Q34: keep `Pools.OwnerId` | Taken | Q34 |
| Q36: the first check in the round | Taken | Q36, step 6 |
| Q37: do not make the scripts into one yet | Taken | Q37 |
| Q40: keep the converted payment as the total | Taken | Q40, D61, step 8 |
| No part of a division with the other sign | Taken, by the cap the review names | D61. Rounding along the running total would move divisions D26 and the guide describe |
| A Needs rule's steps, and a pool that has not started | Taken | Step 8 |
| What a member reads, replaces and has worked out | Taken; two rules are proposed | D66, Q43 and Q44 |
| "Plan this" as one change that takes every selected record or none | Taken | D55, step 5 |
| One definition of an open record, the deletes included, and the rows there are | Taken | D67, script `005` |
| Parse a statement before the lock, and read again under it | Taken | D55 |
| A delete needs more than a transaction | Taken | D55 |
| Load what the tab uses, and count once | Taken | Steps 4 and 9 |
| A notice by pool is too narrow for the months | Taken | D54 |
| Act on what is shown; guard a load's second half | Taken | D58 |
| The add box stays where it is | Taken | Step 9 |
| A link to a figure's records by the plot's id; a period within bounds | Taken | D59 |
| The caller in both scopes, the list of services checked, one day for an operation | Taken | D56, D57 |
| Keep icons, addresses and drawings in the web project; no one chart | Taken | D60 |
| A check in a browser that can be repeated | In part | The walk is written down and followed by hand; a package that runs it is Q45 |
| The way `005` reaches each database | Taken | [Above](#how-005-reaches-the-hosted-database) |
| The time zone said outright when hosted | Taken | D57, Q39 |
| The sign-in page's two pixels, the overview cards' names, the map's selected box | Not here | They are of the look: listed in [what the look left](visual.md#still-open) |

## What it prepares, and what it leaves out

- **Sharing** (M1's step 9) gets Mortar's shape of an owner and members, what a member sees and replaces settled and tested, the versions with one save that uses them, a notice that names its pools, the other windows, and three people in the tests' fixture.
- **The export** (M2's step 8) gets services an endpoint can use.
- **The demo's household** (M1's step 10) writes through what a dialog sends, checked in one place.
- Left out: every feature; the keys and the buttons of D64; the narrow screen; the small things [the look left](visual.md#still-open); the scripts made into one; a check in a browser that runs by itself; a library shared with Mortar (D2), which the round brings nearer and does not start.

## Checked, and not

Three reviews of my own read the services, the code behind the components, and the sums with the tests, each beside Mortar; I read the scripts, the context and `Access`, and checked the reviews' main claims against the code. The counts (33 methods, 62 calls, 35 links, 27 queries) are the reviews' or a search's and are near, not exact. For the merge of 2026-12-27 a program outside the repository ran `Shares.Split`, `Projection.Run`, `Recorded.ByMonth` and `Period.Parse` on the review's made-up figures. Nothing else was built or run: no service, no script, no page, and no fault that is marked "read" was reproduced.