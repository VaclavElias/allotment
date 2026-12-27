# Notes

Working documents for the maintainer and for AI sessions: what waits on a decision, what is planned, and what is done. Nothing here is user documentation; what a user needs belongs in the root `README.md`.

Links run one way, from here outwards: source code and the README do not cite a page in this folder.

The folder is public. No real figures, no real bank statement and no secret go in it.

## What is where

| Path | Holds | Lifetime |
|---|---|---|
| [`now.md`](now.md) | **Open this first.** Where the work stands, what waits on the maintainer, the roadmap by milestone with what is built in a line and what is open under it, and what is done, a line or two a day | Ongoing |
| [`plans/`](plans) | One document per piece of planned work, settled before building | Reduced to what is open when the work lands |
| [`plans/foundation.md`](plans/foundation.md) | The concept, the words, the domain model, the decisions D1 to D21, what comes from Mortar, with the park and the mark, and the questions Q1 to Q10 | Kept: the words and the decisions are cited from everywhere |
| [`plans/m1.md`](plans/m1.md) | Milestone M1, the plan: the foundation's questions settled, the decisions D22 to D38, the model, how a month is worked out, the pages, the steps, of which 9 and 10 are open, what the built steps settled beyond the plan, and the questions Q11 to Q18 | Until M1 is built |
| [`plans/m2.md`](plans/m2.md) | Milestone M2, the records: the decisions D39 to D49, the model, the pages, the steps, of which 7 and 8 are open, the questions Q19 to Q28, and of the built steps what they settled beyond the plan, what real statements showed and what is still open | Until M2 is built |
| [`plans/visual.md`](plans/visual.md) | The look: what a look at every page found beside Mortar, the questions Q29 to Q33 as they were answered, the round as built, and the small things it left | Until those are mended or dropped |
| [`plans/code.md`](plans/code.md) | The round over the code, the logic and the tables: what a survey of every project found beside Mortar, the decisions D50 to D67, the tables after it, eleven steps, the questions Q34 to Q46, all answered, what became of each point of the two reviews, and of the built steps, so far steps 1 and 2, what they settled and what they left | Until the round is built |
| [`plans/code-review-v1.md`](plans/code-review-v1.md) | A review of the code plan by another model, of 2026-12-26, at the maintainer's request; merged into the plan on 2026-12-27 | Until the maintainer deletes it |
| [`plans/code-review-v2.md`](plans/code-review-v2.md) | Second review of the revised code plan, 2026-12-27. Covers shared projections, currency rounding, the Records tab and the upgrade checks. | Until the maintainer deletes it |

## How to use them

- Start a session from `now.md`; follow its link to the plan that owns the work.
- A new piece of work gets a plan in `plans/` first: the goal, the decisions, the open questions, the steps.
- When work lands, update `now.md` and the plan in the same change, with the validation actually performed.
- Keep `now.md` short. A piece of work that waits on review has a line of its own in "Done", with what was validated; once it is committed it is folded into its day's line, and the roadmap says a milestone's built steps in one line.
- A plan says what was decided and what is open, not what the code is: that is in the instructions and in the code. A built step leaves in its plan only what it settled beyond the plan and what it left.
- A row added to this table when a page is added keeps the folder readable.