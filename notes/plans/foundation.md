# Foundation

The concept, the words, the domain model and the decisions taken so far. Written 2026-12-18 from the first design conversation with the maintainer, held in a session of [Mortar](https://github.com/VaclavElias/mortar), whose foundation Allotment starts from. Nothing is built: the repository holds its licence, its README and these notes. The roadmap that orders the work is [../now.md](../now.md).

## Concept

Allot your income to what it must cover, and see the months ahead.

A person's money is rarely one budget. There is the home, what is personal, self-employment, perhaps a second property in another country and another currency, perhaps lodgers, perhaps a partner or friends who share some of it. Allotment keeps each of these as a **pool** of its own and still answers the two questions that span them: where does this month's income go, and what is left in six, twelve or twenty-four months if it keeps going there?

The case it is designed around: a salary comes in. Part goes to the mortgage of a flat, part to that flat's bills and to its future refurbishment, part to the bills of a house abroad, in euros, and to what its upkeep will one day cost, part to the gym, yoga and food, and the rest remains. Allotment shows that split, month by month ahead, with the savings growing and a yearly bill evened out, in pounds, in euros or in any currency the user picks.

- The **plan** comes first: what is expected to come in and go out, and how the income is allotted.
- The **records** come second: what did come in and go out, typed in or read from a bank's statement file, set against the plan.

## Words

| Word | Means | Example |
|---|---|---|
| **Pool** | A set of finances kept apart, with its own currency, income, plots and members | Personal, the flat, the house, self-employment |
| **Plot** | A purpose inside a pool that money is allotted to | The mortgage, the flat's bills, refurbishment, food |
| **Planned line** | An amount expected on a schedule: an **income** into a pool or a **commitment** out of a plot | A salary on the 28th; the mortgage on the 1st; insurance once a year |
| **Allotment** | The rule that gives a plot its part of a pool's income each month | What its commitments need; a fixed amount; a percentage; what reaches a target by a date |
| **Share** | The part of a commitment or a record that belongs to one plot; the shares add up to the whole | An energy bill, two thirds the flat's and one third personal |
| **Remainder** | What is left of a pool's income after every allotment | "This is what remains" |
| **Projection** | The plan run forward, month by month | Twelve months of plots, balances and remainder |
| **Account** | Where the money really is, from M2 | A current account, a card |
| **Record** | What really came in or went out of an account, from M2 | A row of a bank statement |

"Pool" is the maintainer's own word and the working name in the code; what the interface calls it is Q1. An allotment is `AllotmentRule` in the code: a type named `Allotment` cannot be used by that name once the root namespace is `Allotment` (the compiler says CS0118, tried on the .NET 11 SDK during M0 step 1).

## How a month is worked out

1. The incomes that fall in the month come into their pools.
2. Each allotment moves its part of a pool's income to its plot, which can be a plot of another pool: a salary in the personal pool pays the mortgage in the flat's.
3. The commitments that fall in the month go out of their plots, each share out of its own plot.
4. What a plot has left is carried into the next month. So a saving plot grows towards its target, and a bills plot that takes a twelfth each month has the money when the yearly bill comes.
5. What no allotment took is the pool's remainder, carried too.

The projection is this, repeated for as many months as asked. From M2 the records say how a month really went.

## Domain model

A sketch; [the M1 plan](m1.md#the-model) settles the exact shape, and differs from it where it says so: a plot has no kind there.

```text
User ─< UserLogin                          (Provider, ProviderKey)
User ─< Pool ─< PoolMember >─ User         (Role; Currency on the pool)
Pool ─< PoolInvitation                     (TokenHash, Role, ExpiresAt)
Pool ─< Plot                               (Kind: Bills, Spending or Saving; Colour; Target and TargetDate?)
Pool ─< PlannedLine                        (Income or Commitment; Amount, Currency, Schedule, From, Until?)
PlannedLine ─< PlannedLineShare >─ Plot    (a commitment's shares; the plot can be of another pool)
Pool ─< AllotmentRule >─ Plot              (Rule: Needs, Fixed, Percentage or Target; the plot can be of another pool)
ExchangeRate                               (Date, Currency, Rate against the euro)

From M2:
Pool ─< Account ─< Record                  (Date, Description, Amount, Currency)
Record ─< RecordShare >─ Plot
Account ─< StatementImport                 (When, by whom, rows read, rows new)
```

## Decisions

| # | Decision | Why |
|---|---|---|
| D1 | The name is Allotment: income is allotted to plots, and an allotment is a garden plot | The maintainer's choice of 2026-12-18. A web search found no finance app of that name; "Allot", a browser budget tracker, is the nearest. The domain, the trademark and the package names are not checked |
| D2 | Allotment starts as a copy of Mortar's foundation, adapted, with no library shared by the two | What two apps really share shows only once the second has gone its own way. Looked at again when both are stable; the theming is the likeliest first candidate |
| D3 | The stack and the conventions are Mortar's: a Blazor Web App with interactive server rendering on .NET 11, Bootstrap 6 compiled from its Sass, EF Core on SQL Server through `IDbContextFactory`, hand-written SQL scripts and no migrations, cookie authentication with Google and Microsoft, xUnit v3 against LocalDB, NDepend, the version in `App:Version` | One way of working for both apps, and all of it is proven there |
| D4 | The plan comes first, the records second | The maintainer's answer: the projection is the reason for the app |
| D5 | Income is allotted to plots, commitments go out of plots, and a plot's balance and a pool's remainder are carried from month to month | It is how the maintainer put it: this goes to the mortgage, this to the bills, this to the savings, and this is what remains |
| D6 | Pools are kept apart, each with its own currency, income, plots and members, and one overview adds up the pools a user sees | Home, personal and self-employment are different sets of money, and some are shared and some are not |
| D7 | A commitment or a record lives once and belongs to plots by shares that add up to the whole; the plots can be of different pools | With lodgers one bill is partly the flat's and partly personal. A share never counts money twice, which the same amount in two pools would. It is Mortar's "an item lives once" for money |
| D8 | An allotment can feed a plot of another pool | A salary in the personal pool pays the mortgage in the flat's pool |
| D9 | Every amount keeps its own currency and is never converted where it is stored; a summary converts into the currency the user picks for it | The house is in euros and the flat in pounds. A stored conversion goes stale and loses what was really paid |
| D10 | Exchange rates are stored by day. A record converts at the rate of its date, the projection at the latest rate or at a planning rate the user sets, and a total says which it used. The source is behind an interface: by hand first, the European Central Bank's daily reference rates later | The past is a fact and the future an assumption, and the two should not look alike |
| D11 | Money is `decimal` in the code and `decimal(19,4)` in the database, never a floating-point number. Shares are rounded so that they add up to the whole exactly. A date of money is a `DateOnly`, with no time and no zone | A penny must neither appear nor vanish, and a payment on the 1st is on the 1st everywhere |
| D12 | Sharing is by pool, with Mortar's three roles (Owner, Editor, Viewer) and its invitation by a link, in the schema from the first script | Partners, friends or a community work on a pool together. Mortar added sharing late and had to rewrite every query for it |
| D13 | A member sees of a shared commitment or record only the shares in the pools they have access to | The owner's other pools stay private, as Mortar's projects do |
| D14 | No connection to a bank. A record is typed in or read from a statement file, Lloyds Bank's CSV first, each bank's format a reader of its own behind one interface | A feed needs an authorised Open Banking provider, costs money and has a consent that must be renewed. The interface leaves room for one |
| D15 | An import keeps neither the sort code nor the whole account number nor the uploaded file, and leaves out a row it has read before | The least data that does the job, and two statements that overlap must be safe to read |
| D16 | The projection is pure code: from the planned lines, the allotments and the rates it gives the months, with no database, and it is tested that way | It is the heart of the app and must be cheap to test in every corner, as Mortar's `Csv` and `CardColumns` are |
| D17 | A chart is inline SVG drawn by a component; no chart library to start with | Mortar's rule about libraries and scripts, and its icons and artwork are inline SVG already. Looked at again if the charts outgrow it |
| D18 | The read-only demo comes too, with a made-up household | In a finance app a look round without typing one's own figures matters more than in Mortar |
| D19 | The notes are public: no real figures, no real statement and no secret in them or in the tests, which use made-up statement files | An open-source project can show its plan, and nobody's money |
| D20 | Allotment gives no financial or tax advice, and its about page says so | It adds up what the user enters |
| D21 | Hosting is the maintainer's: a web app, a database, a key vault and sign-in registrations of Allotment's own, in the shape of Mortar's | Separate data and separate secrets |

## What comes from Mortar

Mortar is checked out beside this repository (`../mortar`). Read it as it is on the day of the copy and not as this page remembers it: it keeps changing.

| | What |
|---|---|
| **As it is** | `.editorconfig`, `.gitattributes`, `.gitignore`, `global.json`, `Directory.Build.props`; the commit rules and the formatting rules for edits; the solution in four projects and a test project, references running one way; `Styles` with its build, the colours and the `Colour` enum, light and dark, the density of rows, the park of the seasons; `Icon`, `PageHeader`, `ModalDialog`, `ConfirmDelete`, `NameBox`, `EmptyState`, `NotFoundState`, `Loading`, `MenuChoice`, `ChoiceChip`, `ColourPicker`, `CancellableComponent`, `ChangeNotifier`, `BreakpointWatcher`, the reconnect dialog and the error strip; `Csv`, which a statement reader builds on; `DatabaseFixture` |
| **Adapted** | The instructions, rewritten to describe Allotment and nothing that is not built; authentication and the principal, under Allotment's name and with registrations of its own; `CurrentUser` with its read-only guard and the test that every changing method has one; `Access`, by pool; sharing, its service, its members page and its invitation page; the shell, with pools and plots where Mortar has projects and labels; the user's menu and settings; the welcome, about, account, error and theme pages; the demo's mechanism with new content; the deletion of a user's data; the NDepend project with its suppressions; the deployment workflow |
| **Left behind** | Items, labels, views, the cards page with its drag and drop, Markdown, search, the export and import of items. `CardGrid` may come back for plots as cards |

### Seasonal park

The 0.0.23.0 update of 2026-12-25 brings Mortar's aligned theme controls and animated park to Allotment. The welcome page has migrating birds by day, an emperor dragonfly on summer days and a comet in every season. The signed-in footer repeats the comet above the text. Meteors appear in both at night. The [work queue](../now.md#2-done) records the checks and what awaits review.

The park components and their stylesheet match Mortar's. The apps have different icons and rules for tables and navigation. D2 still stands. If another change needs to land in both apps, consider sharing the park components and their CSS in a small Razor Class Library. Each app would keep its own layout, branding and settings.

### Sunlit A

The maintainer chose Sunlit A on 2026-12-25. Allotment has a white A with a curved crossbar on green and shares the golden sun with Mortar. The welcome page, signed-in header and browser tab use `wwwroot/favicon.svg`. Render `wwwroot/favicon.png` from the same artwork at 32 × 32 pixels when the mark changes. The [work queue](../now.md#2-done) records the checks and review status.

## Open questions

Each has a proposal; where the maintainer says nothing, the proposal stands when the M1 plan is written. [The M1 plan](m1.md#the-foundations-questions-settled) says how each was settled.

| # | Question | Proposal |
|---|---|---|
| Q1 | What does the interface call a pool: Pool, Budget or Book? | Pool: it is the maintainer's word, and a pool of money is what partners and friends share |
| Q2 | Is a share right for the lodgers' case (D7), a bill divided between the flat and personal, rather than the whole bill shown in both? And is a lodger's rent an income of the flat's pool? | Yes to both |
| Q3 | Do a plot's balance and the remainder carry over (D5), or does a spending plot such as food start every month afresh? | They carry over; "starts afresh" can be a setting of a spending plot later |
| Q4 | The projection's steps and length | By month; twelve months to start with, and six, twenty-four or thirty-six to pick. No weeks <br> Answer: Yes, including if we add mortgage, we should plan also for the lenght of the mortgage / loan so one can see how it gets paid |
| Q5 | Is it enough that the members of a pool see and change it together, or must Allotment also say who paid and who owes whom? | The first; settling up is an idea for later |
| Q6 | Self-employment in the first versions | A pool like any other, with a plot that sets tax aside. The tax year and the categories of a tax return come as a milestone of their own |
| Q7 | Which statement formats after Lloyds Bank's: the bank of the euro account, a card? | Lloyds first. Its export is expected to have the columns Transaction Date, Transaction Type, Sort Code, Account Number, Transaction Description, Debit Amount, Credit Amount and Balance; a real export, kept out of the repository, must confirm that before the reader is written <br> Answer: Lloyds Bank £ (UK), and Slovenska Sporitelna EUR (SK), for example my SK bank account is used my house is Slovakia |
| Q8 | Rates typed in by hand in M1, fetched daily later (D10)? | Both now |
| Q9 | The artwork: Mortar's park, or an allotment of its own (beds, a shed, a wheelbarrow)? | The park comes with the copy; artwork of its own is an idea for later |
| Q10 | An amount that changes, a pay rise or a mortgage rate that ends: one line with "from this date", or the old line ended and a new one begun? | The second in M1, the first later <br> Answer: Not sure, I can imagine a payrise change every year, but maybe that is just a transaction from the bank, so income is automatically exported, saying that, we should have bank transaction explanantion / assocation feature? Regarding mortgage not sure, but probably if there is mortgage which changes (remortgage) or ending fixed rate, we need somehow be aware of that, that is is one mortgage? |

## Steps

The milestones M0 to M3 in [../now.md](../now.md#1-roadmap). Each gets its own plan in this folder before it starts; M0 is the copy described above and needs none.