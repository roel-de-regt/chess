## Engine Performance Benchmark

| Version | Improvement                   | Total nodes | Time (ms) | Speedup |
|---------|-------------------------------|------------:|----------:|--------:|
| V1.0    | Exhaustive Negamax            |  48,463,773 | 12,843.23 |   1.00x |
| V2.0    | Alpha-beta pruning            |   2,263,253 |    682.35 |  18.82x |
| V2.1    | Capture-first ordering        |     306,947 |    134.54 |  95.46x |
| V2.2    | Incremental evaluation        |     306,947 |    125.02 | 102.73x |
| V2.3    | 16-bit Move                   |     306,947 |    114.72 | 111.95x |
| V3.0    | Tapered positional evaluation |     543,908 |    202.40 |  63.45x |
| V3.1    | Quiescence search (buggy)      |  20,587,100 | 13,768.43 |   0.93x |
| V3.1.1  | Corrected quiescence search   |   4,643,721 |  2,720.15 |   4.72x |

| Version | Regular nodes | Quiescence nodes | Total nodes | Max ply | Time (ms) |
|---------|--------------:|-----------------:|------------:|--------:|----------:|
| V3.1    |       733,184 |       19,853,916 |  20,587,100 | Invalid | 15,129.62 |
| V3.1.1  |       691,812 |        3,951,909 |   4,643,721 |      36 |  2,720.15 |
- **Test positions:** 57
- **Search depth:** 4 plies
- **Build configuration:** Release
- **Runtime:** .NET 11
- **Threads:** 1
- **Warm-up:** Enabled
- **Random move selection:** Disabled