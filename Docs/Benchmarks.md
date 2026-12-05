## Engine Performance Benchmark

| Version | Optimization                | Nodes      | Time         | Speedup |
|---------|-----------------------------|-----------:|-------------:|--------:|
| V1.0    | Exhaustive Negamax          | 48,463,773 | 12,843.23 ms |   1.00x |
| V2.0    | Alpha-beta pruning          |  2,263,253 |    682.35 ms |  18.82x |
| V2.1    | Capture-first               |    306,947 |    134.54 ms |  95.46x |
| V2.2    | Incremental evaluation      |    306,947 |    125.02 ms | 102.73x |
| V2.3    | 16-bit Move                 |    306,947 |    114.72 ms | 111.95x |
| V3.0    | Tapered positional eval.    |    543,908 |    202.40 ms |  63.45x |
| V3.1    | Quiescence search           | 20,587,100 | 13,768.43 ms |   0.93x |
- **Test positions:** 57
- **Search depth:** 4 plies
- **Build configuration:** Release
- **Runtime:** .NET 11
- **Threads:** 1
- **Warm-up:** Enabled
- **Random move selection:** Disabled