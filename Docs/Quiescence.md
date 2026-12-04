## Odd-even effect before quiescence search

| Depth transition | Material score change | Positional score change |
|------------------|----------------------:|------------------------:|
| 1 → 2            |                     0 |                     -50 |
| 2 → 3            |                     0 |                     +95 |
| 3 → 4            |                  -100 |                    -125 |
| 4 → 5            |                  +200 |                    +160 |
| 5 → 6            |                  -200 |                    -185 |

Both evaluators exhibit a pronounced odd-even effect at
greater search depths. This suggests that the primary cause
is the search horizon rather than the positional evaluation
function.

These results serve as a baseline for measuring the effect
of introducing quiescence search.