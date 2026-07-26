# IMPACT LAB // POLYGON 17 — performance budget v1

Статус: **целевые бюджеты, не измеренные результаты**  
Дата актуализации: 2026-07-26

## Принцип честности

Ни одна целевая цифра ниже не означает, что проект уже её достиг. К deformation/collider/player foundation добавлены central projectile pool, четыре definitions с суммарным warm budget `128`, fixed-tick analytic integration, bounded swept query, overflow/lifecycle counters и именованные ProfilerMarkers. Stage 18 Pistol, Stage 19 Sniper, Stage 20 Pump Shotgun и Stage 21 Grenade/Explosion дают проверенные functional reference workloads. Stage 22 добавляет production-layout reference scene, five-slot persistent gallery и bounded lighting/physics policy; Stage 23 — один bounded gameplay HUD, exact generation-cached metrics и logical gallery restore; Stage 24 — fixed material/weapon presentation pools, resettable audio/VFX и replay/scrubbing suppression. Фактические authoring/test/render results записываются только в `PROJECT_STATE.md`. Ни structural validator, ни editor render являются standalone performance capture. Replay recorder также отсутствует; фактические FPS, CPU/GPU time, draw calls/overdraw, Canvas rebuild, full-frame steady-state GC, worst-case explosion queries/effects/forces, PhysX cooking cost, runtime-mesh memory, audio voice/mixer cost и replay memory не измерялись. Запись «passed» для target-hardware budget допустима только вместе с raw capture, build configuration, hardware и методикой.

## Базовая тестовая машина

| Компонент | Подтверждённое значение |
|---|---|
| OS | Windows 11 Home Single Language, `10.0.22631`, build `22631` |
| CPU | Intel Core i7-12700H, 14 cores / 20 logical processors |
| GPU | Intel Iris Xe Graphics, driver `31.0.101.3358`; WMI сообщает 1 GiB adapter memory, shared-memory поведение отдельно не интерпретируется |
| RAM | 15.73 GiB visible |
| Editor | Unity `6000.3.17f1` (`cf0352b38e81`) |
| Pipeline | URP `17.3.0`, PC pipeline asset |
| Target/backend baseline | Standalone Windows x86_64, Mono |

Эта машина с integrated GPU является честной baseline для v1. Результаты другой машины публикуются отдельной строкой и не подменяют baseline.

## Reference scenario

Одинаковый workload обязателен для сравнений:

- standalone Development Build, Windows x86_64;
- `1920 × 1080`, fullscreen mode и quality level записываются в отчёт; VSync выключен для измерения, frame cap фиксируется отдельно;
- полный Stage 23 layout: пять gallery exhibits (`16` tracks), one long-range receiver, три blast-cell receivers и one collision-service receiver — минимум `21` active runtime mesh track; один ScreenSpaceCamera HUD/GraphicRaycaster и единственный Bootstrap EventSystem включены; суммарно до 100 000 render vertices, не более 20 000 на один mesh;
- четыре оружия загружены; последовательно выполняются single-shot, automatic burst, shotgun-like burst и explosive shot;
- до 128 одновременно видимых active projectiles;
- stress burst до 32 impact events в одном render frame, распределённых по целям;
- explosion затрагивает все пять targets не чаще одного раза в секунду во время stress segment;
- Stage 22 production environment, world-space signage, один shadowed mixed Directional light, два unshadowed rake/fill spots, 32 light-probe positions, два custom reflection probes и один global Volume включены;
- replay recording включён, окно 20 s при 60 simulation samples/s;
- 30 s warmup, затем не менее 120 s capture; минимум три повторения после одинакового reset.

Если production content превышает эти vertex/event limits, budget не считается автоматически пройденным: workload обновляется отдельным решением и измеряется заново.

## Обязательные бюджеты

