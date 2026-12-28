# Decisions

What is decided and cannot be read from the code: the decisions by their numbers, which the code cites, what is agreed for work that is not built, why a few things are as they are, what was decided against, and the known gaps. How a built part works is said beside its code, which the [instruction file](../.github/copilot-instructions.md) points to, what a user does with it is in the app's guide, and the story of a piece of work is in its commits. The queue and the roadmap are [now.md](now.md).

## Words

| Word | Means |
|---|---|
| **Pool** | A set of finances kept apart, with its own currency, income, plots and members |
| **Plot** | A purpose inside a pool that money is allotted to |
| **Planned line** | An amount expected on a schedule: an **income** into a pool or a **commitment** out of plots |
| **Allotment** | The rule that gives a plot its part of a pool's income each month. `AllotmentRule` in the code: a type named `Allotment` cannot be used by that name where the root namespace is `Allotment` (CS0118) |
| **Share** | The part of a commitment or a record that belongs to one plot; the shares add up to the whole |
| **Remainder** | What is left of a pool's income after every allotment |
| **Projection** | The plan run forward, month by month |
| **Account** | Where the money really is: a current account, a card. `BankAccount` in the code, where "account" alone is the signed-in user's |
| **Record** | What really came in or went out of an account: a row of a statement, or typed in |
| **Open** | A record that nothing has explained: money out nobody explained, and money in that is still the income it started as (D67) |

## The decisions

Each was the maintainer's, or accepted by the maintainer. A number stays with its decision, since the code cites it; where a later one made an earlier one more exact, the earlier says so.

### The ground, D1 to D21

- **D1.** The name is Allotment: income is allotted to plots, and an allotment is a garden plot. The domain, the trademark and the package names were never checked.
- **D2.** Allotment started as a copy of Mortar's foundation and shares no library with it. What two apps share shows once the second has gone its own way: looked at again when both are stable, the theming and the park first.
- **D3.** The stack and the conventions are Mortar's, so both apps are worked on in one way.
- **D4.** The plan comes first and the records second: the projection is the reason for the app.
- **D5.** Income is allotted to plots, commitments go out of plots, and a plot's balance and a pool's remainder are carried from month to month.
- **D6.** Pools are kept apart, each with its own currency, income, plots and members, and one overview adds up the pools a user sees.
- **D7.** A commitment or a record lives once and belongs to plots by shares that add up to the whole; the plots can be of different pools. A share never counts money twice, which the same amount in two pools would.
- **D8.** An allotment can feed a plot of another pool: a salary in one pool pays the mortgage in another.
- **D9.** Every amount keeps its own currency and is never converted where it is stored; a summary converts into the currency the user picks. A stored conversion goes stale and loses what was really paid.
- **D10.** Rates are stored by day. The projection converts at the latest rate or at the user's planning rate, and a total says which (D31). A record is meant to convert at the rate of its own day (D47, not built): the past is a fact and the future an assumption.
- **D11.** Money is `decimal` in the code and `decimal(19,4)` in the database, never a floating-point number. Shares are rounded so that they add up exactly. A date of money is a `DateOnly`, with no time and no zone.
- **D12.** Sharing is by pool, with Mortar's three roles and its invitation by a link, in the schema from the first script: Mortar added it late and rewrote every query.
- **D13.** A member sees of a shared commitment or record only the shares in the pools they have access to. D34 and D66 say how.
- **D14.** No connection to a bank: a record is typed in or read from a statement file, each bank's format a reader behind one interface. A feed needs an authorised provider and a consent to renew.
- **D15.** An import keeps neither the sort code, nor the whole account number, nor the file, and leaves out a row it has read before (D42, D48).
- **D16.** The projection is pure code, with no database and no clock, and is tested that way (D32).
- **D17.** A chart is inline SVG drawn by a component, with no chart library. Looked at again if a chart needs stacking or zooming.
- **D18.** The read-only demo comes too, with a made-up household. Its mechanism is built and the household is not.
- **D19.** The repository is public: no secret, no real figure of anybody's money, no real statement and no local path of another project in the code, the tests, the notes or a commit message. Examples and tests use made-up figures and files.
- **D20.** Allotment gives no financial or tax advice, and its about page says so.
- **D21.** Hosting is the maintainer's: a web app, a database, a key vault and sign-in registrations of Allotment's own.

### The plan, D22 to D38

