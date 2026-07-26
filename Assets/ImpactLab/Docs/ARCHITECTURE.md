# IMPACT LAB // POLYGON 17 — архитектура v1

Статус: **этап 25 добавляет bounded backend временной шкалы: bootstrap-owned `TimelineRecorder`, session-local stable IDs, упорядоченный event store, projectile samples/interpolation и metadata-only deformation/restore tracks; slider UI, playback applicator, exact geometry rewind и перемотка Unity Physics намеренно не входят в этап**  
Дата: 2026-07-26

## Архитектурные принципы

1. Один вход для любого воздействия: producer создаёт `ImpactData`, receiver реализует `IImpactReceiver`.
2. Imported/shared mesh — immutable source. Каждый `DeformableMesh` владеет отдельной runtime-копией и освобождает её при завершении жизненного цикла.
3. Сначала изменяется CPU-side state, затем dirty-объект загружается в Mesh не более одного раза за кадр.
4. Topology и spatial data кэшируются; воздействие не сканирует все triangles/vertices без необходимости.
5. Replay хранит bounded наблюдаемое состояние. Он не полагается на межмашинную детерминированность PhysX.
6. Runtime не зависит от Editor или Tests. Editor и test assemblies зависят от runtime только в разрешённом направлении.
7. Hot paths не используют LINQ и transient managed collections.
8. Сложная математика сопровождается комментариями о пространстве координат, инвариантах и численной устойчивости.

## Текущие assemblies и зависимости этапа 25

Фактически созданы четыре aggregate assembly boundaries:

| Assembly | Ответственность сейчас | Прямые references |
|---|---|---|
| `ImpactLab.Runtime` | impact/profile/clock contracts; deformation/collider/collision/restore; Bootstrap services; CharacterController player; pooled projectiles; data-driven weapon orchestration; pellet batching; grenade/explosion; five-slot gallery/HUD/presentation; Stage 25 replay session, recorder, stores, tracks и runtime IDs | Input System, uGUI, URP Runtime, TextMeshPro |
| `ImpactLab.Editor` | guarded setup/asset tools; idempotent scene integration; target/collision/player/projectile fixtures; Stage 17–24 weapon/content/layout/HUD/feedback authoring; read-only Polygon17 validation | Runtime, Input System, uGUI, URP Runtime, TextMeshPro; Editor-only |
| `ImpactLab.Tests.EditMode` | scaffold/assets/mesh/impact/clock/deformation/collider/collision/restore/projectile/weapon/explosion/gallery/HUD/presentation/replay backend/validator contracts | Runtime, Editor, Input System, uGUI, URP Runtime, TextMeshPro, TestRunner/NUnit; Editor-only |
| `ImpactLab.Tests.PlayMode` | bootstrap/scene/clock/deformation/collider/collision/restore/player/projectile/weapon/explosion/HUD/presentation/timeline lifecycle integration и production walkthrough | Runtime, Input System, uGUI, URP Runtime, TestRunner/NUnit, TextMeshPro |

`ImpactLab.Runtime` не зависит от Editor/Tests; test assemblies не auto-reference player; циклов нет. Этапы 15–25 расширяют существующую aggregate Runtime assembly player/projectile/weapon/explosion/gallery/HUD/presentation/replay-кодом и используют уже установленные Input System/uGUI/URP/TextMeshPro packages без изменения package manifest/lock. Replay пока остаётся внутри aggregate Runtime: отдельный asmdef потребовал бы сначала разорвать существующие двунаправленные service/type references. Такое разбиение допускается только отдельным проверяемым рефакторингом.

## Планируемое дальнейшее доменное разбиение

Следующая таблица задаёт целевую декомпозицию по мере появления реального domain-кода. Пустые assembly islands на этапе каркаса не создаются; переход от aggregate Runtime к этим boundaries должен быть отдельным проверяемым рефакторингом без циклов.

| Assembly | Ответственность | Разрешённые project dependencies |
|---|---|---|
| `ImpactLab.Core.Runtime` | `ImpactData`, `ImpactKind`, `IImpactReceiver`, общие time/id contracts | только Unity runtime modules |
| `ImpactLab.Deformation.Runtime` | `DeformableMesh`, `DeformationProfile`, topology/spatial caches, normal solver, restore | `ImpactLab.Core.Runtime` |
| `ImpactLab.Projectiles.Runtime` | projectile simulation, swept hit detection, pools, projectile visuals | `ImpactLab.Core.Runtime` |
| `ImpactLab.Weapons.Runtime` | weapon definitions, four-slot inventory, fire orchestration | Core, Projectiles |
| `ImpactLab.Explosions.Runtime` | bounded overlap, falloff, receiver aggregation | Core |
| `ImpactLab.TargetGallery.Runtime` | registry пяти целей, restore orchestration, gallery state | Core, Deformation |
| `ImpactLab.Replay.Runtime` | recorder, bounded event/projectile/deformation tracks и будущий playback adapter | Core; узкие adapters к Deformation/Projectiles/Weapons |
| `ImpactLab.Editor` | custom inspectors, validators, gizmos, authoring utilities | все нужные Runtime assemblies; Editor-only include platform |
| `ImpactLab.Tests.EditMode` | unit/integration tests математики, caches, contracts, assets | Runtime assemblies; Test Assemblies flag |
| `ImpactLab.Tests.PlayMode` | scene/lifecycle/replay/per-frame integration tests | Runtime assemblies; Test Assemblies flag |

Запрещены зависимости Runtime → Editor, Runtime → Tests, а также прямые связи Weapons/Projectiles/Explosions → concrete `DeformableMesh`. Эти producers знают только `IImpactReceiver`.

```text
WeaponInventory -> ProjectileSimulation ------------------+
CollisionImpactEmitter -> DeformationCollisionReceiver ----+--> ImpactData -> IImpactReceiver
ExplosionService ------------------------------------------+                     |
                                                                  v
                                                     DeformableMesh state
                                                                  |
                      TopologyCache + SpatialCache -> deformation kernel
                                                                  |
                                     NormalSolver -> one mesh upload/frame
                                                                  |
Weapon/projectile/impact/deformation/explosion/restore events
                                |
                         TimelineRecorder
                                |
          ReplayEventStore + RuntimeIdRegistry + ProjectileTrack
                                |
             DeformationTrack (metadata only; no vertex snapshots)
```

## Scene, bootstrap и player infrastructure этапа 15

- `Bootstrap` содержит один root с `ServiceBootstrap`, `BootstrapSceneLoader` и `SceneIdentity`. Service root становится `DontDestroyOnLoad`; повторный bootstrap не создаёт второй зарегистрированный instance. Primary `ServiceBootstrap` создаёт и уничтожает единственные `SimulationClock`, `MeshUpdateBatcher`, `ExplosionService` и `TargetService`; у clock нет статического `Instance`.
- Persistent uGUI/TMP status overlay является дочерней инфраструктурой bootstrap root и отображает только результат health self-check. Это не HUD.
- `EventSystem + InputSystemUIInputModule` и player используют один `Assets/InputSystem_Actions.inputactions` с ровно двумя maps: сохранённой `UI` и новой `Gameplay`. UI map остаётся enabled независимо от world-input gate; legacy `UnityEngine.Input`/старый `Player` map отсутствуют.
- `Polygon17` и `PerformanceLab` содержат по одному instance `Player_FirstPerson` и ровно две player cameras/один `AudioListener`. `Polygon17` теперь владеет отдельным `Stage 22 Polygon17 Production` root с двенадцатью именованными зонами: вводный маршрут, защищённая огневая позиция, центральный Material Test Bay, five-slot gallery, grenade cell, collision service bay, replay console, карьерный/промышленный фон, закрытые границы, lighting/atmosphere и signage. Исторические weapon fixtures сохраняются как источники уже настроенных targets/long-range contracts; отключённый legacy Stage 21 blast root не является второй активной картой. `PerformanceLab` сохраняет commissioning deck как лабораторную поверхность.
- `PerformanceLab` по-прежнему содержит ровно один `SimulationClockStatusView` на managed root и отдельный scene-only `Stage13 Collision Ram Demo`. Clock view остаётся development-only `OnGUI`-диагностикой Clock/`MeshUpdateBatcher`, а ram telemetry показывает только параметры и результат управляемого collision fixture; ни одно из них не является production HUD/benchmark UI. Ram по умолчанию не запускается автоматически. При прямом запуске без Bootstrap точный статус остаётся `CLOCK // BOOTSTRAP REQUIRED`, локальные services не создаются, а launch fail-closed отклоняется.
- `ImpactLabProjectSetup` создаёт и обновляет managed scenes только Unity API. Он валидирует exact component counts/build order и active/enabled Bootstrap contract, восстанавливает `persistAcrossScenes`/`loadMainSceneOnStart`, выполняется повторно без дубликатов, сохраняет чужие Build Settings entries и не разрешает путь за пределами `D:\Кеф`.
- `ImpactLabStage15PlayerSetup` владеет только существующим Input Actions asset, `PlayerWeapon` layer/collision matrix, player prefab, commissioning assets и заменой известной legacy camera infrastructure. Он отказывается удалять неизвестную камеру, валидирует prefab/scenes дважды и получает одинаковую signature.
- `ImpactLabStage17WeaponSetup` создаёт четыре first-party `WeaponDefinition`, обновляет только Gameplay bindings и добавляет `WeaponInventory`/`WeaponController` на корень существующего player prefab. Исходные candidate viewmodel prefabs остаются render-only и не получают `MonoBehaviour`, `Collider`, `Rigidbody` или `Animator`; scene instances наследуют систему через prefab.
- `ImpactLabStage20ShotgunSetup` детализирует только Pump Shotgun: сохраняет одобренный source candidate неизменным, настраивает `WD_Shotgun`/pellet visual, добавляет first-party procedural pump и создаёт отдельные `Stage20 Shotgun Pattern Range`/`Stage20 Shotgun Batch Lane`. Production targets остаются статичными на `StaticProxy`; authoring не вводит второй projectile/deformation path.
- Build order: `Bootstrap` → `Polygon17` → `PerformanceLab`; исходная template `SampleScene` сохранена после managed entries.

## First-person player