| Метрика | Budget / gate | Как измерять |
|---|---|---|
| Frame rate | целевые 60 FPS на baseline; p95 CPU frame time ≤ `16.67 ms` и p95 GPU frame time ≤ `16.67 ms` в reference scenario | standalone Profiler/Frame Timing captures, не Editor Game view |
| Severe hitch | p99 frame time ≤ `33.33 ms`; ни одного repeatable deformation/collider spike > `50 ms` | raw frame-time series и marker correlation |
| Impact/projectile CPU | p95 суммарных project markers ≤ `2.0 ms/frame` в stress segment | custom ProfilerMarkers + Profile Analyzer |
| Deformation CPU | p95 apply + normal solve + upload submission ≤ `4.0 ms/frame` суммарно для пяти целей | custom markers; отдельно main/job time, если появятся Jobs |
| Steady-state GC | `0 B/frame` внутри projectile simulation, impact dispatch, deformation apply/normal solve/upload gate и replay record после warmup | Allocation Call Stacks + `GC.Alloc`/ProfilerRecorder; pool growth запрещён в capture |
| Mesh uploads | `≤ 1` positions/normals upload на один deformable object за render frame, независимо от числа impacts | project counter + automated burst test |
| Collider cooking | `StaticProxy`: `0` runtime recooks после init в reference gallery. Dynamic opt-in: shotgun batch не более `1` recook; `ThrottledMeshCollider` поддерживает validated `0.05–1.0 s`, но production recommendation/gate — `0.1–0.2 s` (`5–10 Hz`); `OnDeformationEnd` один recook на завершённую boundary; `ImmediateReference` только debug | `ColliderRecookCount`, geometry/synced generation, `ImpactLab.Deformation.ColliderSync` и Profiler Physics markers |
| Projectile capacity | 128 active без runtime pool expansion после warmup; overflow наблюдаем и deterministic | pool counters и stress test |
| Impact capacity | 32 events/frame обрабатываются без allocation и потери; превышение hard capacity диагностируется | sequence IDs, overflow counter, allocation capture |
| Shotgun tick transaction | `10` physical pellets на accepted shell; один target/`Timestamp.TickIndex` — ровно одна mesh transaction после всех его hits; несколько due ticks сохраняют отдельные transaction counts | fixed-seed PlayMode delta: shot/pool/impact IDs, hits-per-target и `MeshBatchCount`; отдельно проверить mixed-tick due flush |
| Shotgun normals/upload | для одного target за due flush/render gate — не более одного normal solve, одного positions upload и одного normals upload независимо от числа pellets/tick transactions | `NormalSolveCount`, `PositionUploadCount`, `NormalUploadCount`, batcher completed counters и marker correlation |
| Shotgun effects | на target/tick/signature `(ImpactKind, StableEffectId)` не более `4` emitted clusters; raw applied events считаются отдельно | `RawEffectCount`, `EmittedEffectCount`, captured effect stream и stable sequence/projectile IDs |
| Grenade lifecycle | один accepted round создаёт один pooled shell и не более одного terminal contact/fuse explosion event; authored default не отскакивает | projectile contact/fuse/bounce counters, terminal sample/reason, pool spawn/return count и replay identity |
| Explosion query capacity | component defaults: overlap `96`, LOS `32`, unique receivers `32`, unique Rigidbody `32`; canonical Stage 21 scene setup: `128/32/32/32`. Saturation fail-closed и наблюдаема | setup/serialized audit, `ExplosionDiagnostics` capacity/saturation counters и explicit saturation fixtures |
| Explosion receiver fan-out | максимум один `ImpactKind.Explosion` на unique receiver/stable target ID; strict occlusion даёт `0` request; linear falloff вычисляется один раз | receiver impact/occluded/invalid counters, per-target events и stable-ID dedup fixture |
| Explosion Rigidbody force | force только для non-kinematic body в explicit allow-mask, один impulse на unique body; нулевая mask означает `0` force | rigidbody impulse count, layer/occlusion fixtures; чужие physics components до/после byte/config-equivalent |
| Explosion presentation pool | default effect capacity `8`, все instances создаются на initialization; blast только очищает/повторно активирует VFX/audio | effect emission/reuse counts, hierarchy object count и Allocation Call Stacks после warm-up |
| Polygon17 gallery selection | `0` `Instantiate/Destroy`, `0` runtime Mesh replacement, stable five root/object identities и не более одного `Physics.SyncTransforms` на completed selection transaction | gallery counters/object IDs/runtime Mesh IDs до/после пяти переключений; Profiler Physics marker отдельно |
| Polygon17 environment physics | `0` environment `MeshCollider`; только primitive/compound static colliders. Non-kinematic `Rigidbody` допускается только у explicit Collision Service fixture во время управляемого запуска | validator inventory, hierarchy diff и Physics Profiler capture walkthrough/blast/collision segments |
| Polygon17 lighting authoring cap | ровно один shadowed production light; `1–2` non-realtime reflection probes с resolution `≤256`; минимум `12` non-coplanar light-probe positions; один active global Volume без motion blur/DoF/film grain/chromatic aberration/Panini/screen-space lens flare | read-only validator + Rendering Debugger; GPU verdict только по standalone Frame Timing/Profiler |
| Polygon17 material/batching review | production root использует shared materials; `>32` unique shared materials является failed review до объяснения. Static environment отмечен batching/occlusion/reflection flags, deformable roots — non-Static | validator material count, Frame Debugger batches/SetPass calls и draw-call capture на целевом build |
| Replay window | default 20 s, максимум 1200 simulation ticks при 60 Hz | oldest/newest tick counters |
| Replay memory | hard cap `64 MiB` для суммарной allocated payload capacity projectile + geometry tracks | собственный byte accounting, сверенный Memory Profiler snapshot |
| Runtime mesh memory | original/current/accumulator/cache memory выводится per target и суммарно; скрытое удвоение buffers не допускается | explicit byte counters + Memory Profiler; pass limit назначается после реальных five target meshes |

CPU sub-budgets оставляют время physics, rendering, input, UI и engine overhead внутри общего кадра. Они provisional design gates: их можно изменить только вместе с измеренными данными и обновлением этого документа, а не постфактум ради зелёного статуса.

## Mesh upload definition

Одним upload считается один commit актуальных positions/normals объекта в render mesh за frame. Несколько API-вызовов, которые Unity неизбежно требует внутри одного coalesced commit, должны быть помечены одним project upload sequence; повторный commit того же объекта в том же frame нарушает gate. Bounds/tangents учитываются отдельными counters, но не дают права повторно отправлять positions после каждой дробины.

## GC scope