- **D22.** A month is a value of its own, `Month`, and the projection counts in whole months. A planned line falls in the month of its date.
- **D23.** An amount with its currency is `Money`. The currencies offered are the euro and those the European Central Bank publishes a rate for: one with no rate cannot be added up with the others.
- **D24.** A schedule is a first date and an interval in months: 0 for once, 1 for monthly, up to 120. The day is the first date's, or the month's last where the month is shorter. Weeks are not counted.
- **D25.** A planned line is an income into a pool or a commitment out of plots, in one table. "Change from a date" ends the line on the day before and begins a copy with the new amount, so the past stays as it was planned.
- **D26.** A commitment's shares are stored as parts, 2 and 1 for two thirds and one third, and the amounts are worked out from them (D61): parts survive a change of the amount.
- **D27.** A plot has no kind: a name, a colour, what it opens with and, when it saves, a target and its month. Nothing in the projection would treat kinds differently.
- **D28.** An allotment rule takes from one pool and gives to one plot, of that pool or another, in four kinds: Needs, Fixed, Percentage and Target. A rule has a first month and can have a last, which is also how a plot is topped up once. A plot has one Needs rule at most.
- **D29.** A pool's remainder can go below zero and is shown so. Rules are not cut back in an order of priority, which would hide the problem in whichever plot came last, so the percentages of a pool are not checked against 100.
- **D30.** A pool's plan starts in a month, with the remainder it opens with, and a plot with a balance in its own first month. The projection runs from there and shows the months from the current one; "Start again from this month" sets both to what the user says is really there.
- **D31.** Rates are stored by day against the euro, as the European Central Bank publishes them, the same for everybody, fetched at the start and once a day. A planning rate is a user's own, one per currency, and that user's projection uses it in place of the latest: a rate typed by one user must not move another's totals.
- **D32.** The projection is `Projection.Run`: it takes a `Plan` and gives the months, and a query loads the plan and filters the result. Its place is `Allotment.Core` since D50.
- **D33.** Access is by pool: an owner, editors and viewers. A rule or a share that crosses pools needs the right to change both, since it moves one pool's money into another, and an editor of both may make one. A planned line belongs to one pool, whose editors change it.
- **D34.** A member sees a pool whole, also what comes into it from a pool they do not see. Of that pool they see only "another pool", never its name, its income or its other plots (D66).
- **D35.** Deleting a plot deletes its rules and its shares, and a commitment left with no share goes with it; deleting a pool deletes all of it. Both are asked about first, with how many lines and rules go. A record that loses its line or its last plot is open again (D67).
- **D36.** A new user has no pool, and the overview asks for the first: neither the name nor the currency can be guessed.
- **D37.** The summary currency is a setting of the user's; until it is set it is the currency of the user's first pool.
- **D38.** A pool's page can show its Months and Flow tabs in the summary currency (`pools/4?in=GBP`). The amounts are converted to look at, each on its own, and nothing typed is shown converted. Converting the result keeps one plan, at the cost of a sum that can differ from its parts added up, which the page says.

### The records, D39 to D49

- **D39.** A bank account belongs to one pool and has a name, a currency, which starts as the pool's, and the last four digits of its number, which tell two accounts apart and say when a file is read into the wrong one. Whoever sees the pool sees the account.
- **D40.** A record is one row of an account: a date, the bank's description and type, an amount in the account's currency, above zero for money in and below it for money out, the balance after it where the statement has one, and a note of the user's. A record typed by hand is the same with no import.
- **D41.** A statement's format is a reader of its own behind `IStatementReader`, which says by the header row whether a file is its own. Of Lloyds Bank's three files the export of transactions as CSV is read: a row that came once from each of two formats would not be known again.
- **D42.** A row that was read before is left out: of the rows of a file that are alike in every column, only as many are added as the account does not have yet. A row's key is a hash of its columns and is not unique by design: two coffees on one day are two rows that look the same.
- **D43.** An import is shown before it is stored and can be taken back, which deletes its records: a file read into the wrong account must be easy to undo.
- **D44.** A record is explained in one of four ways: it pays or is a planned line, and takes the line's shares; it is given to plots by shares; it is the pool's income; or it is a transfer between the user's own accounts, which is nobody's income and nobody's spending.
- **D45.** A record rule says that a description which contains a text is explained in one way, optionally for one direction. It belongs to the pool, runs on the new rows of an import, and never changes a record that is explained.
- **D46.** The records do not change the projection. A page sets them beside it, and "Start again from this month" offers what the accounts really hold. A plan that rewrote its own past would hide where it was wrong.
- **D47.** A share of a record in another currency is converted at the reference rate of the record's day, or of the nearest day before it, with the past rates read once from the European Central Bank's file. Not built: until then a record is converted at the rate in use today.
- **D48.** A statement file is read in the server's memory and is gone when the import is stored or closed. Nothing but the columns of D40 is kept: no sort code, no account number beyond four digits and no file name, which often has the number in it.
- **D49.** What is read is analysed, and what the analysis finds is offered, never done without the user: the planned line a record most likely pays, and a description that repeats with no line as a commitment. A wrong guess applied silently is found late.