- `FirstPersonPlayerController` требует `CharacterController`, применяет world-space gravity, grounded stick, jump, walk/sprint и yaw/pitch с configurable mouse/gamepad sensitivity и clamp `-85°…85°`. Downward non-alloc probe исправляет только безопасный spawn в заданном vertical budget; падение ниже recovery depth телепортирует к последней подтверждённой точке.
- `PlayerInputRouter` один раз разрешает и кэширует actions. `Move/Look/Jump/Sprint/Aim` читаются как continuous state. Fire/Reload, slots `1–4` и wheel вызывают единственный `WeaponController`; target next/previous/direct `T01–T05`, restore current/all и future replay/pause controls проходят через typed command path. Контроллер намеренно не подписывается на `CommandIssued`, поэтому один input edge не обрабатывается дважды.
- `PlayerInputGate` блокирует physical world commands при UI focus, slider drag, потере application focus и `Paused/Playback/Scrubbing`. UI map остаётся активной. Stage 23 public UI path допускает только explicit weapon/target/restore whitelist и только в `LiveRecording`; `Fire` через UI запрещён. `Tab` открывает HUD focus/unlocked cursor, `Escape` освобождает его; при возврате в clean gameplay cursor снова lock/hide.
- В `Polygon17` target navigation проходит через единственный scene-owned `Polygon17TargetGalleryController`: `Q/E`, Previous/Next и direct `T01–T05` выбирают ровно пять logical exhibits и синхронизируют representative stable ID с `TargetService`. В сценах без gallery (`PerformanceLab`) `PlayerInputRouter` сохраняет fallback на прямой stable-ID registry. T05 остаётся multi-shell exhibit: selection перемещает весь root и сохраняет все instance states; `TargetService.CurrentTargetId=5001` остаётся representative ID, а current HUD restore вызывает bounded group `5001…5012`.
- Fire и Reload теперь проходят через clock-driven weapon state/ammo gates. Они остаются заблокированы общим UI/mode gate; дополнительно `WeaponController` fail-closed отклоняет fire вне `LiveRecording`.
- `PlayerWeaponViewmodel` показывает ровно один из четырёх уже одобренных candidate prefabs как floating weapon. Body, legs, rigged hands, viewmodel colliders, `Rigidbody` и пустые Animator states отсутствуют. Equip/reload offsets, recoil, sway и aim FOV являются procedural presentation и получают параметры выбранного `WeaponDefinition`.
- `FirstPersonCameraRig` использует одну URP Base world camera и одну Overlay camera только для layer `PlayerWeapon`. Единственный `AudioListener` расположен на world camera. World camera исключает `PlayerWeapon`; layer исключён из всех physics layer pairs, поэтому render-only geometry не участвует в projectile/collision queries и не клиппуется world depth.

## Simulation clock и timeline contract

### Ownership и источники времени

`ImpactLab.Simulation.SimulationClock` — обычный sealed `IDisposable` object, не `MonoBehaviour` и не mutable singleton. Единственный primary `ServiceBootstrap` создаёт его при успешной инициализации, передаёт в owner-only `Advance` только `Time.unscaledDeltaTime` и вызывает owner-only `Dispose` при уничтожении persistent root. Остальные подсистемы получают отдельный `ISimulationClock` façade: он позволяет читать время, менять режим/cursor на границе timeline, получать timestamps и управлять tick registrations, но не допускает второй `Advance` или внешний `Dispose`. Повторный `ServiceBootstrap.Initialize()` сохраняет тот же clock/facade; duplicate Bootstrap отклоняется до создания clock.

Clock никогда не читает и не изменяет `Time.timeScale`. Поэтому project pause является `SimulationMode.Paused`, а не побочным эффектом глобального масштаба Unity. Отдельный `UnscaledUiTimeSeconds` продвигается во всех режимах, включая pause/scrub, и не является simulation time.

Bootstrap defaults этапа 9:

- fixed tick — `1/60 s` (`0.016666668` после float serialization);
- максимум `64` fixed ticks за один вызов `Advance`;
- initial deterministic seed — `170017`.

Если frame delta требует больше лимита, оставшееся время сохраняется как catch-up debt; оно не отбрасывается и не превращается в один variable tick. Регистрация/сортировка tickables выполняется только при lifecycle-изменении. Steady fixed-tick iteration не создаёт коллекции, LINQ или delegate snapshots.

### Режимы

| Режим | Автоматическое продвижение | Seek | Фактическое назначение после этапа 25 |
|---|---|---|---|
| `LiveRecording` | вперёд fixed ticks | запрещён | авторитетный live frontier и bounded запись observed events/tracks |
| `Paused` | simulation time/ticks стоят; UI time идёт | запрещён | остановка без накопления wall-time catch-up; pre-pause sub-tick remainder сохраняется |
| `Playback` | вперёд fixed ticks | разрешён вперёд/назад | чтение уже записанных tracks разрешено, но applicator/reverse-rate ещё не реализованы |
| `Scrubbing` | отсутствует | разрешён вперёд/назад | явная установка replay cursor без записи; tracks существуют, их scene applicator ещё отсутствует |

Seek отклоняет negative/NaN/Infinity, значения без достаточной `double`-точности для следующего fixed tick и очищает старый accumulator. Seek и mode transition разрешены только между canonical ticks: попытка вызвать их из tick callback fail-closed возвращает `false`, поэтому immutable `SimulationTickContext`, clock properties и timestamps поздних фаз не расходятся. Возврат в `LiveRecording` не может поставить время раньше последнего live frontier; branching record из прошлого пока не поддерживается и не имитируется. Смена режима публикует `SimulationModeChanged` только при реальном переходе; handler видит уже установленный новый режим. `Dispose` очищает mode subscribers и tick registrations.

### Fixed tick order

`ISimulationTickable` фиксирует `TickPhase`, stable integer `TickOrder` и `Tick(in SimulationTickContext)`. Clock сортирует registrations один раз по `(phase, TickOrder, registrationOrdinal)`. Повторная регистрация той же ссылки возвращает `false`; повторная отмена безопасна. Изменения registrations внутри callback откладываются до границы tick, поэтому новый объект начинает работу со следующего tick и не сдвигает текущий обход.

Canonical phase order:

1. `ProjectileSimulation = 100` — central pooled swept projectile simulation.
2. `ImpactBatching = 200` — `DeformableMesh` применяет ordered due requests к per-instance CPU vertex state.
3. `MeshUpload = 300` — `MeshUpdateBatcher` принимает логическую ready/dirty фазу; реальный Unity Mesh commit откладывается до render-frame gate.
4. `Recorder = 400` — `TimelineRecorder` фиксирует уже применённое post-simulation состояние в bounded session stores.

Несколько catch-up ticks могут произойти в одном render frame. Реализованный `MeshUpdateBatcher` на `MeshUpload` phase коалесцирует dirty targets, а в `LateUpdate` отправляет финальное CPU state не чаще одного раза на объект за render frame. Disable/re-enable сохраняет registry, снимает stale scheduled flags и повторно планирует оставшуюся dirty geometry. Это функционально покрыто счётчиками и PlayMode test, но hardware/GC budget отдельно ещё не измерен.

### Ordered event timestamp и seed

`SimulationClock.CreateEventTimestamp()` выдаёт immutable `SimulationTimestamp`:

- `TimeSeconds` — текущий simulation cursor;
- `TickIndex` — fixed tick index;
- `SequenceId` — глобальный `ulong` данного clock lifetime, начиная с `1`, не сбрасываемый seek;
- `DeterministicSeed` — integer-only SplitMix64-derived seed из bootstrap seed и sequence.

Два события одного времени имеют одинаковые seconds/tick, но разные sequence/seed. Одинаковые initial seed и порядок запросов дают одинаковую seed sequence и не меняют `UnityEngine.Random.state`. Simulation time монотонно в `LiveRecording`; Playback/Scrubbing намеренно могут перемещать cursor назад, поэтому event ordering одного времени опирается на sequence.

Stage 9 добавляет overloads `ImpactData.TryCreate*`, принимающие clock-issued `SimulationTimestamp`: `ImpactData` сохраняет tick/sequence/seed без потери. Старые Stage 8 overloads `double timestamp + uint seed` оставлены только для source compatibility тестов и имеют `SequenceId=0`; новые runtime producers обязаны использовать clock-issued overload.

### Граница timeline и PhysX

Project timeline управляет только будущими projectiles, weapon/replay events и фактическим состоянием деформируемых meshes. Обычная физика мира может продолжать жить отдельно. Реализованный collision producer наблюдает live `OnCollisionEnter`, но получает timestamp/seed от Clock только после threshold/cooldown gates. `Playback`/`Scrubbing` не пытаются запускать PhysX назад, восстанавливать rigidbody world или получать геометрию повторным проигрыванием forces. Reverse replay позже читает записанные projectile/geometry tracks; collision/explosion callbacks являются наблюдаемыми live producers, а не обратимой физической истиной.

## Core impact contracts

### `ImpactKind` и `ImpactData`

`ImpactKind` имеет ровно пять стабильных значений: `Bullet=0`, `Pellet=1`, `Collision=2`, `Explosion=3`, `Debug=4`.

`ImpactData` реализован как non-serializable `readonly struct`, передаваемый по `in`; `default(ImpactData)` невалиден. Он не содержит `GameObject`, `Material`, producer component, Mesh или строки. Поля:

- `WorldPointMeters` — world-space точка, метры;
- `SurfaceNormalWorld` — единичная нормаль наружу от receiver;
- `IncomingDirectionWorld` — единичное направление движения к receiver;
- `VelocityMetersPerSecond` — world-space velocity/relative velocity, `m/s`;
- один физический driver, выбранный `ImpactMagnitudeMode`: масса `kg`, явно заданная энергия `J` либо impulse `N·s`;
- `RequestedRadiusMeters` — запрос producer до surface scaling;
- `Timestamp` — clock-issued `SimulationTimestamp` с seconds, tick, глобальным sequence и event seed; compatibility properties сохраняют `SimulationTimestampSeconds`, `SimulationTickIndex`, `SimulationSequenceId` и `DeterministicSeed` без allocation;
- `SourceId` — стабильный ненулевой numeric ID producer; это не `GetInstanceID()` и не имя объекта;
- `Kind`.

Три семейства фабрик исключают двойной учёт величин: `TryCreateKinetic`, `TryCreateEnergy`, `TryCreateImpulse`. Авторитетный scalar задаёт discriminant `KineticEnergy / ExplicitEnergy / Impulse`; неактивные scalar fields равны нулю. Stage 9 overload принимает `in SimulationTimestamp` и fail-closed отклоняет default/нулевой sequence. Нормали и направления нормализуются в double precision. Невалидные значения не исправляются молча: factory возвращает `false`, default result и flags `ImpactValidationError`.

Энергия в SI фиксируется явно:

```text
Kinetic: E = 1/2 * m * |v|^2
Explicit: E = suppliedEnergyJoules
Impulse: E_equiv = 1/2 * J * |v_relative|
```