Gate `0 B/frame` относится к steady-state project hot paths после создания pools, caches, runtime meshes, replay buffers и первого shader/input warmup. Однократные allocations при загрузке сцены документируются отдельно. Engine/editor background allocations не приписываются проекту без call stack, поэтому основной verdict снимается в standalone Development Build.

## Replay memory model

Полный snapshot всех vertices каждый tick не является допустимой default-моделью. План:

- periodic keyframes;
- compact dirty-vertex deltas между ними;
- bounded preallocated blocks/ring storage;
- configurable quantization только после теста максимальной world-space ошибки;
- eviction старейшего полного блока при достижении 20 s или 64 MiB, в зависимости от того, что наступило раньше.

Отчёт обязан показывать target count, vertex counts, dirty ratio, keyframe interval, bytes/sample, allocated capacity, oldest/newest tick и максимальную reconstruction error.

## Протокол измерения

1. Зафиксировать commit/archive identity, Unity revision, package lock hash, scene, resolution, quality, backend и command line сборки.
2. Перезагрузить standalone build; выполнить scripted 30-second warmup без записи capture.
3. Запустить deterministic workload script с sequence IDs и сохранить 120-second raw capture внутри `D:\Кеф\work\Performance`.
4. Повторить минимум три раза. Публиковать median run и худший p95/p99; не выбирать лучший прогон.
5. Сверить Profiler markers, Frame Timing, GC allocation stacks, upload/recook/overflow counters и replay byte accounting.
6. Сохранить machine-readable CSV/JSON и краткий Markdown report внутри проекта. Screenshots не заменяют raw data.
7. Любой failed gate остаётся failed либо сопровождается одобренным изменением scope/budget и причиной.

## Состояние на этапе 12

- Реализованы именованные `ProfilerMarker` для initialization, queue, spatial query/cells, batch solve, triangle safety, dirty-normal collect/solve, positions/normals upload, full reference comparison, tangent policy/reference и `ImpactLab.Deformation.ColliderSync`. Development diagnostics показывают policy, dirty state, `Never`/last-sync time, recook counters, collider-sync Stopwatch time и geometry/synced generation; standalone capture этих markers ещё не выполнялся.
- Functional EditMode/PlayMode tests подтверждают coalescing нескольких impacts до одной planned/actual `SetVertices` и одной `SetNormals` channel operation на target за render-frame commit, включая несколько simulation ticks и disable/re-enable. Tangent rebuild учитывается отдельно и не повторяет positions/normals. Это проверка логики/counters, не driver-level upload или p95 measurement.
- Runtime full `RecalculateNormals` удалён. `DirtyNormalSolver` меняет только topology closure, а optional full CPU fallback/reference comparison измеряются counters. Full `RecalculateTangents` остаётся только для `FullReference`, `Debounced` или явной `OnImpactEnd` boundary; worst-case стоимость ещё не измерена.
- Два warmed EditMode regression tests выполняют `64` warmup и `256` measured iterations и получили exact current-thread managed delta `0 B` для `MeshSpatialGrid.Query + DirtyNormalSolver` и `RuntimeMeshData.ApplyRequest + FinalizeNormalBatch`. В measured region не входят Mesh API uploads, весь component/batcher dispatch, worker threads, native allocations, player build или IL2CPP; поэтому общий бюджет `0 B/frame` не объявлен пройденным.
- Все пять production profiles/prefabs используют `StaticProxy`; 16 `DeformableMesh` не содержат `MeshCollider`/`Rigidbody`, а collision остаётся primitive/compound proxy. Dynamic policies используют отдельную runtime collider mesh, post-upload debounce и один assignment/cook boundary, но включены только procedural/reference fixtures.
- Render bounds не пересчитываются на pellet: один conservative envelope строится из profile maximum displacement, повторно назначается только при переходе reset→deformation, а reset возвращает exact original bounds. PlayMode проверяет containment всех max-displaced vertices и camera-frustum acceptance; это не заменяет rendered five-target review.
- Targeted PlayMode подтверждает: 10 pellets одного tick дают один throttled recook, повторный raycast/hit после sync даёт следующий recook, `OnDeformationEnd` coalesce-ит burst, reset форсирует один post-upload sync, а StaticProxy остаётся на `0`. Это функциональная проверка counters/behavior, не measurement стоимости PhysX cook.
- Final full EditMode `100/100`, PlayMode `15/15`, targeted Stage 12 EditMode `8/8` и PlayMode `6/6` прошли; test runner duration не является FPS/CPU/GPU performance result.
- Ни один budget 60 FPS, p95/p99, full-frame `0 B/frame`, replay memory или full five-target standalone scenario не заявлен выполненным.

## Дополнение этапа 15 — player/viewmodel scope

