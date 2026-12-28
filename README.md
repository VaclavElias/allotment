# Allotment

Allotment is an open-source app for home, personal and self-employment finances: allot your income to what it must cover, and see the months ahead.

Money is rarely one budget. There is the home, what is personal, self-employment, perhaps a second property in another country and another currency, perhaps a partner or friends who share some of it. Allotment keeps each of these apart as a pool of its own, and still answers the two questions that span them: where does this month's income go, and what is left in six, twelve or twenty-four months if it keeps going there?

> [!NOTE]
> Allotment is at its very start. The app builds, signs in, keeps pools and their plots, planned incomes and commitments, the allotments and exchange rates, shows the months ahead of a pool, of a plot and of all pools together in a currency you pick, and keeps accounts with records typed in by hand or read from a bank's statement file, so far Lloyds Bank's and Slovenská sporiteľňa's, each record explained by the line it pays, by plots, as income or as a transfer, with rules that remember it, draws where a pool's money really went beside where the plan says it goes, sets the two against each other by plot and by month, and offers a commitment for what repeats in the records with no planned line; sharing is not built yet, and this page describes what is planned.

## The idea

- Pools - sets of money kept apart, each with its own currency and its own members: the home, personal, self-employment, a property
- Plots - the purposes inside a pool that income is allotted to: a mortgage, the bills, a refurbishment, food
- Allotments - the rules that give each plot its part of the income every month: what its bills need, a fixed amount, a percentage, or what reaches a target by a date
- The remainder - what is left of the income once every plot has its part
- The projection - the plan run forward month by month, with a saving growing towards its target and a yearly bill evened out over the year

A salary comes in. Part goes to a mortgage, part to the bills and to a future refurbishment, part to a house abroad and its upkeep in another currency, part to everyday spending, and the rest remains. Allotment is meant to show that split, month by month ahead, in whichever currency you pick.

## Planned

In this order:

- The ground - an app that builds, signs in and shows its shell, with light and dark and a colour of your own
- The plan - pools and plots, planned incomes and commitments, allotments, the projection with a chart, an overview across pools in the currency you pick, a pool shared with others, and a read-only demo with a made-up household
- The records - what really came in and went out, typed in or read from a bank's statement file, set against the plan; no connection to a bank
- Self-employment - the tax year and what is set aside for tax

Allotment adds up what you enter. It gives no financial or tax advice.

## Built with

- Blazor Web App with interactive server rendering, on .NET 11
- Bootstrap 6
- EF Core on SQL Server, with LocalDB in development
- Sign-in with Google, on cookie authentication, and a development sign-in for a local run; a sign-in with Microsoft is prepared and has no registration yet

## Run it

With the .NET 11 SDK and SQL Server LocalDB:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "CREATE DATABASE Allotment"
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "ALTER DATABASE Allotment SET READ_COMMITTED_SNAPSHOT ON"
sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\001-initial.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\002-pools-and-plan.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\003-records.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\004-account-balance-day.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\005-bank-accounts-and-versions.sql
dotnet run --project src/Allotment.Web --launch-profile http
```

Then open http://localhost:5210 and choose "Sign in as the local developer".

The second line makes the database read as Azure SQL does, where the option is on from the start: a read takes no lock, so it does not wait behind a change and cannot hold up one. Without it Allotment works, and two changes of one bank account's records at the same moment can end with one of them refused by SQL Server.

Allotment starts from the foundation of [Mortar](https://github.com/VaclavElias/mortar), its sibling project, as a copy that goes its own way.

## Contributing

The project is too young for outside contributions to land smoothly, but issues and ideas are welcome. Commit messages follow [.github/git-commit-instructions.md](.github/git-commit-instructions.md).

## Licence

[MIT](LICENSE)