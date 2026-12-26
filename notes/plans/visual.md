# The look

A round over how Allotment looks, asked for by the maintainer on 2026-12-26: easier on the eye, one family with [Mortar](https://github.com/VaclavElias/mortar), and consistent, with components merged where that keeps it so. Breaking changes to components are welcome. The app is used at a desk first; a narrow screen is kept in mind and sorted later. A second round, over the code, the logic and the tables, follows this one, and [what waits for it](#for-the-second-round) is listed at the end.

Nothing here is built but the line under [Done](#done). The steps wait on the maintainer's answers to [the questions](#questions).

## What was looked at

Every page on 2026-12-26: with made-up data in a database of the session's own, in light and in dark, and, read only, in the maintainer's running app, on a window 2,300 pixels wide.

## What is one family already

The shell, the sidebar, the colours and the themes, the park, `PageHeader`, the dialogs, `EmptyState`, `Loading`, `ConfirmDelete`, `NameBox` and the Rows setting are Mortar's, and of the files the two apps share nearly all are the same to the line. What differs is what Allotment added: the page of a pool and of a plot, the lists, the tables and the drawings. The findings are about those.

## Findings

1. **Too many rows of controls above the content.** A pool's page has its name, then the tabs, then a switch in the middle (Planned, Real), then what to show with the month or the year. A plot's page has the pool's name, the pool's tabs, the plots as tabs on two or three lines, and the plot's name. Each row is laid out its own way: at the start, in the middle, at the end. Mortar has one row: the title, its tabs as pills, its buttons.
2. **Nothing has a width.** On a wide window a row of a list has its name at one edge and its amount at the other, two thousand pixels apart; an explanation runs to three hundred characters a line; a table's columns drift apart; the flow drawing leaves half of its box empty. The guide alone holds its text to a width.
3. **The headings are flat.** A section's heading is as large and as heavy as the page's title, 20 pixels and semibold, so "Accounts" is as loud as the pool's name. Each of the pages' seventeen or so sections writes its heading out, with a "+" beside it that has no word and under it an explanation that is always there: useful once, noise from then on.
4. **Rows of lists differ.** Plots, allotments, accounts and rules start with an icon, incomes and commitments with none. Most rows have the menu, the Rules tab a pencil and a bin, the Rates page a button with words. A section with nothing says so with the leaf of `EmptyState` in one place and as a bare sentence in another. An amount's figure and its currency have the same weight, so the eye reads a column of currencies.
5. **The tables of figures are bare.** Five tables have three sets of classes. No row is lit under the pointer, on rows as wide as the window. In the months of the plan a cell's first line is empty where a plot holds nothing, and its figures stand in the smallest and palest text of the app.
6. **The overview starts with a table.** What is wanted first, this month's four figures of each pool, stands in the cells of a table; Mortar's way to show several things at once is a card for each.
7. **Small things.** The tab that is shown is bold, so the others move as it changes. A pool's name in the overview's table is underlined, where every other name in a list is a quiet link. Buttons that do little are outlined, where Mortar's are text. Ticking records takes four buttons, where Mortar's list has one tick above the rows and the actions beside it.

## Steps

Each is a piece of work of its own, left for review with its version, and the guide changes with it where a label changes. The order is the one I would build them in.

1. **The top of a page.** The pool's tabs go into the header's row as pills, after the name and the currency, as Mortar's views do on its cards page; the row wraps where it has no room. Under it one bar holds what a tab lets one choose: the switch at the start, the month or the year in the middle, the rest at the end. The five switches written out in `PoolDetails` and `PoolRecords` become one component. Above a plot, the plots are small pills on a line that wraps. Breaks `TitleHeader`, `PoolTabs`, `PlotTabs` and `PeriodBar`.
2. **A width.** Lists, forms and text are held to about 64rem and tables of months and drawings to about 96rem, both at the start of the page as the guide is; a table that needs more scrolls as it does today. Set once, by the kind of page, and not page by page.
3. **One header for a section.** A `SectionHeader`: the heading, a size under the page's title, how many there are, the button that adds with its word ("New plot"), as Mortar's "New view" is, and the explanation behind an information button, shown outright only while the section is empty.
4. **Rows alike, and an amount.** Every row of a list is a `ListRow` with what leads it and one menu, the Rules tab and the Rates page included. `EmptyState` gets a small form for a section. An `Amount` component shows a figure with its currency smaller and quieter after it and a true minus sign, in the place of `Money`'s text in a row or a cell. Records are ticked as Mortar's items are: one tick above the rows, and the actions beside it while something is ticked.
5. **Tables of figures.** One component, or one set of classes, for the five: the row under the pointer lit, small quiet headings, totals marked one way, and a cell's second line no smaller than `fs-xs` and no paler than `fg-2`.
6. **The overview as cards.** A card for each pool: its name with its colour and its currency, this month's four figures and a small line of the months ahead; one more for the total. The months ahead stay below as they are.
7. **The drawings.** The flow drawing starts at the top of its box, with names that can be read from where one sits; the map likewise; a balance that never leaves zero gets a low chart.

## Questions

Each has what I would do. "As recommended" is an answer to all of them.

- **Q29, the tabs.** Pills in the header's row, as Mortar's views are (recommended), or the row of underlined tabs kept, with its line close to the word as it is now?
- **Q30, the width.** Lists and text held to about a thousand pixels and tables to about fifteen hundred, at the start of the page (recommended), the same in the middle of the page, or everything as wide as the window, as now?
- **Q31, the explanations under the headings.** Behind an information button, and shown outright only while a section is empty (recommended), or kept where they are?
- **Q32, the overview.** A card for each pool (recommended), or the table kept?
- **Q33, the colour of money.** In the list of records, money in in the success colour with a plus before it, there alone (recommended), or no colour but the red of what went over its plan, as now?

## For the second round

What Mortar has gained since the copy and Allotment has not, none of it about the look:

- `Mortar.Core`, here `Allotment.Core`: the read models, the results of a change and the rules of text in a project with no database, with the names `Service` and `Queries` told apart.
- A change told with its kind and its items (`ChangeNotice`), a page that takes it in place, `LatestRequest` for a load, and `ChangeRelay` for what another window changed.
- A component that gives its token to what loads and none to what changes.
- An add box that the browser empties (`boxes.js`): a `NameBox` that stays open may lose what is typed straight after Enter, as Mortar's add box did. Not tried here.
- The keys, the refresh button and the copy button, where Allotment has a use for them.
- The schema as one script, the NDepend project and the workflow that checks the styles (M0's step 4), and instructions with a table of where to look in the place of the long lists.

## Done

- 2026-12-26, version 0.0.33.4: the line under the tab that is shown stands close under its word. A tab has 2 pixels of room above and below where it had 6: one rule in `wwwroot/app.css`, for a pool's tabs and for its plots'. Measured in the browser on a pool's page and on a plot's, on a build of the session's own.