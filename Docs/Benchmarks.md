## Engine Performance Benchmark

| Version | Improvement                   | Total nodes | Time (ms) | Speedup |
|---------|-------------------------------|------------:|----------:|--------:|
| V1.0    | Exhaustive Negamax            |  48,463,773 | 12,843.23 |   1.00x |
| V2.0    | Alpha-beta pruning            |   2,263,253 |    682.35 |  18.82x |
| V2.1    | Capture-first ordering        |     306,947 |    134.54 |  95.46x |
| V2.2    | Incremental evaluation        |     306,947 |    125.02 | 102.73x |
| V2.3    | 16-bit Move                   |     306,947 |    114.72 | 111.95x |
| V3.0    | Tapered positional evaluation |     543,908 |    202.40 |  63.45x |
| V3.1    | Quiescence search (buggy)     |  20,587,100 | 13,768.43 |   0.93x |
| V3.1.1  | Corrected quiescence search   |   4,643,721 |  2,720.15 |   4.72x |
| V3.2    | Transposition table           |   4,308,640 |  2,618.17 |   4.91x |
| V3.3    | Preferred move ordering       |   4,304,605 |  2,741.44 |   4.68x |
| V3.4    | Quiescence caching            |   3,330,354 |  2,177.67 |   5.90x |
| V3.4.1  | Depth-preferred replacement   |   3,321,911 |  2,116.00 |   6.07x |

| Version | Regular nodes | Quiescence nodes | Total nodes | Max ply | Time (ms) |
|---------|--------------:|-----------------:|------------:|--------:|----------:|
| V3.1    |       733,184 |       19,853,916 |  20,587,100 | Invalid | 15,129.62 |
| V3.1.1  |       691,812 |        3,951,909 |   4,643,721 |      36 |  2,720.15 |
| V3.2    |       654,183 |        3,654,457 |   4,308,640 |      36 |  2,618.17 |
| V3.3    |       653,533 |        3,651,072 |   4,304,605 |      36 |  2,741.44 |
| V3.4    |       655,993 |        2,674,361 |   3,330,354 |      36 |  2,177.67 |
| V3.4.1  |       654,843 |        2,667,068 |   3,321,911 |      36 |  2,116.00 |

- **Search depth:** 4 plies
- **Build configuration:** Release
- **Runtime:** .NET 11
- **Threads:** 1
- **Warm-up:** Enabled
- **Random move selection:** Disabled
  
Game benchmarks

| Version | Configuration             | Depth | Regular nodes | Quiescence nodes | Total nodes | Time (ms) |
|---------|---------------------------|------:|--------------:|-----------------:|------------:|----------:|
| V3.4.1  | New engine per move       |     6 |     9,873,745 |       56,554,091 |  66,427,836 | 48,441.04 |
| V3.4.2  | Persistent TT with aging  |     6 |     9,297,098 |       54,002,448 |  63,299,546 | 44,607.97 |
| V3.4.3  | Four-entry buckets        |     6 |     8,234,868 |       47,911,269 |  56,146,137 | 41,386.62 |
| V3.4.4  | Eight-entry buckets       |     6 |     7,739,865 |       44,509,939 |  52,249,804 | 39,087.80 |
| V3.4.5  | 32 MiB table              |     6 |     7,633,464 |       43,623,707 |  51,257,171 | 38,798.11 |
| V3.4.6  | 64 MiB table              |     6 |     7,242,363 |       38,402,378 |  45,644,741 | 34,477.48 |
| V3.5    | Iterative deepening       |     6 |     4,610,677 |       17,362,984 |  21,973,661 | 15,828.24 |
| V3.5.1  | Root ordering & mate exit |     6 |     3,279,126 |        9,606,704 |  12,885,830 |  9,368.18 |