- `PlayerInputRouter` кэширует maps/actions один раз и в frame path читает value/button state без LINQ и без создаваемых каждый кадр collections. `FirstPersonPlayerController` использует заранее выделенный `RaycastHit[16]` для spawn/ground probes и выполняет не более одного `CharacterController.Move` за `Update`.
- URP Base→Overlay camera stack намеренно добавляет отдельный render pass для viewmodel. Он исключает near-world clipping и второй `AudioListener`, но стоимость дополнительных culling/draw calls/GPU state changes ещё не измерена. Четыре candidate slots существуют одновременно в prefab, но активен и рендерится ровно один.
- `PlayerWeapon` исключён из world camera и всех physics layer pairs; viewmodel не содержит colliders/`Rigidbody`, поэтому не участвует в projectile/PhysX queries. Это functional policy, а не измеренный CPU/GPU saving.
- Commissioning decks сохраняются как историческая safe-spawn/locomotion infrastructure, но Stage 22 Polygon17 production root теперь является reference map workload. PerformanceLab deck по-прежнему остаётся только laboratory surface.
- Stage 15 tests подтверждают routing/gating, movement, safe spawn/fall recovery, scene camera/listener counts и authoring invariants. Rendered preview `1280×720` подтверждает camera/viewmodel композицию, но его `Camera.Render` duration не является benchmark.
- Этап 15 не объявляет выполненными 60 FPS, p95/p99, full-frame `0 B/frame`, camera-stack GPU budget или standalone/IL2CPP gate. Перед production acceptance нужен Development Build capture с world + active viewmodel, input/UI interaction, target deformation и worst-case restore workload.

## Дополнение этапа 16 — ballistic projectile core

- Bootstrap конфигурирует четыре archetypes как один central pool: Pistol `32`, Sniper `16`, Shotgun Pellet `64`, Grenade Shell `16`, итого exact `128` prewarmed instances. Runtime expansion отсутствует; exhausted family возвращает явный failure/counter.
- Один pool, а не каждый slot, зарегистрирован в `ProjectileSimulation=100`. Fixed slot traversal, cached visual components, preallocated `RaycastHit[64]` и direct interface lookup исключают LINQ/per-tick collections. Trail/particles очищаются на return/rent; visual prefabs не имеют Collider/Rigidbody.
- Маркеры: `ImpactLab.Projectiles.PoolWarmUp`, `PoolSpawn`, `Tick`, `Sweep`, `Impact`, `PoolReturn`. Diagnostics считают active/prewarmed, spawn/return/impact, pool miss, sweep saturation и invalid impact.
- Targeted tests функционально подтверждают reuse, intermediate positions, high-speed thin-wall sweep, deterministic trajectory, gravity arc, owner/layer filters, lifetime/range cap, trail reset и contact-time energy. Они не являются allocation capture: managed `0 B/frame`, native query cost, worst-case 128-active p95 и shader/trail GPU cost ещё не измерены.
- `DemonstrationSpeedScale` уменьшает локальный ballistic `dt`; число ticks на тот же физический путь возрастает. Это не benchmark mode и не даёт права делить измеренный CPU cost на scale без отдельного workload report.
- Sweep buffer saturation fail-closed возвращает projectile и увеличивает counter. Reference stress обязан намеренно превысить capacity и проверить telemetry; молчаливое продолжение с неполным unordered result set запрещено.
- На этапе 16 конкретные weapons не создают projectile, поэтому reference scenario с four-weapon cadence/shotgun burst ещё не существует. Projectile capacity budget считается **реализованной конфигурацией**, но не performance pass до standalone Development Build capture.

## Дополнение этапа 17 — weapon orchestration

- `WeaponInventory` создаёт четыре runtime slots, state machines и ammo objects только при initialization. Muzzle/AimReference transforms кэшируются; fire/update path не ищет sockets и не создаёт коллекции каждый frame.
- `WeaponController` использует один заранее выделенный `RaycastHit[32]` для camera aim и camera→muzzle obstruction. Aim выбирает ближайший допустимый hit вручную; saturation отклоняет выстрел fail-closed. Markers: `ImpactLab.WeaponController.Aim` и `ImpactLab.WeaponController.Fire`.
- Shotgun definition запрашивает `10` pellets на один round. Перед batch controller проверяет `ProjectilePool.CanSpawnBatch`; normal capacity failure не создаёт partial burst и не списывает ammo. Pool остаётся synchronous/fixed-capacity, но explicit reservation/rollback API пока отсутствует для неожиданного invariant failure после успешного preflight.
- Four-weapon reference workload теперь функционально достижим через player: Pistol/Shotgun/Sniper/Grenade Launcher имеют реальные cadence/ammo/launch overrides. Это позволяет следующему standalone capture использовать production routing вместо test-only `TrySpawn`.
- Procedural equip/reload/recoil/sway/FOV выполняются на одном активном viewmodel; Animator и animation-event overhead отсутствуют. Четыре slot instances остаются загруженными, но неактивные renderers не рисуются.
- Stage 17 tests подтверждают exact cooldown/reload boundaries, single subscription/event, muzzle-origin spawn, wall fail-closed и фактическую передачу mass/velocity/energy/radius в projectile impact. Они не являются standalone allocation/p95/GPU measurement. Бюджеты 60 FPS, `0 B/frame`, camera-stack GPU и 128-active/shotgun stress всё ещё не объявлены пройденными.

## Дополнение этапа 18 — detailed Pistol

