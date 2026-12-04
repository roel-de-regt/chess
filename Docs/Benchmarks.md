## Engine Performance Benchmark

| Version | Optimization           | Nodes      | Time         | Speedup |
|---------|------------------------|-----------:|-------------:|--------:|
| V1.0    | Exhaustive Negamax     | 48,463,773 | 12,843.23 ms |   1.00× |
| V2.0    | Alpha-beta pruning     |  2,263,253 |    682.35 ms |  18.82× |
| V2.1    | Capture-first          |    306,947 |    134.54 ms |  95.46× |
| V2.2    | Incremental evaluation |    306,947 |    125.02 ms | 102.73× |
| V2.3    | 16-bit Move            |    306,947 |    114.72 ms | 111.95× |

- **Test positions:** 57
- **Search depth:** 4 plies
- **Build configuration:** Release
- **Runtime:** .NET 11
- **Threads:** 1
- **Warm-up:** Enabled
- **Random move selection:** Disabled