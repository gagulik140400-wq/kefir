# Impact Lab // Polygon 17

Interactive Unity lab for real-time, reversible mesh deformation and bounded replay.

- Unity `6000.3.17f1`; Universal Render Pipeline `17.3.0`.
- Five visually and geometrically distinct targets with data-driven material profiles.
- Four weapons: pistol, pump shotgun, sniper rifle and grenade launcher.
- Bullet, strong-collision and explosion impacts share one `ImpactData` receiver pipeline.
- Instance-owned runtime meshes support deformation, current/all restore and a Replay Slider with projectile ghosts.

Open `Assets/ImpactLab/Scenes/Bootstrap.unity` and press Play; it loads `Polygon17`.

Controls: `WASD` move, mouse look, LMB fire, RMB aim, `R` reload, `1–4` or wheel weapon, `Q`/`E` target, `F`/`Shift+F` restore, `P` pause and `Tab` HUD. Replay transport is mouse-operated.

Final acceptance: Project Validator `0` errors / `0` warnings, EditMode `207/207`, PlayMode `83/83`. A Windows x64 non-development Release build was smoke-tested from `Builds/Windows/Kefir`.

Replay is a bounded deterministic presentation layer: it does not branch history or rewind the camera, NPCs or full PhysX state. The current Windows release uses Mono; IL2CPP and long-session target-hardware p95/p99 profiling remain outside this release gate. Full evidence is in [PROJECT_STATE.md](Assets/ImpactLab/Docs/PROJECT_STATE.md).

Third-party provenance and retained notices: [THIRD_PARTY_ASSETS.md](Assets/ImpactLab/Docs/THIRD_PARTY_ASSETS.md). First-party code is not assigned a separate open-source license by this repository.
