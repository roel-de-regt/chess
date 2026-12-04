## Positional evaluation after 1. e4 — Quiescence search

All scores are in centipawns from Black's perspective.
Search depth is expressed in plies.

| Depth | Score without QS | Nodes without QS | Move without QS | Score with QS | Nodes with QS | Move with QS | Node factor |
|------:|-----------------:|-----------------:|-----------------|--------------:|--------------:|--------------|------------:|
|     1 |              +10 |               20 | Nf6             |           +10 |            42 | Nf6          |       2.10x |
|     2 |              -40 |              303 | Nf6             |           -40 |           751 | Nc6          |       2.48x |
|     3 |              +55 |            2,576 | Nf6             |           +10 |         6,180 | Nf6          |       2.40x |
|     4 |              -70 |           34,159 | Nc6             |           -35 |        89,443 | Nf6          |       2.62x |
|     5 |              +90 |          248,400 | Nc6             |             0 |       551,427 | e5           |       2.22x |
|     6 |              -95 |        2,280,135 | d5              |           -25 |    15,004,790 | Nc6          |       6.58x |

Quiescence search substantially reduces the odd-even effect
in the positional evaluator.

The evaluation swing between depths 5 and 6 decreases
from 185 to 25 centipawns, a reduction of 86.5%.

Unlike the material-only evaluator, the positional evaluator
retains some oscillation due to positional differences and
the remaining limitations of the search horizon.