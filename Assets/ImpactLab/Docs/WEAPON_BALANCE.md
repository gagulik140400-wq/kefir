# IMPACT LAB // POLYGON 17 — Weapon Balance

## Pistol reference pass (Stage 18)

`WD_Pistol` is the reference firearm used to validate the complete runtime path. Values are SI
unless noted otherwise.

| Parameter | Value |
|---|---:|
| Stable ID / mode | `1701` / SemiAutomatic |
| Cadence | `300 RPM` |
| Magazine / reserve | `12 / 60` |
| Reload / equip | `1.35 s / 0.18 s` |
| Projectiles per trigger edge | `1` |
| Muzzle velocity | `260 m/s` |
| Projectile mass | `0.009 kg` |
| Physical muzzle energy | `304.2 J` |
| Deformation energy multiplier / effective energy | `2.4 / 730.08 J` |
| Requested impact radius | `0.095 m` |
| Deterministic spread half-angle | `0.08°`, SimulationEvent seed |
| Gravity / linear drag | `1.0 / 0.002 s⁻¹` |
| Lifetime / range | `3 s / 500 m` |
| Recoil | `0.021 m`, `3.2°`, return `0.78 m/s` |
| Aim FOV | `55°` |

The physical projectile remains the Stage 16 `PV_PistolBullet` with a pooled head visual and
tracer. It spawns at factual `Muzzle`, converges toward the camera aim point, and is never replaced
by hitscan. `MuzzleFlashAnchor` and `ShellEject` drive fixed-capacity first-party presentation
pools. Fire uses Kenney `impactTin_medium_000.ogg`; reload uses Kenney
`switch_001.ogg`. Both sources were already approved and documented as CC0 in
`THIRD_PARTY_ASSETS.md`; Stage 18 added no download.

## Identical fixed-seed response on five profiles

The table is the direct `ImpactResponseCalculator` result for the same `730.08 J`,
`0.095 m`, seed `180018` Pistol impact. Radius/depth differences come from profile
hardness, radius/depth multipliers, falloff, noise, rim and anisotropy—not from a cosmetic effect.

| Target profile | q | Response radius | Response depth | Character |
|---|---:|---:|---:|---|
| Basalt | `0.447880` | `0.054041 m` | `0.007659 m` | compact, sharp, noisy |
| Concrete | `0.529013` | `0.079461 m` | `0.019097 m` | granular linear crush |
| Soft Sandbag | `0.941941` | `0.142912 m` | `0.073377 m` | broad, deep, partially recoverable |
| Steel | `0.634808` | `0.128675 m` | `0.033169 m` | broad smooth plastic dent with rim |
| Wood | `0.820241` | `0.077435 m` | `0.015585 m` | narrow anisotropic grain response |

All responses remain local relative to the production target dimensions. `StaticProxy` remains
the production collider compromise: geometry and lighting follow the visual runtime mesh, while
primitive collision proxies do not reproduce every millimetre of a dent.

## Sniper Rifle detailed pass (Stage 19)

`WD_SniperRifle` is the long-range reference for a small physical projectile with a high-energy
swept hit. It remains a real pooled projectile and uses the same `IImpactReceiver` path as Pistol;
the scope and bolt are presentation, not an alternate simulation.

| Parameter | Value |
|---|---:|
| Stable ID / mode | `1703` / SemiAutomatic |
| Cadence / bolt cycle | `40 RPM / 1.5 s` |
| Magazine / reserve | `5 / 25` |
| Reload / equip | `2.35 s / 0.34 s` |
| Projectiles per trigger edge | `1` |
| Muzzle velocity | `900 m/s` |
| Projectile mass | `0.0113 kg` |
| Physical and effective muzzle energy | `4576.5 J` |
| Requested deformation radius | `0.11 m` |
| Physical sweep radius | `0.0025 m` |
| Deterministic spread half-angle | `0.02°`, StableWeaponSequence seed |
| Gravity / linear drag | `1.0 / 0.001 s⁻¹` |
| Lifetime / range | `4 s / 1500 m` |
| Weapon recoil | `0.072 m`, `11°`, return `0.42 m/s` |
| Camera recoil | `5.2°`, recovery `8°/s` |
| Scope aim | `24°` FOV, `0.22 s` transition |
| Tracer persistence | `0.002 s` |