Impulse-формула — документированная full-stop оценка transferred work: `N·s × m/s = J`, а не попытка восстановить всю динамику PhysX. Collision producer обязан передавать contact relative velocity; explosion без такой пары использует explicit-energy factory. Orientation gate требует `dot(incoming, outwardNormal) < -0.0001`; для ненулевой velocity дополнительно `dot(normalize(velocity), incoming) >= 0.5`. Raw validation также отклоняет NaN/Infinity, нулевые directions/source ID, неположительные mass/energy/impulse/radius, отрицательное время и величины выше диагностических SI limits (`20 000 m/s`, `100 000 kg`, `1e9 J`, `1e7 N·s`, `10 m` requested radius).

### `IImpactReceiver`

Реализована единственная команда `void ReceiveImpact(in ImpactData impact)`. Интерфейс не обещает, что receiver обязательно деформирует mesh: одна и та же шина пригодна для test spies, визуальных реакций и целей. Bullet, Pellet, Collision, Explosion и Debug проходят через один тип без знания Mesh.

Поиск receiver выполняется без `GetComponents`/создания списков на каждый hit: ссылка кэшируется при регистрации collider/projectile target либо извлекается через заранее подготовленный adapter.

## Deformation module

### `DeformationProfile`

Реализован как `ScriptableObject` только с surface-response authoring data, без mutable vertex state и без названий оружия: effective hardness `H` в Joules, radius/depth multipliers, maximum cumulative displacement `m`, falloff enum, rim strength, deterministic noise amplitude fraction/frequency `cycles/m`, receiver-local anisotropy axis/amount, blend incoming direction с inward normal, passive recovery mode/speed `m/s`/fraction, tangent quality, `ColliderUpdatePolicy`, collider sync interval `0.05–1.0 s` и typed `MaterialImpactEffectProfile` reference.

Все designer-facing поля имеют tooltip, диапазон/единицы и `OnValidate`. Inspector clamp не является runtime security boundary: `Validate` и `TryBuildSnapshot` повторно проверяют finite/ranges/enums/effect reference и fail closed. Calculator принимает immutable `DeformationProfileSnapshot`; asset профиля не меняется.

Пять canonical assets Stage 8:

| Surface profile | Основное различие |
|---|---|
| `DP_Wood_Anisotropic` | `H=160 J`, узкий radius, grain axis `+Y`, anisotropy `0.60`, noise `8%`, residual |
| `DP_Basalt_RigidNoisy` | `H=900 J`, малый radius/depth, sharp falloff, noise `28%`, no recovery |
| `DP_Steel_WidePlastic` | `H=420 J`, radius multiplier `1.70`, depth cap `0.12 m`, noise `3%`, partial springback `12%` |
| `DP_Concrete_Granular` | `H=650 J`, средний footprint, depth cap `0.085 m`, noise `16%`, no recovery |
| `DP_Soft_Sandbag` | `H=45 J`, radius multiplier `1.55`, depth cap `0.18 m`, noise `14%`, partial linear recovery `35%` at `0.012 m/s` |

Каждый profile ссылается на отдельный `FXP_*` asset со stable effect ID `801…805` и debug color. Optional VFX/decal/audio references намеренно не назначены до соответствующих content stages; runtime dispatch уже не требует `material.name`/`GameObject.name`.

### `ImpactResponseCalculator`

Pure calculator не обращается к Mesh, Transform, Time, `UnityEngine.Random` или именам assets. Для валидных `E>0`, `H>0`:

```text
q = E / (E + H)
r_raw = requestedRadius * radiusMultiplier * sqrt(q)
d_raw = requestedRadius * depthMultiplier * q
r = clamp(r_raw, 0.001 m, 2.0 m)
d = min(d_raw, profile.maxCumulativeDisplacement, 0.5 m, 0.75 * r)
direction = normalize(lerp(incomingDirection, -surfaceNormal, normalDirectionBlend))
```

При взаимном уничтожении двух direction vectors используется детерминированный fallback `-surfaceNormal`. `maxCumulativeDisplacement` здесь является fail-safe upper bound одного response; Stage 10 stateful solver дополнительно clamp-ит фактическое накопленное смещение каждой вершины относительно original position.

`ImpactResponse` хранит bounded radius/depth/direction, uncapped diagnostics, cap flags и validated surface metadata для solver/effect dispatch. Geometry noise sample строится integer hash-функцией только из `DeterministicSeed` и fixed physical stream; замена effect profile/ID не меняет геометрию. Amplitude ограничена `depth × profile.noiseAmplitudeFraction`. `DeterministicImpactRandom.SampleUnitDisk(seed, pelletIndex)` подготовлен для воспроизводимого shotgun spread и не меняет global Unity random state.

Историческая граница Stage 8 заканчивалась response plan. Stage 10 подключил его к runtime geometry owner, Stage 11 заменил reference-normal hot path на dirty solver, Stage 12 добавил conservative bounds/collider sync, Stage 13 подключил collision producer, Stage 14 — explicit target restore, Stage 16–20 — pooled bullet/pellet producers и weapon orchestration, Stage 21 — pooled grenade lifecycle и общий explosion producer, а Stage 25 — bounded recorder factual patch metadata и restore outcomes. Passive profile recovery, replay/apply UI, exact reverse-geometry state и production dynamic-collider mapping по-прежнему отсутствуют.

### `DeformableMesh`

Фактический lifecycle после Stage 14:

1. Проверить profile/BakeData, stable target ID, readable triangle topology, fingerprint, tangent prerequisites и unit/orthogonal positive world basis.
2. Один раз создать уникальную runtime-копию `MeshFilter.sharedMesh`, вызвать `MarkDynamic`, назначить копию только этому `MeshFilter` и сохранить source mesh только для чтения.
3. Скопировать original/current positions, normals, tangents, bounds и triangles всех submeshes в `RuntimeMeshData`.
4. Скопировать complete-link displacement groups в per-instance `SeamDisplacementMap`; один раз построить immutable `MeshTopologyCache` и `MeshSpatialGrid` по original geometry.
5. При приёме request атомарно зафиксировать point и displacement direction в receiver-local space и добавить immutable request в fixed-capacity ordered array.
6. На `ImpactBatching` выбрать due requests в strict ordered queue, partition-ить их по exact `Timestamp.TickIndex`, выполнить отдельную accumulation/clamp/triangle-safety transaction каждой tick-группы и объединить принятые dirty vertex closures.
7. Один раз финализировать dirty-normal batch и запланировать dirty target в `MeshUpdateBatcher`; несколько simulation ticks до одного render frame дополнительно coalesce-ятся.
8. В `LateUpdate` выполнить ровно один `SetVertices` и один `SetNormals` для geometry commit, затем только при срабатывании policy выполнить tangent rebuild. CPU state не перечитывается из Mesh.
9. Держать render bounds в заранее вычисленном envelope `original bounds ± maximum cumulative displacement`; после reset восстановить exact original bounds в том же commit. `RecalculateBounds` не вызывается на impact path.
10. Во втором post-upload проходе `MeshUpdateBatcher` проверить collider dirty/generation и выполнить максимум один разрешённый sync; render runtime Mesh никогда не назначается `MeshCollider`.
11. Зарегистрировать instance в Bootstrap-owned `TargetService` по `StableTargetId`; service выбирает target, но не владеет geometry buffers.
12. Для explicit restore использовать тот же CPU state/upload/collider pipeline, затем при уничтожении вернуть source mesh/collider assignment и освободить только принадлежащие экземпляру runtime-копии.

Прямое изменение imported `sharedMesh` запрещено. Public `ResetDeformation` остаётся compatibility entry к тому же exact-original core, который использует `RestoreMode.Immediate`; отдельного расходящегося reset path нет. Успешный low-level reset по-прежнему означает, что frame-gated upload принят batcher-ом. Explicit restore меняет только instance-owned current state; source fingerprint/hash и topology остаются неизменными.

### Restore subsystem

`RestoreMode` имеет стабильные значения `Immediate=0`, `Smooth=1`; для smooth `RestoreTimingMode` задаёт `Duration=0` либо `Speed=1`. Immutable `RestoreOptions` fail-closed валидирует duration `0.001–120 s` или speed `0.0001–100 m/s`; `default(RestoreOptions)` является валидным Immediate command.

`TargetService` — Bootstrap-owned fixed-capacity registry, отсортированный по уникальному `DeformableMesh.StableTargetId`. Public API предоставляет `RestoreCurrentTarget`, `RestoreTarget(targetId)` и `RestoreAllTargets`; all-target command получает один clock-issued timestamp и обходит targets в stable ID order. Service владеет только registry/current selection и command stamping, а не vertices. Команды принимаются только при доступном Clock в `LiveRecording`/`Paused`; smooth sampling выполняется на live fixed ticks, поэтому pause не продвигает transition.

Restore command является ordered state boundary: старые pending impacts target очищаются, а timestamp boundary не позволяет им появиться после restore. Immediate копирует exact original positions/normals/tangents, восстанавливает mutable dirty-normal/spatial diagnostics и current deformation statistics, exact original bounds и policy-consistent collider state через общий coalesced upload path. Lifetime profiler/upload/recook counters остаются монотонными и не смешиваются с statistics текущей deformation epoch.

Smooth один раз копирует factual current positions в заранее выделенный per-instance start buffer. Для duration-mode `p = clamp01((clockTime - startTime) / duration)`; speed-mode сначала вычисляет `effectiveDuration = maximumStartDisplacement / speed`, затем использует ту же normalized progress. Каждый sample вычисляет `original + (capturedStart - original) × (1-p)`, а не lerp от предыдущего sample, поэтому результат не зависит от render FPS и catch-up chunking. Intermediate state использует dirty-normal solve, conservative bounds и существующие tangent/collider policies; один object всё ещё имеет максимум один positions/normals upload за render frame. Terminal sample делегирует exact-original core, чтобы исключить drift.

Только полностью валидированный, order-compatible impact отменяет active restore. Cancellation не делает snap: factual partial CPU state остаётся текущим, и новый impact продолжает deformation из него. Новая restore command завершает старую с `SupersededByRestore`. Terminal immutable `RestoreEvent` содержит command timestamp/scope/options/effective duration/outcome и `RestorePatch` из before/after `RestoreStateSnapshot`; snapshots хранят IDs/generations/hash/bounds/dirty/statistics, но не alias-ят mutable vertex arrays. Stage 25 записывает эту factual metadata и hashes; exact vertex-state track и replay UI по-прежнему отсутствуют.

Explicit restore не активирует `DeformationProfile.RecoveryMode`. `DeformationRecoveryMode` остаётся surface metadata для будущего passive material recovery и не должен смешиваться с user/service restore commands.

### Topology cache

`MeshTopologyCache` один раз строит immutable данные, зависящие только от source topology:

