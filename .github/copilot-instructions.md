# Copilot for Allotment

These repository instructions guide GitHub Copilot, Claude and similar AI assistants working on Allotment. `CLAUDE.md` and `AGENTS.md` point here; this file is the single source.

> [!NOTE]
> Allotment is at the very start. Breaking changes are acceptable when they move the project forward; call them out clearly.

This file holds the conventions and says where to look. How a part works is said beside its code: in the summary of the type that owns it, or in the comment that opens a component. Read that before changing the part; [Maintenance](#maintenance) says what goes where.

## Project overview

Allotment is an open-source app for home, personal and self-employment finances: income is allotted to what it must cover, a projection shows the months ahead, and the records of what really came in and went out are set beside the plan. Its words (pool, plot, planned line, allotment, share, record, open) are defined in [notes/decisions.md](../notes/decisions.md#words): use them as defined there. It began as a copy of the foundation of [Mortar](https://github.com/VaclavElias/mortar), the maintainer's sibling project, and shares no library with it (D2).

- **Runtime:** .NET 11, nullable reference types and implicit usings enabled.
- **UI:** Blazor Web App with interactive server rendering, Bootstrap 6 (alpha); see [Bootstrap 6](#bootstrap-6).
- **Data:** EF Core on SQL Server only for now: LocalDB in development and tests, Azure SQL when hosted. The schema is hand-written SQL scripts under `sql/`, not EF Core migrations.
- **Authentication:** a cookie, with Google and Microsoft as the external providers; no ASP.NET Core Identity. See [Authentication](#authentication).
- **Hosting:** an Azure web app, deployed by a workflow the maintainer runs by hand.

"Planned" means decided and not built, as sharing a pool is; what is agreed for it is in [notes/decisions.md](../notes/decisions.md), with the decisions by the numbers the code cites (D61, Q35). Do not write code that assumes a planned part exists; check the tree first.

## Repository structure

- `src/Allotment.Web`: the Blazor Web App. `Program.cs` is the composition root; `Authentication` holds the cookie, the providers and the `/auth` endpoints, `Configuration` the Key Vault loading, `DemoBuilder` and `RateFetcher`. `Components/Layout` is the shell, `Components/Pages` the routable pages, `Components/Shared` the reusable components.
- `src/Allotment.Services`: whatever reads or writes the database or needs the host: the services and queries a page is given, `Access`, `Summaries`, `CurrentUser`, and the internal helpers that only a service uses. `AddAllotmentServices` registers them.
- `src/Allotment.Core`: what needs neither: the sums, the value types, the read models a page is handed, what a dialog sends, how a change ended, the rules of text, and `ChangeNotifier`. `Allotment.Services` and the tests see its internal members, so only a service calls `ChangeNotifier.Notify`.
- `src/Allotment.Infrastructure`: `AllotmentDbContext`, which maps the schema, and the clients for external systems: the source of the reference rates and a reader for each bank's statement file.
- `src/Allotment.Domain`: the entities, the enums and `Month`; references nothing and stays free of EF Core.
- `sql/`: the schema as numbered, hand-written scripts; a change is the next number, and each ends by recording its number in `SchemaVersions`. Only numbered scripts go in `sql/` itself, which the tests run; `sql/checks` holds what the maintainer runs beside a script and what changes nothing.
- `tests/Allotment.Tests`: xUnit v3 on Microsoft Testing Platform (`global.json` selects it), with AwesomeAssertions; see [Tests](#tests).
- `notes/`: working documents; see [Notes and work queue](#notes-and-work-queue).
- `.github/`: this file, [git-commit-instructions.md](git-commit-instructions.md) and `workflows`: `allotment-app.yml`, the deployment, which the maintainer runs by hand, and `styles.yml`, which checks the compiled stylesheet.
- `Allotment.slnx`: the solution. `Allotment.ndproj` is its NDepend project; see [NDepend](#ndepend).

References run one way: `Allotment.Web` to `Allotment.Services`, that to `Allotment.Infrastructure` and to `Allotment.Core`, and each of those two to `Allotment.Domain`; `Allotment.Infrastructure` references `Allotment.Core` too, for `IStatementReader`. Do not add one in the other direction: nothing in Core or the domain knows EF Core, SQL Server or the host.

The target framework, nullable and implicit usings are set once, in the root `Directory.Build.props`; a nested one, as `tests/Directory.Build.props` is, must import it.

### Where to look

Open these before changing an area; each type's summary says how its part works and why. A section below names the types of its own area.

| Area | Open first |
|---|---|
| The pool's page, its tabs and addresses | `Pages/PoolDetails`, `PoolAddress`, `PoolTabs`, `PoolTabsShown`, `PoolMonthsAhead`, `Links` |
| A plot's page, and the overview | `Pages/PlotDetails`, `PlotCompared`, `Pages/Overview`, `OverviewCard` |
| The plan: plots, lines, allotments | `PoolPlots`, `PoolLines`, `PoolRules`, `LineDialog`, `RuleDialog`, `PlannedLineService`, `AllotmentRuleService` |
| The months ahead | `Projection`, `Plan`, `LoadedPlan`, `ProjectionQueries`, `PoolMonths`, `PoolMonthsTotals`, `MonthsGuide`, `StartAgainDialog` |
| Currencies and rates | `Shares`, `ExchangeRates`, `RateService`, `ExchangeRateUpdater`, `Pages/Rates` |
| The Records tab | `PoolRecords`, `PoolBankAccounts`, `RecordList`, `RecordRow`, `RecordListView`, `RepeatPlanning`, `TypingPause`, `RecordQueries`, `RecordSearch` |
| Bank accounts and statements | `BankAccountService`, `RecordService`, `StatementDialog`, `StatementImportService`, `StatementRows`, `StatementReaders` |
| What a record is: explaining, rules, offers | `ExplainDialog`, `ExplainingService`, `RecordExplaining`, `RecordRuleService`, `RecordRules`, `PoolRecordRules`, `LineOffers`, `Repeats` |
| The plan beside the records | `Recorded`, `Compared`, `RecordedQueries`, `ComparisonQueries`, `PoolCompared` |
| The flow and the map | `Flow`, `PlannedFlow`, `RecordedFlow`, `FlowDrawing`, `PoolFlow`, `PoolRealFlow`, `PlanMap`, `PoolMap` |
| Settings, colours, density, seasons | `UserSettings`, `UserSettingsService`, `Colour`, `App.razor`, `wwwroot/app.css`, `Pages/Theme`, `SeasonArt` |
| Signing in, the demo, the account | `AuthenticationExtensions`, `AllotmentPrincipal`, `CurrentUser`, `UserService`, `DemoService`, `AccountService`, `UserData` |

### NDepend

`Allotment.ndproj` analyses a Debug build, and its results go to `NDependOut/`, which is ignored. An issue check is clean when it reports one issue alone, ND1407 on the assembly `Allotment.Domain`: do not add interfaces or references to the domain to satisfy it. An accepted issue is suppressed in `src/Allotment.Web/GlobalSuppression.cs`, for every project, with its reason; `Allotment.Web.csproj` defines `CODE_ANALYSIS` for it. What trips it most:

- A type has at most 20 methods and 15 fields, and a constructor at most seven parameters: something new goes in the smaller type it belongs to, or in a class of its own, as `RecordListView` is.
- In `Allotment.Web` a collection expression that is not empty, given to an `IEnumerable<T>`, an `IReadOnlyCollection<T>` or an `IReadOnlyList<T>`, makes the compiler add a type to the global namespace, reported as a cycle of namespaces (ND1401): use `.ToList()` or `new[] { ... }` there.
- A private nested class gets a written-out `internal` constructor and `internal` members (ND1807).
- `Allotment.Core` and `Allotment.Services` are each one namespace over their folders by area: a namespace for a folder would make a cycle.
- A method of twenty lines or more says its steps in comments inside it (ND1006).
- A field is assigned from at most three methods (ND1906): state that changes in many places goes into a small type of its own, as `RepeatPlanning` is.
- A field or a property that is a collection is named in the plural of what it holds (ND2017).
- ND2001 is off: it disagrees with the `_camelCase` of static fields.

## Build, run and test

```powershell
dotnet build Allotment.slnx
dotnet run --project src/Allotment.Web --launch-profile http     # http://localhost:5210
dotnet test --project tests/Allotment.Tests/Allotment.Tests.csproj
npm run css --prefix src/Allotment.Web                           # after a change to Styles; npm ci there first, once
```

- The app needs its database before it can sign anybody in: the [README](../README.md#run-it) makes one, with `READ_COMMITTED_SNAPSHOT` on, as the hosted one has it.
- The maintainer's own build and the hosted app share one database, which holds real records, and both are looked at only: a session changes nothing there, runs nothing against a database of the maintainer's but gives them the command, and keeps every figure and name it saw out of the code, the tests and the notes.
- An AI session that runs the app gives it a throwaway database of its own and switches the Key Vault off, `KeyVault__Enabled=false` beside `ConnectionStrings__Allotment`: the maintainer's user secrets switch the vault on, and its connection string wins over an environment variable. Make sure of the database before the first click, by a row the app wrote in it.
- Validate a change with a build that has no warnings and the tests, and say so when a change was not run in the browser. `dotnet test` needs `--project`, and filters are xUnit's (`--filter-class`, `--filter-method`). Check the test count, not only the exit code: a filter that matches nothing still passes.
- The database tests use `(localdb)\MSSQLLocalDB`; set `ALLOTMENT_TEST_SQL_SERVER` to run them against another server, such as the instance's named pipe (`np:\\.\pipe\LOCALDB#...\tsql\query`) when a session cannot reach LocalDB by its name.

## Working norms

- **Leave finished work uncommitted.** The maintainer reviews file by file and commits what is approved. Never commit, stage, push or open a pull request.
- Read [notes/now.md](../notes/now.md) and what it links for the work in hand before substantive work, and update the notes afterwards. The user's current request takes precedence over the queue.
- Inspect the existing implementation before proposing changes; do not invent APIs or patterns that are not in the repository.
- **Mortar is read only.** A part that comes from it is copied as it is that day and then adapted, not written anew, with the rule of Mortar's instructions that comes with it.
- Keep changes focused. List nearby cleanup ideas as suggestions with a reason and an effort; apply them only after confirmation. Flag an obvious bug, a missing disposal or an async mistake with its severity.
- Reuse existing services, extensions and components. Search for one before adding a helper, a wrapper, a base class or a package.
- Do not introduce an unrelated framework or a large library (a component suite, a mediator, a repository layer, a chart library) unless asked.
- Use descriptive, real-word identifier names. Single-letter names are for short-lived loop indices only.
- **The repository and its notes are public.** No secret, no real figure of anybody's money, no real bank statement and no local path of another project goes into the code, the tests, the notes or a commit message (D19); examples and tests use made-up ones.
- **Raise the version with the work.** `App:Version` in `src/Allotment.Web/appsettings.json` has four numbers; the first is the maintainer's. Raise one of the other three once for each piece of work left for review, not for each edit: the last for a fix or a small change, the third for a new feature or a step of a plan, the second when a milestone is finished; the numbers to its right go back to 0. A change to the notes or the instructions alone raises nothing. Say the new version in the handoff.
- Never put a secret in `appsettings*.json`. Local secrets go in user secrets; a client ID and a callback path are public and can stay in configuration.

## Coding style and conventions

`.editorconfig` sets only the spelling languages, the encoding, the line endings and the whitespace. The style rules below are not enforced by tooling, so follow them by hand.

- A project has a `GlobalUsings.cs` for the namespaces nearly every file of it needs. Do not repeat those in a file; add a namespace there only when most files of the project use it.
- Use the latest C# features where they improve clarity: file-scoped namespaces, target-typed `new`, pattern matching, collection expressions, raw string literals, `required`/`init`, the `field` keyword, primary constructors where they reduce boilerplate.
- Use `var` when the type is obvious from the right-hand side or it improves readability.
- Keep nullable-reference warnings at zero. Avoid the null-forgiving operator (`!`) unless the invariant is obvious or documented.
- One public type per file. Avoid `#region`. Partial classes are for Blazor `.razor.cs` code-behind and generated code only.
- Private and internal fields are `_camelCase`, a `static readonly` one included; constants are `PascalCase`.
- A type in `src` has an XML summary that says what it is for and how its part works, and every XML comment block has a `<summary>`. A component says it in its code-behind's summary or in a `@* ... *@` comment that opens the `.razor` file; a page that is only a header and a list needs none.
- Comments describe the code as it is now; the story of a change goes in the commit message. A reason that is not obvious gets one or two lines beside the code it explains, and a decision is cited by its number alone (D61).
- Async-first: `async`/`await` with a `CancellationToken` on I/O; no sync-over-async. In Blazor code keep the UI context, and update state from outside it through `InvokeFromOutside`.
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

A made-up example of the grouping:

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

- Blazor-first: no MVC or Razor Pages. Minimal API endpoints are for what a component cannot do, such as setting and clearing the cookie.
- Keep pages and components thin: they orchestrate services, do not query the database and do no sum. What a component works out that is no drawing (a chart's amounts, a table's rows, a sentence, what a tab shows) goes in `Allotment.Core`, with tests (D60).
- A simple component stays in one `.razor` file; a complex one has a `.razor.cs` code-behind, which takes its services through a primary constructor, not `[Inject]` properties.
- A component that calls a service inherits `CancellableComponent`, with `@inherits CancellableComponent` in the `.razor` file too, or the two halves disagree about the base class. It passes `DisposalToken` to every call that loads something (`Get...`) and to none that changes something. Code after a change that opens a page asks `DisposalToken.IsCancellationRequested` first, and a change acts on the id of what is shown (`_pool.Id`), not on the address's. Do not give a component a `CancellationTokenSource` of its own, do not catch the error of a cancelled query, and add nothing to the base class but cancellation and `InvokeFromOutside`. One that listens to an event overrides `Dispose(bool)`, stops listening and calls the base, and does what the event asks through `InvokeFromOutside`, never as `_ = InvokeAsync(...)`: nobody waits for that work, so its error would not be shown and the page would stay as it was.
- **Bootstrap 6 classes first.** Style with Bootstrap's components and utilities; write a class of Allotment's own only where Bootstrap has none, and say in a comment why. Prefer setting a component's `--bs-*` variable over overriding its rules. What remains goes in the component's `.razor.css`, with no `cursor` there; `wwwroot/app.css` is for the few global rules and `Styles/custom.scss` for the colours.
- Keep JavaScript interop minimal, in a collocated `.razor.js` module. Put a JS interop call, `FocusAsync` included, in a `try` that catches `JSDisconnectedException`; the build warns otherwise (BL0016), though not about `FocusAsync`.
- Keys of sibling components must differ even between different components: two siblings keyed with the same number throw when the page renders, which the build does not catch. Give a key a prefix (`compared-{id}`).
- A page that is reused from one address to the next says that something is missing only from what it loaded for the address it shows (`PoolDetails`).
- What Blazor shows by itself, `Layout/ReconnectModal.razor` and the strip `#blazor-error-ui` in `MainLayout`, it finds by ids and classes: keep those.
- A narrow screen gets another arrangement from the responsive classes, not from a second copy of the markup. `BreakpointWatcher`, which nothing uses yet, is for where code must know the window's width.

### Components to reuse

Do not write any of these out again; each one's comment says what it takes.

| For | Use |
|---|---|
| The top row of every page; no `h1` of a page's own | `PageHeader`; `TitleHeader` for a pool or a plot, with `SettingsMenu` |
| The tabs of a pool, and its plots above a plot | `PoolTabs`, `PlotTabs` |
| A section's heading, with its count and the button that adds | `SectionHeader` |
| The controls above what a tab shows; choices always in sight; the month or year shown | `ControlBar`, `ChoiceSwitch` with `SwitchChoice`, `PeriodBar` |
| Content still loading: never a blank page or a spinner of one's own | `Loading` |
| Nothing to show, and a page that is not found | `EmptyState`, `NotFoundState` |
| A question before a delete | `ConfirmDelete` |
| A modal dialog; no component writes a `<dialog>` itself or imports Bootstrap's script for one | `ModalDialog`, with a `<DemoRefusal />` in one that changes things |
| A choice in a dialog, and one that is on or off in a menu | `ChoiceChip`, `MenuChoice` |
| The save of a dialog | `ChangeSend` |
| A name typed in place | `NameBox` |
| A month with an amount; plots with their parts | `MonthAmountBox`, `PlotParts` |
| A row of a list | `ListRow`; `LineRow`, `RuleRow`, `RecordRow` |
| An amount at a row's end, on a card, in the head of a list | `Amount` |
| Examples under a search box | `SearchExamples` |
| The records beside the plan, as a table | `ComparedTable` |
| What a table's rows say, under it, with examples of its own sums | `TableGuide` with `GuideToggle` and `GuidePick`; the points are made in `Allotment.Core` (`MonthsGuide`, `ComparedGuide`) from the sums the table shows, never worked out again |
| A line of amounts by month; bands of money | `BalanceChart`, `Sparkline`; `FlowDrawing` |
| A currency with no rate | `MissingRateNote` |
| A sentence: a count, a schedule, a rule, a record, the rates of a sum, how a change ended | `Plural`, `ScheduleText`, `RuleText`, `RecordText`, `RecordRuleText`, `RateText`, `ChangeText`, in Core: a new one goes there, with a test |
| An icon | `Icon` with an `IconName`; add a shape there before reaching for an icon library |
| A colour to pick, and to show | `ColourPicker`, `ColourIcon` |

### A change, and the pages that show it

- For communication across components prefer a scoped state service over a chain of cascading `EventCallback`s. `ChangeNotifier` is the example, one for the circuit: a service calls `Notify` once after it stored a change, with a `ChangeNotice` of all its kinds and the pools it touched (D54), and a component hears `Changed`, picks the kinds it shows (`Is`, `IsAny`) and reads again through `InvokeFromOutside`. Do not give a service an event of its own; add a kind to `DataChange` when none fits.
- What is one pool's alone, its records, its counts and its record rules, also asks `MayConcern(poolId)`. The months ahead are read again on any change of the plan, whatever the pool, and on no change of the records, which the plan does not follow (D46).
- What the user changes in another window is heard the same way (Q38), through `ChangeRelay` and `OtherWindows`. Do not raise the notifier of another circuit any other way.
- A load that can be asked for again before it answered goes through a `LatestRequest`, one for each thing that is refreshed on its own: load into locals, ask `IsLatest`, then set the fields together. A component replaces the records it is handed and never changes them.
- A page that shows one pool or one plot loads it again on a notice, and leaves when it is gone.
- A dialog shows the answer of a change with `ChangeText` and stays open with what was typed; where the answer is behind (`ChangeText.IsBehind`) it raises `OnChangedMeanwhile`, and its list reads again. A delete from a row does the same: a row that was gone already brings no notice. A dialog asked for in the sidebar is shown by `MainLayout`, since the drawer closes.
- A table's header stays under the top bar: a table that nothing scrolls sideways has `table-head-sticky`, and a table of months, in its `table-responsive` frame, has `table-frame` on the frame, which `wwwroot/tables.js` moves the header in. Do not give a table a height and a scrollbar of its own.
- An add box, a `NameBox` with `IsAddBox`, is emptied in the browser, by `wwwroot/boxes.js`, as its form is sent: the code that adds does not empty it and does not key it by what it adds to, or an answer would take with it what was typed meanwhile.

### Rows, amounts, links and drawings

- A row of a list is a `ListRow` and a table of figures a `table`: both follow the user's Rows setting (`Density`) through `wwwroot/app.css`. Do not write a row's markup out again or give a density a rule in a component's stylesheet.
- What is done to a row is in its one menu, which opens upwards (`data-bs-placement="top-end"`): the sticky footer covers one below the last row. Buttons of a row's own go through `ListRow.Actions`, only where a menu is not what it needs.
- A row's second line is `ListRow`'s `Note`, or takes `row-note`. A row that holds a box or a question in the place of its content is `list-group-item py-3` and no `item-row`.
- A name or an amount that leads to its thing from inside a list, a table or a drawing is a `quiet-link`, with `fg-reset` or the colour of its text.
- An amount is shown through `Money`'s text ("1,234.50 GBP"), or `Money.AmountText` where a table names its currency once, and a month through `Month.Name`, `ShortName` or `Abbreviation`: do not format either in a component. An amount goes into a box rounded with `Currencies.Round`, or the box shows "100.0000".
- A component that shows a projection takes `Projection.Currency` for its amounts, not `Pool.Currency`, and shows no second currency where `IsConverted`.
- Every link to a pool's page asks `PoolAddress` (D59), as `PoolAddress.Of(pool.Id, PoolTab.Lines)`, and one to a plot's page `Links.OfPlot`: do not write `pools/...` or `plots/...` out in a component. A link from a figure names its plot by the id (`PoolAddress.OfRecords`), so the records are those the figure counted.
- `PoolTabs` alone counts the pool's unexplained records and tells the page: nothing counts them a second time.
- A chart is inline SVG drawn by a component, with no chart library (D17), beside a table of its numbers and with a caption that says in words what it shows. A number written into a drawing or a `style` is formatted with the invariant culture, or a server in another language writes a comma.

### Colours, the read-only user and the guide

- A colour a user picks is a value of the `Colour` enum, stored by name and never as a hex value. A new colour is a value of the enum with its `DisplayName`, and a line in each of `$colours` and `$colour-themes` in `Styles/custom.scss`; `npm run css` fails until the two agree.
- The user's settings are `User.Settings`, one JSON column: a new one is a property of `UserSettings`, with no script. What a setting does to every page goes on `<html>` as a `data-` attribute, written by `App.razor` once per page load, so the menu that changes it loads the page again.
- A read-only user, the demo's, is cascaded by `MainLayout` under `ReadOnlyUser.CascadeName`. A control that creates something is disabled for one, with `ReadOnlyUser.CannotAdd` as its title; one that changes something stays as it is: the service refuses and `DemoRefusal` says so.
- `Pages/Guide.razor` names the pages' own buttons and labels: when a label, a kind of rule or a sum it describes changes, change the guide in the same piece of work, and move what is built out of its last part, "What is not here yet". `Pages/About.razor` tells anybody what Allotment keeps, who sees it and how it is deleted: change it with the sign-in, the cookie, what is stored, sharing or deletion.

## Bootstrap 6

Bootstrap 6 renames much of Bootstrap 5, and class names remembered from version 5 fail silently. Check a class against `wwwroot/css/allotment.css`, the stylesheet as it is compiled, or the documentation (https://getbootstrap.com/llms.txt is its index) before using it; the migration guide is https://getbootstrap.com/docs/6.0/guides/migration/.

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
- Use the `--bs-*` variables in custom CSS, never a fixed colour, and check a new page in light and in dark, which `wwwroot/theme.js` sets as `data-bs-theme` on `<html>`; `/theme` shows every colour.
- `Styles/custom.scss` is the one place with fixed colours. Use a role for the interface (`theme-primary`, `theme-danger`) and a colour's own theme, through `Colour.ThemeClass()`, for something the user coloured, so a role can change its colour without repainting anybody's plots.
- The stylesheet is compiled from Bootstrap's Sass by `npm run css`, and the result, `wwwroot/css/allotment.css` and `allotment.min.css`, is committed: compile after every change to `Styles` or to Bootstrap's version, and never edit the compiled files or Bootstrap's script under `wwwroot/lib`, which the same command copies. `npm run css:check` fails when they are not what the sources give; `styles.yml` runs it.
- `custom.scss` leaves out the components Allotment has no use for, which its comment lists. One that is left out has no styles and nothing says so: add its `@use` line first.
- Bootstrap's script is an ES module, so there is no `window.bootstrap` global. Components start from their `data-bs-*` attributes; import the module in a `.razor.js` file when one must be driven from code.
- A `vstack` or `hstack` has `align-self: stretch`, so one with a fixed or a largest width sits at the start of its parent whatever the parent's `align-items` says: give it `align-self-center`.
- Below `lg` the sidebar is a drawer, which `wwwroot/sidebar.js` closes when a link in it is followed; a button that should close it has `data-closes-drawer`. From `lg` up the bar's menu button takes the sidebar out of the page and then opens it as that drawer; the script says how, and swaps the dialog's `lg:drawer` for `drawer` itself, so do not bind that class. Do not put `data-bs-dismiss` on a link: Bootstrap cancels its click, and Blazor then does not navigate. An inline `lg:drawer` lays its `drawer-body` out as a row with no padding; wrap its content in a column.
- A table of figures has the classes of `PoolMonths`' table, its headings and totals too. Give `table-responsive` `overflow-y-hidden` as well, or the table's last border brings a second scrollbar; draw the edge of a `position-sticky` cell with a `box-shadow`, as `.pool-months` in `wwwroot/app.css` does.
- A page holds what it shows in one element with a width, `page-narrow` or `page-wide`, which `wwwroot/app.css` tells apart; a list inside a wide page is a `section` with `page-narrow`.
- The prefixes of a grid's cells (`md:g-col-6`) ask the width of the grid, not of the window: they are container queries, as those of `list-group-horizontal` and `table-stacked` are.
- A button that does little, beside a heading, in a bar or in a sentence, is `btn-text theme-secondary btn-sm`; an outlined one is a switch's choice or the action of a notice.

## Authentication

- The cookie carries Allotment's own user: `AllotmentPrincipal.Create` builds the claims, and the name identifier is `Users.Id`, never the provider's id. Read it with `GetUserId()`.
- A service takes the user id from the scoped `CurrentUser`, which is told who it works for once, at the edge, with `Set` (D56). Do not ask the `AuthenticationStateProvider` in a service or set the user by hand in an endpoint; a background job makes a scope of its own and calls `Set`, unless it works for no user, as the fetching of the rates does.
- A user is found by provider and provider key only (`UserService.SignInAsync`), never by email address. Do not link accounts by email: not every provider verifies it.
- Every page requires a signed-in user through `@attribute [Authorize]` in `Components/Pages/_Imports.razor`; a page for anonymous visitors adds `[AllowAnonymous]`.
- A return address is passed through `AuthenticationExtensions.LocalUrlOrOverview`, and a link to the overview is `href="overview"`, never `href=""`.
- The pages on `SignInLayout` are static: a link to an `/auth` endpoint has `data-enhance-nav="false"`, so the browser follows the provider's redirect, and signing out is a POST with an antiforgery token.
- A provider is added only when its `Authentication:{Google|Microsoft}:ClientId` and `ClientSecret` are both configured; the secret comes from Azure Key Vault, loaded when `KeyVault:Enabled` is true, and without it only the development sign-in works, in Development alone. The registrations are Allotment's own (D21), never Mortar's: `appsettings.json` has Google's client id, and a Microsoft registration is not there yet.
- The demo (D18), on when `Demo:Enabled` is true, signs a visitor in as its one user, read only (`/auth/demo`). Change `DemoContent.Version` with its content, which is nothing yet, and a running demo is replaced at the next start.

## Data access

- EF Core through `IDbContextFactory<AllotmentDbContext>`, one context per operation. A scoped `DbContext` lives as long as the circuit and goes stale.
- `await using var context = await contextFactory.CreateDbContextAsync(token);` stands alone, with a blank line before and after it.
- No repository or unit-of-work layer over EF Core. Business and data-access logic lives in services. Do not copy a query into a second service; move it to the service that owns the entity and depend on that.
- SQL Server is the only supported database for now; keep its own features behind an interface, so a second provider stays possible. No SQL text is in a service: a locked read is written in `AllotmentDbContext`, whose `SearchCollation` is the one name of SQL Server's that a query holds.
- A new type goes where its needs put it: one that reads or writes the database, or needs the host, in `Allotment.Services`; one that needs neither and that a page or a test holds (a sum, a read model, what a dialog sends, a rule of text) in `Allotment.Core`, in the folder of its area; a helper that only a service uses beside that service. An entity makes nothing of the sums. A comment in Core or the domain names a type of a project it does not reference as code (`<c>RecordQueries.MostShown</c>`): a `cref` to it leads nowhere.
- A class's suffix says what it is for: `Service` for one a page is given that changes something, though it may read too, `Queries` for one that only reads and returns read models, and neither for a static helper nobody is given (`Access`, `UserData`).
- "Account" alone, as in `AccountService`, is the signed-in user's own. An account at a bank is `BankAccount` in the code and `BankAccounts` in the database (Q35); the pages go on saying "account".

### Money and time

- Money is `decimal` in the code and `decimal(19,4)` in the database, never a floating-point number; a date of money is a `DateOnly`; every amount keeps its own currency, and nothing is stored converted (D9 to D11, D37). An amount with its currency is `Money`.
- An amount is rounded with `Currencies.Round` and divided between plots by `Shares` alone (D61). Do not round a part anywhere else, and do not convert a plot's part on its own where a sum is in its pool's own currency: only a converted view does (D38). A share's amount is not stored: `Summaries.PartsOf` works it out over all the parts before it leaves out those the user does not see.
- A sum across currencies takes its rates from `RateService.GetRatesInUseAsync`, never from the table; `ExchangeRateUpdater` alone stores the reference rates, and a test stands in for their source. The records are converted at today's rates (D47).
- The day it is comes from `Today` alone (D57), in the zone `App:TimeZone` names: `today.Date`, `today.Month`, and `today.DateOf` for the day of an instant. Neither a service nor a component works a day out from `TimeProvider`, `DateTime.Now` or `ToLocalTime`, and an operation that needs the day twice asks once. `TimeProvider` is for the instant a row was written, which stays UTC.
- The context's conventions map every `Month`, `decimal` and `DateTime` (UTC, `datetime2(3)`): do not configure one per property. An enum is stored by its name, a currency as `char(3)`.

### The schema

- No EF Core migrations. A schema change is a new numbered script in `sql/` that the maintainer runs, with the matching change in `AllotmentDbContext`; say in the handoff which script a change needs. Never edit a script that has been committed.
- `SchemaMappingTests` reads and writes every entity against a database built from the scripts: extend it with each new table or column.
- A new script is run by `UpgradeTests` with no change to them, over a database at version 4 that holds made-up rows of every table (`version-4-data.sql`, D62): nothing that was there may be lost, the services must read what came out, and a second run must be refused. A script that converts or takes away something is named there, in `_converted`, and brings tests of its own. Never change `version-4-data.sql` to suit a script.
- SQL Server allows one cascading path to a table: whatever deletes a plot, a planned line or a pool first calls `UserData.DeleteLinksToPlotsAsync`, `DeleteLinksToLinesAsync` or `DeleteLinksToPoolsAsync`, in a transaction, and a new table that hangs on a user, a pool or a plot without a cascade is deleted in `UserData`.
- Seven tables have a `Version`, a SQL `rowversion`, mapped by `AllotmentDbContext.MapVersion` as a value the database generates and not as EF Core's concurrency token: a change must not be refused because the row changed meanwhile. Do not put `IsRowVersion()` or `IsConcurrencyToken()` on it. Only a save that depends on what it read names the version, in its own `WHERE`, so far `PlannedLineService.UpdateAsync` alone (Q36). Whatever changes a line's shares writes the line's row in the same transaction (`LineVersion.MoveAsync`), and a test in `PlannedLineVersionTests` fails without it.

### Who sees and changes what

- A service that reads or changes a user's data takes the user id from `CurrentUser` and starts every query from `Access` (D12, D13): `VisibleTo(userId)`, `EditableBy(userId)` and, for a pool's name, colour and deletion, `OwnedBy(userId)`. Who sees a pool and who may change it is said once, in `PoolAccess`: do not write `OwnerId == userId`, or the owner and the members, out again. A change to a row that is missing or not the user's to change does nothing.
- What a page is handed is a read model and never an entity (D51), with the user's part of it said in one place, `Summaries`.
- Of a pool or a plot the user does not see nothing is handed, no name, no id and no link (D66): a read model says so (`HasPartElsewhere`, `IsElsewhere`), and a page writes "another pool". How a line or a record with a part in a plot the user may not change is divided is not theirs to change (Q46).
- A sum is worked out over what it depends on, whoever asks (D66), so everyone gets the same sums: `LoadedPlan` and `RecordedQueries` read past what the user sees for that, hand on nothing as it is, and no other query does the same.
- A user can be read only, as the demo's is (D18). A query asks `currentUser.GetId()`. A method that changes something starts with `if (currentUser.GetIdForWriting() is not { } userId) return;`, or returns `ChangeResult.ReadOnly` there, a create too. Every new public method of a service whose name does not start with `Get` needs a call in `ReadOnlyUserTests`, and a new service that changes something joins the list there; a test fails until both are so.

### A change and how it ends

- A change says how it ended, as a `ChangeResult` (D53), with `Made(id)` for what a create made; a statement's reading answers inside a `StatementAnswer`, and the settings' changes answer nothing.
- The checks of a change come in one order. What no dialog sends throws, as a mistake of the code; then comes the read-only user; then the sentence for what was typed, which the input says of itself in Core, with tests and no database (`RecordInput.Refusal`, `Currencies.Refusal`, `TypedText.Refusal` for a name); then the database.
- A change that would change nothing is not written and tells nobody. `PlanChangesTests` writes down how each change of the plan's side ends and what it tells: a new change gets its lines there.
- What belongs together is one method of a service, one context and one transaction, which reads again what it decides on and tells once (D55), as `ExplainingService.PlanAsync` does. Its write names what it expects of each row; where a row is no longer so, nothing is stored and the answer is "changed meanwhile".
- A transaction alone does not hold a check: what must not change meanwhile is read locked. Whatever stores in a bank account or changes what its records are reads `AllotmentDbContext.LockedBankAccount` first, the account's row before its records. Where an index is the last guard, as for a plot's one Needs rule, the write's error becomes the sentence (`AllotmentRuleService.IsStoredAsync`).

### The sums and the records

- What can be worked out without a database is pure code in `Allotment.Core`, tested without one (D16, D32), as `Projection.Run` over a `Plan` is; a type's tests are named after it (`SharesTests`).
- A month of any sum is a `Monthly<TSums>`, and an amount by its line or its plot a `ById<TAmount>`: do not write a type of its own for a month of a new sum.
- What a record is, is said through `ExplainingService` alone; of one read from a statement, with a `RowKey`, only the note is changed otherwise. A record is open in one way (D67): `OpenRecords` says it to a query and `RecordExplaining.IsOpen` to code, and whatever takes an explanation away puts the record back to what it starts as.
- A record rule, which leads to a line, a plot, income or a transfer, and an offer take only an open record: what a user said by hand, neither changes. The line a record looks like (`LineOffers`) and what repeats with no line (`Repeats`) are offered and never applied by themselves (D49).
- A new way of searching the records, as `plot:`, `account:`, `date:` and `> 500` are, goes in `RecordSearch`, with `RecordSearchTests`, and in `RecordSearchExamples`; a record is found by a plot's name only where the user sees the plot's pool.
- A statement file is read by its bank's reader, through `StatementReaders`, which `StatementImportService` alone asks. A new format is a new `IStatementReader`, pure code that gives the rows oldest first, money out below zero, tested on made-up rows and registered in `AddAllotmentServices`.
- A statement's preview stores nothing (D43), and the file is never stored: nothing of it but the rows is kept, of the account's own number only its last four digits and of anybody else's nothing (D48).

### Tests

- Tests run against LocalDB in a database of their own, built from the scripts by `DatabaseFixture` with `READ_COMMITTED_SNAPSHOT` on, never against the development database.
- Each test creates its own user, so tests sharing a database do not see each other's rows: `await using var services = await database.SignInNewUserAsync(token);`. `DatabaseFixture` says what else it gives, and `TestChanges` reads back what a change made.
- In the tests `Record` is the domain's, by an alias in their `GlobalUsings.cs`: xUnit has a `Record` of its own.
- A test of two changes at the same moment does not start two tasks, which can pass without meeting: a `BeforeCommand` runs the second just before the first one's write is sent (`ExplainingTests`), and one that has to wait for a lock is started there, the test going on once `database.WaitUntilBlockedAsync` sees it wait (`StatementImportServiceTests`, `BankAccountServiceTests`), with `waiting: 2` for a second change behind the same lock.
- The figures are held still by a made-up household, `Household`, and the files under `tests/Allotment.Tests/Figures` (`HouseholdFiguresTests`). A change that moves a figure makes a test fail and write `<name>.actual.txt` beside the binaries: copy it over the old file by hand only where the change means to move the figure, and say in the handoff which figures moved and why. Never copy one to make a test pass.
- `HouseholdMembersTests` states the rules of what a member is handed, and `FaultsOfTheSumsTests` names faults of the sums as they are: whoever mends one changes its test. `RecordsTabCommandsTests` says how many commands a call sends.

## Notes and work queue

- [notes/now.md](../notes/now.md) is the single queue: what waits on the maintainer, the roadmap, and what is done, a line each. [notes/decisions.md](../notes/decisions.md) holds what is decided and cannot be read from the code, the known gaps with it: read it before proposing a change of direction. [notes/README.md](../notes/README.md) says what else is where.
- After work that changes implementation, behaviour, architecture or a decision, update `notes/now.md` in the same change, and the plan or `notes/decisions.md` where the work changes them. Record what remains and the validation actually performed.
- A piece of work that needs deciding first gets a plan in `notes/plans/`, a folder that is not there while there is none, settled before building; a decision gets the next number and keeps it. When its work lands, move what stays true beside the code or into this file, put what is decided and still not built in `notes/decisions.md`, and delete the plan. The story of finished work is in the commits.
- Keep proposed ideas, built code and the maintainer's acceptance distinct. Do not mark work done that was not verified.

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

A made-up example:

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
> Keep this document short and accurate: every session reads all of it.

- A rule that a session must know before it opens a file goes here: a convention, a "do not", a trap the build does not catch. Give it a line, and name the type to open.
- How a part works, and why it is built so, goes beside the code: in the summary of the type that owns it or the comment that opens the component. A new component, service or rule of text is described there, not here; add it to [Where to look](#where-to-look) only when it starts an area or is where an area's work begins.
- When a planned part is built, rewrite what this file says of it to describe what exists; remove guidance that no longer applies.