### The code, D50 to D67

- **D50.** `Allotment.Core` holds what needs neither the database nor the host, and `Allotment.Domain` the entities, the enums and `Month`, a column's type. The references run one way, Core references the domain alone, and Core and the services are each one namespace over folders by area.
- **D51.** A page is handed a read model and never an entity. The user's part, the role, what may be changed and which shares are seen, is said in one place, `Summaries`; a query projects the rest itself. The sums take records of their own, as `Projection` takes a `Plan`, so none is wrong for a forgotten `Include`.
- **D52.** A class that only reads is `...Queries` and one that changes is `...Service`.
- **D53.** Every change says how it ended, as a `ChangeResult`: stored, nothing to change, refused with a sentence, changed meanwhile, no longer there, or read only. What a dialog sends checks itself in Core. A change that would change nothing is not written and tells nobody. An `ArgumentException` means a mistake of the code.
- **D54.** One change is one notice, after it is stored, with its kinds and the pools it touched. What is a pool's alone asks `MayConcern(poolId)`. What shows the months ahead reads again on any change of the plan, the rates, the members or the summary currency, whatever the pool: a commitment in one pool changes what a Needs rule of a second puts into a plot of a third. A rename names no pool, since other pages show the name.
- **D55.** What belongs together is one method, one context and one transaction, which reads again what it decides on. "Plan this" names what it expects of each record and is refused as a whole otherwise. A delete carries its condition or reads its parent's row locked: a transaction alone holds no check. A statement is stored under its account's lock, only as its preview said. What can meet has a test that makes it meet.
- **D56.** The services are told who they work for once, at the edge (`CurrentUser.Set`), so an endpoint and a job can say it too.
- **D57.** One day: `Today` says the day and the current month, once for each operation, in the zone of `App:TimeZone`, or the server's own where that is empty. When a row was written stays UTC.
- **D58.** A load goes through `LatestRequest`. The component's token goes to what loads and to nothing that changes, so a change the user made is stored whatever page is shown by then. A component acts on the id it shows.
- **D59.** The address of a pool's page is `PoolAddress`'s, and every link asks it. A link from a figure to its records names the plot by its id; a search that is typed stays by name, and an address written before is still read. A period is kept within years that have a next month. A sum in Core says where a figure leads as a `Destination`, and the web project makes the link.
- **D60.** What a component works out that is no drawing is in Core, with tests; icons, links, themes and the paths of a drawing stay in the web project. The two compared tables share the period's bar, the cells and the months and keep their own rules. The dialogs save through `ChangeSend`.
- **D61.** A share is divided in one place, `Shares.Split`: the plots in the order of their ids, each part rounded and never more than what is left, and the last takes the rest, so no part has the other sign. A plot's part of a payment is one figure in the plot's own currency, the same for the plan and for the records: the whole is divided in its own currency, and the parts of the plots of another currency are added up, converted together and divided again there. In a sum of a pool's own currency those plots share what the pool's own plots leave of the payment converted, so a pool adds up to what its bank says; only a converted view converts each part on its own (D38), as the maintainer accepted on 2026-12-27. What a Needs rule puts by is stepped in the plot's currency, so the steps add up to the payment.
- **D62.** The tests have Mortar's fixture and one made-up household of three people, the owner of two pools, an editor of one and a viewer of one. Every script from `005` on is run by `UpgradeTests` over made-up rows of every table. What only a browser shows is looked at by hand, on a build of the session's own.
- **D63.** Mortar's tools are Allotment's too: the NDepend project with `GlobalSuppression.cs`, and the workflow that checks the stylesheet. The instructions keep Mortar's shape, with how a part works beside its code: every session reads all of them.
- **D64.** Not brought from Mortar: the keys, the refresh button and the copy button. They would be features, and nobody asked.
- **D65.** The figures are held still: the household's months ahead, flows and comparisons are written down (`tests/Allotment.Tests/Figures`). A change that means to move a figure copies the new file over the old one by hand and says which figures moved and why.
- **D66.** What a member sees and what a member replaces are decided on the server. A sum is worked out over what it depends on, whoever asks, and over no more, at the rates of whoever looks (D31): everyone gets the same contributions, and the same balance at the same rates. Of money from a pool the user has no access to, the page is handed "another pool" and what arrives: no name, no link, no id, no formula and no amount of the source, since a quarter beside what it came to says the income. A save is set against the parts as they are stored. How a line or a record that reaches a plot the user may not change is divided is not the user's to change; the line's name, amount and days and the record's note are.
- **D67.** A record is open in one way. `RecordExplaining` says what a record starts as, money in as the pool's income and money out as not explained, and whatever takes an explanation away, a line or a plot that is deleted, a link taken off, an amount that changes its sign, puts the record back there. The queries and the code ask one definition, and a test sets the two side by side.