- плоские triangles всех submeshes с сохранением исходных vertex indices;
- CSR lookup `vertex → incident triangles`;
- исходный area-weighted face vector каждого triangle и его double area;
- исходную сумму incident face vectors каждого vertex;
- degenerate triangles как нулевой вклад, не как источник `NaN`.

BakeData остаётся shared read-only, но `SeamDisplacementMap` копирует его CSR-группы в runtime-owned arrays. Совпадающие indices получают один абсолютный displacement, при этом hard-edge/UV-seam indices не свариваются и их normals остаются независимыми. Mutable current face vectors, vertex sums, stamps, dirty buffers и counters принадлежат конкретному `DirtyNormalSolver` экземпляра. Asset-side BakeData валидируется по geometry fingerprint до создания runtime Mesh.

### Spatial cache

`MeshSpatialGrid` — uniform spatial hash по исходным центрам displacement groups в local space. Он неизменяем после initialization; каждый запрос расширяется на `impact radius + profile max cumulative displacement + maximum group extent`, а точный distance test выполняется уже по current geometry. Это гарантирует отсутствие false negatives при разрешённой глубине накопленной деформации без перестройки индекса. Критерии:

- query не выделяет память;
- результат пишется в preallocated candidate buffer;
- meshes с не более чем `24` groups используют явно считаемый linear fallback; запросы свыше `32 768` cells или с невалидным range используют безопасный full-scan fallback;
- candidate/visited-cell, linear/full fallback и timing counters доступны development diagnostics;
- Stage 11 по-прежнему требует заранее запечённый scale и fail-closed отклоняет non-unit, mirrored и sheared world basis; поддержка произвольной world metric намеренно не имитируется;
- выбор структуры подтверждается профилированием на фактических meshes.

### Normal solver

`DirtyNormalSolver` поддерживает per-instance current face vectors и суммы incident face vectors. После batch он собирает incident dirty triangles через topology CSR, вычитает старый face contribution из трёх vertex sums, пересчитывает cross product по current positions, добавляет новый contribution и нормализует только closure vertices затронутых triangles. Все остальные normal values остаются byte-identical. Вырожденный/non-finite face даёт нулевой вклад и безопасный finite fallback normal.

Hard edges сохраняются естественно, потому что кэш не объединяет разные vertex indices. Совпадающие seam indices двигаются через общий displacement group, но normal sum не разделяют. При доле dirty triangles по умолчанию `>= 60%` либо при невалидной накопленной сумме solver выполняет считаемый full CPU rebuild. Опциональное reference comparison вычисляет полный area-weighted результат в заранее выделенных buffers, не вызывает Unity `RecalculateNormals` и по умолчанию выключено.

Positions и normals отправляются по одному разу за geometry commit. Tangents имеют независимую policy: `Off`, `Debounced`, `OnImpactEnd` или измеряемый `FullReference`; `RecalculateTangents` не вызывается на каждую дробину. Числовые значения enum сохранены для существующих serialized profile assets.

### Stage 10 prefab binding и runtime граница

Пять production target candidates подключены patch-only Editor tool без rebuild исходных assets: T01–T04 имеют stable target IDs `1001/2001/3001/4001`, а двенадцать независимых T05 bag shells — `5001…5012`. Каждый track получает matching typed `DeformationProfile` и `DeformationMeshBakeData`; `RigidVisual`, `CollisionProxy`, materials и generated source Mesh не изменяются solver-ом.

Solver реализует smoothstep-like radial falloff, profile rim, deterministic spatial noise, local anisotropy и cumulative vector-magnitude clamp. Перед принятием изменения выполняется bounded half-step backoff, если incident triangle инвертируется или падает ниже допустимой доли исходной площади. Topology, UV, indices и submesh assignment неизменны; runtime subdivision/cutting отсутствуют.

## Impact producers

### Projectile simulation

Stage 16 реализует один Bootstrap-owned `ProjectilePool` как единственный `ISimulationTickable` в фазе `ProjectileSimulation=100`. Четыре family definitions суммарно прогревают ровно `128` visual instances, включая `64` Shotgun Pellet slots. После warm-up spawn только активирует свободный стабильный slot; на выстрел нет `Instantiate/Destroy`, а исчерпание capacity возвращает явный `PoolExhausted` и увеличивает counter. Stage 17 добавляет nonbreaking `ProjectileLaunchParameters`: конкретное оружие передаёт физические mass/gravity/drag/lifetime/range и итоговые deformation radius/energy multiplier на каждую активацию, поэтому эти поля не остаются декоративными данными.

Каждый slot хранит previous/current position и velocity, физический возраст, накопленную дальность, owner root, stable `ProjectileId`, уникальный для активации `ActivationId`, per-slot generation и последний terminal sample. Stage 20 дополнительно переносит immutable `ProjectileReplayIdentity = (WeaponId, ShotSequence, PelletIndex, PelletSeed)` от fire transaction через spawn/sample до terminal impact event; identity не заменяет pool-lifetime `ProjectileId`/activation identity. Интегратор решает `dv/dt = gravity - drag × velocity` аналитически для constant gravity/linear drag; при нулевом drag получается точная парабола. `DemonstrationSpeedScale=0.01…1` масштабирует локальный ballistic `dt`, а не начальную скорость и не заменяет путь raycast-ом. В `Playback/Paused/Scrubbing` live pool не движется и не создаёт impacts.

Между previous/current physical centers выполняется bounded `PhysicsScene.SphereCast` в заранее выделенный buffer. Результаты не считаются отсортированными: выбирается минимальная distance, equal-distance tie внутри текущей session разрешается `Collider.GetInstanceID`. Заполнение всего buffer трактуется fail-closed как `SweepBufferOverflow`, а не как разрешение потенциально пропустить ближний collider. `PlayerWeapon` layer 8 и `ReplayGhost` layer 9 принудительно исключаются из mask; shooter исключается точным owner-root/subtree test. Для bullet/pellet первый допустимый solid hit завершает projectile и при активном `IImpactReceiver` создаёт ordered kinetic event. Grenade использует тот же swept contact, но terminal authority задаёт `ContactOrFuse`/`FuseOnly`: contact синхронно вызывает ExplosionService либо bounded analytic bounce, а fuse ограничивает интеграционный шаг точным endpoint. Ни grenade, ни explosion не подменяются hitscan.

Lifetime и range ограничивают ещё предстоящий sweep, поэтому hit за terminal boundary невозможен. Нелинейные range/contact times при drag/gravity находятся фиксированным числом coarse bracket + bisection iterations. Пул хранит последний hit/despawn sample после возврата slot до следующей активации. Physical root всегда находится в center swept sphere; увеличенная first-party mesh и root `TrailRenderer` являются только визуалом. Trail/particles кэшируются на warm-up и очищаются на return/rent; `autodestruct` и любой `ParticleSystemStopAction`, отличный от `None`, отклоняются.

Текущая render-поза обновляется на fixed tick без отдельной render-frame interpolation. Stage 25 recorder сохраняет fixed samples и даёт bounded interpolation API для будущего playback, но live render-frame applicator ещё отсутствует. Development-only trajectory использует compile guards `UNITY_EDITOR || DEVELOPMENT_BUILD`; markers `ImpactLab.Projectiles.PoolWarmUp/PoolSpawn/Tick/Sweep/Impact/PoolReturn` доступны Profiler.

### Weapon inventory

`WeaponDefinition` является immutable-at-runtime designer asset со stable ID/display name, fire mode/cadence, magazine/reserve, reload mode/duration, equip duration, projectile family/prefab и физическими launch overrides, pellet/spread policy, deformation multipliers, recoil/sway/aim FOV, procedural mechanism policy и optional VFX/audio references. Для grenade family тот же asset дополнительно формирует validated `GrenadeFlightParameters` и `ExplosionParameters`. Текущие stable IDs: Pistol `1701`, Pump Shotgun `1702`, Sniper Rifle `1703`, Grenade Launcher `1704`. Pistol/Sniper/Shotgun сохраняют проверенные Stage 18–20 detailed passes; canonical Stage 21 Grenade balance, authoring, tests и visual evidence проверены и зафиксированы в `WEAPON_BALANCE.md`/`PROJECT_STATE.md`.

`WeaponInventory` владеет ровно четырьмя runtime slots. Каждый slot кэширует существующие `Muzzle`/`AimReference`, отдельные `AmmoState` и pure `WeaponStateMachine`. Exact states: `Unequipped → Equipping → Idle → Firing → Cooldown` и `Idle → Reloading → Idle`; переходы используют абсолютное время `SimulationClock`, не Animation Events. Ammo списывается один раз только после принятого полного fire batch; reload переносит rounds только на terminal clock boundary. Переключение отменяет reload текущего slot и запускает equip выбранного.

`WeaponController` является единственным fire/reload/switch command sink. Он строит immutable `FireRequest` и публикует selection/ammo/state/fire result events; Stage 23 `GameplayHudPresenter` потребляет authoritative snapshots, а Stage 25 `TimelineRecorder` идемпотентно подписывается на тот же authoritative fire boundary. Camera aim ray определяет безопасную convergence point, но physical projectile всегда рождается в `Muzzle`; отдельный camera→muzzle non-alloc query отклоняет выстрел, если ближайшая стена находится перед стволом. Shooter hierarchy, `PlayerWeapon` и replay ghosts остаются исключены downstream pool. Один shotgun request получает shot seed, а каждый pellet — отдельный derived non-zero seed и replay identity; перед десятью synchronous spawns выполняется family-capacity preflight, и один shell списывается только после полного принятого batch.

Inventory configuration не содержит deformation implementation и не ветвится по material/object name. Все четыре оружия делегируют Stage 16 `ProjectilePool`, а первый swept receiver hit продолжает общий `ImpactData → IImpactReceiver` pipeline.

### Collision adapter

`CollisionImpactEmitter` размещается на принадлежащем источнику динамическом `Rigidbody`, обрабатывает только `OnCollisionEnter` и не изменяет чужие colliders/bodies. Он использует полный `collision.impulse`, `relativeVelocity` и массу доступного source body, требует одновременного прохождения настраиваемых minimum impulse и closing-speed thresholds, а затем за один проход выбирает representative contact. Нормаль фиксируется наружу от target receiver, знак relative velocity закрепляется один раз, а incoming direction направляется в target в соответствии с orientation contract `ImpactData`.

Один physics callback создаёт не более одного `ImpactData`, независимо от числа contacts. Source-owned fixed-capacity cooldown хранится per receiver: resting `OnCollisionStay` не является producer path, а bounce/re-entry того же источника в cooldown подавляется до получения timestamp, поэтому rejected events не расходуют sequence Clock. После gates emitter вызывает `ImpactData.TryCreateImpulse` с clock-issued timestamp/seed и передаёт результат target-side `DeformationCollisionReceiver`, который является только явным relay к настроенному `IImpactReceiver`; material response остаётся profile-only.