- `WeaponFeedbackPool` прогревает ровно `4` muzzle-flash и `12` shell visual instances на player initialization. Accepted fire только переиспользует массивы/Transform/GameObject; `Instantiate/Destroy` находятся исключительно в warm-up/shutdown. Fire/tick paths не создают коллекции и имеют markers `ImpactLab.WeaponFeedbackPool.Emit/Tick`.
- Muzzle flash, shell, bullet и tracer используют существующие PlayerWeapon/projectile pools. `AudioSource.PlayOneShot` работает на заранее существующем non-spatial source; временные audio GameObject не создаются.
- `ImpactEffectEvent[pendingRequestCapacity]` выделяется один раз вместе с deformation queue. Событие формируется только для request с `AffectedVertices > 0` и испускается после batch bookkeeping; отдельная коллекция на impact отсутствует.
- Polygon17 Pistol range использует пять production target-prefab instances и primitive `StaticProxy`. Scene-only `DeformationCollisionReceiver` relay связывает sibling collision proxy с ближайшим `DeformableMesh`; source target prefabs не изменены.
- Stage 18 targeted tests подтверждают single projectile/ammo debit, промежуточную physical position, active tracer, pooled feedback, actual swept hit, effect event, batched deformation, partial-normal result, dirty collider policy, reload и Playback lock. Повторный synchronous accepted-fire transaction после прогрева измерен через `GC.GetAllocatedBytesForCurrentThread` как `0` managed bytes.
- Этот probe и source audit не доказывают full-frame `0 B/frame`: ProfilerRecorder/Development Build capture с projectile ticks, audio, render и deformation upload на target hardware всё ещё обязателен до production performance acceptance.

## Дополнение этапа 19 — detailed Sniper

- Sniper ограничен `40 RPM`, то есть одним accepted shot не чаще `1.5 s`, и создаёт один pooled projectile массой `0.0113 kg` со стартовой скоростью `900 m/s` (`4576.5 J`). Низкая cadence уменьшает nominal concurrent spawn pressure, но не считается доказательством CPU/GPU budget.
- Physical sweep radius равен `0.0025 m`, requested deformation radius — независимо настроенные `0.11 m`. `PerformanceLab / Stage19 Sniper Thin Surface Lane` содержит статический primitive relay толщиной `0.002 m`; scene contract проверен структурно, а one-impact bounded swept behavior — isolated PlayMode fixture. Это не PhysX cook или collider recook workload.
- `Polygon17 / Stage19 Sniper Long Range` фиксирует `120 m` между aim origin и production steel target. Реальный режим использует `DemonstrationSpeedScale=1`; контролируемый `0.1×` режим уменьшает локальный ballistic step и увеличивает число ticks на ту же дистанцию, поэтому его CPU cost нельзя сравнивать с real-time workload как optimization result.
- Sniper trail сокращён до `0.002 s`: visual head остаётся заметнее physical radius, но tracer GPU cost и читаемость на целевом мониторе ещё не измерены. Stable handle, previous/current/terminal `ProjectileSample` готовы для будущего recorder boundary; ring storage, serialization и replay memory accounting не реализованы.
- Scope — один pre-authored `ScreenSpaceOverlay`/`CanvasGroup` без `GraphicRaycaster`, второй камеры, второй симуляции и второго `AudioListener`. Он использует существующий world-camera FOV (`24°`, transition `0.22 s`) и не создаёт runtime texture/material. Это сохраняет camera/listener count, но Canvas rebuild/draw cost ещё должен быть измерен в standalone.
- Scope texture имеет фиксированный authoring raster `960×540` (`16:9`). Correctness/quality на ultrawide, `4:3`, DPI scaling и dynamic resolution не подтверждены; эти режимы нельзя включать в visual acceptance без отдельного aspect audit.
- Approved source Sniper остаётся monolithic. First-party procedural bolt overlay добавляет presentation geometry поверх него, не изменяя source prefab. Уже прогретые Pistol flash/casing families переиспользуются без runtime pool growth; casing пока испускается на accepted shot, а не в bolt-extraction phase. Дополнительные draw calls, визуальное наложение baked bolt, feedback timing и фактическая аудио-громкость/тембр требуют standalone Profiler и physical-device audition.
- Functional свойства перечисленного Sniper path проверяются Stage 19 tests. До публикации фактических test results и standalone Development Build raw captures этап не объявляет пройденными 60 FPS, p95/p99, full-frame `0 B/frame`, GPU/canvas/audio budget или IL2CPP gate.

## Дополнение этапа 20 — Pump Shotgun budgets и метод

Functional gates ниже выполнены в Unity Editor: fixed-seed PlayMode получил `10` requested,
spawned, hit и returned pellets; `1` mesh batch, `1` positions upload, `1` dirty-normal
solve/upload, `0` `StaticProxy` recooks и `1…4` emitted effects. Повторный прогретый trigger
сохранил hierarchy projectile count и дал `0 B` current-thread managed allocation именно внутри
`TryFire`. Полные suites: EditMode `156/156`, PlayMode `51/51`. Standalone/target-hardware
пункты этого раздела остаются методикой, а не достигнутым performance verdict.

- Functional workload: после полного warm-up один fixed-seed accepted trigger на factual
  `12 m` batch lane должен списать один shell, запросить/создать ровно `10` physical
  `ShotgunPellet` activations и сохранить десять различных
  `(WeaponId, ShotSequence, PelletIndex, PelletSeed)` identities. Повтор того же authored
  request/seed обязан дать те же derived seeds/directions; PhysX equal-distance ties не входят в
  cross-session promise.
- Pool gate: Shotgun family остаётся фиксированной на `64` prewarmed slots. После warm-up
  `PrewarmedCount` и hierarchy object count не растут; fire/tick/return не вызывают
  `Instantiate`, `Destroy` или managed collection allocation. Недостаток десяти свободных slots
  должен отклонить shell до ammo debit/normal spawn, увеличить явный failure counter и не
  расширить pool.
