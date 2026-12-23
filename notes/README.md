# Notes

Working documents for the maintainer and for AI sessions: what waits on a decision, what is planned, and what is done. Nothing here is user documentation; what a user needs belongs in the root `README.md`.

Links run one way, from here outwards: source code and the README do not cite a page in this folder.

The folder is public. No real figures, no real bank statement and no secret go in it.

## What is where

| Path | Holds | Lifetime |
|---|---|---|
| [`now.md`](now.md) | **Open this first.** What waits on the maintainer, the roadmap by milestone, and what is done | Ongoing |
| [`plans/`](plans) | One document per piece of planned work, settled before building | Reduced to what is open when the work lands |
| [`plans/foundation.md`](plans/foundation.md) | The concept, the words, the domain model, the numbered decisions, what comes from Mortar and the open questions | Until the first milestones are built |
| [`plans/m1.md`](plans/m1.md) | Milestone M1, the plan: the foundation's questions settled, the decisions D22 to D38, the model, how a month is worked out, the pages, the steps and the questions Q11 to Q18 | Until M1 is built |
| [`plans/m2.md`](plans/m2.md) | Milestone M2, the records: the decisions D39 to D49, the model, the pages, the steps and the questions Q19 to Q28 | Until M2 is built |

## How to use them

- Start a session from `now.md`; follow its link to the plan that owns the work.
- A new piece of work gets a plan in `plans/` first: the goal, the decisions, the open questions, the steps.
- When work lands, update `now.md` and the plan in the same change, with the validation actually performed.
- A row added to this table when a page is added keeps the folder readable.