`PerformanceLab` содержит отдельный управляемый ram fixture: ram idle/kinematic до explicit launch, параметры mass/speed доступны дизайнеру, telemetry различает nominal source kinetic energy, measured collision impulse и `ImpactData` equivalent energy. Подготовленный T03 scene-instance остаётся статичным на authored compound primitive `StaticProxy`; ни target `Rigidbody`, ни concave runtime `MeshCollider` к нему не добавляются. Fixture является служебной демонстрацией, а не production map или standalone performance evidence.

Детерминирована нормализация одинакового уже извлечённого collision input при одинаковом clock seed. Actual PhysX contact generation/trajectory не объявляется bit-exact между машинами и не используется как reverse-replay truth.

### Explosion service

Bootstrap-owned `ExplosionService` выполняет один synchronous `Physics.OverlapSphereNonAlloc` непосредственно из terminal grenade path в фазе `ProjectileSimulation=100`. Такой вызов сохраняет фактический projectile traversal/Clock order: explosion получает один clock-issued timestamp/seed до более поздних projectile events того же tick, а `DeformableMesh` принимает его до `ImpactBatching=200`. `ProjectilePool` ставит per-slot one-shot detonation latch до вызова сервиса, поэтому совпавшие contact/fuse условия не могут породить второй blast.

Сервис заранее выделяет overlap, line-of-sight, unique-receiver и unique-`Rigidbody` buffers. Несколько child colliders агрегируются по receiver reference либо non-zero `IImpactReceiverIdentity.StableTargetId`, затем candidates сортируются по stable target ID. На каждый уникальный receiver отправляется не более одного `ImpactData.TryCreateEnergy(ImpactKind.Explosion, ...)`; surface point/normal и радиальное incoming direction берутся из representative visible contact. Distance curve равна `pow(max(0, 1 - distance/radius), exponent)`; Stage 21 authored exponent `1` означает строго linear falloff. Material response, cumulative displacement cap и отсутствие fracture остаются полностью profile/solver-owned.

Occlusion является строгой: reusable `RaycastNonAlloc` должен доказать line of sight. Закрытый receiver получает ноль deformation requests, а насыщенный LOS buffer также fail-closed блокирует этот candidate. Saturation общего overlap buffer блокирует весь physical fan-out, saturation receiver/rigidbody buffers блокирует соответствующий класс результата; все случаи считаются отдельно. Один receiver, найденный через несколько colliders, не дублируется.

Dynamic `Rigidbody` получает ровно один `AddForceAtPosition(..., ForceMode.Impulse)` только если его root layer входит в explicit `rigidbodyForceLayerMask`; нулевая mask является безопасным visual/deformation-only значением. Owner hierarchy, kinematic/inactive bodies и occluded bodies пропускаются. Сервис не добавляет и не перенастраивает чужие physics components.

`ExplosionEvent` и per-target `ExplosionTargetEvent` сохраняют projectile handle, fire/replay identity, detonation reason, timestamp/seed, center/radius, falloff и bounded outcome counters. Pooled VFX/audio instances создаются только при initialization, очищаются и повторно используются; detonation не создаёт временный effect/audio object. Stage 25 `TimelineRecorder` сохраняет observed explosion metadata в bounded store; scene playback/apply по-прежнему отсутствует.

## Collider policy

Деформируемая render geometry и collision geometry разделены. Exact enum contract:

- `StaticProxy = 0`: production default; primitive/compound proxy не меняется, visual/collider divergence намеренна и диагностируется;
- `ThrottledMeshCollider = 1`: dirty generations объединяются, sync не чаще `ColliderSyncIntervalSeconds` по unscaled time;
- `OnDeformationEnd = 2`: один sync после явной boundary, включая latch до обработки последней дробины;
- `ImmediateReference = 3`: один sync после каждого coalesced render commit, только debug/reference.

Для трёх dynamic policies `RuntimeColliderSync` создаёт отдельную instance-owned collision Mesh. Visual runtime Mesh к `MeshCollider` не назначается: перед копированием positions collider mesh временно отсоединяется, затем один раз назначается обратно под `ImpactLab.Deformation.ColliderSync`; исключение восстанавливает последнее collision assignment. Перед initialization и каждым sync повторно отклоняется non-kinematic `Rigidbody`. Batcher сначала завершает render upload, затем сканирует fixed registry и сравнивает geometry/synced generations, поэтому несколько pellets и даже несколько logical ticks одного render frame не могут вызвать независимые cooks.

Текущий dynamic reference path требует collision topology, совпадающую с source render mesh. Mapping на отдельную упрощённую deformable collision topology не реализован и не заявлен production-ready. Поэтому пять production profiles и все 16 production `DeformableMesh` используют `StaticProxy`, zero `MeshCollider`/`Rigidbody` и authored primitive `CollisionProxy`. Полный per-pellet recook и сложный concave collider на non-kinematic body запрещены. Подробная target-specific матрица — в `COLLIDER_POLICY.md`.

## Target service

Фактически реализованный `TargetService` хранит bounded registry активных `DeformableMesh`, поддерживает current target и orchestration для current/specific/group/all restore. Duplicate stable IDs fail-closed не регистрируются; enable/disable lifecycle регистрирует и снимает тот же instance. `RestoreTargetGroup` принимает pre-cached exact instances, отклоняет null/duplicate/unregistered members, выдаёт один timestamp и обходит group в registry stable-ID order. Service не является HUD, не выбирает material response и не деформирует mesh самостоятельно. `Polygon17TargetGalleryController` группирует 16 gallery mesh tracks в пять logical exhibits для выбора, метрик и restore: current охватывает выбранный group, а gallery-all — только эти 16 tracks. Global `RestoreAllTargets` сохраняет прежнюю semantics и вместе с long-range receiver, тремя blast-cell targets и service target затрагивает минимум 21 active track.

## Replay backend этапа 25

### Ownership и порядок

`ServiceBootstrap` создаёт ровно один `TimelineRecorder` после
`ProjectilePool`, `ExplosionService` и `TargetService`, а при shutdown освобождает
recorder первым. Recorder регистрируется как
`SimulationTickPhase.Recorder = 400`, то есть наблюдает уже рассчитанный projectile
state и фактически применённые deformation/restore события, не меняя физическую
логику.

На live boundary pending records коммитятся в canonical category order:
`WeaponFired` → `ProjectileSpawn`/fixed `ProjectileSample` →
`ProjectileImpact` → `DeformationPatch` → `Explosion` → `Restore` →
`ProjectileDespawn`. `ReplayEventStore` затем стабильно упорядочивает их по
`(Timestamp.TimeSeconds, session SequenceId)`. Producer sequence сохраняется
отдельно как `SourceSequenceId`; synthetic spawn/sample/despawn/session timestamps
используют session-local high-bit domain и не расходуют sequence/seed stream
`SimulationClock`.

Spawn с валидной fire identity получает точные time/tick принятого
`FireRequest`, найденного по weapon/shot, а не реконструированный
`currentTime - fixedDelta`; assigned session sequence сохраняет `WeaponFired`
раньше spawn даже на floating-point boundary. Для diagnostic projectile без
соответствующей transaction используется закэшированная точная предыдущая
recorder boundary.

### Session и stable IDs

`ReplaySession` владеет event store, `RuntimeIdRegistry`, reusable projectile tracks
и deformation tracks. Authored target/weapon/source IDs хранятся в раздельных
domains. Runtime projectile получает non-zero session-local ID по полному
`ProjectileHandle` вместе с `ProjectileReplayIdentity`; Unity instance/collider ID
не является сохраняемой identity. Полная ссылка на projectile имеет вид
`(SessionId, StableProjectileId)`.

Deformation provenance разрешается по producer kind, а не по совпавшему числу:
`Bullet/Pellet/Explosion` требуют зарегистрированный projectile activation;
`Collision/Debug` всегда остаются authored Source с
`StableProjectileId = 0`. Неизвестный projectile source и неизвестный kind
отклоняются fail-closed. У coalesced patch с несколькими contributors identity
представляет первый contributor в stable encounter order, а counts/response
описывают aggregate.

`RestoreAllTargets` остаётся обычным набором factual `Restore` records текущей
session. Только явный timeline clear/global reset вызывает
`ClearAndBeginNewSession`: outgoing session получает `SessionCleared` и summary с
hash/counts, reusable buffers логически очищаются без уменьшения capacity, а новая
session начинается с `SessionChanged`, ссылающегося на предыдущий ID. Команда
fail-closed отклоняется до любой мутации, пока `TargetService.HasActiveRestore`:
delayed terminal Smooth Restore обязан завершиться и записаться в прежнюю session.
После успешного clear retained inactive terminal pool samples становятся baseline
без ghost events, а фактически активная activation открывает свежий track на
границе новой session.

### Bounded stores и tracks

- `ReplayEventStore` — controlled-growing reusable ring с default окном `20 s`,
  максимумом `30 s`, stable insertion, deterministic numeric FNV-1a hash и
  diagnostics по count/capacity/dropped/bytes.
- `ProjectileTrack` хранит fixed-tick position/rotation/velocity/active samples и
  явный полуинтервал видимости `[spawn, despawn)`. Между factual samples применяются
  `Vector3.Lerp`/`Quaternion.Slerp`; вне retained range extrapolation запрещена.
- `DeformationTrack` хранит только metadata реально применённого coalesced patch:
  target/source/seed, point/direction, radius/depth, changed count, effect route и
  geometry generation. `Restore` дополнительно хранит factual before/after hashes.
  Полные Mesh/vertex snapshots отсутствуют.

Production defaults: `20 s`, memory budget `64 MiB`, до `256` projectile track
objects, `128` deformation tracks и `256` patches на deformation track. Event
maximum дополнительно уменьшается консервативным budget calculation. Logical clear
сохраняет прогретые arrays/objects; counters позволяют отличить retained capacity
от active payload. При заполнении projectile object limit completed track
перерабатывается только после выхода его despawn boundary из history window;
иначе acquire отклоняется наблюдаемо и retained history не теряется досрочно.

### Replay gate и граница этапа

`Playback` и `Scrubbing` блокируют recorder callbacks, session boundaries,
runtime-ID registrations и любые event/projectile/deformation mutations;
read-only lookup/interpolation/hash/JSON остаются доступны.
`Origin=ReplayGenerated` дополнительно отклоняется даже в live store. Переход из
Live сначала коммитит текущую boundary, затем очищает pending one-shots. Это
предотвращает повторную запись и spam при будущих slider callbacks.
Внешняя lifecycle mutation проходит только через
`TimelineRecorder.ClearAndBeginNewSession`; session/store/registry/track mutators
закрыты на assembly-internal уровне и не образуют обходной UI API.