- Batching gate: для каждого фактически поражённого target значения
  `HitCount/HitsPerTarget` совпадают с числом его accepted pellet impacts. Все impacts одного
  `SimulationTimestamp.TickIndex` увеличивают `MeshBatchCount` ровно на `1`; две разные due
  tick-группы увеличивают его на `2`, но один containing due flush/render commit всё равно
  увеличивает `NormalSolveCount`, `PositionUploadCount` и `NormalUploadCount` не более чем на
  `1`.
- Upload/normal gate: запрещены `N` calls полного `Mesh.RecalculateNormals` или `N`
  positions/normals commits для `N` pellets. Сверять target diagnostics с
  `MeshUpdateBatcher.CompletedPositionUploadCount/CompletedNormalUploadCount` и markers
  `ImpactLab.Deformation.ApplyBatch`, `DirtyNormalSolve`, `UploadPositions`,
  `UploadNormals`.
- Collider gate: production `StaticProxy` Shotgun lane обязана иметь
  `ColliderRecookCount delta = 0`. Изолированная dynamic-policy reference fixture, если она входит
  в capture, допускает только один post-upload sync по выбранной policy, а не один cook на pellet;
  измерять marker `ImpactLab.Deformation.ColliderSync` и Physics cooking markers отдельно.
- Effect gate: `RawEffectCount` равен числу geometry-applied pellet responses последней tick-группы,
  а `EmittedEffectCount` находится в диапазоне `1…min(4, RawEffectCount)` для одной
  `(ImpactKind, StableEffectId)` signature. Сравнение проводится по target/tick; сокращённый
  emitter count не уменьшает hit или mesh-batch counters.
- Presentation budget: десять simultaneous short trails должны оставаться различимыми без
  непрозрачной световой стены. Проверять overdraw/GPU, pooled flash/shell reuse и
  `ImpactLab.WeaponFeedbackPool.Emit/Tick` в standalone; screenshot не заменяет GPU capture.
- Standalone workload: `DemonstrationSpeedScale=1`, `1920×1080`, тот же quality/backend и
  общий `30 s` warmup + `120 s` capture из основного протокола. Снять минимум три повтора
  fixed-seed single-shell, sustained cadence до пустой tube, reload и controlled pool-exhaustion
  segments. Публиковать median и худший p95/p99 вместе с raw counters/markers. Slow observation
  измеряется отдельным workload и не сравнивается как optimization result.
- GC verdict: functional tests могут проверять counter deltas и локальный current-thread probe,
  но pass `0 B/frame` разрешён только по Allocation Call Stacks/ProfilerRecorder в standalone
  Development Build, включая weapon fire, десять sweeps, impact dispatch, batch solve,
  upload/effects, audio и returns.

## Дополнение этапа 21 — Grenade/Explosion budgets и метод

Этот раздел фиксирует проверенный live capacity/counter contract и методику следующего измерительного
gate. Stage 21 functional tests и rendered visual pass пройдены; target-hardware budgets не пройдены.

- Canonical single-shot workload: `24 RPM`, magazine/reserve `1/10`, reload/equip
  `2.35/0.38 s`; один `0.23 kg` shell стартует с `32 m/s`, gravity `1`, drag `0.04 s⁻¹`,
  lifetime/range `2.4 s / 80 m`, physical radius `0.024 m`, spin `720°/s`. Contact-or-fuse
  terminal должен вернуть тот же pooled slot ровно один раз. Fuse равен `2.25 s`; authored
  maximum bounce count равен `0`.
- Reusable bounce stress не является authored balance: только `FuseOnly` разрешает `0…2`
  analytic bounce iterations с restitution/friction и deterministic rest. Измерять
  `GrenadeBounceCount` отдельно; live projectile `Rigidbody`, collision callbacks и
  uncontrolled PhysX bounce в workload запрещены.
- Blast workload: radius `4.25 m`, peak explicit energy `2400 J`, exponent `1` (linear), local
  deformation footprint `0.24 m`, strict occlusion zero. Один synchronous blast может затронуть
  несколько targets, но не более одного request на unique receiver и не более одного allowed
  impulse на unique Rigidbody.
- Allocation contract после initialization: component defaults создают `Collider[96]`,
  `RaycastHit[32]`, receiver candidates `[32]`, Rigidbody candidates `[32]`; canonical Stage 21
  scene setup сериализует `Collider[128]` при тех же `32/32/32`. Optional presentation pool
  равен `[8]`.
  Detonation не создаёт массив, `HashSet`, LINQ collection, projectile/effect/audio GameObject.
  Linear dedup и insertion sort являются bounded CPU tradeoff, который требуется измерить на
  заполненных buffers.
- Fail-closed gate: `OverlapBufferSaturationCount`, `ReceiverBufferSaturationCount`,
  `RigidbodyBufferSaturationCount` и `LineOfSightBufferSaturationCount` обязаны увеличиваться
  только для соответствующей saturation. Неполный unordered overlap не должен частично
  деформировать мир; LOS saturation не даёт deformation/force невидимому candidate.