## Answers that are cited

The questions of the plans, as they were answered: those the code or the instructions cite by their number, and two that say what no decision does, Q19 and Q28.

| # | Answer |
|---|---|
| Q19 | What each bank's file looks like was shown outside the repository; the readers and their tests on made-up files say it |
| Q21 | Money in is the pool's income until something else is said, so only money out must be explained. A refund is given to its plot by hand, and a transfer is marked as one |
| Q25 | A statement file of up to 5 MB or 20,000 rows is read, and a larger one is refused with a message |
| Q28 | An offer that is sure is still only offered: shown first, with one button that accepts every such offer together (D49) |
| Q34 | The owner stays in `Pools.OwnerId` and is no member's row: the column is what makes the database refuse a pool with no owner. "The owner, or a member" is said once, in `PoolAccess` |
| Q35 | The bank's account is `BankAccount` from the table to the code; the pages go on saying "account" |
| Q36 | Seven tables have a `Version`, a value the database makes and no concurrency token: explaining a hundred records must not be refused because one was noted meanwhile. One save names the version it read, the planned line's with its parts. The other saves get their check with sharing |
| Q38 | A change is heard in the user's other windows, through `ChangeRelay`: those of one user in one process. Another member and a second instance of the app are sharing's work |
| Q43 | Of a place the user has no access to, a page says "another pool", with no name and no link. Of a commitment of such a pool the user is handed its name and the part of their own plots, not the whole; of a rule of such a pool what arrives, not its formula |
| Q46 | Someone who cannot change every plot of a line or a record cannot change how it is divided: another weight moves the part that is not theirs. The line's name, amount and days and the record's note are theirs |

## Agreed and not built