The physical radius is intentionally independent of the visible bullet head and tracer. The
`PerformanceLab / Stage19 Sniper Thin Surface Lane` uses a static primitive relay exactly
`0.002 m` thick to exercise the previous→current swept query at `900 m/s`; it is not a larger
hidden collision projectile. `Polygon17 / Stage19 Sniper Long Range` places the aim origin and
production steel target at a factual horizontal separation of `120 m`.

The normal demonstration runs at `DemonstrationSpeedScale=1`. A controlled `0.1×` observation
uses the same fixed-tick trajectory and swept collision path with a smaller local ballistic step;
it is never a hitscan replacement and is not a performance benchmark because it requires more
ticks to cover the same distance. Existing stable projectile handle, previous/current states and
terminal `ProjectileSample` make the shot ready for a future replay recorder, but Stage 19 does
not claim that recorder or playback storage exists.

## Identical fixed-seed Sniper response on five profiles

The table is the direct profile-response audit for the same `4576.5 J`, `0.11 m` Sniper input.
The same energy/radius/seed is used for every row; the profile alone produces the distinct shape.

| Target profile | q | Response radius | Response depth | Character |
|---|---:|---:|---:|---|
| Basalt | `0.835661` | `0.085473 m` | `0.016546 m` | compact brittle high-energy mark |
| Concrete | `0.875634` | `0.118373 m` | `0.036601 m` | granular crush with a broader closure |
| Soft Sandbag | `0.990263` | `0.169668 m` | `0.089322 m` | broad, deep, partially recoverable |
| Steel | `0.915941` | `0.178968 m` | `0.055414 m` | wide smooth plastic dent with rim |
| Wood | `0.966220` | `0.097314 m` | `0.021257 m` | narrower anisotropic grain response |

The scope is a pre-authored non-interactive ScreenSpaceOverlay over the existing world camera.
It creates no second camera, simulation or `AudioListener`. The first-party procedural bolt
overlay supplies readable cycle motion without editing the approved source prefab; the imported
Sniper mesh itself remains monolithic, so this is an explicit visual compromise rather than a
claim that a real source bolt was separated. The current scope texture is authored at `960×540`
(`16:9`), and non-16:9 aspect acceptance remains a separate visual check. The reused fire/reload
audio also still requires physical-device level audition. Stage 19 deliberately reuses the
already-warmed Pistol muzzle-flash and casing visual families instead of introducing per-shot
allocation or unlicensed content. The casing is emitted with the accepted shot, not delayed to
the procedural bolt-extraction phase; Sniper-specific feedback art/timing remains an explicit
presentation limitation.

## Pump Shotgun detailed pass (Stage 20, verified)

`WD_Shotgun` is authored as a short-range physical-pellet weapon. One accepted semi-automatic
trigger transaction consumes one shell and requests ten independent prewarmed projectile slots;
it is not a cone of impact raycasts.

| Parameter | Authored value |
|---|---:|
| Stable ID / mode | `1702` / SemiAutomatic |
| Cadence / nominal cycle | `70 RPM / 0.857143 s` |
| Tube / reserve | `6 / 30` |
| Reload / mode / equip | `0.62 s per shell / PerShell / 0.28 s` |
| Physical pellets per trigger edge | `10` |
| Muzzle velocity | `320 m/s` |
| Projectile mass | `0.0032 kg` per pellet |
| Physical muzzle energy | `163.84 J` per pellet / `1638.4 J` nominal full shell |
| Deformation energy multiplier | `0.72` |
| Effective deformation energy | `117.9648 J` per pellet / `1179.648 J` nominal full shell |
| Definition / effective requested radius | `0.045 m / 0.0405 m` after `0.9` multiplier |
| Physical sweep radius | `0.003 m` |
| Deterministic spread half-angle | `2.75°`, SimulationEvent shot seed + per-pellet derived seed |
| Gravity / linear drag | `1.0 / 0.035 s⁻¹` |
| Lifetime / range | `0.55 s / 45 m` |
| Weapon recoil | `0.09 m`, `13°`, return `0.48 m/s` |
| Camera recoil | `3.8°`, recovery `13°/s` |
| Aim | `56°` FOV, `0.13 s` transition |
| Procedural pump travel | `0.105 m` |
| Pellet presentation | `0.012 m` visual head; `0.025 s` trail, width `0.0045→0.0005 m`, start alpha `0.46` |