- Outcome counters: `ExplosionCount`, `ReceiverImpactCount`, `OccludedReceiverCount`,
  `RigidbodyImpulseCount`, `InvalidImpactCount`, `EffectEmissionCount` и `EffectReuseCount`.
  Projectile diagnostics отдельно считают contact/fuse detonations и analytic bounces. Сверять
  их с одним terminal `ExplosionEvent`, per-target events и projectile terminal sample.
- Markers для capture: `ImpactLab.Explosions.Explode`, `OverlapSphereNonAlloc`, `LineOfSight`,
  `Dispatch`, `RigidbodyImpulse`, `Effect`; совместно
  `ImpactLab.Projectiles.Grenade/Tick/Sweep/PoolReturn` и downstream deformation
  apply/normal/upload/collider markers.
- Rigidbody budget является opt-in: нулевая force mask должна давать `0` impulses; enabled
  workload указывает точный allow-mask, body count/mass и occluders. Player/targets не получают
  body или новые colliders ради теста, а `AddForceAtPosition` cost измеряется отдельно от
  deformation.
- Presentation workload обязан использовать prewarmed VFX/audio и проверить overlap восьми
  effect lifetimes/round-robin reuse. Screenshot или слышимый clip не подтверждает GPU, voices,
  audio mixing либо allocation budget.
- Standalone stress: real `1×`, те же `1920×1080`/quality/backend и `30 s` warmup + `120 s`
  capture. Отдельно снять open five-target fan-out, fully occluded targets, repeated cadence,
  allowed-body force, every saturation path и eight-effect reuse. Публиковать raw counters,
  Allocation Call Stacks, median и худшие p95/p99 минимум трёх повторов.
- До такого Development Build capture нельзя заявлять `0 B/frame`, 60 FPS, p95/p99,
  VFX/audio/GPU pass, cross-platform PhysX determinism или IL2CPP readiness. Пройденные Stage 21
  EditMode/PlayMode assertions подтверждают только contracts/counts.

## Дополнение этапа 22 — Polygon17 production-layout budgets и метод

Stage 22 делает `Polygon17` фактической reference scene для будущего standalone capture. Указанные
ниже числа являются authoring caps/методикой; текущее значение `Passed/Failed` и точные Unity
команды публикуются только в `PROJECT_STATE.md`.

- Persistent-gallery workload: все пять logical roots и все gallery `16` `DeformableMesh` живут
  одновременно, чтобы pose switching не терял state. Вместе с long-range, тремя blast-cell и
  service receivers production scene содержит минимум `21` active track. Memory accounting должен
  включать original/current/normal/tangent/spatial buffers каждого track даже когда exhibit
  находится в storage. Выбор цели измеряется отдельно: пять последовательных `Q/E` cycles обязаны
  сохранить scene object count, root/runtime-Mesh IDs, deformed vertices/statistics и дать не
  более одного `Physics.SyncTransforms` на selection transaction.
- Layout physics gate: production environment и closed boundaries используют только
  Box/Sphere/Capsule colliders; environment `MeshCollider` запрещён. Gallery/blast targets
  остаются без non-kinematic `Rigidbody`. Единственный динамический body принадлежит управляемому
  collision-service ram (`80 kg`, authored launch `7 m/s`) и не включается автоматически.
  Walkthrough capture обязан включать весь маршрут spawn→shelter→Material Bay→blast cell→service
  bay, отсутствие провалов, boundary escape и obstruction трёх factual muzzle sightlines.
- Lighting cap: один `4500 K` mixed Directional key имеет soft shadows; два mixed spot rake/fill
  не отбрасывают shadows. Light-probe lattice содержит `32` positions на двух высотах. Два custom
  box-projected reflection probes используют общий first-party cubemap и resolution `128`; realtime
  probes запрещены. Один global Volume содержит tonemapping/color adjustments и умеренные
  Bloom/Vignette. Fog linear `58…138 m`. Эти caps ограничивают authoring, но не доказывают
  стоимость shadow map, probes, transparent trails, world-space TMP или post processing.
- Static/batching boundary: Environment, Protected Firing Position, Material Test Bay, Replay
  Control Console, quarry/industrial backdrop, Closed Boundaries и Signage получают static
  batching/occluder/occludee/reflection flags. Deformable roots принудительно non-Static и используют
  `BlendProbes`. До standalone capture нельзя интерпретировать flags как фактическое уменьшение
  SetPass/draw calls или как готовый lightmap bake.
- Materials/signage gate: first-party wrappers переиспользуют shared materials; validator выдаёт
  review warning выше `32` unique materials на production root. Двенадцать world-space labels
  используют один preseeded `1024²` Static Rajdhani TMP atlas и не создают Canvas/EventSystem.
  Frame Debugger capture должен отдельно показать batches/SetPass calls, TMP atlas/material count
  и overdraw; visual читаемость на скриншоте не является GPU measurement.
- Reflection/lightmap caveat: текущий visual contract использует custom cubemap, ambient/fog,
  mixed lights и Light Probes. Dedicated `LS_Polygon17` задаёт baked GI, Shadowmask, Progressive
  CPU, fixed `32/256/128` direct/indirect/environment samples, `15 texels/m`, max `1024` map,
  Combined Directional и AO. Это authoring configuration, а не выполненный bake. Перед заявлением
  baked/mixed readiness нужно записать bake time, lightmap count/resolution/bytes, static flags,
  visual defects и player-build memory, а не только editor preview.