Этап 25 не содержит slider UI, playback/apply adapter, full Unity Physics rewind,
NPC/player/camera track или exact geometry rewind. Metadata-only deformation track
недостаточен для восстановления произвольного vertex state; будущему geometry
playback нужен отдельный bounded keyframe/delta design. Точная версия схемы,
лимиты и lifecycle находятся в `TIMELINE_FORMAT.md`.

## Обновление кадра

Текущая runtime использует следующую последовательность; пункты 3–6 являются canonical fixed-tick phases, а input/player movement/render/PhysX callback остаются frame-level:

1. `PlayerInputRouter` обновляет UI/timeline gate, применяет CharacterController movement/look и маршрутизирует разрешённые commands.
2. `WeaponController` продвигает inventory state по clock time; принятый Fire строит camera-converged/muzzle-origin `FireRequest`, проверяет obstruction/pool capacity, активирует один или несколько projectile slots, затем атомарно списывает один round и публикует UI/replay-facing events. Pump Shotgun создаёт `10` отдельных physical pellets со stable per-pellet replay identity.
3. `ProjectileSimulation`: центральный pool продвигает активные slots, выполняет swept sphere queries и при первом receiver hit синхронно создаёт ordered kinetic `ImpactData`. Обычный PhysX world не перематывается Clock. Live `OnCollisionEnter` collision producer после threshold/cooldown использует тот же receiver contract.
4. `ImpactBatching`: active smooth restore сначала вычисляет normalized sample текущего Clock tick; затем queued impacts в stable `(TickIndex, SequenceId)` order разбиваются на отдельные per-`TickIndex` transactions. Внутри одной transaction spatial queries остаются per impact, но accumulated displacement, cumulative clamp и triangle safety применяются после полной tick-группы. Валидный новый impact уже отменил restore при приёме. Несколько due tick transactions могут быть обработаны одним flush, после чего dirty normals финализируются один раз; tangent boundary/debounce также вычисляется по simulation ticks.
5. `MeshUpload`: dirty state объявляется готовым; render-frame gate выполняет не более одного geometry commit (`SetVertices` + `SetNormals` + batched bounds) на объект, отдельно считает tangent rebuild, затем выполняет post-upload collider policy pass.
6. `Recorder`: Stage 25 фиксирует authoritative producer events, stable projectile samples, metadata-only deformation patches и restore/session boundaries в bounded stores; Mesh/vertex snapshots на tick не создаются.
7. Projectile visuals получают factual current fixed-tick pose; viewmodel получает procedural state/recoil/sway/FOV. Отдельная projectile render interpolation пока отсутствует; будущий Scrubbing оценивает recorded tracks без live ticks.

Один объект не должен загружать промежуточное состояние после каждой дробины.

## Проверяемые архитектурные инварианты

- Любой `ImpactData` создан factory; default/NaN/Infinity/negative SI data отклоняются типизированной диагностикой.
- `LiveRecording` time/tick монотонны; два event stamps одного времени имеют разные global sequence IDs и deterministic seeds.
- Tick order всегда `ProjectileSimulation → ImpactBatching → MeshUpload → Recorder`, независимо от обратного порядка регистрации; одна ссылка не тикает дважды.
- `Paused` не продвигает simulation time и не накапливает wall-time catch-up, но отдельный UI time продолжает идти; `Time.timeScale` Clock не меняет.
- Seek доступен только в `Playback`/`Scrubbing`; invalid cursor отклоняется атомарно. Bootstrap destroy dispose-ит clock, registrations и mode subscriptions.
- Одинаковые `ImpactData + DeformationProfileSnapshot + seed` дают bit-exact response на текущей закреплённой runtime/platform configuration.
- Response не зависит от `material.name`, `GameObject.name` или конкретного оружия; пять surface profiles дают разные data signatures.
- Source mesh hash не меняется после impacts/restore; terminal restore возвращает exact original positions/normals/tangents/bounds и mutable solver state без изменения topology.
- Два экземпляра одного source mesh не разделяют mutable vertex state.
- Weapon/projectile, collision и explosion producers проходят через один `IImpactReceiver` и не зависят от concrete `DeformableMesh`: bullet/pellet создаёт kinetic event после swept hit, PerformanceLab ram — один агрегированный impulse event через `DeformationCollisionReceiver`, а grenade contact/fuse синхронно fan-out-ит bounded explicit-energy `ImpactKind.Explosion`. Bullet, collision и explosion остаются тремя раздельными демонстрационными сценариями по `REQUIREMENTS_TRACEABILITY.md`.
- Ровно один `WeaponController` обрабатывает Fire/Reload/switch. Один input edge не создаёт двойной event/ammo debit; fire вне `LiveRecording`, во время UI focus/slider drag или до equip/cooldown boundary отклоняется.
- Projectile spawn position равна factual `Muzzle`, а направление сходится с camera aim point. Препятствие camera→muzzle обрабатывается fail-closed; пуля не переносится в центр экрана и не появляется за ближайшей стеной.
- Один и тот же fixed initial projectile state/definition даёт одинаковые sampled positions/velocities на текущей runtime/platform configuration; реальный PhysX query result и session-local equal-distance collider tie не объявляются cross-session replay truth.
- Pooled visual reuse сохраняет stable slot `ProjectileId`, меняет `ActivationId/generation`, очищает TrailRenderer/particles и оставляет terminal sample доступным до следующего rent. PlayerWeapon/ReplayGhost/owner colliders не расходуют event sequence.
- Threshold/cooldown rejection не расходует clock event sequence; одинаковый extracted collision input с одинаковым fresh clock seed нормализуется воспроизводимо. Межмашинная bit-exact детерминированность actual PhysX не обещается.
- Production targets остаются без `Rigidbody`/`MeshCollider`; динамическим является только принадлежащий Stage 13 fixture ram. Collision integration не меняет чужие physics components и не запускает collider recook напрямую.
- `RestoreCurrentTarget`, `RestoreTarget`, `RestoreTargetGroup` и `RestoreAllTargets` используют один `TargetService`; target isolation и stable-ID order не зависят от hierarchy/name. Group/all command разделяет один timestamp, но каждый instance завершает собственный lifecycle. Gallery current/all не захватывают unrelated production receivers.
- Smooth restore вычисляется только от captured start/original и normalized Clock progress; terminal state byte-exact, повторные restores не накапливают drift. Valid impact отменяет только restore своего target и продолжает из factual partial state.
- Restore completion означает завершённый render upload и policy-consistent dynamic collider sync; `StaticProxy` не recook-ится. Current deformation statistics/dirty сброшены, lifetime diagnostics остаются монотонными.
- EditMode fixtures подтверждают `0 B` managed allocations текущего thread для прогретых CPU-путей `MeshSpatialGrid.Query + DirtyNormalSolver` и `RuntimeMeshData.ApplyRequest + FinalizeNormalBatch`; это не доказывает полный frame/player/IL2CPP/native budget.
- Functional counters/tests подтверждают один positions и один normals channel upload каждого `DeformableMesh` за coalesced render-frame commit; standalone p95 и фактический driver upload ещё не измерены.
- Partial normal solver совпадает с независимым full area-weighted reference в tolerance, удалённые normals не меняются, hard edges не смешиваются, seams геометрически не расходятся, degenerate triangles не создают `NaN`.
- Tangent rebuild выполняется только по `Off/Debounced/OnImpactEnd/FullReference` policy и имеет отдельные planned/completed counters; его full-mesh стоимость остаётся измеряемым риском.
- Conservative bounds содержат все vertices при profile maximum displacement; reset возвращает exact original bounds без unconditional `RecalculateBounds`.
- `StaticProxy` production gallery имеет `0` runtime recooks, dynamic policies используют отдельную collider Mesh и coalesce-ят cooks; 10 same-tick pellets дают не более одного, а reset динамической fixture — один forced post-upload sync.
- Shotgun requests сохраняют строгий `SequenceId` order, но accumulation/clamp/triangle-safety boundary задаётся `Timestamp.TickIndex`: десять hits одного target/tick образуют одну mesh transaction, а разные due ticks — разные transactions. Один due flush выполняет не более одного dirty-normal solve и одного positions/normals render commit.
- Каждый physical pellet имеет replay identity `(WeaponId, ShotSequence, PelletIndex, PelletSeed)` и остаётся отдельным projectile/sample/impact; mesh batching не превращает полёт в массив raycasts и не сливает replay trajectories.
- Material effects coalesce-ятся отдельно на каждом target/tick/signature `(ImpactKind, StableEffectId)` в stable encounter order: близкие события объединяются, а hard cap равен `4` emitters. Geometry request count и raw/emitted effect counters остаются различимыми.
- Collider policy/dirty/last-sync/recook/generation diagnostics и `ImpactLab.Deformation.ColliderSync` реализованы; production topology cooking cost остаётся standalone measurement gate.
- `RestoreEvent`/`RestorePatch` не alias-ят mutable geometry; Stage 25 bounded recorder хранит их metadata/hashes под hard memory cap. Exact vertex-state playback и replay UI остаются будущими инвариантами.
- Один Input System asset содержит только `Gameplay` и `UI`; player runtime не вызывает deprecated `UnityEngine.Input`, а UI map не отключается world-input gate.
- UI focus, active slider drag, потеря application focus и `Paused/Playback/Scrubbing` исключают physical movement/look/fire/aim/reload/selection/restore. Deliberate HUD callbacks используют отдельный bounded whitelist только в `LiveRecording`; `Fire` туда не входит. Cursor возвращается к `Locked + hidden` только после возврата в разрешённый gameplay focus.
- Каждый managed gameplay scene имеет ровно один `CharacterController` player, две URP cameras в Base→Overlay stack и один `AudioListener`; player не имеет `Rigidbody`, body/legs/rigged hands.
- Все viewmodel renderers находятся на `PlayerWeapon`, не имеют colliders, исключены из world camera и всех physics layer pairs. Overlay camera не создаёт второй listener.
- Safe spawn помещает capsule bottom над solid deck в заданном clearance и не делает unbounded snap; fall recovery возвращает controller к последней принятой safe position.
- Editor namespace/type не присутствует в player assemblies.
## Stage 18 Pistol feedback and applied-impact boundary

`WeaponFeedbackPool` is presentation-only and lives on the player root beside the existing
`WeaponController`/`WeaponInventory`. It prewarms first-party muzzle and shell visuals, listens to
accepted `WeaponFireResult` and reload state transitions, and resolves already-cached active
sockets from `WeaponInventory`. It never owns ballistic state or impact authority.

The complete reference path is:

`PlayerInputRouter → WeaponController → ProjectilePool → IImpactReceiver →
DeformableMesh batch → ImpactEffectEvent`.

`ImpactEffectEvent` is emitted only after `RuntimeMeshData.ApplyRequest` reports affected vertices.
The event carries stable target/source/effect IDs and response geometry values, but no mutable Mesh
reference. Its buffer has the same fixed capacity as the deformation request queue.

Polygon17 target source prefabs retain sibling `CollisionProxy` and `DeformableShell` branches.
Stage 18 scene instances explicitly attach `DeformationCollisionReceiver` relays to primitive
proxy collider objects and serialize the nearest deformable receiver. This keeps source assets
immutable and preserves `StaticProxy`, while making projectile hits use the same public
`IImpactReceiver` contract as collision and the Stage 21 explosion producer.

## Stage 19 Sniper aim, mechanism and high-speed boundary

Sniper remains the same Stage 16/17 ballistic transaction: factual `Muzzle` spawn, fixed-tick
previous/current integration and a swept sphere query provide the only impact authority. Camera
raycasts still resolve convergence and near-muzzle obstruction; neither scope nor aim presentation
can dispatch `ImpactData`. Physical radius (`0.0025 m`), visible head/tracer and requested
deformation radius (`0.11 m`) are independent values.

`WeaponDefinition` owns the Sniper presentation policy: aim FOV/transition, scope mode, camera
recoil/recovery and procedural bolt travel/lift. `WeaponController` derives effective aim only in
aim-capable weapon states, drives exact world/weapon FOV endpoints and the passive
`WeaponScopeOverlay`, and restores hip FOV when input is locked or the state changes. The overlay
is a pre-authored non-interactive `ScreenSpaceOverlay`/`CanvasGroup`; it has no second Camera,
AudioListener, physics object, input subscription or simulation.

`PlayerWeaponViewmodel` caches one optional `ProceduralBoltHandle` per slot and evaluates absolute
normalized cooldown/reload progress from the weapon clock. It always applies motion relative to a
cached rest pose and assigns the exact rest transform at terminal boundaries, so frame rate cannot
accumulate bolt drift. The approved source Sniper prefab remains render-only and immutable; the
first-party handle is an explicit presentation overlay over a monolithic source silhouette.

Polygon17 authors a factual `120 m` Sniper lane. PerformanceLab authors a separate static
`0.002 m` primitive relay to a production steel `IImpactReceiver`; it introduces no Rigidbody or
MeshCollider recook path. Scene contracts are structurally validated, while high-speed,
one-impact, `1×`/`0.1×` sample and tracer-head behavior use isolated PlayMode physics fixtures.
An interactive end-to-end shot through both authored lanes remains a manual acceptance item.

## Stage 20 Pump Shotgun physical-pellet and batching boundary

`WD_Shotgun` authors one semi-automatic shell transaction at `70 RPM`: tube/reserve `6/30`,
per-shell reload `0.62 s`, equip `0.28 s`, and exactly `10` pooled physical pellets. Every pellet
starts at factual `Muzzle` with `320 m/s`, mass `0.0032 kg`, gravity scale `1`, linear drag
`0.035 s⁻¹`, lifetime/range `0.55 s / 45 m`, physical sweep radius `0.003 m`, and a short
presentation-only head/tracer. Definition radius `0.045 m` is multiplied by `0.9` before dispatch;
kinetic energy is multiplied by `0.72`. The procedural presentation uses weapon recoil
`0.09 m / 13°` with return `0.48 m/s`, camera kick/recovery `3.8° / 13°/s`, and pump travel
`0.105 m`. These are authored contracts; final Unity verification is recorded separately in
`PROJECT_STATE.md`.

One accepted trigger creates one clock-issued `FireRequest` and debits one shell only after a
successful ten-slot spawn transaction. `SpreadSeedPolicy.SimulationEvent` supplies the shot seed;
pellet `i` derives a non-zero seed by an integer hash of `(shot seed, i + 1)` and samples the
`2.75°` cone without touching `UnityEngine.Random`. The immutable replay join key
`(WeaponId, ShotSequence, PelletIndex, PelletSeed)` travels with every `ProjectileSpawnRequest`,
sample and impact event. Stable pool-slot `ProjectileId` and unique activation identity remain
separate lifecycle facts.

`DeformableMesh` accepts pellet impacts in strict `(TickIndex, SequenceId)` order and partitions
all due requests by exact `SimulationTimestamp.TickIndex`. Each tick group opens one
`RuntimeMeshData` transaction: individual requests may run separate spatial queries, but their
group deltas are accumulated against one captured batch start. Only after the complete group does
the solver apply the cumulative displacement clamp and triangle-safety backoff. This preserves a
predictable post-batch result instead of making clamp behavior depend on a per-pellet upload.
Different due ticks keep separate transaction boundaries; their dirty-normal closures are then
unioned and finalized once for the containing due flush, followed by one positions/normals render
commit at the existing frame gate.

Effects do not control geometry. Applied raw events are coalesced per target, tick and signature
`(ImpactKind, StableEffectId)` in stable encounter order. Nearby responses merge, and each
signature has a hard maximum of `4` emitted clusters per target/tick. Diagnostics retain both raw
and emitted counts, so presentation reduction cannot conceal pellet/mesh work.

Collider synchronization remains post-upload and policy-owned. Production Shotgun lanes use
`StaticProxy`, therefore pellet count does not create collider cooks. A dynamic reference target
may perform at most the single sync allowed by `ThrottledMeshCollider`,
`OnDeformationEnd` or `ImmediateReference` after coalescing; no pellet invokes recook directly.

The allocation-free `DeformationBatchDiagnostics` snapshot exposes last processed tick,
hits-per-target, lifetime mesh batch count, positions upload count, normal solve/upload counts,
collider recook count and raw/emitted effect counts. Shot diagnostics expose requested/spawned
pellets, shot sequence and spread seed; projectile diagnostics retain stable slot/activation and
replay identities. Relevant markers remain `ImpactLab.WeaponController.Fire`,
`ImpactLab.Projectiles.Tick/Sweep/Impact/PoolReturn`,
`ImpactLab.Deformation.ApplyBatch/DirtyNormalSolve/UploadPositions/UploadNormals/ColliderSync`
and `ImpactLab.WeaponFeedbackPool.Emit/Tick`.

The fixed pool is an explicit capacity/memory tradeoff: Shotgun owns `64` prewarmed pellet slots,
normal fire performs a ten-slot preflight, and runtime expansion/shot-time allocation is forbidden.
Pool exhaustion rejects the shell transaction observably. The current synchronous pool does not
offer reservation rollback for an unexpected invariant failure after a successful preflight; such
a failure is not silently reclassified as a valid partial shell.

## Stage 21 Grenade Launcher and synchronous explosion boundary

The canonical Grenade Launcher transaction is semi-automatic at `24 RPM`, magazine/reserve `1/10`,
reload/equip `2.35/0.38 s`, and launches one `0.23 kg` physical shell from factual `Muzzle` at
`32 m/s`. Gravity scale is `1`, linear drag is `0.04 s⁻¹`, lifetime/range are `2.4 s / 80 m`,
and the independent swept-sphere radius is `0.024 m`. The visible shell remains a pooled visual
root; a deterministic `SpinRoot` rotates at `720°/s` from replay seed without introducing a
`Rigidbody`.

The authored gameplay rule is `ContactOrFuse` with a `2.25 s` fuse and no bounce. A qualifying
swept solid contact detonates before the fuse endpoint; otherwise integration is clipped exactly
to the fuse time. `FuseOnly` is a reusable policy, not the authored default: it permits `0…2`
bounded analytic bounces using configured restitution/friction and then rests deterministically
until fuse. No live PhysX `Rigidbody` is attached to the shell, and no bounce callback owns
detonation.

One accepted shell preserves its existing stable pool-slot ID, unique activation ID,
`ProjectileReplayIdentity`, previous/current samples, spin and bounce counters. Terminal contact
or fuse produces exactly one `ExplosionEvent`, then returns the shell and clears trail/particles.
The latch is set before service dispatch; a service failure is terminal and observable rather
than retried as a second explosion.

The canonical blast uses radius `4.25 m`, peak explicit energy `2400 J`, linear distance falloff
and requested local deformation footprint `0.24 m`. Occlusion is strict zero. One logical
receiver gets at most one request even if several child colliders overlap; several different
receivers may be affected in the same synchronous event. Profile response remains the final
authority for depth/radius/cumulative caps, and fracture/topology change is not introduced.

`ImpactLabStage21GrenadeSetup` authors the separated `Polygon17 / Stage21 Grenade Blast Zone`:
a `13.5 m` firing mark, arc centerline, `4.25 m` radius footprint, backstop, containment berms and
warning panels. The command passed its two-pass semantic/idempotence validation, and the serialized
scene, pooled VFX/audio references, exact balance, Unity test suites and rendered safe-zone/viewmodel
captures were verified. Exact commands, counts and evidence hashes are recorded in
`PROJECT_STATE.md`; this functional acceptance is not a standalone CPU/GPU/GC or audio-device sign-off.

## Stage 22 Polygon17 production-layout boundary

`ImpactLabStage22PolygonSetup` владеет только root `Stage 22 Polygon17 Production` и
first-party derivative assets под `Art/FirstParty/Environment/Stage22`. Два authoring pass
пересобирают этот явно owned root и сравнивают semantic signature, но не изменяют исходные
Kenney/Poly Haven/Quaternius assets, package files или несвязанные scene roots. Production
layout использует уже принятые Factory Kit и City Kit Industrial meshes, существующие Poly Haven
textures/HDRI и отдельные first-party shared materials/wrappers. Новый сторонний pack или готовая
чужая карта не вводятся.

Мировая система остаётся метрической, `+Z` направлен downrange. Route начинается у безопасного
spawn, проходит короткий коридор и защищённую позицию к центральному stand на `z=28 m`.
Shotgun/Pistol marks находятся на фактических горизонтальных дистанциях `12/28 m` от deployed
anchor; отдельный Stage 19 steel receiver сохраняет factual `120 m` sniper line через узкий
физический aperture в rear boundary. Blast cell находится вокруг `(18, 0, 29)`, имеет floor,
rear/side containment и открытый южный вход. Collision service bay изолирован слева и содержит
только принадлежащий fixture тяжёлый `80 kg / 7 m/s` ram; target остаётся статичным и принимает
удар через общий `DeformationCollisionReceiver`.