The aggregate energy rows are arithmetic context only. The solver receives ten ordered per-pellet
impacts and applies the profile cumulative clamp after the complete same-tick batch; it does not
replace them with one `1179.648 J` mega-impact. A `FireRequest` retains one shot seed, while each
pellet derives its own non-zero seed and immutable replay identity
`(WeaponId, ShotSequence, PelletIndex, PelletSeed)`. Thus spread, trajectories and impact samples
remain individually recordable even though one target uploads geometry once.

The following values are a direct analytical `ImpactResponseCalculator` check for one
`117.9648 J`, `0.0405 m` pellet before overlap, rim/noise sampling, mesh density, triangle backoff
and cumulative batch clamp. They are not measured Unity deformation or a claim that all ten pellets
hit one target.

| Target profile | q | Response radius | Response depth | Intended character |
|---|---:|---:|---:|---|
| Basalt | `0.115883` | `0.011719 m` | `0.000845 m` | compact, rigid, noisy pellet mark |
| Concrete | `0.153607` | `0.018254 m` | `0.002364 m` | granular local crush |
| Soft Sandbag | `0.723867` | `0.053409 m` | `0.024040 m` | broad/deep overlapping response |
| Steel | `0.219280` | `0.032241 m` | `0.004884 m` | smooth local dent with rim |
| Wood | `0.424388` | `0.023745 m` | `0.003438 m` | anisotropic grain response |

The projectile family owns `64` fixed prewarmed slots. A normal shell performs a ten-slot
capacity preflight and cannot grow the pool at runtime. Short `0.55 s / 45 m` termination and
`70 RPM` cadence are part of the concurrency budget, not proof that exhaustion is impossible in
slow observation or stress workloads. Pump motion and per-shell transfer use clock-normalized
state progress; no Animation Event owns ammo or cadence. Current authoring reuses the already
approved pooled flash/shell families, uses the approved Kenney
`impactSoft_heavy_002.ogg`/`switch_001.ogg` clips, and keeps the imported Pump Shotgun candidate
immutable.

Stage 20 Unity verification confirms the authored values and physical path. The fixed-seed
PlayMode fixture observes exactly `10` requested/spawned/hit/returned pellets, one target mesh
batch, one positions upload, one dirty-normal solve/upload, `0` `StaticProxy` recooks and
`1…4` coalesced effect emitters. A second warmed trigger leaves projectile object count unchanged
and reports `0` current-thread managed bytes for the trigger transaction. Real captures confirm
ten separated short tracers/heads and the Polygon17/PerformanceLab authored lanes. These are
functional Editor results, not standalone full-frame GC, p95/p99 or GPU measurements.

## Grenade Launcher detailed pass (Stage 21 verified functional baseline)

`WD_GrenadeLauncher` is the low-velocity physical-shell reference for the common synchronous
`ExplosionService`. The values below are the verified serialized Stage 21 baseline: two-pass
authoring/validation, targeted/full Unity suites and rendered viewmodel/safe-zone captures passed.
Exact commands, counts and evidence hashes are recorded in `PROJECT_STATE.md`.