- Reference capture после Stage 22: real `1×`, `1920×1080`, тот же quality/backend, `30 s` warmup
  + `120 s` capture. Сегменты: полный walkthrough; five-slot cycle с сохранённой deformation;
  Pistol/Shotgun/Sniper с трёх marks; one grenade blast в contained cell; one explicit ram launch;
  worst-case Smooth `RestoreAllTargets`. Публиковать raw Frame Timing/Profiler/Memory/Frame Debugger
  data, counters и худшие p95/p99 минимум трёх повторов.
- До такого Development Build capture нельзя заявлять 60 FPS, p95/p99, full-frame `0 B/frame`,
  GPU/draw-call/overdraw pass, runtime-mesh memory pass, baked-light readiness, physical-input UX
  или IL2CPP readiness. Read-only validation и PlayMode walkthrough проверяют структуру/поведение,
  но не заменяют hardware sign-off.

## Дополнение этапа 23 — production HUD budgets и метод

- HUD cap: один `ScreenSpaceCamera` Canvas, один `GraphicRaycaster`, один
  Bootstrap-owned `EventSystem/InputSystemUIInputModule`, ровно `16` Buttons, без
  persistent UnityEvents и второго gameplay/scope Canvas. Existing scope overlay
  остаётся отдельным element на sorting order `400`, HUD — `250`.
- Scale contract: reference `1920×1080`, `MatchWidthOrHeight=0.5`; structural и
  rendered gates также выполняются на `1600×900` и `1280×720`. Ultrawide, `4:3`, DPI
  и dynamic resolution не считаются принятыми.
- Update contract: inventory/clock/selection/restore используют events; bounded
  status refresh равен `0.15 s`; crosshair меняется только при aim/scope state change,
  pointer использует один `WorldToScreenPoint` и `SmoothDamp` за frame. LINQ и
  per-frame collections запрещены.
- Metrics contract: vertex comparison пересчитывается только при изменении runtime
  geometry generation. Selection без deformation не должна повторно сканировать
  geometry buffers.
- Restore contract: current group содержит `1` mesh либо `12` T05 shells;
  gallery-all — ровно `16` tracks. Один command получает один timestamp. HUD-all не
  должен случайно включать минимум пять unrelated production receivers global
  registry. Прежний global `RestoreAllTargets` всё ещё охватывает минимум `21` track
  и измеряется отдельным stress workload.
- Functional Editor tests/renders не доказывают Canvas rebuild, TMP formatting
  allocation, draw calls, overdraw, input latency или GPU cost. Standalone
  Development Build capture остаётся обязательным.

## Дополнение этапа 24 — pooled impact/weapon feedback budgets и метод

- Material-impact warm set фиксирован: `Wood 8 + Basalt 8 + Steel 10 + Concrete 8 +
  SoftTarget 8 = 42` `ImpactEffectInstance`. Ни один impact не расширяет pool:
  saturation детерминированно переиспользует bounded slot и увеличивает diagnostics.
- Weapon presentation прогревает четыре muzzle families по `4` instances, две
  unique shell families по `12` instances и `8` audio voices. Projectile pool,
  explosion-effect pool и grenade smoke child сохраняют прежних владельцев; feedback
  не создаёт второй projectile/explosion lifecycle.
- Steady-state shot/impact gate: после warmup в presentation path запрещены
  `Instantiate`, `Destroy`, `PlayOneShot`, LINQ, component lookup и transient
  collections. При возврате обязательно остановить/очистить particles и trails,
  сбросить clip/time/loop/playOnAwake/pitch/volume у `AudioSource`, transform и MPB.
  Functional object-ID/reuse tests являются regression gate, но не заменяют
  standalone Allocation Call Stacks и full-frame GC measurement.
- Effect lifetime bounded per profile: Wood `1.05 s`, Basalt `1.15 s`, Steel
  `0.70 s`, Concrete `1.25 s`, SoftTarget `1.05 s`. Decals отсутствуют; эти
  world-space particles не являются persistent marks. Capture должен отдельно
  проверить saturation, restore во время active effect и отсутствие зависшего
  renderer/audio state после reuse.
- Replay workload обязан сравнить `Full`, `VisualOnly`, `Suppressed` и Scrubbing.
  Scrubbing не должен запускать тяжёлый one-shot на каждый slider callback; fixed
  dedupe ring должен блокировать повтор одного recorded event без allocation/growth.
- Camera shake измеряется только как render-only feedback: он не должен менять
  authoritative aim/FOV/projectile direction/recorded state и обязан блокироваться
  вне `LiveRecording` либо при UI input lock. Subjective comfort проверяется отдельно
  на physical mouse/controller и не выводится из numeric PlayMode fixture.
- Visual A/B пяти одинаковых Pistol impacts подтверждает различимые geometry/effect
  signatures в controlled `1280×720` fixture. Это не GPU/overdraw/audio-mix verdict
  production scene. Standalone reference capture должен включить повторяемые impacts
  всех пяти profiles, четыре muzzle families, maximum simultaneous shells/trails,
  grenade smoke/explosion и saturation каждого pool; публикуются raw CPU/GPU/audio/
  GC counters, p95/p99 минимум трёх повторов.
