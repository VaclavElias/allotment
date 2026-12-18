# Copilot for Allotment

These repository instructions guide GitHub Copilot, Claude and similar AI assistants working on Allotment. `CLAUDE.md` and `AGENTS.md` point here; this file is the single source.

> [!NOTE]
> Allotment is at the very start: the repository holds its configuration files, these instructions and the notes, and no code. Breaking changes are acceptable when they move the project forward; call them out clearly.

## Project overview

Allotment is an open-source app for home, personal and self-employment finances: income is allotted to what it must cover, and a projection shows the months ahead. Sets of money that are kept apart (the home, what is personal, self-employment, a property) are pools, each with its own currency, plots and members; a plot is a purpose inside a pool that income is allotted to. The plan comes first, and the records of what really came in and went out come second. The words (pool, plot, planned line, allotment, share, remainder, projection, account, record) are defined in the [foundation plan](../notes/plans/foundation.md#words); use them as they are defined there.

None of the app is built. Its stack is decided (D3 of the foundation plan) and is that of [Mortar](https://github.com/VaclavElias/mortar), the maintainer's sibling project: Allotment starts as a copy of Mortar's foundation, adapted, with no library shared by the two (D2).

- **Runtime (planned):** .NET 11, nullable reference types and implicit usings enabled. `Directory.Build.props` sets them already, for projects that do not exist yet.
- **UI (planned):** Blazor Web App with interactive server rendering, Bootstrap 6 (alpha); see [Bootstrap 6](#bootstrap-6).
- **Data (planned):** EF Core on SQL Server only for now, with LocalDB in development and tests. The schema is hand-written SQL scripts under `sql/`, not EF Core migrations. See [Data access](#data-access-planned).
- **Authentication (planned):** cookie authentication with Google and Microsoft as the external providers; no ASP.NET Core Identity. See [Authentication](#authentication-planned).
- **Tests (planned):** xUnit v3 on Microsoft Testing Platform, against LocalDB. `global.json` selects the platform already.
- **Hosting (planned):** the maintainer's (D21): a web app, a database, a key vault and sign-in registrations of Allotment's own.

"Planned" means decided and not built. The decisions (D1 to D21) and the open questions (Q1 to Q10) are in [notes/plans/foundation.md](../notes/plans/foundation.md), and the order of the work is in [notes/now.md](../notes/now.md). Do not write code that assumes a planned part exists; check the tree first.

## Repository structure

What exists:

- `.github/`: this file and [git-commit-instructions.md](git-commit-instructions.md), the full commit message rules.
- `notes/`: working documents for the maintainer and AI sessions. [notes/now.md](../notes/now.md) is the page to open first; `notes/plans/` holds one document per piece of planned work, so far [foundation.md](../notes/plans/foundation.md): the concept, the words, a sketch of the model, the decisions, what comes from Mortar and the open questions.
- `.editorconfig`, `.gitattributes`, `global.json` and `Directory.Build.props`, at the root: the same as Mortar's. `global.json` selects Microsoft Testing Platform as the test runner, and `Directory.Build.props` sets the target framework, nullable and implicit usings once for every project.
- `README.md` and `LICENSE`, and `CLAUDE.md` and `AGENTS.md`, which point here.

What is planned, each part with the step of milestone M0 that brings it (the steps are in [notes/now.md](../notes/now.md#1-roadmap)). The names are Mortar's with Allotment's in their place; until a part is in the tree, its name here is an intention:

- `Allotment.slnx` (planned, step 2): the solution, in four projects and a test project.
- `src/Allotment.Web` (planned, step 2): the Blazor Web App: the composition root, authentication and the shell with the theme; from step 3 the welcome, about, account, error and theme pages.
- `src/Allotment.Services` (planned, step 2): the business and data-access services, with the signed-in user and the rules of who sees and who changes what.
- `src/Allotment.Infrastructure` (planned, step 2): the EF Core context that maps the schema, and, later, the clients for external systems.
- `src/Allotment.Domain` (planned, step 2): the entities and enums; references nothing and stays free of EF Core.
- `sql/` (planned, step 2): the schema as numbered, hand-written scripts, the first one with the users, their logins, their settings and the Data Protection keys.
- `tests/Allotment.Tests` (planned, step 2): xUnit v3 with AwesomeAssertions, under a `tests/Directory.Build.props` that imports the root one.
- `.github/workflows` (planned, step 4): the check of the compiled stylesheet. The deployment workflow is the maintainer's.
- `Allotment.ndproj` (planned, step 4): the NDepend project. Its results will go to `NDependOut/`, which `.gitignore` leaves out already.

References will run one way: `Allotment.Web` to `Allotment.Services` to `Allotment.Infrastructure` to `Allotment.Domain`. Do not add a reference in the other direction.

The target framework, nullable and implicit usings are set once, in the root `Directory.Build.props`, so a project file that lacks them is not missing anything. MSBuild reads only the nearest `Directory.Build.props`: a nested one, as `tests/Directory.Build.props` will be, must import the root one.

## Build, run and test

There is nothing to build, run or test yet. The solution arrives with M0's step 2, and this section then gets its commands: the build, the run, the tests and the compiling of the stylesheet.

Until then a change is to documents and configuration only. Validate it with the checks of [Formatting rules for edits](#formatting-rules-for-edits) and by following its links, and say in the handoff what was not checked.

From step 2 on (planned): validate a change with a build that has no warnings and the tests, and say so when a change was not run in the browser. `dotnet test` needs `--project`, and filters are xUnit's (`--filter-class`, `--filter-method`). Check the test count, not only the exit code: a filter that matches nothing still passes. The database tests will use `(localdb)\MSSQLLocalDB`, and an environment variable of Allotment's own, `ALLOTMENT_TEST_SQL_SERVER`, will run them against another server, such as the instance's named pipe (`np:\\.\pipe\LOCALDB#...\tsql\query`) when a session cannot reach LocalDB by its name.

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
- **Raise the version with the work (planned).** Once the web project exists, `App:Version` in its `appsettings.json` has four numbers. The first is the maintainer's. Raise one of the other three once for each piece of work left for review, not for each edit: the last for a fix or a small change, the third for a new feature or a step of a plan, the second when a milestone is finished; the numbers to the right of the one raised go back to 0. A change to the notes or the instructions alone raises nothing. Say the new version in the handoff. Until that file exists there is no version to raise.
- Never put a secret in `appsettings*.json`. Local secrets go in user secrets; a client ID and a callback path are public and can stay in configuration.

## Coding style and conventions

`.editorconfig` sets only the spelling languages, the encoding, the line endings and the whitespace; everything else is the Visual Studio default. The style rules below are not enforced by tooling, so follow them by hand. There is no C# in the repository yet; the rules hold from the first file.

- A project gets a `GlobalUsings.cs` (planned) for the namespaces nearly every file of it needs. Do not repeat those in a file; add a namespace there only when most files of the project use it.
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

## Blazor guidelines (planned)

No Blazor code exists yet. These are the conventions the app is built to from M0's step 2, and they are Mortar's; a component or a folder named here arrives with the copy and is not in the tree until then.

- Blazor-first: no MVC or Razor Pages. Minimal API endpoints are for what a component cannot do, such as the sign-in and sign-out endpoints that set and clear the cookie.
- Pages declare their route with `@page` and live in `Components/Pages`; layouts live in `Components/Layout` and reusable components in `Components/Shared`.
- Keep pages and components thin: they orchestrate services and do not query the database.
- A simple component stays in one `.razor` file; a complex one uses `.razor` with a `.razor.cs` code-behind. A code-behind class takes its services through a primary constructor, not `[Inject]` properties.
- A component that calls a service inherits `CancellableComponent` and passes `DisposalToken` to every call. One with a code-behind names the base class there and has `@inherits CancellableComponent` in the `.razor` file, or the two halves disagree about the base class. Do not give a component a `CancellationTokenSource` of its own. One that listens to `ChangeNotifier.Changed` overrides `Dispose(bool)`, stops listening and calls the base; one that is `IAsyncDisposable` calls `Dispose()` from `DisposeAsync`, since Blazor calls only the latter. The base class is for cancellation only: do not add loading flags, titles or logging to it.
- **Bootstrap 6 classes first.** Style with Bootstrap's components and utilities; write a class of Allotment's own only where Bootstrap has none (a fixed size of the shell, a sticky offset), and say in a comment why. Prefer setting a component's `--bs-*` variable over overriding its rules. What remains goes in the component's `.razor.css`; `wwwroot/app.css` is for the few global rules and `Styles/custom.scss` for the colours.
- Keep JavaScript interop minimal; a collocated `.razor.js` module when it is needed. Put a JS interop call in a `try` that catches `JSDisconnectedException`; the build warns otherwise (BL0016). `FocusAsync` is such a call, and the build does not warn about it.
- For communication across components prefer a scoped state service over a chain of cascading `EventCallback`s. `ChangeNotifier` is the example, one for the circuit: a service calls `Notify` with a `DataChange` after it stored a change, and whatever shows that data hears `Changed`, picks the kinds it shows and reloads, through `InvokeAsync`. Do not give a service an event of its own; add a kind to `DataChange` when none fits.
- Keys of sibling components must differ even between different components: two siblings keyed with the same number throw when the page renders, which the build does not catch. Give a key a prefix when a sibling is keyed by an id too.
- Use the shared components and do not write their markup out again: `PageHeader` as the first thing of every page, with its buttons or tabs as child content and no `h1` of a page's own; `Loading` where content is still being loaded, so a page is never blank while it loads; `EmptyState` where there is nothing to show, and `NotFoundState` for a page that is not found; `ConfirmDelete` to ask before a delete; `ModalDialog` around the content of a modal dialog, with a `ChoiceChip` for a choice inside one and a `MenuChoice` for a choice that is on or off in a menu; `NameBox` for a name typed in place; `ColourPicker` for a colour a user picks; and `Icon`, which draws a shape of the `IconName` enum: add a shape there before reaching for an icon library. Each one's full rule is written here, from Mortar's instructions, when the component is in the tree.
- A colour a user picks is a value of the `Colour` enum, stored by name and never as a hex value, so the enum's order can change.
- A chart is inline SVG drawn by a component, with no chart library to start with (D17).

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
- A narrow screen gets another arrangement from the responsive classes, not from a second copy of the markup: `order-first md:order-0` moves an element to the front below `md`, and an empty `w-100 order-first md:d-none` block breaks the line after it. A control with no room in its place on a narrow screen is `d-none md:d-inline-flex` there and `md:d-none` where it stands instead.

### The stylesheet and the theme (planned)

None of this is in the tree. It comes in M0's step 2 with Mortar's `Styles` folder, its build, its colours, light and dark, the density of rows and the park of the seasons.

- Light and dark: a script, `wwwroot/theme.js`, sets `data-bs-theme` on `<html>` before the page paints, from the choice in local storage or else the system setting. Use the `--bs-*` variables in custom CSS, never a fixed colour, so both modes work, and check a new page in both.
- Colours: `Styles/custom.scss` is the one place with fixed colours. It gives Bootstrap's Sass the app's own colours, each with the ramp Bootstrap builds for its own, makes every colour a theme of its own name, and says which colour each of Bootstrap's roles follows. Use a role for the interface (`theme-primary`, `theme-danger`) and a colour's own theme for something the user coloured, so a role can be given another colour without repainting anybody's plots.
- The stylesheet is compiled from Bootstrap's Sass, the `bootstrap` package of npm, by `npm run css` in the web project. The compiled files are committed, so `dotnet build` and the deployment need no Node: compile after every change to `Styles` or to Bootstrap's version, leave the result with the change, and never edit the compiled files. `npm run css:check` writes nothing and fails when they are not what the sources give; a workflow runs it (planned, step 4).
- `custom.scss` takes Bootstrap part by part and leaves out the components the app has no use for. A component that is left out has no styles and nothing says so: add its `@use` line before using one.
- Below `lg` the sidebar is a drawer, and a script closes it when a link in it is followed: Blazor changes the page without loading it again, so the drawer would stay open.

## Authentication (planned)

No authentication code exists yet. It arrives with M0's step 2, adapted from Mortar's, under Allotment's name and with sign-in registrations and secrets of Allotment's own (D21): never use Mortar's client ids or secrets. The rules it holds to:

- The cookie carries Allotment's own user: the name identifier is `Users.Id`, never the provider's id. A service takes the user id from the scoped `CurrentUser`.
- A user is found by provider and provider key only, never by email address. Do not link accounts by email: not every provider verifies it.
- Every page requires a signed-in user through `@attribute [Authorize]` in `Components/Pages/_Imports.razor`; a page for anonymous visitors adds `[AllowAnonymous]`.
- A provider is added only when its client id and its client secret are both configured. The secret comes from Azure Key Vault, loaded when `KeyVault:Enabled` is true; with it false the app starts and only the development sign-in works, which exists in Development only and signs in a fixed local user.
- Signing out is a POST with an antiforgery token, and a return address is followed only when it is local.
- Data Protection keys are stored in the database, so the app needs its database to issue or read a cookie.

## Data access (planned)

No data-access code exists yet. These are the rules it is built to from M0's step 2. They are Mortar's, with Allotment's names in the place of Mortar's (`AllotmentDbContext`, `AddAllotmentServices`, `ConnectionStrings:Allotment`), and a type named here is not in the tree until its step.

- EF Core through `IDbContextFactory<AllotmentDbContext>`, one context per operation. A scoped `DbContext` lives as long as the circuit and goes stale. `AddAllotmentServices` registers the factory from `ConnectionStrings:Allotment`.
- `await using var context = await contextFactory.CreateDbContextAsync(token);` stands alone, with a blank line before and after it.
- No repository or unit-of-work layer over EF Core.
- SQL Server is the only supported database for now, on LocalDB in development. Keep SQL Server-only features behind an interface, so a second provider stays possible.
- No EF Core migrations. A schema change is a new numbered script in `sql/` that the maintainer runs, with the matching change in the context; say in the handoff which script a change needs. Each script ends by recording its number in `SchemaVersions`. Never edit a script that has been committed. A test reads and writes every entity against a database built from the scripts (`SchemaMappingTests` in Mortar), so extend it with each new table or column.
- Times are UTC in `datetime2(3)`; the context's convention converts every `DateTime`, so do not configure one per property.
- Money is `decimal` in the code and `decimal(19,4)` in the database, never a floating-point number; a date of money is a `DateOnly`, with no time and no zone; every amount keeps its own currency and is never converted where it is stored (D9 to D11). There is no money in the code before M1, whose plan settles the shape.
- Tests run against LocalDB in a database of their own, built from the same scripts by `DatabaseFixture`, never against the development database. Each test creates its own user, so tests sharing a database do not see each other's rows.
- A service that reads or changes a user's data takes the user id from the scoped `CurrentUser` and starts every query from `Access`, which says who sees and who changes what, by pool (D12, D13). Do not write `OwnerId == userId` in a query of a service. A change to a row that is missing or not the user's to change does nothing.
- A user can be read only, as the demo's is (D18). A query asks `CurrentUser.GetIdAsync()`. A method that changes something starts with `if (await currentUser.GetIdForWritingAsync() is not { } userId) return;`, which does nothing for a read-only user; a method that returns what it creates asks `GetIdForCreatingAsync()`, which throws for one. Every new public method of a service that is not a query (its name does not start with `Get`) needs a call in `ReadOnlyUserTests`, and a test fails until it has one.
- What can be worked out without a database is pure code and is tested that way: the projection takes the planned lines, the allotments and the rates and gives the months (D16).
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