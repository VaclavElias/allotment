# Copilot for Allotment

These repository instructions guide GitHub Copilot, Claude and similar AI assistants working on Allotment. `CLAUDE.md` and `AGENTS.md` point here; this file is the single source.

> [!NOTE]
> Allotment is at the very start: the app builds, signs in and keeps pools with their plots, planned incomes and commitments, allotment rules and exchange rates, and shows the months ahead of a pool, of a plot and of all pools together. Breaking changes are acceptable when they move the project forward; call them out clearly.

## Project overview

Allotment is an open-source app for home, personal and self-employment finances: income is allotted to what it must cover, and a projection shows the months ahead. Sets of money that are kept apart (the home, what is personal, self-employment, a property) are pools, each with its own currency, plots and members; a plot is a purpose inside a pool that income is allotted to. The plan comes first, and the records of what really came in and went out come second. The words (pool, plot, planned line, allotment, share, remainder, projection, account, record) are defined in the [foundation plan](../notes/plans/foundation.md#words); use them as they are defined there.

Milestone M0 is under way: the solution, the first SQL script, authentication with the development sign-in, the shell with the theme, the about and account pages and the demo's mechanism are built. Of milestone M1 the sums are built, as pure code, the tables with their entities and the rules of access, the pools, the plots, the planned lines, the allotment rules and the rates with their services and pages, the projection with its service, on the pool's and the plot's pages, and the overview across pools in the summary currency; sharing and the demo's household are not built. Of milestone M2, the records, the readers of two banks' statement files, the tables with their entities, and the accounts at a bank with records typed in by hand or read from a bank's statement file, on the pool's Records tab, are built, and a record is explained, by hand, by a rule or from an offered line; the Flow tab draws what the records say came in and where it went, and nothing sets the plan against the records in one table yet. The stack (D3 of the foundation plan) is that of [Mortar](https://github.com/VaclavElias/mortar), the maintainer's sibling project: Allotment starts as a copy of Mortar's foundation, adapted, with no library shared by the two (D2).

- **Runtime:** .NET 11, nullable reference types and implicit usings enabled, set once in `Directory.Build.props`.
- **UI:** Blazor Web App with interactive server rendering, Bootstrap 6 (alpha); see [Bootstrap 6](#bootstrap-6).
- **Data:** EF Core on SQL Server only for now, with LocalDB in development and tests. The schema is hand-written SQL scripts under `sql/`, not EF Core migrations. See [Data access](#data-access).
- **Authentication:** cookie authentication with Google and Microsoft as the external providers; no ASP.NET Core Identity. See [Authentication](#authentication).
- **Tests:** xUnit v3 on Microsoft Testing Platform, against LocalDB. `global.json` selects the platform.
- **Hosting (planned):** the maintainer's (D21): a web app, a database, a key vault and sign-in registrations of Allotment's own.

What is marked "planned" in this file is decided and not built. The decisions (D1 to D21) and the first questions (Q1 to Q10) are in [notes/plans/foundation.md](../notes/plans/foundation.md), those of milestone M1 (D22 to D38, and Q11 to Q18, answered as proposed), in [notes/plans/m1.md](../notes/plans/m1.md), those of milestone M2, the records (D39 to D49, and Q19 to Q28, which wait on the maintainer), in [notes/plans/m2.md](../notes/plans/m2.md), and the order of the work is in [notes/now.md](../notes/now.md). Do not write code that assumes a planned part exists; check the tree first.

## Repository structure

What exists:

- `.github/`: this file and [git-commit-instructions.md](git-commit-instructions.md), the full commit message rules.
- `notes/`: working documents for the maintainer and AI sessions. [notes/now.md](../notes/now.md) is the page to open first; `notes/plans/` holds one document per piece of planned work, so far [m1.md](../notes/plans/m1.md), the plan of milestone M1, [m2.md](../notes/plans/m2.md), the plan of milestone M2, the records, of which steps 1 to 5 and the real flow of step 6 are built, and [foundation.md](../notes/plans/foundation.md): the concept, the words, a sketch of the model, the decisions, what comes from Mortar and the open questions.
- `.editorconfig`, `.gitattributes`, `global.json` and `Directory.Build.props`, at the root: the same as Mortar's. `global.json` selects Microsoft Testing Platform as the test runner, and `Directory.Build.props` sets the target framework, nullable and implicit usings once for every project.
- `README.md` and `LICENSE`, and `CLAUDE.md` and `AGENTS.md`, which point here.

- `Allotment.slnx`: the solution, in four projects and a test project.
- `src/Allotment.Web`: the Blazor Web App: the composition root (`Program.cs`), authentication (`Authentication/`), the configuration (`Configuration/`, with `DemoBuilder` and `RateFetcher`, and `Seasons/`), the stylesheet's sources (`Styles/`) and the components: `Components/Layout` with the shell and the sidebar, `Components/Pages` with the welcome, overview, pool (`PoolDetails`), plot (`PlotDetails`), rates, guide, account, about, theme, error and not-found pages, `Components/Seasons` with the park and `Components/Shared`.
- `src/Allotment.Services`: the business and data-access services: so far `UserService`, `UserSettingsService`, `AccountService`, `DemoService`, `PoolService`, `PlotService`, `PlannedLineService`, `AllotmentRuleService`, `RateService`, `ProjectionService`, `BankAccountService`, `RecordService`, `RecordRuleService`, `RecordedService`, `StatementImportService`, `ExchangeRateUpdater`, `Access`, `ChangeNotifier`, the signed-in user (`CurrentUser`, `AllotmentPrincipal`) and their registration, `AddAllotmentServices`.
- `src/Allotment.Infrastructure`: `AllotmentDbContext`, which maps the schema, and the clients for external systems: so far `Rates/`, with `IExchangeRateSource` and the European Central Bank's file behind it, and `Statements/`, with `IStatementReader`, a reader for each bank's statement file, so far `LloydsStatementReader` and `SlovenskaSporitelnaStatementReader`, `StatementCells` with what the readers share, `StatementText`, which turns a file's bytes into text, and `StatementReaders`, which finds a file's reader. `Csv` reads and writes comma-separated values.
- `src/Allotment.Domain`: the entities (`User`, `Pool` with `PoolMember` and `PoolInvitation`, `Plot`, `PlannedLine` with `PlannedLineShare`, `AllotmentRule`, `ExchangeRate`, `PlanningRate`, and of the records `Account`, `StatementImport`, `Record` with `RecordShare`, and `RecordRule`) and enums, and the sums that need no database: `Month`, `Period`, a month or a year as an address says it, `Money`, `Currencies`, `ExchangeRates`, `Schedule` and `Shares`, and in `Planning/` the projection, `Projection.Run`, with the `Plan` it takes and the months it gives, and in `Records/` a statement's row, `StatementRow`, with the key that says it was read before, `StatementRows` with `NewAmong` and `TypedAmong`, `RecordPattern`, `RecordExplaining`, which says what a record starts as and which rule takes it, `LineOffers`, which finds the planned line a record looks like the payment of, `RecordSearch`, the words, the amount and the limits to the amount of a search, and `Recorded`, which adds the records up month by month, each month a `RecordedSums`. It references nothing and stays free of EF Core.
- `sql/`: the schema as numbered, hand-written scripts; `001-initial.sql` has the users, their logins, their settings and the Data Protection keys, and `002-pools-and-plan.sql` the pools with their members and invitations, the plots, the planned lines with their shares, the allotment rules and the rates, `003-records.sql` the accounts, the imports of their statements, the records with their shares and the record rules, and `004-account-balance-day.sql` the day an account's balance is said for.
- `tests/Allotment.Tests`: xUnit v3 with AwesomeAssertions, under a `tests/Directory.Build.props` that imports the root one.

What is planned, each part with the step of milestone M0 that brings it (the steps are in [notes/now.md](../notes/now.md#1-roadmap)); until a part is in the tree, its name here is an intention:

- The records (planned, [the M2 plan](../notes/plans/m2.md#steps)): the plan set against the records, with the commitments offered for what repeats, the rates of past days and the user's data taken out as a file. The readers of step 1, the tables and entities of step 2, the accounts with records typed in by hand of step 3, the reading of a statement into an account of step 4 and the explaining of step 5, with its rules and its offered lines, exist, and of step 6 the real flow on the Flow tab: nothing sets the records against the plan in one view yet. Sharing (planned, step 9 of [the M1 plan](../notes/plans/m1.md#steps)) and the demo's household (planned, step 10) come after the records are read and explained, by the maintainer's order of 2026-12-23.
- `.github/workflows` (planned, step 4): the check of the compiled stylesheet. The deployment workflow is the maintainer's.
- `Allotment.ndproj` (planned, step 4): the NDepend project. Its results will go to `NDependOut/`, which `.gitignore` leaves out already.

References run one way: `Allotment.Web` to `Allotment.Services` to `Allotment.Infrastructure` to `Allotment.Domain`. Do not add a reference in the other direction.

The target framework, nullable and implicit usings are set once, in the root `Directory.Build.props`, so a project file that lacks them is not missing anything. MSBuild reads only the nearest `Directory.Build.props`: a nested one, as `tests/Directory.Build.props` is, must import the root one.

## Build, run and test

```powershell
dotnet build Allotment.slnx
dotnet test --project tests/Allotment.Tests
dotnet run --project src/Allotment.Web --launch-profile http
```

- The app needs its database before it can sign anybody in. Once, on LocalDB: `sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "CREATE DATABASE Allotment"`, then each script of `sql/` in order, as its first lines say. The connection string is `ConnectionStrings:Allotment` in `appsettings.Development.json`.
- An AI session that runs in a sandbox does not reach the maintainer's LocalDB: its own `sqlcmd`, tests and preview see a private instance or none. Run the tests and the app in the user's Terminal panel, and give the maintainer a database command to run rather than running it.
- The app answers at http://localhost:5210 (and https://localhost:7210 with the `https` profile). In Development the welcome page has "Sign in as the local developer", which needs no provider.
- The stylesheet is compiled in `src/Allotment.Web`: `npm ci` once, then `npm run css`, or `npm run css:check` to compare without writing. See [The stylesheet and the theme](#the-stylesheet-and-the-theme).
- Validate a change with a build that has no warnings and the tests, and say so when a change was not run in the browser. `dotnet test` needs `--project`, and filters are xUnit's (`--filter-class`, `--filter-method`). Check the test count, not only the exit code: a filter that matches nothing still passes.
- The database tests use `(localdb)\MSSQLLocalDB`, and the environment variable `ALLOTMENT_TEST_SQL_SERVER` runs them against another server, such as the instance's named pipe (`np:\\.\pipe\LOCALDB#...\tsql\query`) when a session cannot reach LocalDB by its name.

## Working norms

- **Leave finished work uncommitted.** The maintainer reviews file by file and commits what is approved. Never commit, stage, push or open a pull request.
- Read [notes/now.md](../notes/now.md) and the plan it links before substantive work, and update both afterwards (see [Notes and work queue](#notes-and-work-queue)). The user's current request takes precedence over the queue.
- Inspect the existing implementation before proposing changes; do not invent APIs or patterns that are not in the repository.
- **Mortar is the source of the foundation, and is read only.** It is checked out beside this repository (`../mortar`) and is at https://github.com/VaclavElias/mortar. While M0 lasts, a part that comes from it is copied from it as it is on the day of the copy and then adapted, not written anew; the table [What comes from Mortar](../notes/plans/foundation.md#what-comes-from-mortar) says which parts come as they are, which are adapted and which are left behind. Change nothing there.
- Keep changes focused. List nearby cleanup ideas as suggestions with a reason and an effort; apply them only after confirmation. Flag an obvious bug, a missing disposal or an async mistake with its severity.
- Reuse existing services, extensions and components. Search for one before adding a helper, a wrapper, a base class or a package.
- Do not introduce an unrelated framework or a large library (a component suite, a mediator, a repository layer, a chart library) unless asked.
- Use descriptive, real-word identifier names. Single-letter names are for short-lived loop indices only.
- **The repository and its notes are public.** No secret, no real figure of anybody's money, no real bank statement and no local path of another project goes into the code, the tests, the notes or a commit message (D19). Examples and tests use made-up figures and made-up statement files.
- **Raise the version with the work.** `App:Version` in the web project's `appsettings.json` has four numbers. The first is the maintainer's. Raise one of the other three once for each piece of work left for review, not for each edit: the last for a fix or a small change, the third for a new feature or a step of a plan, the second when a milestone is finished; the numbers to the right of the one raised go back to 0. A change to the notes or the instructions alone raises nothing. Say the new version in the handoff.
- Never put a secret in `appsettings*.json`. Local secrets go in user secrets; a client ID and a callback path are public and can stay in configuration.

## Coding style and conventions

`.editorconfig` sets only the spelling languages, the encoding, the line endings and the whitespace; everything else is the Visual Studio default. The style rules below are not enforced by tooling, so follow them by hand.

- A project has a `GlobalUsings.cs` for the namespaces nearly every file of it needs. Do not repeat those in a file; add a namespace there only when most files of the project use it.
- Use the latest C# features where they improve clarity: file-scoped namespaces, target-typed `new`, pattern matching, collection expressions, raw string literals, `required`/`init`, the `field` keyword, primary constructors where they reduce boilerplate.
- Use `var` when the type is obvious from the right-hand side or it improves readability.
- Keep nullable-reference warnings at zero. Avoid the null-forgiving operator (`!`) unless the invariant is obvious or documented.
- One public type per file. Avoid `#region`. Partial classes are for Blazor `.razor.cs` code-behind and generated code only.
- Private and internal fields are `_camelCase`, a `static readonly` one included; constants are `PascalCase`.
- XML documentation comments are optional, but every XML comment block has a `<summary>`.
- Comments describe the code as it is now. The story of a change goes in the commit message. When a reason is not obvious from the code, give it in one or two lines.
- Async-first: `async`/`await` with a `CancellationToken` on I/O; no sync-over-async. In Blazor code keep the UI context and use `InvokeAsync` when updating state from outside it.
- Prefer specific exception types and messages that say what is wrong and what to do. Do not catch `Exception` broadly, except at a known boundary.
- Validate arguments early (`ArgumentNullException.ThrowIfNull`).
- British spelling in documentation, comments and user-facing text ("colour", "normalise"); identifiers and framework names keep their own.
- No em dashes in documentation; use a colon, a comma or ` - `.

### Braces and short conditions

- Use braces for control-flow bodies by default, in Allman style, including single-statement loops and `if`/`else` branches.
- Braces may be left out only for a very short `if` that fits naturally on one line, typically a guard: `if (plot is null) return;`.
- An `if`/`else if`/`else` chain keeps braces throughout. Never remove existing braces to save a line.

### Blank lines and logical groups

- A blank line separates logical steps, not every statement. Keep together the statements that perform one small operation: related declarations, paired state assignments, a lookup and its immediate use.
- Separate distinct phases (validation, loading, transformation, persistence, UI notification) with one blank line.
- A one-line `if` that returns (`if (plot is null) return;`) has a blank line above and below it, also straight after the lookup it tests. The exceptions are the brace it stands next to, a comment of its own above it, and another such guard beside it.
- Keep related fields, `[Inject]` properties and `[Parameter]` properties contiguous; separate the groups, and separate methods, with one blank line.
- No blank line directly inside braces, inside a fluent chain, or between every service registration.

The names in this example are made up; the grouping is what it shows:

```csharp
_isLoading = true;
_errorMessage = null;

var plots = await plotService.GetPlotsAsync(poolId, token);
_plots = plots;
_selectedPlot = plots.FirstOrDefault();

_isLoading = false;
StateHasChanged();
```

## Blazor guidelines

These are Mortar's conventions.

- Blazor-first: no MVC or Razor Pages. Minimal API endpoints are for what a component cannot do, such as the sign-in and sign-out endpoints that set and clear the cookie.
- Pages declare their route with `@page` and live in `Components/Pages`; layouts live in `Components/Layout` and reusable components in `Components/Shared`.
- Keep pages and components thin: they orchestrate services and do not query the database.
- A simple component stays in one `.razor` file; a complex one uses `.razor` with a `.razor.cs` code-behind. A code-behind class takes its services through a primary constructor, not `[Inject]` properties.
- A component that calls a service inherits `CancellableComponent` and passes `DisposalToken` to every call. One with a code-behind names the base class there and has `@inherits CancellableComponent` in the `.razor` file, or the two halves disagree about the base class. Do not give a component a `CancellationTokenSource` of its own. One that listens to `ChangeNotifier.Changed` overrides `Dispose(bool)`, stops listening and calls the base; one that is `IAsyncDisposable` calls `Dispose()` from `DisposeAsync`, since Blazor calls only the latter. The base class is for cancellation only: do not add loading flags, titles or logging to it.
- **Bootstrap 6 classes first.** Style with Bootstrap's components and utilities; write a class of Allotment's own only where Bootstrap has none (a fixed size of the shell, a sticky offset), and say in a comment why. Prefer setting a component's `--bs-*` variable over overriding its rules. What remains goes in the component's `.razor.css`; `wwwroot/app.css` is for the few global rules and `Styles/custom.scss` for the colours.
- Keep JavaScript interop minimal; a collocated `.razor.js` module when it is needed. `ModalDialog.razor.js` opens the browser's modal dialog, for `ModalDialog`, and `BreakpointWatcher.razor.js` reports the window's breakpoint. Put a JS interop call in a `try` that catches `JSDisconnectedException`; the build warns otherwise (BL0016). `FocusAsync` is such a call, and the build does not warn about it.
- For communication across components prefer a scoped state service over a chain of cascading `EventCallback`s. `ChangeNotifier` is the example, one for the circuit: a service calls `Notify` with a `DataChange` after it stored a change, and whatever shows that data hears `Changed`, picks the kinds it shows and reloads, through `InvokeAsync`. Do not give a service an event of its own; add a kind to `DataChange` when none fits.
- Keys of sibling components must differ even between different components: two siblings keyed with the same number throw when the page renders, which the build does not catch. Give a key a prefix when a sibling is keyed by an id too.
- Use the shared components and do not write their markup out again: `PageHeader` as the first thing of every page, with its buttons or tabs as child content and no `h1` of a page's own; `Loading` where content is still being loaded, so a page is never blank while it loads; `EmptyState` where there is nothing to show, and `NotFoundState` for a page that is not found; `ConfirmDelete` to ask before a delete; `ModalDialog` around the content of a modal dialog, with a `ChoiceChip` for a choice inside one and a `MenuChoice` for a choice that is on or off in a menu; `NameBox` for a name typed in place; `TitleHeader` in the place of `PageHeader` on the page of something with a name and a colour, a pool or a plot, with `SettingsMenu` as its menu, which the sidebar's rows and the rows of the pool's Plots tab use too; `MonthAmountBox` for a month and an amount asked together; `ListRow` for a row of a list, with what leads it, its name, the small line under it, what stands at its end and its menu or its buttons; `LineRow`, which is made of it, for a planned line in a list, with `ScheduleText` for when it falls, and `RuleRow` for an allotment rule, with `RuleText` for what it gives and `MovedAmounts` for what it moved in a month; `RecordRow` for a record in a list, with `RecordText` for what it is and for its day, `StatementDialog` for the statements of an account, the one place that takes a file, `ExplainDialog` for what one record or several are, `OffersDialog` for the planned lines offered to records, and `RecordRuleText` for what a record rule looks for and where it leads; `PlotParts` for plots chosen with their parts, in the Explain dialog and in a commitment's, the pool's own first and each other pool's under its pool's name; `RefusalText.Of` for what a service said when it refused what was typed, which a dialog shows; `RateText.Of` for the rates a sum across currencies was worked out with, beside that sum; `Plural.Of` for a count in words; `ColourPicker` for a colour a user picks and `ColourIcon` to show it; `BalanceChart` for a line of amounts by month, and `MissingRateNote` where a currency with no rate leaves no months to show; `FlowDrawing` for bands of money between what comes in and where it goes, with `PeriodBar` for the month or the year they add up; `GuideSection` for a part of the guide; and `Icon`, which draws a shape of the `IconName` enum: add a shape there before reaching for an icon library.
- A delete is asked about first with `ConfirmDelete`, the question as its child content, `IsSmall` in a row, `ConfirmText` where the word is not "Delete". Do not write it out again.
- A modal dialog is `ModalDialog` around its content (`<ModalDialog Label="..." OnClosed="..." @ref="_dialog">`): a native `<dialog class="dialog">` opened with `showModal()` when it is rendered and closed with its `CloseAsync`; Bootstrap's styles follow the `open` attribute, so its script is not involved. Do not import the script or write a `<dialog>` in another component. A choice inside a dialog is a `ChoiceChip`, a chip with a tick, not a menu; a choice that is on or off in a menu is a `MenuChoice`.
- A row of a list is a `ListRow`, which writes `list-group-item item-row`, and a table of figures is a `table`: both follow the user's Rows setting (`Density`, which `App.razor` writes on `<html>`), through `wwwroot/app.css`. Do not write a row's markup out again: only a row that must be another element or another arrangement takes `item-row` itself, as the `label` of `OffersDialog` and the row of the Rates page, which stacks on a narrow screen, do. A row's second line, the small one under a name or an amount, is `ListRow`'s `Note`, and anywhere else in a row it takes the class `row-note`; in a table's cell it is a `div` after the cell's first thing. So marked or so placed, it comes a pixel closer with each step of the setting. A row that holds a box or a question in the place of its content, a rename, a rule's words, the asking before a delete, is `list-group-item py-3` and no `item-row`: it keeps its room whatever the setting.
- A name or an amount that leads to its thing from inside a list, a table or a drawing, a plot's name, a line's, a pool's, is a `quiet-link`, with `fg-reset` or the colour of the text it stands in: it is underlined only under the pointer. A link in a sentence stays as Bootstrap draws it.
- Use `BreakpointWatcher`, which reports the window's breakpoint (`ScreenBreakpoint`) after the first render and when the window crosses one, only where code must know the width; what classes can do, classes do.
- A read-only user, the demo's, is known to the shell: `MainLayout` cascades it, and a component takes it with `[CascadingParameter(Name = ReadOnlyUser.CascadeName)] private bool IsReadOnly { get; set; }`. A control that creates something is disabled for one, with `ReadOnlyUser.CannotAdd` as its title (`NameBox` has `IsDisabled` and `DisabledTitle`). A control that changes something stays as it is: the service refuses, and `DemoRefusal` shows the message, in the shell through `DemoBar`; a modal dialog covers everything outside it, so one that changes things holds a `<DemoRefusal />` too.
- An amount is shown with its currency through `Money`'s text ("1,234.50 GBP") and a month through `Month.Name` ("March 2027"); do not format either in a component. What a rule moves between two pools is a `MovedAmounts`, taken and given, each in its own pool's currency, made from the projection's allotments: a page shows the end in its own currency and, where the two differ, the other in brackets. A table that names its currency once takes `Money.AmountText` ("1,234.50"), and where a whole name has no room a month is `Month.ShortName` ("Mar 2027") or, beside its year, `Month.Abbreviation`.
- A menu on a row of a list opens upwards (`data-bs-placement="top-end"`): the last row of a page is close to the sticky footer, which covers a menu below it.
- A number that comes from the database has four decimals: round an amount with `Currencies.Round` before it goes into a box, or the box shows "100.0000".
- A page that shows one pool or one plot listens to `ChangeNotifier`, loads it again, and leaves when it is gone: for the overview from a pool, for the pool from a plot. The pool's page has its parts in tabs, Months, Flow, Plots, Lines, Allotments, Records and Rules, with the tab in the address (`pools/4?tab=lines`): a link that sends the user to add something leads to its tab. The address holds the currency the Months and Flow tabs are shown in too (`pools/4?in=GBP`), which the switch beside the pool's name sets where the summary currency is another than the pool's, and what the Flow tab draws, the plan or, with `view=real`, the records, of the month or the year it says (`of=2027-03`, `of=2027`): a drawing takes that as a `Period`, draws the nearest it has and asks the page for another, which the page puts in the address in the place of the one it had. The page keeps what the Flow tab drew last, so the tab's link on another tab leads back to it. A dialog that is asked for in the sidebar is shown by `MainLayout`, as `NewPoolDialog` is, since the sidebar is a drawer on a narrow screen and closes.
- A colour a user picks is a value of the `Colour` enum, stored by name and never as a hex value, so the enum's order can change.
- A chart is inline SVG drawn by a component, with no chart library to start with (D17). `BalanceChart` is the line of amounts: the drawing is stretched to the width it is given and its labels are text laid over it, the amount under the pointer is shown with CSS alone, and the caption says in words what the line shows. `FlowDrawing` draws where money goes: bands as wide as their amounts between what comes in, the pool and where it goes, with the names as text beside the stretched drawing, each a link to where the thing is kept. Whoever shows it makes the `FlowBand`s of both sides, which add up to the same, and says the sums in words as its caption, with `PeriodBar` above for the month or the year. On the pool's Flow tab `PoolFlow` makes the bands of a month or a year of the plan, and `PoolRealFlow` those of the records. A chart stands beside a table of its numbers. A number written into a drawing or a `style` is formatted with the invariant culture, or a server in another language writes a comma.
- The guide (`Pages/Guide.razor`, at `/guide`) shows by situation where a thing is added and what the sums then do, with made-up figures. It names the pages' own buttons and labels: when a label, a kind of rule or a sum it describes changes, change the guide in the same piece of work, and when something of its last part, "What is not here yet", is built, give it a part of its own. The about page says what the app does with a person's data in the same way.

## Bootstrap 6

Bootstrap 6 renames much of Bootstrap 5, and class names remembered from version 5 fail silently. Check a class against the documentation before using it, and against the compiled stylesheet once there is one: the index is https://getbootstrap.com/llms.txt, the pages are under https://getbootstrap.com/docs/6.0/, and the migration guide is https://getbootstrap.com/docs/6.0/guides/migration/.

| Bootstrap 5 | Bootstrap 6 |
|---|---|
| `btn btn-primary`, `btn-outline-primary` | `btn-solid theme-primary`, `btn-outline theme-primary`; also `btn-subtle`, `btn-text`, `btn-icon` |
| A colour per component (`alert-danger`, `badge bg-primary`) | The component with `theme-primary`, `theme-secondary`, `theme-danger` and so on |
| `d-md-none`, `col-md-6`, `p-lg-3` | A prefix: `md:d-none`, `md:col-6`, `lg:p-3` |
| `xxl` | `2xl`; the breakpoints are 1024px for `lg`, 1280px for `xl`, 1536px for `2xl` |
| `offcanvas` on a `div` | `drawer` on a `dialog`, with `data-bs-toggle="drawer"`; `lg:drawer` is inline from `lg` up |
| `modal` | `dialog` on a `dialog` element, with `dialog-header`, `dialog-body`, `dialog-footer` |
| `dropdown-menu`, `dropdown-item` | `menu`, `menu-item`, with `data-bs-toggle="menu"`; no wrapper and no `dropdown-toggle` |
| `form-check-input` | `check` on the input, inside `form-field` |
| `text-muted`, `text-body-secondary`, `bg-body-tertiary` | `fg-2`, `fg-3` and `bg-1`, `bg-2`, `bg-3` |
| `text-danger` | `fg-danger` |
| `fs-5` | `fs-xs` to `fs-6xl` |
| `--bs-body-bg`, `--bs-body-color` | `--bs-bg-body`, `--bs-fg-body`, with `--bs-bg-1` to `--bs-bg-3` and `--bs-fg-2`, `--bs-fg-3` |

- The spacing scale is not version 5's: `1` is 4px, `2` 6px, `3` 8px, `4` 12px, `5` 16px, `6` 20px, `7` 24px, `8` 28px, `9` 32px, and it continues past `9`. `p-3` is 8px, not 16px.
- `rounded-1` to `rounded-9` run from small to 1rem; `rounded-pill` and `rounded-circle` remain. Radius utilities have no responsive prefix.
- Bootstrap's script is loaded as an ES module, so there is no `window.bootstrap` global. Components start from their `data-bs-*` attributes; import the module in a `.razor.js` file when a component must be driven from code.
- A `vstack` or `hstack` has `align-self: stretch`, so one with a fixed or a largest width sits at the start of its parent whatever the parent's `align-items` says: give it `align-self-center`.
- An inline `lg:drawer` lays its `drawer-body` out as a row with no padding; wrap its content in a column.
- Do not put `data-bs-dismiss` on a link: Bootstrap cancels the click of a link that has it, and Blazor then does not navigate.
- A table of figures takes `font-tabular-nums`, so its columns stay in line. `table-responsive` scrolls sideways; give it `overflow-y-hidden` as well, since the table's last border reaches a hair below it and brings a second scrollbar. A cell that stays in place (`position-sticky`) leaves its border behind when the rest scrolls: draw its edge with a `box-shadow`.
- A narrow screen gets another arrangement from the responsive classes, not from a second copy of the markup: `order-first md:order-0` moves an element to the front below `md`, and an empty `w-100 order-first md:d-none` block breaks the line after it. A control with no room in its place on a narrow screen is `d-none md:d-inline-flex` there and `md:d-none` where it stands instead.

### The stylesheet and the theme

- Light and dark: a script, `wwwroot/theme.js`, sets `data-bs-theme` on `<html>` before the page paints, from the choice in local storage or else the system setting. Use the `--bs-*` variables in custom CSS, never a fixed colour, so both modes work, and check a new page in both.
- Colours: `Styles/custom.scss` is the one place with fixed colours. It gives Bootstrap's Sass the app's own colours, each with the ramp Bootstrap builds for its own, makes every colour a theme of its own name, and says which colour each of Bootstrap's roles follows. Use a role for the interface (`theme-primary`, `theme-danger`) and a colour's own theme for something the user coloured, so a role can be given another colour without repainting anybody's plots.
- The stylesheet is compiled from Bootstrap's Sass, the `bootstrap` package of npm, by `npm run css` in the web project. The compiled files are committed, so `dotnet build` and the deployment need no Node: compile after every change to `Styles` or to Bootstrap's version, leave the result with the change, and never edit the compiled files. `npm run css:check` writes nothing and fails when they are not what the sources give; a workflow will run it (planned, step 4).
- `custom.scss` takes Bootstrap part by part and leaves out the components the app has no use for. A component that is left out has no styles and nothing says so: add its `@use` line before using one.
- `SeasonArt` places the seasonal park on the sign-in layout and in the shell. `ParkTrails` draws the comet and night meteors in the sky and above the footer text. The daytime backdrop also has `ParkFlock` in every season and `ParkDragonfly` in summer. Keep motion in `wwwroot/seasons/park.css` under `prefers-reduced-motion: no-preference`. Honour `data-motion="off"` and `Season:DriftingLeaves=0` for a still park. `Season:Current=None` turns off all the artwork.
- Below `lg` the sidebar is a drawer, and a script closes it when a link in it is followed: Blazor changes the page without loading it again, so the drawer would stay open.

## Authentication

Adapted from Mortar's, under Allotment's name. The sign-in registrations and secrets are Allotment's own (D21) and do not exist yet, so `appsettings.json` has no client id and only the development sign-in works: never use Mortar's client ids or secrets. The rules it holds to:

- The cookie carries Allotment's own user: the name identifier is `Users.Id`, never the provider's id. A service takes the user id from the scoped `CurrentUser`.
- A user is found by provider and provider key only, never by email address. Do not link accounts by email: not every provider verifies it.
- Every page requires a signed-in user through `@attribute [Authorize]` in `Components/Pages/_Imports.razor`; a page for anonymous visitors adds `[AllowAnonymous]`.
- The demo (D18) is on when `Demo:Enabled` is true, which it is in Development only: `DemoBuilder` then builds its one user at the start, with the content of `DemoContent`, which is nothing yet, and `/auth/demo` signs a visitor in as that user, read only. Change `DemoContent.Version` with the content, and a running demo is replaced at the next start.
- A provider is added only when its client id and its client secret are both configured. The secret comes from Azure Key Vault, loaded when `KeyVault:Enabled` is true; with it false the app starts and only the development sign-in works, which exists in Development only and signs in a fixed local user.
- Signing out is a POST with an antiforgery token, and a return address is followed only when it is local.
- Data Protection keys are stored in the database, so the app needs its database to issue or read a cookie.

## Data access

These rules are Mortar's, with Allotment's names in the place of Mortar's.

- EF Core through `IDbContextFactory<AllotmentDbContext>`, one context per operation. A scoped `DbContext` lives as long as the circuit and goes stale. `AddAllotmentServices` registers the factory from `ConnectionStrings:Allotment`.
- `await using var context = await contextFactory.CreateDbContextAsync(token);` stands alone, with a blank line before and after it.
- No repository or unit-of-work layer over EF Core.
- SQL Server is the only supported database for now, on LocalDB in development. Keep SQL Server-only features behind an interface, so a second provider stays possible.
- A month is stored as the date of its first day (`MonthConverter`, by convention for every `Month`), a currency as `char(3)`, and an enum by its name. A `decimal` is `decimal(19,4)` by convention; a rate or a share's parts sets its own precision.
- A share and a rule do not go with their plot in the database, a record does not go with its import or its planned line, a record rule does not go with its line or its plot, and a pool does not go with its owner: SQL Server allows one cascading path to a table. Before plots are deleted, `UserData.DeleteLinksToPlotsAsync` deletes the rules and the record rules that lead to them and the shares that go out of them, of other pools' lines and records too, with a commitment left with no share, and leaves a record with no share unexplained. Before planned lines are deleted, `DeleteLinksToLinesAsync` leaves the records that paid them unexplained and deletes the record rules that lead to them. Before pools are deleted, `DeleteLinksToPoolsAsync` does both and deletes their accounts' records. Whatever deletes a plot, a planned line or a pool calls its one first, in a transaction.
- No EF Core migrations. A schema change is a new numbered script in `sql/` that the maintainer runs, with the matching change in the context; say in the handoff which script a change needs. Each script ends by recording its number in `SchemaVersions`. Never edit a script that has been committed. A test reads and writes every entity against a database built from the scripts (`SchemaMappingTests`), so extend it with each new table or column.
- Times are UTC in `datetime2(3)`; the context's convention converts every `DateTime`, so do not configure one per property.
- Money is `decimal` in the code and `decimal(19,4)` in the database, never a floating-point number; a date of money is a `DateOnly`, with no time and no zone; every amount keeps its own currency and is never converted where it is stored (D9 to D11). An amount with its currency is `Money`, a month is `Month`, and an amount is rounded with `Currencies.Round` and divided with `Shares.Split`, so that the parts add up to the whole.
- Tests run against LocalDB in a database of their own, built from the same scripts by `DatabaseFixture`, never against the development database. In the tests `Record` is the domain's, by an alias in their `GlobalUsings.cs`: xUnit has a `Record` of its own. Each test creates its own user, so tests sharing a database do not see each other's rows.
- A service that reads or changes a user's data takes the user id from the scoped `CurrentUser` and starts every query from `Access`, which says who sees and who changes what, by pool (D12, D13): `VisibleTo`, `EditableBy` and `OwnedBy` for pools, the first two for plots, planned lines, rules, accounts and records, `WithMembershipOf` and `SetRoles` to say on a loaded pool what the user may do, and `WithSharesFor` to load of a line or of a record only the shares the user sees. An account and a record are seen and changed through the account's pool, and a record's share in a plot of another pool does not show the record there. A line is changed by the editors of its own pool, and a rule by those of the pool it takes from. A pool's name, colour and deletion are its owner's (`OwnedBy`); its opening and its plots are its editors' too (`EditableBy`). A name is trimmed and checked with `RequiredText.Trim`. A share or a rule goes only into a plot the user may change, of whichever pool. A share's amount is not stored: `PlannedLineService` works it out from all the parts of the line before it leaves out the shares the user does not see, and `PlannedLineShare.Amount` carries it. Do not write `OwnerId == userId` in a query of a service. A change to a row that is missing or not the user's to change does nothing.
- A user can be read only, as the demo's is (D18). A query asks `CurrentUser.GetIdAsync()`. A method that changes something starts with `if (await currentUser.GetIdForWritingAsync() is not { } userId) return;`, which does nothing for a read-only user; a method that returns what it creates asks `GetIdForCreatingAsync()`, which throws for one. Every new public method of a service that is not a query (its name does not start with `Get`) needs a call in `ReadOnlyUserTests`, and a test fails until it has one.
- A user deletes their account on the account page (`Pages/Account.razor`), in its danger zone, asked about with `ConfirmDelete`: `AccountService.DeleteAccountAsync` deletes the user, and the page then loads `/` anew, where the cookie finds no user and the browser is signed out. `UserData` deletes users, for an account and for an old demo alike, and their pools before them: a new table that hangs on a user or a plot without a cascade is deleted there first, in the order the foreign keys ask for. `UserData.DeleteAsync` deletes the data and keeps the users, and "Delete all my data" on the account page calls it through `AccountService.DeleteDataAsync`.
- The reference rates are everybody's and are stored by `ExchangeRateUpdater`, which `RateFetcher` runs at the start and once a day where `Rates:Enabled` is true; no user's action writes them. A planning rate is one user's, through `RateService`, and a sum across currencies takes its rates from `RateService.GetRatesInUseAsync`, never from the table. A test stands in for the source with rates of its own and never asks the bank.
- What can be worked out without a database is pure code and is tested that way: `Projection.Run` takes a `Plan` (the pools, the plots, the planned lines, the rules and the rates) and gives the months (D16, D32). `ProjectionService` loads the plan of everything the user sees and gives a pool's months, a plot's, what a pool holds at the start of a month, and for the overview every pool's month with the months of all pools added up (`GetOverviewAsync`); a page asks it and does no sum of its own. A pool's months come with the other pools the user sees (`PoolProjection.OtherPools`), and `PoolMonth.GivenTo` says what the allotments gave to the plots of one of them, which the Months tab shows as a row of its own. A currency with no rate comes back named in the result (`MissingRate`), which a page shows with `MissingRateNote`. The sums stay in the domain project, and their tests in `tests/Allotment.Tests/Domain` need no database.
- A total across pools is in the summary currency (D37): `UserSettings.SummaryCurrency`, which the overview's picker sets, and until it is set the currency of the user's first pool; `ProjectionService.GetSummaryCurrencyAsync` says which. Nothing is stored converted. `PoolProjection.In` gives a pool's months in another currency to look at, each amount converted and rounded on its own, with one amount at both ends of an allotment (D38): a component that shows a projection takes `Projection.Currency` for its amounts, not `Pool.Currency`, and shows no second currency where `IsConverted`. What is typed, the plots, the lines and the allotments, is shown in the currency it was typed in.
- An account at a bank is `Account` in the domain and `BankAccountService` in the services: `AccountService` and the `Account` page are the signed-in user's own account. What an account holds is what was said for a day, `StatedBalance` at the end of `StatedOn`, and the records of the days after, and is not stored: `BankAccountService` gives it as `AccountStanding`. A record of that day or of one before is in it already, so typing in or reading the past moves nothing. An account keeps its currency once it has a record. A record typed by hand is `RecordService`'s: money in is the pool's income until something else is said and money out is not explained, and of a record read from a statement, one with a `RowKey`, only the note is changed. Both services say `DataChange.Records`, and no month is worked out again for it: the plan does not follow the records (D46). A list of records is `RecordService.GetPoolRecordsAsync` with a `RecordFilter`: a month or every month, of which the newest `MostShown` are given, the unexplained alone, money in or money out alone, and a search, whose words `RecordSearch` gives and which the database compares without case and accents by `AllotmentDbContext.SearchCollation`, the one name of SQL Server's a query holds. A sign before an amount, as in `> 500`, is a limit (`RecordSearch.Limits`, each an `AmountLimit`) and no word: it is about the size of an amount, whichever way the money went. A record is found by the name of a plot only where the user sees the plot's pool.
- What a record is, is said through `RecordService.ExplainAsync`, for one record or several, with an `ExplanationInput`: a planned line of the record's own pool, an income for money in and a commitment for money out, plots by parts, income, a transfer, or nothing, which takes it back. A record the explanation does not fit is left alone (`RecordExplaining.Fits`), and a share goes only into a plot the user may change. A record's share has no stored amount, as a line's has none: `RecordService` works it out with `Shares.Split`. A transfer is a mark on a record, counted as neither income nor spending, and its two ends are not tied.
- A record rule is `RecordRuleService`'s: a text, which is found whatever its case and its accents and is changed with `SetTextAsync`, a direction or none, and one line, one plot or a transfer. The text is one phrase or several with commas between them (`RecordPattern.Phrases`), a record with any of them is found, and a description's own commas count as spaces. `CreateAsync` puts words into the rule of the same direction that leads there already and takes them out of a rule that leads elsewhere. The rules run when one is made or given other words and over the new rows of an import, and take only an open record (`RecordExplaining.IsOpen`): money out nobody explained, or money in that is still the income it started as. What a user said by hand, no rule and no offer changes. Of the rules that find a record the one that found it by the longest phrase wins, then one about a single direction, then the first of the pool (`RecordExplaining.RuleFor`); two that are level there and lead to different places tie (`RecordExplaining.Ties`, through `GetTiesAsync`), which the pool's Rules tab says in a warning above the rules and by a number beside its name. The tab is `PoolRecordRules`: the rules by where they lead, each with how many records it finds that are explained as it says (`RecordExplaining.IsAs`, through `GetRecordCountsAsync`), which is worked out and not stored, since a record does not keep the rule that took it. The planned line a record looks like is `LineOffers`' to say, pure code, and is offered through `RecordService.GetLineOffersAsync` and never applied by itself (D49): `ExplainByLinesAsync` says what the user accepted.
- What the records say month by month is `Recorded.ByMonth`, pure code, each month a `RecordedSums`: a record by what it was said to be, an income by its line, money out by the plots of the commitment it paid or by its own shares, less what came back into a plot, with what nobody explained and the transfers apart. An amount of an account in another currency is converted on its own and only then divided. A transfer is nobody's income and nobody's spending: `Moved` is what the transfers left, taken together, and `Change` is all the records added up. `RecordedService.GetPoolAsync` loads the records of a pool's accounts for the months asked, adds up every share and names only the lines and plots the user sees, and converts at the rates in use today, since the rates of past days are not built (D47); a page asks it and does no sum of its own.
- A statement is read into an account by `StatementImportService`: `GetPreviewAsync` says what a file would add and stores nothing (D43), `CreateAsync` stores the rows the account does not have yet, the oldest first, and `DeleteAsync` takes an import back with the records it still has. A record typed by hand that has a new row's amount within `StatementRows.DaysApart` days takes the row and is not added twice. A statement that says the balance after its last row sets what the account holds, for that row's day. A file that is not read is a `StatementRefusedException`, whose message a dialog shows. The file is a `byte[]` for as long as the dialog is open, and is never stored.
- A statement file is read by its bank's reader, through `StatementReaders`, which `StatementImportService` alone asks, and never by a component: a new format is a new `IStatementReader`, pure code that gives the rows oldest first, money out below zero, with the file's currency where it names one, and is tested on made-up rows, and is registered in `AddAllotmentServices`; what readers share is in `StatementCells`. Nothing of the file but the rows is kept, of the account's own number only its last four digits and of anybody else's nothing (D48).
- Business and data-access logic lives in services, registered through one `IServiceCollection` extension method. Do not copy a query into a second service; move it to the service that owns the entity and depend on that.

## Notes and work queue

- [notes/now.md](../notes/now.md) is the single queue: what waits on the maintainer, the roadmap, and what is done. [notes/README.md](../notes/README.md) says what the other pages hold.
- After work that changes implementation, behaviour, architecture or a decision, update `notes/now.md` and the owning plan in the same change. Record what remains and the validation actually performed.
- A plan in `notes/plans/` is settled before building. When its work lands, move what stays true into the README or this file and reduce the plan to what is open.
- Keep proposed ideas, built code and the maintainer's acceptance distinct. Do not mark work done that was not verified.
- The notes are public: no secret, no real figure and no real bank statement goes in them (D19).

## Commit messages

Visual Studio's commit message generator reads this file and not `.github/git-commit-instructions.md`, so the rules are here in short. That file is the full version, with the type table, the scopes and examples, and it wins where the two differ.

```text
<type>[(scope)][!]: <description>                   several files changed
<type>[(scope)][!]: FileName.ext - <description>    one file changed

- body bullets, optional
```

- The type is one of `feat`, `fix`, `refactor`, `perf`, `docs`, `test`, `build`, `ci`, `style`, `chore`, `revert`. The scope is optional and lowercase, the changed area: `fix(auth): ...`. `!` before the colon marks a breaking change.
- One file changed: its name stands before the description, then ` - `. Several files changed: no file name in the subject.
- The description is imperative ("Add", not "Added"), starts with a capital letter and has no full stop; pull request titles take the same form. The whole subject line is 72 characters or fewer; aim for about 50.
- Spelling is British ("normalise", "colour"); identifiers and file names keep their own.
- The body follows one blank line and is bullet points starting with `- `, never paragraphs; leave it out for a small change. With several files, one bullet per file, `- FileName.ext: What changed`; above about ten files, group by area.
- No trailers nobody asked for (`Signed-off-by`, `Co-authored-by`). For the commit box, output the message alone, with no code fence and no introduction.

The file in this example is made up, to show the form:

```text
feat(projection): Projection.cs - Carry the remainder forward

- Add what no allotment took to the pool's remainder
- Start the next month from that remainder
```

## Formatting rules for edits

- **Keep the file's line endings.** Files are CRLF in the working copy (the index holds LF; `core.autocrlf` converts). Never convert a file to LF and never mix the two. A tool that writes LF (a heredoc, a script, a whole-file rewrite) must be followed by normalising the file back to CRLF; check with `git ls-files --eol <path>`, which should read `w/crlf`.
- **Files end on their last character, with no trailing newline.** An editor that shows an empty last line is showing a newline that should not be there. A tool that appends a final newline must be followed by trimming it.
- After an edit, check the touched region for a doubled blank line; the file should read as if the removed text had never been there.
- Trailing whitespace is trimmed (`.editorconfig`); do not introduce any.
- When moving or copying code, preserve its blank lines.
- Do not create line-ending-only or whitespace-only diffs.

## Maintenance

> [!IMPORTANT]
> Keep this document accurate. When a planned part is built, rewrite its section to describe what exists and drop "(planned)"; remove guidance that no longer applies. A rule that comes back with a part copied from Mortar is taken from Mortar's instructions as they are on that day.