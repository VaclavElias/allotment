# Notes

Working documents for the maintainer and for AI sessions: what waits on a decision, what is decided, and what is done. Nothing here is user documentation; what a user needs belongs in the root `README.md` and in the app's guide.

Links run one way, from here outwards: source code and the README do not cite a page in this folder. The code cites a decision by its number alone, as in D61, and `decisions.md` keeps the numbers.

The folder is public. No real figures, no real bank statement and no secret go in it.

## What is where

| Path | Holds | Lifetime |
|---|---|---|
| [`now.md`](now.md) | **Open this first.** What waits on the maintainer, the roadmap, and what is done, a line each | Ongoing |
| [`decisions.md`](decisions.md) | What is decided and cannot be read from the code: the words, the decisions D1 to D67 and the answers that are cited, what is agreed for work that is not built, why a few things are as they are, what was decided against, and the known gaps | Ongoing |
| `plans/` | The plan of a piece of work while it is in hand, settled before building; the folder is not there while there is none | Deleted when the work lands |

## How to use them

- Start a session from `now.md`, and read `decisions.md` before proposing a change of direction.
- A piece of work that needs deciding first gets a plan in `plans/`: the goal, the decisions, the open questions, the steps. A decision gets the next number and keeps it.
- When work lands, update `now.md` in the same change, with the validation actually performed. Move what stays true beside the code or into the instructions, put what is decided and still not built, and what was left, in `decisions.md`, and delete the plan. The story of finished work is in the commits.
- Keep `now.md` short: work that waits on review is in "Waiting on you", with what was checked; once it is committed it is a line in "Done".