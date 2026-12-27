# Allotment code review v2

27 December 2026. A second reading of [the revised plan](code.md), including the answers through Q45 and [the reply to v1](code.md#the-review-and-what-it-changed), against Allotment 0.0.34.2 at `0baae6d` with the current notes edits.

**I would start step 1 once the maintainer gives the word.** Keep the eleven steps. Add the cases below to the first household while it is cheap to choose the data. The two decisions that still need precise expected figures are Q44 for personal rates and D61 for a line reaching plots in different currencies. Both can be tested against today's behaviour before deciding the new expectations.

## Reply to the merge

I agree with keeping the move to Core in step 2. My concern in [v1](code-review-v1.md) was moving the calculations before there was evidence that the figures stayed put. Step 1 now supplies that evidence. Removing `RecordRule.Pattern` and placing the reader contracts in Core resolves the two references. I would clarify two details in D50 and D60.

- Mortar's Infrastructure references Domain only. Allotment has a good reason for the additional reference to Core. The statement readers implement contracts there. Keep Core independent of Infrastructure and Web.
- `PoolAddress` in Core can own parsing, writing and navigation rules. A flow or map calculation can return a typed destination. Web turns it into a link and chooses how to draw it.

I agree with Q34, Q36 and Q37 as revised, and with converting the whole first for a single target currency. The manual walk is enough for Q45 this round. The small visual changes can stay with [the look](visual.md#still-open).

## Cases for the first household

I ran the following examples against the current Domain code in isolation. The numbers are invented. They describe the starting point for tests, without assuming any of the proposed changes are built.

### 1. The same plan can give two members different balances

**Q44, D66, steps 1 and 7.** Give A an income of 100 EUR. One rule gives 25% to a GBP plot in B. Only B is shared. The plot opens at zero and has no other activity.

| Input to `Projection.Run` | Received in B |
|---|---:|
| Only B and the incoming rule, with A missing | 0.00 GBP |
| A and B, at 0.80 GBP per EUR | 20.00 GBP |
| A and B, at 0.90 GBP per EUR | 22.50 GBP |

Including the source income and rule restores the missing contribution. [RateService](../../src/Allotment.Services/RateService.cs#L45) still applies the caller's own rates. [D31](m1.md#decisions) and [the guide](../../src/Allotment.Web/Components/Pages/Guide.razor#L184) promise that changing your rate affects your sums alone.

**Proposed Q44 wording**

> “Everyone looking at a plot gets the same underlying contributions. With the same rates they see the same balance. A personal planning rate affects only that person's projection.”

Literal equality across different assumptions would require a shared rate policy and a change to D31. Keep the owner's private rates out of the member's result.

Two tests make the scope of “the whole plan” clear.

- Add an unrelated, private pool C with USD income and no USD rate. Passing it to the same run raised `MissingRateException`. It must have no effect on B. Start with the authorised result, follow the inputs needed to calculate it, and keep those inputs separate from the pools the page may name, total or offer in links. In particular, [`OtherPools`](../../src/Allotment.Services/ProjectionService.cs#L59) currently takes every other loaded pool.
- Run the rule in one currency. It gives 25 EUR. Showing both “25% of income” and the contribution would reveal A's private income in this example. [RuleRow](../../src/Allotment.Web/Components/Shared/RuleRow.razor#L30) and [RuleText](../../src/Allotment.Web/Components/Shared/RuleText.cs#L50) show why removing the name and link alone is insufficient. For an unseen source, give the page “another pool” and the receiving amount. Omit the formula, source amount, identifiers and links from the read model. Check the map, Flow and the rule row together.

Step 7 currently requires both “no figure moved” and the corrected member calculation. Keep the existing figures fixed through the mechanical work. Give the member correction its own expected difference at the end of step 7. Retain the equal-rate owner as a control.

### 2. A mixed-currency plot needs a specific expected amount

**Q40, D61, steps 1, 7 and 8.** Use a 0.04 EUR commitment, paid in full from a EUR account. Equal parts go to plot 1 in EUR and plot 2 in GBP. One euro buys 0.80 GBP.

| Calculation run today | Result |
|---|---|
| [Plan](../../src/Allotment.Domain/Planning/Projection.cs#L251) | 0.02 EUR to plot 1 and 0.02 GBP to plot 2 |
| [Recorded.OfPlot](../../src/Allotment.Domain/Records/Recorded.cs#L42) in each plot's currency | 0.02 EUR to plot 1 and **0.01 GBP** to plot 2 |
| [Recorded.ByMonth](../../src/Allotment.Domain/Records/Recorded.cs#L119) for the whole payment displayed in GBP | 0.03 GBP, divided into 0.02 and 0.01 GBP |

D61's currency grouping gives plot 2 **0.02 GBP** in the plan. Applying it only to the plan would leave a penny of apparent underspending on that plot. Applying it to the real plot changes a historical breakdown. Q40 currently says the past will stay still.

I would use the same grouping for planned and real amounts **in the plot's own currency**, using the payment's actual amount and currency for Real. Keep a pool's single-currency view reconciled to the converted payment. State explicitly that stored bank amounts stay unchanged while derived plot figures can move. A converted view already has a separate purpose under D38.

Give the calculation the currency of every destination, including a hidden one. [PlanShare](../../src/Allotment.Domain/Planning/PlanShare.cs) currently carries just the plot id and weight. Specify a stable order for rounding between currency groups, then within each group. Test reversed input, a refund, a third plot sharing a currency and one hidden destination. The member's visible part must stay the same.

### 3. Keeping a weight can still change a private share

**Q43, D66, steps 4 and 5.** Split 30 EUR with weights 1 and 1. The hidden part is 15 EUR. Change only the visible weight to 2 and the untouched hidden weight now receives 10 EUR. Both results came from [Shares.Split](../../src/Allotment.Domain/Shares.cs).

For an editor who cannot change every destination, I would allow notes and refuse a redistribution that changes a protected allocation. Test a visible but viewer-only destination too. If the intended protection is the stored weight alone, say this explicitly and assert the resulting change in the owner's view. Either way, compare the full stored allocation on the server. Include the case where a new protected part appears after the dialog opens.

## Changes I would make to the steps

### Steps 1, 4 and 9. Make the Blazor checks repeatable

[The tests](../../tests/Allotment.Tests/Allotment.Tests.csproj) reference Services. A service test can count database commands for a query. It cannot tell how often a component calls it. Record those two measurements separately. On the isolated build, count the commands for a fresh visit to Records, switching to Rules, changing one filter and saving once. Use the same household and wait for the page to finish loading. Changing only a search term should not reload rules, offers, repeats or the whole projection.

I would split [the manual walk](code.md#steps) into three short checks, all on invented data.

1. From a sorted comparison follow a plot total, verify the plot and year, then use Back. With two similarly named plots, verify the contributing records by id after step 10.
2. Tick two rows, refresh the list, then save a **Note**. [PoolRecords](../../src/Allotment.Web/Components/Shared/PoolRecords.razor.cs#L398) deliberately keeps ticks after a note and clears them after **Explain**. Check each action separately. Compare the badge with the whole pool's unexplained count. A filtered list can have fewer rows.
3. Open **Plan this** on one of two repeating records. It works on [the repeat](../../src/Allotment.Web/Components/Shared/PoolRecords.razor.cs#L411), independently of the ticks. Change one record in another window, then save the first draft. Expect a refusal and no partial line or rule. Before step 9 check the stored outcome by reopening. After step 9 also check that the relay refreshes the list without replacing the draft.

D54 also needs a test where a record in A refers to a plot in B. Rename B's plot in the other window. [The row in A](../../src/Allotment.Web/Components/Shared/RecordRow.razor#L26) must update its label. Keep a broad refresh for changes to linked names until the notice can identify both ends.

### Step 5. Distinguish what the user saw from what is still true

- **Offer or deliberate replacement.** [LineOffers](../../src/Allotment.Domain/Records/LineOffers.cs#L74) requires an open record. [Repeats](../../src/Allotment.Domain/Records/Repeats.cs#L32) also permits spending already given to plots. A single `IsOpen` check for both would break a valid “Plan this”. Check the expected explanation and parts for the latter and guard them through the write. A change after the command's last read must still be detected. In step 5, use the relevant business fields in the write condition or lock the affected rows. `005` adds versions only in step 6. A note-only edit should survive.
- **Statement preview.** The [dialog](../../src/Allotment.Web/Components/Shared/StatementDialog.razor.cs#L143) sends the account and file. Under D55 another window may have changed which typed record a row matches. Even the same count can now mean a different match. If the proposed matches or resulting balance materially change, return a refreshed preview before storing. If nothing remains, report no change. Test a typed edit during import as well as two imports. Recheck the match at the write or have typed edits and import deletion take the same account lock.

### Step 6. Finish the upgrade and rollback checks

- **Existing rows.** The [`005` outline](code.md#the-tables-after-the-round) covers positive `None` records. An old [sign change](../../src/Allotment.Services/RecordService.cs#L308) can leave a positive payment linked to a commitment, or a negative payment linked to income. For the first case I verified that `Fits` and `IsOpen` both return false and the proposed positive-`None` repair misses it. Seed both cases in `004`. Report the mismatches and agree on repair before deployment. A repair should clear the link and set the sign-appropriate explanation together, preserving valid transfers, plot refunds, notes and import identity. Verify the expected field changes alongside row counts.
- **Parts-only conflict.** Open a two-plot line, delete one plot through [UserData](../../src/Allotment.Services/UserData.cs#L63), then save the old line. A surviving line has lost a child without an ordinary line save. Require the version to advance on that path too. Assert one conflict, a retained draft and no second notice. An unchanged save should leave the version alone.
- **Rollback.** The [rollout](code.md#how-005-reaches-the-hosted-database) correctly treats the local and hosted builds as two clients of one database. Point-in-time restore creates a separate database. [Microsoft’s Azure SQL restore guidance](https://learn.microsoft.com/en-us/azure/azure-sql/database/automated-backups-overview?view=azuresql) Add the missing switch to the restored database. Keep both clients stopped, verify the restored schema and data, select the restored database for both clients, and bring up the matching previous build. The [deployment workflow](../../.github/workflows/allotment-app.yml) deploys the app. Re-running it alone does not switch the database. Rehearse the switch on a disposable copy and define how to reconcile later writes if rollback happens after normal use resumes.

## What I could verify in the browser

The Chrome extension reached the signed-in overview. In a separate tab I followed a **Planned and real** total to Records, saw the plot and year search, returned to the same address with Back, and checked Map and Rules. This confirms the navigation part of the walk. I did not tick rows, save, import, change settings or exercise the two-window write cases.

**One addition for the visual backlog.** On the same row of [overview cards](../../src/Allotment.Web/Components/Shared/OverviewCard.razor#L28), the top figures aligned. Where a second currency added a line, the next figures and sparklines started lower than their neighbours. Align those two sections across a row on wide screens. Keep the natural height for stacked cards. I also confirmed that amount links had numeric text and a title without an explicit accessible label. The v1 suggestion still stands.

The only code I compiled and ran was the Domain code with a temporary test harness. The service, migration and concurrency checks are proposed tests. No database scripts, deployment, full build or integration tests were run. No live figures were copied into the review.