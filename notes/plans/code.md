# The code

The second round over what is built, asked for by the maintainer on 2026-12-26 after [the look](visual.md): the code, the logic and the tables, made simpler to read and to change, with what [Mortar](https://github.com/VaclavElias/mortar) has gained since the copy. Breaking changes are welcome, in the code and in the tables. What the app does stays: the round adds no feature, and a step that changes what a page shows or a figure says so.

The maintainer answered [the questions](#open-questions) as recommended on 2026-12-26 and had the plan reviewed by another model: [the review](code-review-v1.md). It was merged here on 2026-12-27, and [what became of each of its points](#the-review-and-what-it-changed) is at the end. It changed the order of the steps and my recommendation for four of the nine answers, and it brought three new questions: the maintainer accepted all seven on 2026-12-27, and agreed that the move to `Allotment.Core` stays as step 2. The reviewer read the plan a second time, [the second review](code-review-v2.md), which was merged on 2026-12-27 as well: it would start step 1, and it made D61 and D66 more exact with cases it ran. The maintainer accepted the one question it brought, Q46, and what it changes of Q40 on 2026-12-27, and said to start: the round is being built, step by step. [Step 1](#step-1-as-built) and [step 2](#step-2-as-built) are built and committed, and [step 3](#step-3-as-built) is built and waits on review.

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
| A commitment in another currency that is shared between plots is divided and then converted by the plan, converted and then divided by the records. The plan's parts do not add up to the whole converted: 0.05 in five parts at 1.6 is 0.10 by the plan, and 0.08 by the records, which is the whole converted. Of 0.04 between a plot in euros and a plot in pounds at 0.80, the plan gives the second 0.02 and the records 0.01 | Run | Low | 8 |
| What a Needs rule puts by for a commitment in another currency is converted step by step, so the steps do not add up to the payment and the plot is left a penny over or short | Run | Low | 8 |
| `Shares.Split` gives the last part the opposite sign where the parts before it were rounded up past the whole: 0.03 in five parts is 0.01 four times and -0.01, which the records' sums then count as money in | Run | Low | 8 |
| An address that names the year 9999 ends the circuit: the month after its December does not exist (`Period.Parse`) | Run | Low | 10 |
| A record of money in whose income line is deleted, and a refund whose last plot goes, are left "not explained" (`UserData`). Money in starts as income, so such a record is counted as unexplained and no rule or offer takes it | Read | Low | 5, mended for what is deleted from now on: the record is the pool's income again; script `005`, of step 6, mends the rows there are |
| A record typed by hand that pays a commitment keeps that line when its amount is turned from money out to money in (`RecordService.UpdateAsync`): it then fits nothing and is not open | Read and run | Low | 5, mended: it leaves the line and is open again; script `005`, of step 6, mends the rows there are |
| An offered line that is accepted late takes a record that was explained by hand meanwhile: `ExplainByLinesAsync` asks whether the line fits, not whether the record is still open | Read | Low | 5, mended: the record is left, and the dialog says how many were |
| "Plan this" can leave a line without its records, and takes only the records that still fit without saying so. Seen at step 1: one of its records was made a transfer in a second window, and the save was not refused and made that record pay the new line again, with nothing said | Read, and seen in part on the session's own build | Medium | 5, mended: one change, refused as a whole where a record is no longer as the dialog saw it |
| An editor's save of a record's plots takes away the parts in pools the editor does not see (`RecordService.Set`); a line's save keeps them by their weight and still moves what they come to: 30 by 1 and 1 is 15 each, and by 2 and 1 it is 20 and 10 | Read and run | None while no pool is shared, high once one is | 5, mended: another division is refused with a sentence, for a record and for a line; a record's note and a line's name, amount and days stay the user's |
| A record rule that leads to a plot of another pool is handed to a member with that plot's and that pool's names (`GetPoolRulesAsync`); an allotment rule hides the pool and leaves the plot's name | Read | None while no pool is shared, high once one is | 4, mended for the record rule: no plot is handed, and the page says "Another pool"; 7 for the allotment rule |
| A member's months leave out what a pool the member does not see gives: a plot that is given a quarter of 100 holds nothing for the member, and 20 or 22.50 for whoever sees both pools, by the rate | Run | None while no pool is shared, high once one is | 7 |
| A rule's row says its formula (`RuleText`): "25% of the income" beside 25 received says what a pool the member does not see earns | Read | None while no pool is shared, high once one is | 7 |
| "Today" is local in seven places and UTC in two | Read | Medium, now that it is hosted | 3, mended: one day, in the zone that is set |
| Two readings of one statement at once, and a second Needs rule at once; a typed record that changes between the reading and the import keeps its amount under the statement's key | Read, the last by the review alone | Low until a pool is shared | 5, mended for the statement: stored under its account's lock, and only as the preview said; 9 for the second Needs rule |
| The earlier year under the later year's name on the Flow tab, and the real flow settles on an answer it dropped | Read, the second by the review alone | Low | 9 |
| The add box of the Plots tab loses what is typed straight after Enter, also when another window adds a plot, and adds twice | Read | Low | 9 |
| A records notice leaves the counts of the map and of the Plots tab as they were, since both ask whether the pool is the same object | Read by the review alone | Low | 9 |
| A link from a figure of **Planned and real** finds its records by the plot's name, which finds those of a plot with a like name too | Read by the review alone | Low | 10 |

## Decisions

They continue the numbers of the M2 plan. D50 to D64 stand as the questions were answered on 2026-12-26, made more exact by the review; D65 to D67 come from it.

| # | Decision | Why |
|---|---|---|
| D50 | A fifth project, `Allotment.Core`, between the services and the domain, for what needs neither the database nor the host: the sums (`Planning`, `Records`), the value types but `Month`, the read models, what a dialog sends, how a change ended, `ChangeNotifier`, the address of a pool's page. `Allotment.Domain` keeps the entities, the enums and `Month`, which is a column's type, and references nothing: `RecordRule.Pattern`, the one place an entity makes something of the sums, goes from the entity. The references run as Mortar's rule has them: the services to Core and to the infrastructure, each of those to the domain, and the infrastructure to Core for what it implements, which Mortar allows and has no use for yet. Core references the domain alone, never the infrastructure or the web project. So the contract of a statement's reader (`IStatementReader`, `Statement`, `StatementRow`) is written in Core. Core and the services are each one namespace over folders by area. It replaces the place D32 gave the projection, not its purity | Mortar's layering, and one rule for where a type goes. A test can reach what a page works out, and an entity stops being the place for whatever has none |
| D51 | A page is handed a read model and never an entity: of a pool with the user's role, of a plot, a line and a rule with their `Money`, of a bank account and a record with the shares the user sees. The user's part, the role, what may be changed and which shares are seen, is said in one place, `Summaries`; a query projects the rest itself, to what its page needs, and no class knows every graph. The entities lose `Pool.Role`, `CanEdit` and a share's `Amount`. The records' sums take records of their own, as `Projection` takes a `Plan`; the plan that is not there, a planned nothing and a month with no record stay three things, and a refund stays less spent beside the plan and money in on the real flow | What the user may see is decided in the query and not by changing a loaded entity, and a sum cannot be wrong for a forgotten `Include` |
| D52 | A class that only reads is `...Queries` and one that changes is `...Service`, as in Mortar: `ProjectionQueries`, `RecordedQueries`, `ComparisonQueries`. `RecordService` becomes three: `RecordQueries` (the list, the counts, the offers, what repeats), `RecordService` (a record typed, noted, deleted) and `ExplainingService` (by hand, by a line, by a rule, and "Plan this") | Each is one thing, and the names stop sounding alike |
| D53 | Every change says how it ended, as a `ChangeResult`: stored, nothing to change, refused with the sentence for the user, changed meanwhile, no longer there, or read only; one that creates says what it made, and one over several rows says how many it changed and how many it left. What a dialog sends checks itself in Core, with tests and no database. A change that would change nothing is not written and tells nobody. `ArgumentException` goes back to meaning a mistake of the code, and `RefusalText` goes | A dialog reads one answer in place of catching an exception, and a page can say "it is gone" or "this was changed meanwhile" and keep what was typed |
| D54 | One change is one notice, after it is stored: `ChangeNotice` with its kinds, as a set, and the pools it touched. What is a pool's alone, its records, its counts and its rules, asks `MayConcern(poolId)`. What shows the months ahead reads again on any change of the plan, the rates, the members or the summary currency, whatever the pool: a commitment in one pool changes what a Needs rule of a second puts into a plot of a third. A count says what it depends on and does not ask whether the pool is the same object. A name that other pages show, a plot's, a pool's or a line's, concerns them all: a rename is heard everywhere until a notice can say both ends. Whoever counts the unexplained is one component | "Plan this" loads once and a page of records leaves the other pools alone, without a page of months that is silently out of date |
| D55 | What belongs together is one method of a service, one context and one transaction, which reads again what it decides on: "Plan this" makes the line, gives it all the records it was opened for or refuses, joins and runs the rule, and tells once. Its write names what it expects of each record, the explanation and the line the user saw: a record that is given to plots can be planned and one that pays another line cannot, so "still open" is not the question, and a note written meanwhile refuses nothing; a rule that is made and run is the same. A delete's own statement carries its condition, or reads its parent's row locked: a transaction alone does not hold a check. Reading a statement parses the file first, then locks its account's row (`AllotmentDbContext.LockedBankAccount`, as Mortar's `LockedProject`) and reads again the account, its currency, how many of each row it has, the typed records it would take and the day of the balance; two readings of one file that has two rows alike leave two. Storing sends what the preview said: where the new rows, the typed records they take or the balance are no longer those, nothing is stored and the new preview comes back, and a typed record's edit and an import's deletion take the same lock. Only the index a second Needs rule meets becomes a refusal with a sentence | Half a change is never stored, and what can meet has a test that makes it meet |
| D56 | The services are told who they work for once, at the edge: `CurrentUser.Set`, by a circuit handler and by the middleware `UseCurrentUser`, as in Mortar. Asking is no longer awaited. Tested for nobody, a read-only user and an ordinary one, and the list of services in `ReadOnlyUserTests` is checked against what is registered | The export of M2's step 8 is an endpoint and the rates are a job; neither has an `AuthenticationStateProvider` |
| D57 | One day: `Today` and the current month come from `TimeProvider` in one place, once for each operation, and no component asks the clock. The zone is a setting, `App:TimeZone`, empty for the server's own. What says when a row was written stays UTC | See Q39 for which day. Tested at midnight over the year's end with a clock that is not UTC |
| D58 | A load goes through `LatestRequest`, one for each thing that is refreshed on its own: into locals, `IsLatest`, then the heading, the period, the currency and the figures together, and a second load that follows the first is under the same guard. `CancellableComponent` is Mortar's, with the error of a cancelled query dropped; the token goes to what loads and to nothing that changes; a component acts on the id it shows, not on the parameter that is ahead of it | The race is closed in one way everywhere, and a change the user made is stored whatever page is shown by then |
| D59 | The address of a pool's page is `PoolAddress`, in Core: it reads the address and writes it, the tabs are an enum, and every link asks it. A link from a figure to its records names the plot by its id, so the records are those the figure counted; a search that is typed stays by name, and an address written before is still read. A period is kept within years that have a next month before anything is asked for it. A sum in Core says where a figure leads as a destination with a type, and the web project makes the link | One place to change, with tests, and a link that keeps what it promises |
| D60 | What a component works out that is no drawing goes to Core with tests: the period shown and its steps, the amounts and destinations of both flows, the map's connections and places, the sums above the records, the texts of a rule, a schedule and a rate. Icons, addresses, themes and the paths of a drawing stay in the web project. `PoolCompared` and `PlotCompared` share the period's bar, the cells and the months, and keep their own rules; there is no one chart with a switch for every difference. The dialogs' save is one small class that sends once, shows the answer and closes on success | The pairs stop drifting apart, and the largest untested block gets tests |
| D61 | A share is divided in one place: `Shares.Split` takes the plots with their parts, sorts them by id itself and gives each plot its amount. Each part is rounded and is never more than what is left, and the last takes the rest: no part has the other sign, and an ordinary division is as D26 and the guide say. A plot's part is one figure in the plot's own currency, worked out in one way for the plan and for the records, for which it is the payment's own amount that is divided: the whole is divided in its own currency, the parts of the plots of one currency are added up, converted together and divided again there. Where every plot is in one currency, that is the whole converted and then divided, as the records do today, so the parts add up to it. A part comes with its plot's currency, one the user does not see too, and the order is the plots' ids throughout. A part that is shown in a currency not its own is converted on its own, as D38 says of every converted view. What a Needs rule puts by is stepped in the plot's currency, so the steps add up to the payment | The convention becomes the code, and the plan, the records and the bank say one total. See Q40 |
| D62 | The tests get Mortar's fixture: a clock that stands, a change run just before another's write (`BeforeCommand`), a wait for a change that is blocked, a database at an earlier version, how many commands a call sent, which is not how often a page calls, so that is counted on the session's own build, from its log, for each action of the walk, and the builders of a household in one place, with three people in it: the owner of two pools, an editor of one and a viewer of one. Every script from `005` on is run by `UpgradeTests` over a database that holds made-up rows of every table. What only a browser shows is a walk written down in this plan and followed on the session's own build (Q45) | The round changes much that only tests can hold still |
| D63 | The tools of M0's step 4 come with the round: `Allotment.ndproj` with `GlobalSuppression.cs`, and the workflow that checks the stylesheet. The instructions are cut to Mortar's shape, with a table of where to look, and how a part works moves beside its code | Every session reads all of the instructions |
| D64 | Not brought from Mortar: the keys, the refresh button and the copy button. Allotment has no list that is worked through by keys and nothing that is copied out | They would be features, and nobody asked |
| D65 | The figures are held still before the code that works them out is touched: a made-up household whose months ahead, flows and comparisons are written down as they are now, by pool and by plot, in the pool's currency and in another, and the faults of the sums written down as they are. A step that moves a figure changes its test and says which | It is a finance app: a step over the structure proves that it moved nothing, and a mended figure is seen in the test that changed |
| D66 | What a member sees and what a member replaces are decided on the server. A sum is worked out over what its result depends on, whoever asks, and over no more: a pool that has nothing to do with it is not loaded, so neither its name nor a rate it lacks reaches the page. It is worked out at the rates of whoever looks (D31): everyone gets the same contributions, and the same balance at the same rates. The page is handed what the user may see of it. Of money from a pool the user has no access to, that is "another pool" and what arrives: no name, no link, no id, no formula and no amount of the source, since a quarter beside what it came to says the income (Q43, Q44). A save says what it replaces, and the server sets it against the parts as they are stored, one that came after the dialog opened too. How a line or a record that reaches a plot the user may not change is divided is not the user's to change, since another weight moves that plot's part; a line's name, amount and days and a record's note are (Q46) | D13 and D33, said where the read models are made, before a pool has a second member |
| D67 | A record is open in one way. `RecordExplaining` says what a record starts as, and whatever takes an explanation away, a line or a plot that is deleted, a link that is taken off, an amount that changes its sign, puts the record back there by the sign of its amount. The queries and the code ask one definition, and a test sets the two side by side. Script `005` puts right the rows there are: money in that is "not explained", and a record whose line does not fit the sign of its amount | Three paths write "not explained" for money in, which starts as income |

## The tables after the round

Script `005`, in one piece, converting what is there; what does not change is left out here. It is small, since the owner stays where it is (Q34):

```text
BankAccounts      was Accounts, with its keys and indexes renamed
StatementImports  BankAccountId, was AccountId
Records           BankAccountId, was AccountId
Pools, Plots, PlannedLines, AllotmentRules, BankAccounts, Records, RecordRules   + Version (rowversion)
Records           money in that is "not explained" becomes the income it starts as (D67)
Records           a line that does not fit the sign of the amount is taken off, and the record starts again (D67)
Records           money out that is "income" becomes "not explained", as it starts (D67; added when the script was written)
```

- `Pools.OwnerId` and both `Position` columns stay (Q34). `Access` says "the owner, or a member" once, as the pools the user sees and those the user may change, and every other rule starts from those; a pool's place among the user's pools is read in one place.
- `Version` is mapped as a value the database makes and not as EF Core's concurrency token, as Mortar's `Items.Version` is: explaining a hundred records must not be refused because one of them was noted meanwhile. Only a save that depends on what it read names the version. In the round that is one save, the planned line with its parts (Q36): the dialog sends the version it was opened with, the line's row is written in the same transaction as its parts, also when only the parts changed and when a plot that is deleted takes a part with it, so the version moves, a save that changes nothing leaves it, and a save that is late keeps the dialog open with what was typed. Every other save stays "the last one wins" until sharing: a pool, a plot with its opening, an allotment rule, a bank account, a record's note and its explanation, a record rule. "Start again" changes several plots at once, so it will need more than the pool's version.
- The scripts are not made into one in this round (Q37).

### How `005` reaches the hosted database

Since 2026-12-27 the maintainer's records are in one database, in Azure SQL: the hosted app and the build on the maintainer's machine both use it. The build before step 6 does not know `BankAccounts`, and the build from step 6 on does not know `Accounts`, so the script and the build go together:

1. The script is tried first: by `UpgradeTests` over made-up rows, and by the maintainer on a copy of the hosted database, which the portal makes. A query that changes nothing, `sql/checks/005-records-to-put-right.sql`, lists the records `005` would put right, and the maintainer agrees to that before the script is run.
2. The hosted app is stopped and no build runs on the maintainer's machine. The time is written down: Azure SQL restores a database to a point in time.
3. `005` is run and checked: `SchemaVersions` holds 5, and the tables hold as many rows as before, which `sql/checks/row-counts.sql` says when it is run before the script and after it.
4. Step 6's build is deployed and started, and the same build is run on the machine.
5. If a check fails, both stay stopped. Azure SQL restores to a new database beside the old one, so the restored one is checked and then takes the old one's place, by its name or in the connection string both read, and only then is the last good run of the workflow run again, which deploys the build before: the workflow alone changes no database. The switch is tried once on a copy. Once the app is in use again there is no way back by a restore, which would lose what was written since: a fault found later is mended forwards.

## Steps

Each is left for review on its own, keeps the build without warnings and the tests passing, and raises the version's third number. A round is no milestone, so the second number stays. The order is the review's: tests first, then one page taken all the way, the Records tab, before the same is done to the others. Until step 6 every build runs on the tables as they are, and can be deployed.

1. **What must hold still.** Tests and the fixture alone (D62, D65): the made-up household with its figures written down, the faults of the sums as they are, three people and what each is handed today, and the commands counted both ways (D62). The household has the cases the two reviews ran: a plot that is given to from a pool only its owner sees, at the owner's rates and at another's; a payment shared between a plot in one currency and a plot in another; a division with a part its editor may not change; and a pool that has nothing to do with a result and needs a rate nobody set. Nothing of the app changes. **Built, as version 0.0.35.0**: [as built](#step-1-as-built).
2. **The ground.** `Allotment.Core` and the files moved to where D50 puts them, with the folders by area and the tests' folders to match. Nothing behaves differently, and nothing else is in the step. It has the tree to itself. **Built, as version 0.0.36.0**: [as built](#step-2-as-built).
3. **Who and when.** `CurrentUser` told at the edge (D56) and one day (D57). **Built, as version 0.0.37.0**: [as built](#step-3-as-built).
4. **The Records tab, read.** Its read models: bank accounts, records with the shares the user sees, record rules with where they lead and imports (D51); `RecordQueries` (D52); the unexplained counted once and the rules read once; the tab's loads through `LatestRequest` (D58); what a member is handed, mended (D66). **Built, as version 0.0.38.0**: [as built](#step-4-as-built).
5. **The Records tab, changed.** `ChangeResult` (D53) and `ChangeNotice` (D54) with their first users: `RecordService` and `ExplainingService`, "Plan this" as one change, an offer that leaves a record that is no longer open, a record open in one way (D67), a save that keeps the parts its user does not see (D66), and the reading of a statement under its lock (D55), each with the test that makes two changes meet. **Built, as version 0.0.39.0**: [as built](#step-5-as-built).
6. **The tables.** Script `005`, the entities, the context, `UserData`, `SchemaMappingTests`, and `UpgradeTests` with their rows; `Access` said once; the planned line's save as the first that names its version. It has the tree to itself, and the maintainer runs `005` [as above](#how-005-reaches-the-hosted-database). **Built, as version 0.0.40.0, and waiting on review**: [as built](#step-6-as-built).
7. **The plan's side and the sums, with no figure moved.** Read models of pools, plots, lines and rules; `ProjectionQueries`, `RecordedQueries` and `ComparisonQueries`; the records' sums on records of their own, with `Recorded...` and `Compared...` one family; `Projection` made easier to read. The figures of step 1 do not change. Then, as the step's last piece and with an expected difference of its own, a member's months worked out over what they depend on (D66): the member's figures change, and the owner's at the same rates are the control. It has the tree to itself.
8. **The figures.** One at a time, each saying which of step 1's figures it moved: `Shares.Split` (D61), a plot's part worked out in one way for the plan and the records (Q40), a Needs rule's steps in the plot's currency, a Needs rule and a pool that has not started, and the notes that say a sum "can be 0.01 off", which say "can differ" after it. The guide is read against each.
9. **Every other change, and pages that follow.** `ChangeResult`, the notice and the transactions for the pools, plots, lines, rules, bank accounts and rates; the deletes and the second Needs rule (D55); `LatestRequest` and the base component everywhere (D58); a pool's page loading what its tab draws; other windows (Q38), which come after the first save that can say "changed meanwhile"; and the add box that stays, with `boxes.js` for its sending.
10. **The address and what a component works out.** `PoolAddress` with the links by id and the period within its bounds (D59), and the moves of D60.
11. **The tools, the notes and a look at the whole.** D63, the notes as Q42 settles them, the guide and the README read against what changed, and what the look at the whole finds, mended or listed.

A page has no test, so every step that touches one is looked at on a build of the session's own, with made-up data in a database of its own, and the handoff says what was looked at and what was not. The walk through the Records tab is three short checks, the same at every step that touches the tab, with the commands of each counted from the log:

1. From **Planned and real** in an order of its own, follow a plot's figure to its records: the plot and the year are the figure's, and Back returns to the same year and order. With two plots of like names the records are the figure's own, from step 10 on.
2. Tick two rows, refresh the list and save a note: the ticks stay, as they are meant to after a note, and go after **Explain**. The badge is the pool's unexplained, of which a filtered list can show fewer. A search term that changes reads the records again and nothing else.
3. Open **Plan this** on one of two records that repeat, change one of them in a second window, and save: it is refused, and no line and no rule are left behind. Until step 9 that is seen by opening the page again; from step 9 the list follows by itself and the open dialog keeps what was typed.

Beside them, one check of a name: a record of one pool that is given to a plot of another, and that plot renamed in a second window; the record's row says the new name. Until step 9 that is seen by opening the page again.

## Step 1, as built

Version 0.0.35.0, with no script, committed. Tests and their fixture alone: under `src` only the version changed.

- **The fixture** is Mortar's, in `tests/Allotment.Tests/Database`. `DatabaseFixture` gives a user, a member of a pool, a read-only user, services on a clock that stands (`StandingClock`), services whose commands are counted (`CommandCount`) or met by a second change (`BeforeCommand`, with `WaitUntilBlockedAsync`), and a database at an earlier version, which `AccountBalanceDayScriptTests` now uses in the place of a database it made by hand. `BeforeCommand` and the wait get their first users in step 5; the made-up rows of every table for `UpgradeTests` come with step 6.
- **The household** is `Household`, built through the services, so what is stored is what they write. It is made at the start of 2027 and looked at in the middle of June. The owner has Everyday, in euros and nobody else's, and Together, in pounds, with an editor and a viewer. A quarter of Everyday's income goes to Holiday in Together, and Together gives to Car in Everyday. A commitment of 10.04 euros is shared by a plot of each pool. Cottage, and a record of a hardware shop, are divided between House, which the editor may change, and Car, which the editor does not see. The viewer has a rate of their own for the pound, 0.90 where the reference is 0.80, and the editor has a pool of their own, Travel, whose income in dollars has no rate.
- **The figures** are the 21 files under `tests/Allotment.Tests/Figures`, seven for each person: the months ahead of each pool, in its currency and in the other, the months of each plot, the overview, what the records say with what the accounts hold, planned and real, and what the services hand that person of the owner's two pools. They say what the app gives today, faults included: the viewer's Holiday is given 50 pounds a month where the owner's is given 450, and the editor has no months at all. `HouseholdFiguresTests` compares; where a figure differs it writes `<name>.actual.txt` beside the binaries and says the first line that differs. A step that means to move a figure copies that file over the old one by hand and says in its handoff which figures moved and why. Nothing writes into the repository by itself.
- **Each fault has a test that says it in words**, passes while the fault is there, and is changed by the step that mends it: those of the pure sums in `FaultsOfTheSumsTests`, with the reviews' figures, and those of what a member is handed, and of what an editor's save does to a part that is not the editor's, in `HouseholdMembersTests`.

### The commands, counted both ways

For a call, in `RecordsTabCommandsTests`, as the household's owner. A change that adds a command to a call or saves one changes its number there.

| Call | Commands |
|---|---|
| The pools of the sidebar | 1 |
| The pool; what deleting it would take; its months ahead; the summary currency | 3; 6; 7; 2 |
| The tab bar's two badges: the unexplained, and the rules that meet | 1; 2 |
| The Records tab on the way in: the accounts, the unexplained, the lines offered, the records that repeat | 1; 1; 2; 2 |
| The records listed, whatever the filter | 4 |
| The Rules tab: the rules, the rules that meet, the records each rule explained | 1; 2; 2 |
| A note on two records; two records given to a plot | 2; 3 |

For a page, from the log of the session's own build on 2026-12-27, signed in as the development user, on made-up rows of another shape than the household's: a pool with three accounts, 180 records and five rules, beside a second pool.

| Action | Commands |
|---|---|
| A fresh visit to the Records tab, which is drawn twice, before the circuit and in it | 83 |
| From Records to Rules; back to Records | 5; 10 |
| A filter changed; a search term typed or changed | 4; 4 |
| The Explain dialog opened for a record | 6 |
| A record given to a plot, with what the page reads after it | 22 |
| A note on two ticked records, with what the page reads after it | 21 |
| Check 1: a fresh visit to Planned and real; a plot's figure followed to its records; Back | 101; 11; 19 |
| Check 2: Explain opened and saved for a ticked record | 28 |
| Check 3: what repeats shown and **Plan this** opened; **Plan this** saved | 1; 83 |

What [the walk](#steps) showed, as the tab is today:

1. Back returns to the same year and order, and the records found add up to the figure they were reached from.
2. The ticks stay when a filter reads the list again and after a note, and go after **Explain**; a tick of a record that a search no longer lists goes with it. The badge stays the pool's while the list shows fewer. A search term reads the records and nothing else. A save reads everything of the tab again: of a note's 21 commands two write, and of an explanation's 22 three.
3. **Plan this** was not refused. One of its twelve records had been made a transfer in a second window; the save added the line and its rule, took the words out of the older rule that held them, and made that record pay the line again, with nothing said in either window. Step 5 mends it (D55), and [the fault's row](#faults-seen-on-the-way) says what was seen.

The check of a name, a plot of another pool renamed in a second window, was not run: it has no count, and it is first due at step 5.

### What it left

- A page's counts depend on its rows, and the rows of 2026-12-27 are not kept: a step that touches the tab counts the walk before its change and after it, on the same rows, and compares the two.
- The older tests still add a member with code of their own. `DatabaseFixture.AddMemberAsync` is there for them; moving them is a tidy that no step needs.

## Step 2, as built

Version 0.0.36.0, with no script, committed. Files moved and named anew: nothing behaves differently, and step 1's figures and command counts are as they were.

- **`Allotment.Core`** is one namespace over 83 files, in folders by area: `Planning`, `Pools`, `Records`, `Statements`, `Rates` and `Users`, with `Money`, `Currencies`, `Shares`, `Schedule`, `Period`, `ChangeNotifier` and `DataChange` at its root. From the domain came the sums and the value types but `Month`; from the services the read models, what a dialog sends, `ChangeNotifier` and `ExternalLogin`; from the infrastructure the contract of a statement's reader. The services and the tests see its internal members, as in Mortar.
- **The domain** keeps the entities, the enums and `Month`. `RecordDirection`, which a rule stores, stays with them, in the domain's own namespace. `RecordRule.Pattern` is `RecordPattern.Of(rule)` now, in three places.
- **The services** are in folders by area too, `Pools`, `Planning`, `Records`, `Statements`, `Rates`, `Users` and `Demo`, in the namespace they had. The tests of what is in Core are in `Core`, and `Domain` keeps those of `Month`.
- **The namespaces of the sums**, `Allotment.Domain.Planning` and `Allotment.Domain.Records`, are gone: a global using has `Allotment.Core` in the services, the web project and the tests, and the readers of the infrastructure name it.
- **Beyond D50's list**: `StatementRefusedException` went with the statement's read models, since a dialog holds it and it needs neither the database nor the host, until D53 takes its place in step 5. Three comments that pointed at a type their project cannot reach name it as code now.

### What step 2 left

- The contract of the rates' source, `IExchangeRateSource` with `DailyRates`, is still in the infrastructure: D50 names the statement's alone. By its rule the two files could follow; the maintainer says.
- `ChangeResult` comes to Core with step 5, and `PoolAddress` and what a component works out with step 10.

## Step 3, as built

Version 0.0.37.0, with no script, committed.

- **Who (D56).** `CurrentUser` is Mortar's: it is told who its scope works for once, with `Set`, and asking is no longer awaited, in 65 places. `CurrentUserCircuitHandler` says so as a circuit opens and the middleware `UseCurrentUser` for each request; nothing in a service knows the `AuthenticationStateProvider`. With nobody told a service throws, a scope has one caller, and what works for no user, the sign-in, the demo and the fetching of the rates, needs nobody told.
- **When (D57, Q39).** `Today`, in Core, is the one place that says the day: `Date`, `Month`, and `DateOf` for the day a row was written on. Its zone is the setting `App:TimeZone`, by name, and the server's own where the setting is empty; a name the server does not know stops the app as it starts. Six services and fifteen components ask it, and none works a day out from the clock any more: the current month was UTC in the plan and local in the records, and is one now. `ProjectionService.CurrentMonth` is gone. When a row was written stays an instant in UTC, from `TimeProvider`.
- **Once for each operation.** A service asks once in each call. A component asks as it draws, and where one operation needs the day twice it asks once: a plot's page counts its months and starts them from one month, and a new record's day and month are one answer.
- **The season and the footer** take the app's day too, so `UserSettings.SeasonOn` takes a day and no instant.
- **Tests**, 16 new: `CurrentUserTests` for nobody, a visitor, two callers in turn and a second caller in one scope; `TodayTests` at midnight over the year's end, east and west of UTC, with summer time and for a row's instant; `OneDayTests` for what the services make and say at that midnight, an hour east and in UTC, and for the setting. `ReadOnlyUserTests` checks its list of services against what is registered, and a refused change is now shown to raise no notice. The check found one service on the list that changes nothing, `ProjectionService`, which is off it.

### What step 3 left

- **The zone is set**: the maintainer put `App:TimeZone`, `Europe/London`, in `appsettings.json`, so the hosted app has it from its next deployment, with no variable of its own.
- A plot's page has eight services since it asks `Today`: steps 7 and 10 thin it.
- A page that stays open over midnight keeps drawing with the day it asks for as it draws, while what it loaded is the day before's, until it loads again. A reload mends it; a page that follows the day by itself is not built.
- A time zone of a user's own, for when members live in two, stays an idea (Q39).

## Step 4, as built

Version 0.0.38.0, with no script. The Records and the Rules tabs are handed read models and no entity, what reads records is a class of its own, and a member is handed nothing of a plot they do not see.

- **The read models (D51)**, in Core: `BankAccountSummary`; `RecordSummary`, with its parts, each a `RecordPart`, and the line it pays, a `RecordLine`; `RecordRuleSummary`, in a `RecordRuleList` with the rules that meet, each a `RuleTie`; `ImportSummary`; and for the offers and what repeats `RecordOffer`, `CandidateRecord` and `RepeatedRecord`. A plot is a `NamedPlot` there, which says its name as a pool reads it (`NameIn`), and a line a `NamedLine`. `AccountStanding` and `ImportStanding` are gone, and so is `RecordShare.Amount`, which the entity carried and nothing stored.
- **The user's part, in one place.** `Summaries`, beside `Access`: the plots the user sees, by name, and a record's parts with what each comes to, divided over all the parts before those the user does not see are left out. A query projects the rest itself.
- **`RecordQueries` (D52)** has every read of records: the list, the count of the unexplained, what the map says, the offers and what repeats. `RecordService` keeps the changes, the explaining among them until step 5. `RecordRuleService.GetPoolRulesAsync` gives the rules with their counts and their ties in one answer, and `GetTieCountAsync` the number beside the tab's name.
- **Counted once (D54).** `PoolTabs` alone counts the unexplained and tells the page, which hands the number to the Records tab; the tab's own count is gone. The Rules tab asks once where it asked three times, and the map once, for its records and its record rules, where it asked twice.
- **`LatestRequest` (D58)**, Mortar's, in the Records tab, with one for the tab and one for its list, in the Rules tab and in the tab bar: a load goes into locals, and is dropped where a later one was asked for meanwhile.
- **What a member is handed (D66, Q43).** A record rule that leads to a plot the member does not see has no plot and says `IsElsewhere`, where it had the plot's and the pool's names: the half of [the fault](#faults-seen-on-the-way) that was this step's is mended. A record with a part in such a plot says `HasPartElsewhere` and its line `HasPlotElsewhere`, where nothing said that a part was left out. The page writes "Another pool", with no link.
- **Tests**, 4 new: `SummariesTests`, for the parts and what each comes to; what repeats naming no plot where a part is elsewhere; and a record handed to a member with the parts they see. The rule's test in `HouseholdMembersTests` says the mending now.

### The figures that moved

The three files of what a person is handed, `owner-handed.txt`, `editor-handed.txt` and `viewer-handed.txt`, copied over by hand. No sum moved. In all three a record rule says how many records it explains, and the line a record pays names its plots with their pools, where it gave their weights. For the editor and the viewer the rule "garage" leads to "a plot of another pool, not named", where it led to "Car of Everyday", and a record or a line with a part they do not see says so in a line of its own.

### The commands, counted again

For a call, in `RecordsTabCommandsTests`:

| Call | At step 1 | Now |
|---|---|---|
| The tab bar's two badges: the unexplained, and the rules that meet | 1; 2 | 1; 2 |
| The Records tab on the way in: the accounts, the unexplained, the lines offered, the records that repeat | 1; 1; 2; 2 | 1; not asked; 2; 2 |
| The records listed | 4, whatever the filter | 2; 1 where none of them names a plot; 3 for a search that names a plot |
| The Rules tab: the rules, the rules that meet, the records each rule explained | 1; 2; 2 | 3, in one call |
| What the map says of the records and of the record rules | 2, and 1 for the rules | 3, in one call |

For a page, from the log of the session's own build on 2026-12-27, on the rows of step 1, made again from the script the session keeps outside the repository:

| Action | At step 1 | Now |
|---|---|---|
| A fresh visit to the Records tab | 83 | 77 |
| From Records to Rules; back to Records | 5; 10 | 3; 7 |
| A filter changed; a search term typed | 4; 4 | 2; 1 |
| A note on two ticked records, with what the page reads after it | 21 | 18 |
| Check 1: a plot's figure followed to its records; Back | 11; 19 | 8; 19 |
| Check 2: Explain opened and saved | 28 | 25 |
| Check 3: **Plan this** saved | 83 | 74 |

All but the first two rows were counted with a third pool beside the two, shared with the signed-in user by a second made-up user, for the member's view; the fresh visit sent 77 commands with it and without.

What [the walk](#steps) showed:

1. As at step 1: Back returns to the same year and order, and the records found add up to the figure they were reached from.
2. As at step 1, and the number beside the tab's name and the one in the filter are one count now: both went from 24 to 22 after **Explain**. A search term reads the records and nothing else, in one command.
3. **Plan this** is still not refused, which is step 5's: one of its twelve records was made a transfer in a second window, and the save made all twelve pay the new line.

The check of a name was run: a record of one pool was given to a plot of another, and the plot renamed in a second window. The row says the new name once the first window's page is opened again, and not before: a window hears no other until step 9 (Q38).

A member's view was looked at, as the editor of a pool shared by a second made-up user: a record given to a plot of a pool the editor has no access to says "Another pool", beside the part the editor sees where there is one, and the rule that leads there says "Another pool". The Rules tab's markup held neither the plot's name, nor its address, nor its pool's name.

### What step 4 left

- **What makes something still gives back its entity**: `RecordService.CreateAsync`, `RecordRuleService.CreateAsync` and `StatementImportService.CreateAsync`, until step 5's `ChangeResult`. A page takes one thing of them, the day of an import's last row.
- **The plan's side still hands entities to the tab's dialogs**: the pool, the plots and the planned lines of `ExplainDialog`, `LineDialog` and `RuleDialog`; and `RecordSearch.PlotsNamed` and `AccountsNamed` take entities. Step 7's.
- **The allotment rule** still hides the pool and leaves the plot's name: the other half of the fault, step 7's, with `Pool.Role` and a planned share's `Amount`.
- **A record open in one way (D67)** is step 5's: the queries still write out what "open" is, beside `RecordExplaining.IsOpen`.
- **The tab bar still reads every record's description** to count the rules that meet, in 2 commands, on every notice of records.
- **The number of the unexplained can be the pool's before, for a moment**, where the page goes to another pool as a count of the first arrives: the tab bar counts the new pool straight after, and the number follows. Low; a count that says its pool closes it.
- The base component that drops a cancelled query's error, and the tokens taken off what changes, are steps 5 and 9.

## Step 5, as built

Version 0.0.39.0, with no script, waiting on review. Every change behind the Records and the Rules tabs says how it ended, one change is one notice that names its pools, and what belongs together is one change that reads again what it decides on.

- **`ChangeResult` (D53)**, in Core, with its `ChangeOutcome`: stored, unchanged, refused with its sentence, changed meanwhile, gone, or read only. `Made` says what a create made, and `Of` how many rows a change over several changed and how many it left. `RecordService`, `ExplainingService`, `RecordRuleService` and `StatementImportService` answer with one, the last inside a `StatementAnswer`, which carries the preview too; `StatementRefusedException` is gone. What a dialog sends checks itself in Core, with tests and no database: `RecordInput.Refusal`, `RecordNotes`, `TypedText`, `RecordPattern.Refusal`, `ExplanationInput.Refusal`, `PlannedLineInput.Refusal` and `PlanInput.Refusal`. In these four services an `ArgumentException` is a mistake of the code again, and a change that would change nothing is not written and tells nobody.
- **`ChangeNotice` (D54)**, in Core: the kinds of one change, as a set, and the pools it touched, with `MayConcern(poolId)`. `ChangeNotifier.Changed` hands one to each of its fourteen listeners. The Records tab, the Rules tab and the tab bar ask `MayConcern` of the pool they show; the others pick their kinds as they did. The services that are step 9's still tell a kind alone, which concerns every pool. The number of the unexplained says its pool, so the page shows it only for the pool it is on, which closes what step 4 left there.
- **`ExplainingService` (D52)** has what says what a record is: by hand (`ExplainAsync`), from the offers (`ExplainByLinesAsync`) and **Plan this** (`PlanAsync`). `RecordService` keeps a record typed, changed, noted and deleted. `RecordRules`, an internal helper beside them, joins a rule and runs the rules, for the three services that need it.
- **Plan this is one change (D55).** `PlanAsync` takes a `PlanInput`: the line, the records as the dialog saw them, and the rule's words. In one transaction it makes the line, gives it every record or refuses, joins the rule and runs it, and tells once, with the kinds `Plan` and `Records`. Its write names what it expects of each record, the explanation it had: a record that was made a transfer or given to another line meanwhile ends it as "changed meanwhile" with nothing left behind, and a note written meanwhile refuses nothing. A rule asked for in the Explain dialog is joined and run in the explanation's own transaction, where the dialog made two calls.
- **An offer accepted late** leaves a record that is no longer open, and the answer says how many were left.
- **A record is open in one way (D67).** `OpenRecords`, in the services, is what a query asks (`Open()`) and what puts a record back (`StartsAs`); a test sets it beside Core's `RecordExplaining.IsOpen` and `StartsAs`. A line or a plot that is deleted puts its records back by the sign of their amount, so money in is the pool's income again. A typed record whose amount turns from out to in, or back, leaves the line it paid, and keeps its plots or its transfer. The rows there are wait for script `005`.
- **The parts a user does not see (D66, Q46).** A record with a part in a plot the user may not change is not given another explanation by them: the save is refused with a sentence, and among several records that one is left and counted. Its note is theirs. The stored parts are what is asked, so a part that came after the dialog opened counts too, and the Explain dialog says it before the save where the page knows. A planned line with such a part takes its name, its amount and its days from them, and another division of it is refused with the same sentence, by the exception its service throws until step 9.
- **A statement under its account's lock (D55).** `AllotmentDbContext.LockedBankAccount`, as Mortar's `LockedProject`. Storing a statement parses the file, locks the account's row and reads again what the preview said: the new rows, the typed records they take and what the account holds. The dialog sends its preview back; where the account is no longer as it said, nothing is stored and the new preview is the answer, which the dialog shows under a sentence. A typed record's edit and deletion and an import's deletion take the same lock. Two readings of one file that has two rows alike leave two.
- **The pages.** `CancellableComponent` is Mortar's, and drops the error of a query that was cancelled as its component went. `ChangeText` says a `ChangeResult` in a dialog, which stays open with what was typed. The changes of the Records and the Rules tabs take no token.
- **Tests**, 61 new, 685 in all. Where two changes meet, through `BeforeCommand` and `WaitUntilBlockedAsync`: **Plan this** against a record changed before its write; two readings of one file at once; a typed record's edit and deletion against a reading; a reading against an import being taken back. Beside them: a typed record changed between the preview and the import; an offer accepted late; a turned amount; the deletion of a line and of a plot, with the one definition of "open" set side by side; an editor's save of a record's plots and of a line's parts, each turned round from the test that named the fault; the notice of each change, with its kinds; and Core's own, for `ChangeResult`, `ChangeNotice`, what the dialogs send and `StatementPreview.IsSameAs`. `ReadOnlyUserTests` expects "read only" of a change that says how it ended, by the method's return type, and a throw of the creates that still return an entity. `TestChanges`, in the tests' `Database` folder, reads back what a change made.

### The commands of step 5

For a call, in `RecordsTabCommandsTests`:

| Call | Commands |
|---|---|
| A note on two records; the same note again | 2; 1 |
| Two records given to a plot; the same plot again | 3; 2 |
| A line made of two records, with its rule | 10 |
| A record typed; changed; deleted | 2; 4; 3 |

For a page, from the log of the session's own build on 2026-12-27, on the rows of step 1 made again:

| Action | At step 4 | Now |
|---|---|---|
| A fresh visit to the Records tab | 77 | 77 |
| A search term typed | 1 | 1, and 2 where a record found names a plot, as the test counts it |
| A note on two ticked records, with what the page reads after it | 18 | 18 |
| Check 1: a plot's figure followed to its records; Back | 8; 19 | 8; 19 |
| Check 2: Explain opened and saved | 25 | 25: 6 to open and 19 to save |
| Check 3: **Plan this** saved | 74 | 39 |
| Check 3: **Plan this** refused | not refused | 5, in a transaction that is rolled back |
| The offers accepted, 18 stored and one left | not counted | 19 |

What [the walk](#steps) showed. A second window was stood in for by a statement run on the session's own database while the dialog was open:

1. As before: Back returns to the same year and order, and the records found add up to the figure they were reached from.
2. The ticks stay after a note and go after **Explain**, and the two numbers of the unexplained go down together. With one of the two ticked records deleted behind the open dialog, the save stored the other, and the dialog stayed open to say that one record was left as before.
3. **Plan this** is refused: one of its twelve records was made a transfer behind the open dialog, the save answered "This was changed meanwhile, here or in another window, and nothing was stored", the dialog kept what was typed, and no line and no rule were left: 19 lines and 5 rules before and after. Opened again on the eleven that remained, it made the line, the eleven pay it, and the rule was joined.

Beyond the three: the offers accepted with one of the ticked records explained behind the dialog, which left that record and said so; a made-up statement of two rows with a typed record added behind its preview, which stored nothing and showed the new preview, with the typed record named, and then stored it, the typed record taking the bank's words and keeping its own as its note; a new record whose amount rounds to nothing, refused with its sentence and stored once corrected; and a rule given the words of another, refused with its sentence.

### What step 5 left

- **The other services say nothing yet**: pools, plots, planned lines, allotment rules, bank accounts and rates return nothing or their entity, refuse with an exception and tell a kind alone, until step 9. `RefusalText` stays for their three dialogs: `LineDialog`'s own save, `BankAccountDialog` and `RuleDialog`. So a change of the plan in any pool still makes the Records tab of every pool read again.
- **Their changes still take the component's token**, in the pool's and the plot's pages, the Plots, Lines and Allotments tabs, the rates, the overview, the account page, the user's menu and their dialogs: step 9, with the base component everywhere.
- **Another window hears nothing** until step 9 (Q38): what was changed there is met at the save, as in check 3, and the list follows once the page is opened again.
- **The rows there are** of money in that lost its line or its last plot, and of a typed record that kept a line its sign no longer fits, wait for script `005`, step 6. So does the version a planned line's save names.
- **An editor's line dialog does not say before the save** that the division is not theirs: it is handed the line as an entity, which does not say that a part is elsewhere. Step 7's read models; until then the save's sentence says it.
- **A rule that leads nowhere**, a line of another kind or several plots, is a mistake of the code in `RecordRuleService.CreateAsync` and throws: no dialog sends one.

## Step 6, as built

Version 0.0.40.0, with script `005`, waiting on review. The bank's account has one name from the table to the code, seven tables say that a row changed, `Access` says "the owner, or a member" once, and the planned line's save is the first that names the version it read.

- **Script `005-bank-accounts-and-versions.sql`**, one batch in one transaction, which refuses a database that is not at version 4. It puts right the records a fault left (D67); renames `Accounts` to `BankAccounts` with its key, its check, its defaults and its index, and `AccountId` to `BankAccountId` in `StatementImports` and in `Records`, with their keys and indexes; and gives `Pools`, `Plots`, `PlannedLines`, `AllotmentRules`, `BankAccounts`, `Records` and `RecordRules` a `Version`. Each rename answers "Caution: Changing any part of an object name could break scripts and stored procedures", fourteen times in all, which is no error. It puts right one kind of record more than the plan named: money out that is "income" becomes "not explained", as step 5's code takes it already. It is the same rule read the other way, and such a record would otherwise stay closed to every rule and offer.
- **Two checks beside it**, in `sql/checks`, which change nothing. `005-records-to-put-right.sql` lists, at version 4 only, each record the script would change: what it is said to be, the line it pays, what it becomes and why. `row-counts.sql` says the schema's version and how many rows each table holds, to run before the script and after it. The folder is apart so that `sql/` itself holds numbered scripts alone, which the tests' fixture runs by their numbers.
- **`BankAccount` everywhere (Q35)**: the entity, `Pool.BankAccounts`, `Record.BankAccountId`, `StatementImport.BankAccountId`, the context's set and its locked read, `BankAccountInput`, and the counts of `DeletionCounts` and `PoolHeld`. "Account" alone is the signed-in user's. The pages go on saying "account", and the methods of `BankAccountService` keep their names.
- **`Version`**, on the seven entities, mapped by `AllotmentDbContext.MapVersion` as a value the database writes with every change and the context reads back, and not as a concurrency token: a test saves a record that was changed since it was read, and the save is stored.
- **`Access` said once (Q34).** `PoolAccess` holds the two sentences, who sees a pool and who may change it, and every rule of `Access` is one line over them, as `plot => plot.Pool!.IsSeenBy(userId)` is. `IsSeenBy` and `IsChangedBy` are marks that are never called: `PoolAccess.Written` puts the sentence in their place before EF Core reads the rule, so the SQL is what it was. A pool's place among the user's pools is `Access.InTheUsersOrder`, which the pools' service and the projection both ask.
- **The planned line's save names its version (Q36).** `PlannedLineService.UpdateAsync` takes the version the dialog was opened with and answers with a `ChangeResult`. In this order: what was typed wrong is refused with its sentence; a save that asks for what is stored already is "unchanged", writes nothing and leaves the version; a line that moved since is "changed meanwhile"; a plot that is not the user's to change is "gone"; another division of a line with a part that is not the user's is refused (D66); and then one transaction writes the line's own row, always and naming the version, and its shares. So a change of the parts alone moves the version, and a save that came between leaves no row to write. A plot's deletion writes the row of each line that loses a part and keeps another (`LineVersion.MoveAsync`, in `UserData.DeleteLinksToPlotsAsync`), before the shares go.
- **The line's dialog** takes the version once, as it opens, and not again when the list behind it is read. A save that is late says "This was changed meanwhile, here or in another window, and nothing was stored", keeps what was typed, and asks the Lines tab to read again, so the line behind the dialog is the stored one. A new line is still made the old way, with its exception, until step 9.
- **Tests**, 15 new, 700 in all. `UpgradeTests`, after Mortar's (D62): a database at version 4 with made-up rows of every table, `version-4-data.sql`, is taken through the later scripts, and a snapshot of every table from before is held against one from after; an owner and a member find through the services what was there, each in an order of their own; the application changes what the scripts left; the tests named `Script005_...` say what became of the accounts and of the five faulty records, that the check lists exactly the records the script changes, and that the script, made to fail at its last statement, leaves nothing of itself; and every script run a second time refuses and changes nothing. `PlannedLineVersionTests`: the parts alone move the version and a late save stores nothing; a save of what is stored writes nothing; two saves that meet, through `BeforeCommand`; a save that meets the deletion of a plot it divides into; a deleted plot moves the version of a line that stays, and of no other. Three of the tests fail without the write in `UserData`, which was tried. `SchemaMappingTests` reads the seven versions back and proves that none refuses a save.

### What step 6 left

- **Script `005` is not run on the hosted database.** Step 6's build does not work without it, nor the build before with it: the two go together, [as above](#how-005-reaches-the-hosted-database).
- **One save names its version.** Every other is still "the last one wins" until sharing: a pool, a plot with its opening, an allotment rule, a bank account, a record's note and its explanation, a record rule. A line's other amount from a date on (`ChangeFromAsync`) and its deletion do not ask the version; the first writes the line's row, so a dialog that was opened before it is late.
- **The dialogs of the records do not ask their list to read again** where a save is "changed meanwhile", as the line's dialog now does: their sentence says to close and look again. Step 9 takes it, with the other windows (Q38).
- **A new line is made the old way**: `CreateAsync` returns the entity and throws what was typed wrong, which `RefusalText` shows, and `ChangeFromAsync` and `DeleteAsync` say nothing, until step 9.
- **An editor's line dialog still does not say before the save** that the division is not theirs: step 7's read models.
- **No test makes `001` to `004` fail half way**, as Mortar's first script is made to: D62 starts at `005`.

## Open questions

They continue the numbers of the look. The maintainer answered Q34 to Q42 as recommended on 2026-12-26. The review made me change what I would do for four of them, and Q43 to Q45 are new; the maintainer accepted those seven on 2026-12-27, so the third column is what is decided. The second review made Q40, Q43 and Q44 more exact and brought Q46.

| # | Question | What I would do | Where it stands |
|---|---|---|---|
| Q34 | Does the owner become a member, with `Pools.OwnerId` gone? | **No, changed.** The column is what makes the database refuse a pool with no owner and a user deleted with pools left behind: an index can say "one owner at most", not "one at least", and a member's row goes with its user. What I wanted from the change, `Access` halved and a pool's place in one home, is had by saying "the owner, or a member" once in `Access` and by the read models of D51. It also keeps Mortar's shape, so sharing, M1's step 9, starts from Mortar's `SharingService` and its tests | Changed, and accepted on 2026-12-27 |
| Q35 | Is the bank's account `BankAccount` everywhere: the table, the entity, `BankAccountId`? | Yes. "Account" alone stays the signed-in user's, as in Mortar. The pages go on saying "account" | Answered |
| Q36 | A `Version` on the rows a dialog saves whole, and a save that says "this was changed meanwhile"? | **The columns and the first check now, changed**: the planned line with its parts, in step 6. One save proves the column before the script is run on the hosted database: a change of the parts alone has to write the line's row, which a column added and left unused would not have shown. The other saves get their check with sharing | Changed, and accepted on 2026-12-27 |
| Q37 | Are the scripts made into one, as Mortar's were, once `005` has been run? | **Not in this round, changed.** Mortar's were made into one when its tables had settled; Allotment's have sharing and the rates of past days still to come, and a hosted database that would have to be told of the new first script | Changed, and accepted on 2026-12-27 |
| Q38 | Is a change heard in the user's other windows (`ChangeRelay`) in this round? | Yes, in step 9, after the planned line's save can say "changed meanwhile". It reaches the windows of one user in one process: another member, and a second server, are sharing's work | Answered; the order is the review's |
| Q39 | Which day is today: the server's local day, or UTC? | The server's local day, everywhere, and the zone is said outright: `App:TimeZone`, which the hosted app's configuration sets. A time zone of the user's own is an idea for when members live in two | Answered; the setting is the review's |
| Q40 | One order for a share in another currency? | **The other order, changed**: converted and then divided, as the records do, so the parts add up to what the bank says (D61). What the bank said does not move, nor a plot's part of a payment whose plots are all in one currency. What can move by the smallest unit: what the plan says of a commitment in another currency that is shared between plots, what a Needs rule puts by for one, and, of the past, a plot's part of a payment shared between plots of two currencies and a part that is shown converted. Step 8 says which of step 1's figures did | Changed, and accepted on 2026-12-27, with what the second review said of the past |
| Q41 | The other session works in the same folder. Which steps have the tree to themselves? | Steps 2, 6 and 7, which move or rewrite many files: what the other session has is committed first, and it waits until the step is reviewed and committed. The other steps share the tree if the two keep to their own files; the version and `notes/now.md` are both sessions', so each reads them again just before it leaves its work. The version stands at 0.0.34.2, so step 1 would be 0.0.35.0 | Answered; the steps are renumbered |
| Q42 | Do the decisions move to `notes/decisions.md`, as in Mortar, with the plans of finished work deleted? | Yes, in step 11: what is decided and cannot be read from the code, with the numbers the code cites (30 files name a D or a Q) kept or the citation replaced by its reason. `foundation.md` and the built parts of `m1.md` and `m2.md` go; their open steps and [what the look left](visual.md#still-open) stay, and every link is checked before a plan goes | Answered |
| Q43 | What does a page say of a place the user has no access to: the plot a rule leads to, the pool a commitment is of? | "Another pool", with no name and no link. Of a commitment of such a pool the user sees its name and the part of the user's own plots, as today, and not the whole; of a rule of such a pool what arrives, and not its formula | New, accepted on 2026-12-27; the formula is the second review's |
| Q44 | Are a member's months ahead worked out over the whole plan, so that a plot holds the same for a member as for its owner? | Yes, over what they depend on: everyone who looks at a plot gets the same contributions, and at the same rates the same balance. A planning rate of one's own moves one's own months alone, as D31 says, so two people with two rates see two balances. Today a rule whose pool the member does not see is left out, and the member's plot holds less | New, accepted on 2026-12-27; the rates are the second review's |
| Q45 | A check in a browser that runs with the tests, by a package such as bUnit or Playwright? | Not in this round: the walk written under [the steps](#steps), followed by hand at each step that touches the tab. D60 moves what a component works out to where the tests are, and a package for the rest is the maintainer's to ask for | New, accepted on 2026-12-27 |
| Q46 | May someone who cannot change every plot of a line or a record change how it is divided? | No. Another weight moves the part of the plot that is not theirs: 30 by 1 and 1 is 15 each, and by 2 and 1 the part nobody touched is 10. Such a user changes a line's name, amount and days and a record's note, and a change of the division is refused with a sentence. Today a line's save lets the other weights change and keeps the stored one | New, from the second review; accepted on 2026-12-27 |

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

### The second reading

[The second review](code-review-v2.md), of 2026-12-27, reads the plan as merged and would start step 1. I ran its cases against the code with its made-up figures: the plot that is given to from a pool that is not in the plan, at two rates and in one currency; the payment shared between a plot in euros and a plot in pounds; the weights of 1 and 1 against 2 and 1; and money in that pays a commitment. Each gave what it says. The pool that has nothing to do with the result ended the run only where its income needed a rate, a line in dollars of a pool in euros; a pool and its income both in dollars did not. I read the code behind its other claims: the rates of whoever asks, the other pools a projection names, the ticks that stay after a note, "Plan this" on what repeats, and the offer that asks for an open record.

| The second review | Here | |
|---|---|---|
| Start step 1, and keep the eleven steps | Taken | The maintainer said to start on 2026-12-27 |
| Mortar's infrastructure references the domain alone; keep Core free of the infrastructure and of the web project | Taken | D50 |
| A sum gives a destination with a type, and the web project makes the link | Taken | D59 |
| The same contributions for everyone, each at their own rates | Taken | D66, Q44 |
| Load what a result depends on, not every pool | Taken | D66 |
| No formula and no amount of a source the member does not see | Taken | D66, Q43 |
| The member's correction apart from "no figure moved" | Taken | Step 7 |
| One division for a plot's planned and real part, in its own currency | Taken | D61, Q40 and step 8. The maintainer accepted that a figure of the past can then move |
| A weight that is kept still moves a part that is not the editor's | Taken, by refusing the division | D66 and Q46, which the maintainer accepted |
| Commands counted for a call and for a page apart | Taken | D62, step 1 |
| The walk as three checks, and a renamed plot seen from another pool | Taken | Under [the steps](#steps), D54 |
| "Plan this" asks what the user saw, not whether a record is open | Taken | D55 |
| A statement's preview that is out of date is shown again before anything is stored | Taken | D55 |
| A sign that turned left rows the mending misses; list them first | Taken | D67, script `005`, the rollout |
| A plot that is deleted moves its line's version | Taken | [The tables](#the-tables-after-the-round) |
| A restore makes a new database, and the workflow does not switch to it | Taken | [The rollout](#how-005-reaches-the-hosted-database) |
| The second line of figures on an overview card | Not here | Listed in [what the look left](visual.md#still-open) |

## What it prepares, and what it leaves out

- **Sharing** (M1's step 9) gets Mortar's shape of an owner and members, what a member sees and replaces settled and tested, the versions with one save that uses them, a notice that names its pools, the other windows, and three people in the tests' fixture.
- **The export** (M2's step 8) gets services an endpoint can use.
- **The demo's household** (M1's step 10) writes through what a dialog sends, checked in one place.
- Left out: every feature; the keys and the buttons of D64; the narrow screen; the small things [the look left](visual.md#still-open); the scripts made into one; a check in a browser that runs by itself; a library shared with Mortar (D2), which the round brings nearer and does not start.

## Checked, and not

Three reviews of my own read the services, the code behind the components, and the sums with the tests, each beside Mortar; I read the scripts, the context and `Access`, and checked the reviews' main claims against the code. The counts (33 methods, 62 calls, 35 links, 27 queries) are the reviews' or a search's and are near, not exact. For the merge of 2026-12-27 a program outside the repository ran `Shares.Split`, `Projection.Run`, `Recorded.ByMonth` and `Period.Parse` on the first review's made-up figures, and those with `Recorded.OfPlot` and `RecordExplaining` on the second's. Nothing else was built or run: no service, no script, no page, and no fault that is marked "read" was reproduced.

Step 1, on 2026-12-27: the build has no warnings and 604 tests pass, 41 of them new, in the session's own run. The walk through the Records tab was followed once, on the session's own build with made-up rows in a database of its own, which is dropped again, and its commands were counted from the log; the check of a renamed plot was not run. Nothing was run against the hosted database.

Step 2, on 2026-12-27: the build has no warnings and the 604 tests pass, with step 1's figures and command counts as they were, in the session's own run. A build with the documentation switched on found two comments that pointed at a type out of reach, which are mended. On the session's own build, with made-up rows in a database of its own, which is dropped again, the Records and Rules tabs, Planned and real, both flows, the overview and a plot's page were opened: no error in the log, and a fresh visit to the Records tab sent the 83 commands of step 1. Nothing that stores was pressed and no dialog was opened.

Step 3, on 2026-12-27: the build has no warnings and the 620 tests pass, 16 of them new, with step 1's figures and command counts as they were, in the session's own run. On the session's own build, with made-up rows in a database of its own, which is dropped again, and with a zone set that was a day behind the machine's: a new record and a new income start on the zone's day; a pool made on the page starts in the zone's month and its row keeps the instant in UTC; the Records tab, Planned and real, both flows, the overview and a plot's page show the figures they showed, and a fresh visit to the Records tab sends 83 commands; a zone with no such name stops the app with a sentence that names the setting; the demo's visitor is refused a change, the page says so and nothing is stored. Not checked: the hosted app, whose zone is the maintainer's to set, and midnight itself in a browser, which the tests stand in for.

Step 4, on 2026-12-27: the build has no warnings and the 624 tests pass, 4 of them new, in the session's own run; three of step 1's figures moved, [as said](#the-figures-that-moved), and the command counts are [the tables'](#the-commands-counted-again). On the session's own build, with made-up rows in a database of its own, which is dropped again: the walk's three checks and the check of a name, with the commands counted; a member's Records and Rules tabs; the tab's dialogs opened, to explain, to note, to change a bank account and a record and to add one, with the offers, what repeats and **Plan this**; and a made-up statement of two rows read into an account, which then lists it as read before. The log holds one refusal, of a stale cookie the browser pane kept from an earlier database, and no error of the app's. Not checked: the dark mode and a narrow screen, where this step changed one span of text; the dialog of a rule; the hosted app. Nothing was run against the hosted database.

Step 5, on 2026-12-27: the build has no warnings and the 685 tests pass, 61 of them new, with step 1's figures as they were, in the session's own run; the commands are [the tables'](#the-commands-of-step-5). On the session's own build, with made-up rows in a database of its own, which is dropped again: the walk's three checks with the commands counted, the offers, a made-up statement, a new record and a rule's words, [as said](#the-commands-of-step-5), each with the change behind the dialog made by a statement on that database and not in a second browser window. The log holds one refusal, of a stale cookie the browser pane kept from an earlier database, and no error of the app's. Not checked in a browser: a member's view, so the Explain dialog's line that a part is not the user's and the line dialog's refusal of another division, which the tests stand in for; the check of a name, which nothing in this step changes; the dark mode and a narrow screen, where this step adds a sentence to four dialogs and under the note box; the hosted app. Nothing was run against the hosted database.

Step 6, on 2026-12-27: the build has no warnings and the 700 tests pass, 15 of them new, with step 1's figures and the command counts as they were, in the session's own run. Script `005` was run by the tests over the made-up rows of `version-4-data.sql`, and once by hand, with `sqlcmd`, on a database of the session's own with those rows, which is dropped again: the check listed the five faulty records, the row counts were the same before and after, the script ended with its fourteen cautions and no error, a second run was refused, and the check then refused too. On the session's own build, with made-up rows in a database of its own made from the five scripts, which is dropped again: the Records, Rules and Months tabs, Planned and real and the overview read as before; a record was typed and a bank account renamed; the pool's delete question and "Start again" count the accounts; a planned line was saved, by its amount and by its parts alone; and a save of a line that a command sent to that database had changed behind the open dialog was refused with the sentence, kept what was typed and showed the stored amount in the list behind. The log holds one refusal, of a stale cookie the browser pane kept from an earlier database, and no error of the app's. Not checked: the script on a copy of the hosted database, which is the maintainer's to run; a statement read in a browser, which the tests stand in for; a member's view; the dark mode and a narrow screen, where this step changes no markup; the hosted app. Nothing was run against the hosted database.