`Polygon17TargetGalleryController` хранит ровно пять уже существующих active roots и пять storage
anchors. При выборе он выполняет одну pose transaction: выбранный root перемещается к
`Deployed Target Anchor`, остальные — к своим storage anchors, затем один раз вызывается
`Physics.SyncTransforms`. Команда не вызывает `Instantiate`, `Destroy`, `SetActive`, замену Mesh
или restore. Поэтому per-instance runtime mesh, accumulated deformation, statistics и collider
policy state каждого exhibit переживают полный цикл выбора. Representative IDs
`1001/2001/3001/4001/5001` синхронизируют player commands с `TargetService`; все двенадцать T05
shells остаются частью одного перемещаемого root, но не сливаются в один mutable mesh.

Environment geometry получает только primitive/compound colliders и static batching/occlusion/
reflection flags. Deformable targets остаются non-Static, без non-kinematic `Rigidbody`, используют
`LightProbeUsage.BlendProbes` и `ReflectionProbeUsage.BlendProbes`. Lighting contract ограничивает
сцену одним shadowed mixed Directional key, двумя unshadowed mixed rake/fill spots, одной
неплоской lattice из `32` light-probe positions, двумя non-realtime custom box-projected reflection
probes `128 px`, линейным fog `58…138 m` и одним global URP Volume. Dedicated
`LS_Polygon17.lighting` задаёт baked GI, Shadowmask mixed mode, Progressive CPU и bounded
sample/lightmap settings, но наличие settings asset не означает, что baked lightmaps уже построены
и визуально приняты. Volume содержит tonemapping, умеренные color/bloom/vignette настройки; motion
blur, depth of field, chromatic aberration, film grain, Panini projection и screen-space lens flare
не входят в production profile.

Signage является world-space `TextMeshPro`, использует first-party `1024²` static atlas,
предварительно заполненный требуемыми glyphs из уже лицензированного `Rajdhani-SemiBold.ttf`, и
сохраняет локальный OFL notice. Панели
`POLYGON 17 // IMPACT LAB`, FIRE LINE, три range labels, BLAST CELL, REPLAY CONTROL и T01–T05
являются навигацией, а не интерактивным HUD. Replay console пока только физический environmental
landmark: наличие экрана не означает recorder/playback/UI.

`Polygon17Validator` отделён от authoring. Он может открыть `Polygon17` additively, строит
детерминированный report/signature и затем закрывает только собственную scene lease. Validator
не сохраняет assets/scenes, не ставит dirty flags, не применяет SerializedObject changes и не
перезаписывает вручную собранный layout. Его scope включает обязательные references/zones,
пять active gallery roots, unit scale, player/camera/listener contract, primitive physics и closed
boundaries, floor/sightlines, grenade containment, collision fixture, licensed signage,
reserved layers, fog/probes/Volume и supported materials. Это structural gate; rendered
materials, фактический lightmap bake, physical-input UX и standalone frame budget требуют отдельных
проверок, зафиксированных в `PROJECT_STATE.md`/`PERFORMANCE_BUDGET.md`.

## Stage 23 production HUD, logical restore и input boundary

Scene-owned `GameplayHudPresenter` является только presenter-слоем над
`Polygon17TargetGalleryController`, `PlayerInputRouter`, `WeaponInventory`,
`WeaponController`, `SimulationClock` и `ProjectilePool`. Он не хранит дублирующее
gameplay state. Все шестнадцать `Button` получают и снимают runtime listeners в
`OnEnable`/`OnDisable`; persistent UnityEvent callbacks отсутствуют.

HUD использует один `ScreenSpaceCamera` Canvas, world camera, sorting order `250` и
`CanvasScaler` `1920×1080 / MatchWidthOrHeight 0.5`. Existing Bootstrap-owned
`EventSystem + InputSystemUIInputModule` остаётся единственным; Polygon17 не создаёт
второй EventSystem. Sniper scope имеет sorting order `400` и перекрывает HUD
crosshair.

`PlayerInputRouter.TryIssueUiCommand` разрешает только weapon selection, target
previous/next/direct slots и restore commands, только в `LiveRecording`. `Fire` не
входит в whitelist. HUD focus блокирует keyboard/mouse world-input, но deliberate
Button callback продолжает работать; `Tab` переводит cursor в UI focus, `Escape`
освобождает focus.

Gallery сохраняет прежние пять stable slots, anchors, roots и runtime Mesh instances.
Выбор остаётся атомарной pose transaction; overlap с player `CharacterController`
отклоняет transaction. Плавный screen-space pointer указывает на selected root,
поэтому camera/player не телепортируются внутрь collider. Selection tint задаётся
через cached `MaterialPropertyBlock`, без изменения `sharedMaterial`.

`TargetService.RestoreTargetGroup` принимает pre-cached exact registered instances,
проверяет unique stable IDs и выполняет command в registry stable-ID order с одним
timestamp. Current gallery restore затрагивает все shells выбранного logical exhibit;
для T05 это `5001…5012`. Gallery Restore All затрагивает только 16 gallery tracks и
не сбрасывает long-range, blast-cell или collision-service receivers. Existing global
`RestoreAllTargets` сохраняет прежнюю semantics.

HUD читает authoritative weapon snapshots/events и показывает ammo, reload progress,
aim/scope/FOV, simulation mode и active projectile count. Crosshair уменьшается при
ADS и скрывается при scope. Target metrics являются generation-cached exact comparison
current/original vertices и показывают display name, material profile,
changed/total vertices, percentage и collider policy.

Весь Stage 23 UI англоязычный и использует расширенный static Rajdhani atlas из уже
принятого SIL OFL 1.1 source; runtime glyph generation и кириллица не требуются.

## Stage 24 pooled impact/weapon presentation boundary

Stage 24 не добавляет новый impact producer и не меняет projectile, deformation,
collider или explosion physics. Persistent dent по-прежнему появляется только после
успешного `DeformableMesh` apply к собственной runtime Mesh instance. Presentation
подписана на resulting `ImpactEffectEvent`; rejected/clamped-to-zero request не может
самостоятельно создать VFX/audio.

`MaterialImpactEffectProfile` сохраняет прежний `StableEffectId` как event route и
добавляет presentation-only `ImpactMaterialKind`, prefab, clip, fixed pool capacity,
lifetime, scale, volume и pitch jitter. Пять signatures однозначны:
`801/Wood`, `802/Basalt`, `803/Steel`, `804/Concrete`,
`805/SoftTarget`. Geometry response остаётся в отдельном `DeformationProfile`; тип
материала никогда не выводится из mutable renderer state или `sharedMaterial`.

Scene-owned `ImpactEffectPresenter` получает все `16` gallery sources, валидирует
полное покрытие пяти profiles и прогревает `42` `ImpactEffectInstance`. Source event
сохраняет ordered simulation timestamp, source ID, target ID, point/direction и
applied geometry statistics; presentation record добавляет только immutable
`(StableEffectId, ImpactMaterialKind)` и фактический result/pool slot.

Каждый pooled impact instance имеет ровно один `AudioSource` и resettable visual
children. Возврат останавливает/очищает particles и trails, сбрасывает audio clip,
time, loop, spatial/pitch/volume state, transform и cached
`MaterialPropertyBlock`. Pools не расширяются на shot/impact: saturation повторно
использует bounded slot, а `Instantiate/Destroy` допустимы только при warmup/teardown.
Hot presentation path не использует LINQ, per-frame component lookup или transient
collections.

Replay adapter вызывает `PresentRecorded` с одним из трёх режимов: `Full` показывает
VFX+audio, `VisualOnly` оставляет только визуал, `Suppressed` не запускает pooled
работу. Scrubbing является отдельным hard gate для one-shot presentation. Fixed-size
ring history дедуплицирует повторный recorded event от нескольких slider callbacks;
при смене replay lease его состояние явно очищается.

Decal material у всех пяти profiles равен `null`. Короткоживущие world-space
particles не претендуют на persistent surface mark и не могут зависнуть после
restore дольше bounded lifetime. Если persistent impact marks понадобятся позже,
они потребуют отдельного surface-following/restore-aware projection contract.

`WeaponFeedbackPool` строит families по четырём уже настроенным
`WeaponDefinition`, а не по одному legacy prefab: четыре distinct muzzle prefabs
прогреваются по четыре instance; два unique shell prefabs — по двенадцать; fire и
reload используют восемь заранее созданных resettable audio voices вместо
`PlayOneShot`. Existing Pistol/Sniper/Shotgun/Grenade projectile prefabs сохраняют
разные head/trail/pellet looks. Grenade projectile содержит resettable world-space
smoke child, а прежний bounded `ExplosionService` остаётся единственным владельцем
explosion event/VFX/audio.

`FirstPersonPlayerController.ApplyPresentationCameraShake` добавляет только малый
LateUpdate visual offset. До gameplay aim/replay sample offset сбрасывается; feedback
не меняет authoritative view angles, camera FOV, projectile direction или recorded
state. Fire/explosion feedback запрещён вне `LiveRecording`, при HUD focus и прочем
world-input lock.

`ImpactLabStage24FeedbackSetup` создаёт/обновляет только first-party feedback
assets, audio import settings и serialized presentation references. Два прохода
подтверждают одинаковую структуру и mapping, но не byte identity: пересоздаваемые
ParticleSystem children могут получать новые local fileIDs. Exact material/weapon,
license и replay mapping зафиксирован в `IMPACT_EFFECT_MAPPING.md`.

## Этапы 29–31 — editor operations и audit boundary

Editor tooling не вводит второй deformation/replay model. `ImpactLabWindow` и
custom `DeformableMesh` Inspector читают только уже опубликованные runtime
properties: `IRuntimeMeshDataView`, `DeformationBatchDiagnostics`, collider
counters и `TimelineRecorder` memory counters. Поэтому timings, dirty counts и
budget в UI принадлежат тем же production owners, а не отдельному editor cache.

`Test Dent` доступен только вне Play Mode. Он вызывает ограниченный editor-only
entry в `DeformableMesh`, который создаёт ordered preview request, применяет
существующий solver и сразу загружает только instance-owned runtime Mesh. В edit
mode нет bootstrap `MeshUpdateBatcher`, поэтому отсутствие production upload plan
не интерпретируется как отказ уже применённой preview geometry. `Undo` регистрирует
component, MeshFilter и runtime Mesh до операции; source `sharedMesh` и
`sharedMaterial` не изменяются. Restore preview использует существующий exact
restore path и такой же owned upload.

SceneView не является paint mode: он только рисует последнюю preview point,
normal, incoming direction и radius через `Handles`. `ImpactLabProjectValidator`
read-only открывает Bootstrap/Polygon17 для проверки, затем закрывает только
собственные additive leases. Он объединяет existing project/Polygon validation с
missing-script/reference, stable-ID, collider-readiness и singleton checks.
Никаких массовых repair, heatmap, package или editor persistence подсистем не
добавлено.
