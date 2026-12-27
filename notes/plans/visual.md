# The look

A round over how Allotment looks, asked for by the maintainer on 2026-12-26: easier on the eye, one family with [Mortar](https://github.com/VaclavElias/mortar), and consistent, with components merged where that keeps it so. Breaking changes to components were welcome. The app is used at a desk first; a narrow screen is kept in mind and sorted later. A second round, over the code, the logic and the tables, follows this one, and [what waits for it](#for-the-second-round) is listed at the end.

The round is built and committed, as version 0.0.34.0. Three small things the maintainer asked for after it, marked below, are version 0.0.34.1 and committed too. Nothing of it needs a script.

## Decided

The maintainer answered all five questions as recommended, on 2026-12-26:

- **Q29, the tabs:** pills in the header's row, as Mortar's views are.
- **Q30, the width:** lists and text held to a width and tables to a wider one, at the start of the page.
- **Q31, the explanations under the headings:** behind an information button, shown outright only while a section is empty.
- **Q32, the overview:** a card for each pool.
- **Q33, the colour of money:** in the list of records alone, money in in the success colour with a plus before it.

## As built

1. **The top of a page.** A pool's tabs are pills in the header's row, straight after its name, and the row wraps where it has no room. The pool's currency stands after the tabs, a badge or, where a tab can be shown in another currency, two pills, so the tabs stay where they are from tab to tab, and the header has no folder, as a project of Mortar has no icon (both 0.0.34.1); above a plot, the plots are small pills on a line that wraps. Under the header one bar, `ControlBar`, holds what a tab lets one choose: the switch at the start, the month or the year in the middle, the rest at the end. The switches of the bars, which were written out, are one component, `ChoiceSwitch` with its `SwitchChoice`s.
2. **A width.** `page-narrow`, 64rem, holds lists, forms and text, and `page-wide` the months, the drawings and the overview, both at the start of the page. The pool's page picks by its tab, and the lists of a plot's page are narrow inside the wide page.
3. **One header for a section.** `SectionHeader`: the heading a size under the page's title, how many there are, the button that adds with its word ("New plot"), and the explanation behind an information button, shown outright while the section is empty.
4. **Rows alike, and an amount.** Every row has what leads it and one menu: incomes and commitments got their icons, the Rules tab and the Rates page a menu in the place of their buttons. `EmptyState` has a small form for a section. `Amount` shows a figure with its currency smaller and quieter after it. Records are ticked as Mortar's items are: one tick above the rows, as large as theirs at every Rows setting (0.0.34.1), and **Explain**, **Note** and **Clear** beside it while something is ticked. A button that does little is a text button, where it was outlined.
5. **Tables of figures.** One set of classes for the five, which the instructions name: the row under the pointer lit, the cells that stay in place with it, headings small and quiet, and the totals under one stronger line.
6. **The overview as cards.** A card for each pool, `OverviewCard`: its name with its colour and its currency, what it holds this month large, what moved small, and a small line, `Sparkline`, of what is not allotted in the months ahead; one more card for all pools. The months ahead stay below. The projection gives each pool its own months for the line (`OverviewPool.Months`).
7. **The drawings.** The flow drawing starts at the top of its box, both sides and the pool's bar, and a name has more room. A balance that never leaves nothing gets a low chart with its one mark. The map started at the top already and is as it was.

What differs from the plan, and why:

- **The minus stays a hyphen.** The plan asked for a true minus sign. A figure copied out of a page into a spreadsheet is a number only with the hyphen, so `Money`'s text is as it was.
- **The wide page is 112rem, not 96rem.** A year of months with its total needs about 1,670 pixels, and at 96rem the last month would have been scrolled to on a window that has the room.
- **The tables got classes, not a component.** Their cells differ too much for one component to hold them; what they share is five classes and two on the headings.

## Checked, and not

On a build of the session's own, with made-up data in a database of its own, dropped afterwards: every tab of a pool's page, a plot's page, the overview, the rates, the account, the guide and the theme page, in light at widths of 1,150, 1,600, 1,900 and 2,300 pixels, and the overview, the months, the records, the flow, a plot's page, the rates and the Rules tab in dark. An empty pool for the small empty states and the explanations shown outright. Pressed: an information button, the menu of a rate's row and its box, the tick above the records and **Clear**. The row under the pointer on the months, with the cells that stay in place. The build has no warnings and the 563 tests pass.

Not checked: a narrow screen below 1,150 pixels, which is for later; Firefox and Safari; the maintainer's own data after the change; a read-only user; the dialogs, which the round did not touch.

## Still open

Seen on the way and left, each small:

- The dialog of offered lines has **Tick all** and **Untick all** as two buttons, where the list of records now has one tick.
- A plot that holds nothing still has an empty first line in its cells of the months, which keeps a column's amounts in line.
- `wwwroot/app.css` says the sidebar's density rules for `.nav-section` and `.nav-row-more` twice.
- In the box of a planning rate Escape did not close the box in the session's browser; **Cancel** does. Not looked into.
- `EmptyState`, `GuideSection`, and the account and theme pages now differ from Mortar's by a few lines, which a library shared by both would have to settle.
- From [the review of the code plan](code-review-v1.md#small-visual-follow-ups), none looked at here: at a window 720 px high the sign-in page is two pixels taller than the window and gets a scrollbar; a linked figure of an overview card has no name of its own for a screen reader and no clear mark of the keyboard's focus; and the map could say the selected box's whole name and note in a line under the drawing.
- From [the second review](code-review-v2.md#what-i-could-verify-in-the-browser), not looked at here: on a wide screen an overview card with a second currency has one line more above its lower figures and its small chart, which then start lower than its neighbours'. Those two parts could be in line across a row, with a card that stands alone keeping its own height.

## For the second round

What Mortar has gained since the copy and Allotment has not, none of it about the look, is taken up by [the plan of the round over the code](code.md): `Allotment.Core`, a change told with its kinds and its pools, the load that knows it is the latest, the token for what loads alone, the add box the browser empties, the schema as one script and the tools of M0's step 4. The keys, the refresh button and the copy button are left out there (D64).