| Parameter | Canonical Stage 21 value |
|---|---:|
| Stable ID / mode | `1704` / SemiAutomatic |
| Cadence / nominal cycle | `24 RPM / 2.5 s` |
| Magazine / reserve | `1 / 10` |
| Reload / mode / equip | `2.35 s / Magazine / 0.38 s` |
| Physical shells per trigger edge | `1` |
| Muzzle velocity | `32 m/s` |
| Projectile mass | `0.23 kg` |
| Physical muzzle energy | `117.76 J` |
| Gravity / linear drag | `1.0 / 0.04 s⁻¹` |
| Lifetime / range | `2.4 s / 80 m` |
| Physical sweep radius | `0.024 m` |
| Deterministic spread half-angle | `0.15°`, StableWeaponSequence seed |
| Fuse / detonation | `2.25 s / ContactOrFuse` |
| Minimum qualifying contact speed | `2 m/s` |
| Authored bounce count | `0` |
| Reusable FuseOnly bounce bounds | `0…2`, restitution `0.42`, friction `0.2` |
| Visual spin | `720°/s` on pooled `SpinRoot` |
| Blast radius / peak explicit energy | `4.25 m / 2400 J` |
| Blast falloff | exponent `1` (linear) |
| Requested local deformation footprint | `0.24 m` |
| Propagation velocity used by explicit-energy impact | `40 m/s` |
| Maximum allowed Rigidbody impulse | `120 N·s`, additionally gated by explicit layer mask |
| Weapon recoil | `0.105 m`, `14°`, return `0.38 m/s` |
| Camera recoil | `4.5°`, recovery `11°/s` |
| Aim | `55°` FOV, `0.16 s` transition |
| Procedural breech travel / lift | `0.09 m / 38°` |
| Explosion presentation capacity | `8` prewarmed VFX/audio instances |

Physical muzzle energy is trajectory context only; it is not silently multiplied into blast
deformation. The explosion producer intentionally supplies explicit radial energy

`E(d) = 2400 × max(0, 1 - d / 4.25) J`

for visible, unique receivers inside the radius. Strict occlusion gives zero request. Several
child colliders of one logical receiver still yield at most one `ImpactKind.Explosion`, while
different receivers can each receive their own distance-scaled event. Each target's
`DeformationProfile` remains authoritative for response shape, cumulative displacement caps and
triangle safety; Grenade tuning does not introduce fracture or topology changes.

The authored gameplay rule has no bounce: the first qualifying swept contact detonates, otherwise
the exact fuse endpoint does. `FuseOnly` with at most two analytic bounces is a reusable stress
policy, not the production launcher balance, and never adds a projectile `Rigidbody`. Stable
slot/activation/fire identity, previous/current flight state, spin/bounce/detonation sample state
and the single terminal `ExplosionEvent` form the future replay boundary. Explosion VFX/audio use
the fixed pool and Rigidbody force remains disabled by the canonical zero allow-mask until a scene
explicitly opts a safe layer in.

`ImpactLabStage21GrenadeSetup` authors a separate `Polygon17 / Stage21 Grenade Blast Zone`
with a `13.5 m` firing mark, `4.25 m` footprint, backstop and containment berms. The scene was
regenerated by the idempotent tool and both the zone and actual floating viewmodel were rendered
and inspected. Functional checks passed; standalone performance and physical audio/input audition
remain open.

## Tuning guardrails

- Keep Pistol at exactly one projectile per accepted semi-auto trigger edge.
- Keep Sniper at one projectile per accepted trigger, a `1.5 s` cycle and a small
  `0.0025 m` physical sweep radius; tune the visible head/tracer separately.
- Keep Pump Shotgun at one shell and ten physical pellets per accepted trigger; do not replace
  trajectories with a cone of impact raycasts or fold ten identities into one projectile.
- Preserve per-tick post-batch clamp and one normals/upload gate. Spread/energy/radius tuning must
  not reintroduce per-pellet Mesh commits, effects beyond the bounded cluster policy or collider
  recooks.
- A balance change must preserve the five-profile response-math distinctness test. The detailed
  weapon stages do not automate every live production-mesh combination, so a topology/balance
  change must additionally require non-zero affected vertices in the production pipeline/manual
  five-target matrix before acceptance.
- Do not increase visual size by changing physical radius. Tune projectile mesh/tracer separately.
- Do not move spawn to the camera. Near-muzzle obstruction must continue to fail closed.
- Do not replace fixed pools with per-shot `Instantiate`, particle stop-action destruction, or
  temporary audio GameObjects.
- Pistol and Sniper rows are verified Stage 18/19 baselines. Shotgun rows are the verified Stage 20
  baseline. Grenade Launcher is the verified Stage 21 functional baseline after serialized setup
  validation, contact/fuse/occlusion/dedup/multi-target/reuse tests and a real safe-zone visual
  pass. Future changes must rerun those gates. Do not trade the `0.024 m` physical radius for presentation size,
  increase blast footprint to hide mesh density, enable uncontrolled Rigidbody bounce, bypass
  strict occlusion or broaden the Rigidbody force allow-mask implicitly.
