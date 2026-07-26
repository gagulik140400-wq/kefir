# Impact Lab // Polygon 17 — performance report

Date: 2026-07-26. Unity `6000.3.17f1`, PlayMode Test Runner, authored `Polygon17` and `PerformanceLab` only. This is Editor/batch measurement evidence, not a standalone-player or hardware sign-off.

## Warmed measurements

`Stage32ProductionProfilePlayModeTests` warmed Polygon17 for 120 frames and sampled 90 frames; PerformanceLab warmed for 90 frames and sampled 90 frames. `GC Allocated In Frame` was read with `ProfilerRecorder`; frame time uses actual `Time.unscaledDeltaTime` samples.

| Workload | Actual result |
|---|---:|
| Polygon17 average frame time / derived FPS | `1.0003 ms` / `999.65` |
| Polygon17 peak GC allocation per sampled frame | `774 B` |
| One dent: partial-normal solve / mesh upload | `3,411 ticks` (`0.3411 ms`) / `124 ticks` (`0.0124 ms`) |
| Ten-pellet shotgun batch | `1` normal solve, `1` mesh upload, `0` static-proxy recooks |
| Authored grenade explosion call | `1.4860 ms` |
| Replay seek to retained start | `4.2014 ms` |
| PerformanceLab average frame time / derived FPS | `0.6813 ms` / `1467.85` |
| PerformanceLab peak GC allocation per sampled frame | `722 B` |
| MeshCollider recook | `0` on the sampled authored paths: Polygon17 uses `StaticProxy`; no synthetic dynamic mesh was introduced merely to manufacture a cook timing. |

Stopwatch frequency was `10,000,000` ticks/s. No synthetic 10k/30k/100k meshes, Jobs, Burst or new packages were used. The profile assertion verifies the production batching contract: a target receives one mesh upload for the tick, shotgun pellets do not split normal/collider work, and replay slider seek stays on the existing coalesced collider path.

These high derived FPS values are the actual uncapped Test Runner frame deltas, not a display-refresh claim. Standalone/IL2CPP hardware profiling remains a separate release gate.