The order of the work is in [now.md](now.md#1-roadmap).

- **Sharing a pool** (M1's step 9), next in line: members and invitations in Mortar's shape, with a Members tab for the owner and the invitation's page. What a member sees and replaces is settled and tested already (D34, D66). Still to come with it: the check of the version in every save but the planned line's, which are "the last one wins" today; "Start again", which changes several plots at once and needs more than the pool's version; a notice that reaches another member and a second instance of the app; and a notice that can say both ends of a rename.
- **The demo's household** (M1's step 10), after sharing and with records in it (D18), written through what a dialog sends. The about page and the README are brought up to date with it.
- **The rates of past days** (M2's step 7), needed once a record's share crosses currencies (D47).
- **The user's data taken out as a file** (M2's step 8): an endpoint, with the guide's part for the records.
- **The loan**, a milestone of its own (2026-12-21): a mortgage or another loan with its balance, its rate and its rate periods, so a fixed rate that ends or a remortgage stays one mortgage, and the projection runs to the end of its term, by year. Overpayments belong to it; until then one is a commitment of its own out of the mortgage's plot.
- **M3, self-employment**: the tax year, what is set aside for tax, and the categories a tax return asks for. Until then it is a pool like any other, with a plot that sets tax aside.
- **Left out of the round over the code**, each for when it is asked for: Mortar's keys and buttons (D64); the narrow screen, the app being used at a desk first; the scripts made into one, which waits until sharing and the past rates have changed the tables; a check in a browser that runs with the tests, by a package such as bUnit or Playwright; and a library shared with Mortar (D2).
- **Ideas, with no milestone:** a feed from a bank; what if, two plans side by side; more statement formats, and a mapping of columns for a bank with no reader; lines by the week; a spending plot that starts every month afresh; who paid and who owes whom among the members of a pool; a time zone of a user's own; artwork of Allotment's own; the park shared with Mortar as a small Razor class library.

### Hosting and the scripts

- Allotment is hosted since 2026-12-27. The maintainer's records are in one database, in Azure SQL, which the hosted app and the build on the maintainer's machine both use. A Microsoft sign-in registration is not there yet.
- The scripts are run on it by the maintainer, `001` to `005` so far. A committed script is never edited.
- That database has `READ_COMMITTED_SNAPSHOT` on, and the tests' database is made the same way: a read takes no lock, so only locked reads and writes meet. A new SQL Server has it off, so the README makes a database with it on.
- A script goes with the build that needs it: tried first by `UpgradeTests` and on a copy of the hosted database, then the app stopped, the time written down, `sql/checks/row-counts.sql` run before the script and after it, and the build deployed. Azure SQL restores to a point in time into a new database beside the old one, and the workflow changes no database. Once the app is in use again a fault is mended forwards.

## Why it is so

Choices that somebody may ask to change, none with a number.

- **Needs is even and does not catch up.** A plot that starts three months before a yearly bill is short when it comes, and the projection shows the gap, which an opening balance or a Fixed rule closes. Catching up needs to know what of a plot's balance is put by for which bill.
- **A pool's currency is chosen once**, since every balance and rule of the pool is in it, and a bank account keeps its currency once it has a record. A pool's name, colour and deletion are its owner's; its start and its plots are its editors' too.
- **What an account holds is said for a day**: the balance at the end of that day, and the records of the days after. So the past can be typed in or read and moves nothing. It came from real use: a balance was typed in, then the month's records, and each was taken off a second time.
- **A record typed by hand takes its row.** A new row and a typed record of the same amount, at most 4 days apart, are one payment: the record takes what the bank said and keeps its explanation.
- **A transfer is a mark on a record,** and its two ends are not tied. A credit card is an account like any other: its rows are what was spent, and the payment of its bill is a transfer at both ends.
- **A rule and an offer take only an open record:** what the user said by hand, neither changes. A tie between two rules is warned of and not refused, since it shows only on a record. A line is offered for the months before it starts too, since the first statement goes a year back.
- **A record counts where its account is,** in the month of its day, whatever pool its plots are in, and money that comes back lowers its plot. The plan that is compared is the one that stands today, and a plot is compared by its commitments and not by what it was allotted.
- **The minus is a hyphen,** not a true minus sign: a figure copied into a spreadsheet is a number only with the hyphen.
- **The mark** is the Sunlit A the maintainer chose on 2026-12-25, `wwwroot/favicon.svg`; `favicon.png` is rendered from the same artwork at 32 by 32 pixels when the mark changes.

## Decided against

So that it is not proposed again without a new reason.

- **The owner as a member's row, with `Pools.OwnerId` gone.** An index can say "one owner at most", not "one at least" (Q34).
- **One class that makes every read model.** Each query projects what its page needs (D51).
- **Rules cut back in an order of priority** (D29), and **a "Personal" pool made for a new user** (D36).
- **Records that rewrite the months past** (D46), and **a plan worked out again in another currency** (D38).
- **An explanation applied by the analysis without the user,** also where it is sure (D49).
- **A chart library or a component suite.** One line needs none, and a suite brings a theme of its own beside Bootstrap 6 (D17).
- **Rounding along the running total when an amount is divided,** which would move the divisions the guide describes, and **the odd unit given to the largest part or by turns**: it goes to the last plot by id (D61).
- **One chart with a switch for every difference** between the two flows or the two compared tables (D60), and **one component for the tables of figures**, whose cells differ too much: they share classes.
- **Accounts as pages of their own in the sidebar.** An account is a part of a pool.
- **UTC as the day everywhere:** a payment on the 1st is on the 1st where the user lives (D57).

## Known gaps

Small, not built, and none asked for. The brackets say where each was left: a step with no milestone before it is a step of the round over the code, whose commits are of December 2026.

The sums and the months:

- A record of the past is converted at the rate in use today, until the past rates are read (D47).
- In a view converted into another currency a sum can differ by the smallest unit from its parts added up or from the whole converted, and on a pool's own page what a payment took elsewhere can differ so from the other plot's own figure. D38 and D61 accept it. Low (step 8).
- A plot that was not read stands in with another currency than its own for one load: the line's in `LoadedPlan`, the bank account's in `RecordedQueries`. Low (step 8).
- The currencies of the plots a pool's records are divided between are a command of their own. Low (step 8).
- The months ask which pools they depend on one step at a time, 2 or 3 commands more on every load; a recursive query would ask once, as SQL text in the context. Low (step 7).
- The overview is one sum over all the user's pools: a rate that one of them lacks leaves no card with sums. Low (step 7).
- A page that stays open over midnight draws with the new day while what it loaded is the day before's, until it loads again (step 3).
- A line of the 31st that is changed from a date in a month of 30 days falls on the 30th from then on (M1).
- The table of rates grows by about thirty rows a working day, and nothing prunes it (M1).
- A plot's page is not shown in the summary currency, and the overview has no length to pick (M1).
- Nothing moves a pool, a plot, an allotment rule, a bank account or a record rule to another place in its list (M1, M2).

The records:

- The sum above a list of records is of the whole records: followed from a plot's figure it can say more than the figure, where a record is shared with another plot. Low (steps 7 and 10).
- **Show every plot** takes the plot from the list and leaves it in the address, so loading the page again brings it back. Low (step 10).
- The dialog of offered lines can be sent again after a record was left, and sends nothing until something is ticked. Low (step 10). It has **Tick all** and **Untick all** as two buttons, where the list of records has one tick (the look).
- `StatementDialog` keeps its two steps and does not save through `ChangeSend` (step 10).
- The tab bar reads every record's description to count the rules that meet, in 2 commands, on every notice of its pool's records. Low (step 4).
- On a database made without `READ_COMMITTED_SNAPSHOT`, a statement's reading and an edit or a deletion of a typed record it takes can meet so that SQL Server ends one of them: rare, and never on the hosted database. `RecordService` could lock the account before it reads the record (after step 7).
- Offers: none is turned down for good, which needs a table; none looks at who was paid, so a payment to a person that has a bill's amount is offered as that bill; none is for a line in another currency than the account's (M2).
- Rules: a rule has no amount and no day, so two direct debits under one description are told apart by the offers alone; two rules that lead to one place are not made one in a step; no button runs the rules when asked; the warning about a tie does not link to its two rules (M2).
- Statements: the preview shows the first five rows; a typed record that took a row is parted from it only by taking the import back; a file is read into one account at a time; nothing says which import a record came with; in a file with no balance, a statement that ends between two like payments of one day cannot be told from one that has both (M2).
- Records: a list of every month has no pages, only the newest 200 and the search; a record cannot be moved to another account; a transfer's two ends are not shown together, and money that arrives from the other pool's account is income until it is marked as a transfer (M2).
- Planned and real: a payment out of another pool's account for this pool's commitment is among that pool's records; a share in another pool's plot is not shown in that pool's currency in the real flow; the opening is not kept after "Start again"; the year of a plot's table is not in the address (M2).
- The map is its simple version, and could say the selected box's whole name and note under the drawing (M2).

Changes and windows:

- One save names its version, and every other is "the last one wins" until sharing (step 6).
- The other windows that are told are those of one user in one process (step 9).
- A change from elsewhere is not held back: a list reads again while the user types. What is typed stays; a row can move under the pointer. Mortar holds such a change behind a line the user presses. Low (step 9).
- A notice that names no pool, a rename, a colour or a deletion, reads every open page of the user again, once (step 9).
- The settings other than the summary currency tell nobody, so a second window keeps its colour, its rows and its season until it is loaded again. Low (step 9).
- A box is not focused in a window that is not in front, a browser's matter (step 9).
- A load that a notice starts is waited for by nobody (`_ = InvokeAsync(...)`, in about twenty components), so an error in it, other than that of a query cancelled, does not reach the strip at the foot of the page. One helper that hands it to `DispatchExceptionAsync` would mend them all. Medium (step 11).
- What a page names can run ahead of what it shows, for as long as one query takes: the heading of a compared table or of the real flow, the currency of the Flow tab and the line above the list of records say the new period, currency or search while the rows are the old ones. Low (step 11).
- An answer that says a row is gone or was changed meanwhile is not followed everywhere: `RuleDialog` and `LineChangeDialog` do not ask their page to read again, and a delete from a row drops the answer, so the row stays until the next notice. Low (step 11).
- `StartAgainDialog` can stay on its loading line where the pool is gone and the answer comes before the dialog's script is loaded: `ModalDialog` drops a close asked before it opened. Low (step 11).
- A commitment whose shares are all in plots the user may not change cannot be saved from `LineDialog`, though its name, amount and days are the user's (D66): it asks for a part, and so does `PlannedLineInput`. It cannot happen before sharing (step 11).
- **Plan this**, in a record's menu and in the list of what repeats, is not disabled for a read-only user, as every other way to add is. There is no such user before the demo's household (step 11).
- A `<DemoRefusal />` inside a dialog is never seen: an answer that says read only closes the dialog (step 11).

The code and the tests:

- The contract of the rates' source, `IExchangeRateSource` with `DailyRates`, is in the infrastructure, where D50 names the statement's alone for Core: left there until the maintainer says (step 2).
- A page has no test. A component's `LatestRequest`, what a pool's page reads for a tab, the address it writes and the paths of a drawing are read from the code and seen in a browser (steps 9 and 10).
- The tests read `pool.Id` off what a create answered, through an extension of their own in `TestChanges`. Low (step 9).
- The older tests add a member with code of their own, where `DatabaseFixture.AddMemberAsync` is there for it (step 1).
- No test makes the scripts `001` to `004` fail half way; `UpgradeTests` start at `005` (step 6).
- Sums and sentences that are still worked out in a component, with no test: the Months tab's totals and its first short month (`PoolMonths`), the total, the difference and the text of what the accounts hold (`StartAgainDialog`), the amounts by currency and the order of the lines in `ExplainDialog`, what a compared cell marks (`ComparedCell`), and a sentence here and there that a text class of Core would say. D60 puts them in Core (step 11).
- The same code in several components: the stepping through periods and the filter of notices in the two compared tables and the two flows, `ConvertedText` twice, "the pool's own plots first" in three dialogs, `Number(...)` in four drawings. Low (step 11).
- In the services: `PlotService` writes out the membership that `Access.WithMembershipOf` reads; the rule of the summary currency is twice in `ProjectionQueries`, and a line's `Schedule` is made in four places; `RecordRules.Has` and `Check` need no database and are in the services. Low (step 11).
- Members that only the tests call: `Schedule.Once`, `Monthly` and `Yearly`, `Csv.Write`, `ChangeNotice.Kinds` (step 11).
- Mortar's leftovers that nothing uses: `BreakpointWatcher` with `ScreenBreakpoint`, kept for the narrow screen; ten shapes of `IconName`; a few parameters no caller sets (`NameBox.IsDisabled`, `ChoiceChip.IsDisabled`, `NavSectionHeading.IsAdding`, some `Class`); the rules of `wwwroot/app.css` for what is dragged, for a title that opens its item and for a card's items; Bootstrap's tooltip, which is compiled (step 11).
- `FlowBand` has nine parameters in its constructor, and nine records of Core have eight to ten: NDepend counts a record's positions as no constructor of the code's. `StartAgainDialog` is the one large dialog with no code-behind. Low (step 11).
- Not looked into: a plot deleted in one window while another adds a share or a rule that gives to it may end as an error of the database's key, where every other meeting of two changes ends as a sentence (step 11).

The look:

- A plot that holds nothing has an empty first line in its cells of the months.
- In the box of a planning rate Escape did not close the box in a session's browser; **Cancel** does. Not looked into.
- The box of a planning rate starts with the column's eight decimals, "0.90000000", where the row beside it trims them, and a rate has six decimals on the rates page and five in `RateText` (step 11).
- `EmptyState`, `GuideSection`, and the account and theme pages differ from Mortar's by a few lines.
- At a window 720 pixels high the sign-in page gets a scrollbar; a linked figure of an overview card has no name for a screen reader and no clear mark of the keyboard's focus (the first review of the round's plan, by another model).
- On a wide screen an overview card with a second currency starts its lower figures and its small chart lower than its neighbours' (the second such review).
- Below `md` a month's cell can slide under the total of a compared table, where the total has a note under it (step 10).

Never checked by a session; the maintainer tests each piece in the browser:

- Firefox and Safari, a touch screen, a screen reader, and a window narrower than 1,150 pixels beyond single pages.
- A second real account as a member of a shared pool, and a viewer's pages as against an editor's; the tests carry the rules.
- Two instances of the app.
- The hosted app after a step, and a script on a copy of the hosted database: both are the maintainer's.