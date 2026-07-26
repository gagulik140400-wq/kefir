# IMPACT LAB // POLYGON 17 — трассировка источников воздействия

Дата: 2026-07-26  
Область: требование FR-04 о раздельных bullet, collision и explosion demonstrations поверх единого `ImpactData` / `IImpactReceiver`

## 1. Правило приёмки

Три источника воздействия являются тремя отдельными демонстрационными сценариями. Один debug-вызов `ReceiveImpact`, удар ram или explosion не может одновременно засчитываться как bullet, collision и explosion. Каждый реализованный producer обязан:

1. сформировать валидный `ImpactData` с собственным `ImpactKind`;
2. получить `SimulationTimestamp` и deterministic seed от Bootstrap-owned `SimulationClock`;
3. передать событие через один и тот же публичный `IImpactReceiver`, не вызывая concrete deformation API;
4. оставить выбор material response за `DeformationProfile`, без условий по имени объекта, материала или сценарию;
5. иметь собственную управляемую сцену/fixture и отдельные проверки producer-specific ограничений.

Статусы ниже отделяют bullet, collision и explosion producers. Pistol, Sniper и Pump Shotgun остаются bullet-family demonstrations, Collision — отдельным физическим producer, а Grenade Launcher/`ExplosionService` образуют отдельный explosion producer через тот же `IImpactReceiver`. Stage 22 размещает эти сценарии в разных production zones одной карты, Stage 23 даёт единый HUD, Stage 24 только наблюдает уже принятые события и добавляет presentation, а Stage 25 записывает их observed timeline без слияния producer paths и без повторной симуляции PhysX. HUD, VFX/audio и recorder не заменяют producer event, fixture или acceptance. Точные команды и результаты записываются только в `PROJECT_STATE.md`.

## 2. Матрица сценариев

| Scenario ID | Источник | Отдельный демонстрационный сценарий | Общий receiver path | Статус | Что ещё требуется |
|---|---|---|---|---|---|
| `DEMO-BULLET-01` | Projectile / bullet | `Polygon17 / Protected Firing Position → Material Test Bay`: first-person player выбирает оружие и один из пяти logical exhibits; projectile видимо стартует в factual `Muzzle`, проходит swept path и поражает deployed target как `ImpactKind.Bullet` | `PlayerInputRouter` → `WeaponController` → `ProjectilePool` → `ImpactData.TryCreateKinetic` → `IImpactReceiver` | **Weapon path implemented at Stage 17–20; Stage 22 gallery и Stage 23 authoritative HUD/direct selection/MPB highlight/exact metrics интегрированы, evidence в `PROJECT_STATE.md`** | Physical-device UX и standalone performance capture остаются отдельными gates; они не меняют независимость producer path. |
| `DEMO-BULLET-02` | Sniper projectile / bullet | `Polygon17`: отдельная `SNIPER // LONG (120 m)` mark и существующий production steel receiver на factual `120 m`; `PerformanceLab / Stage19 Sniper Thin Surface Lane`: static `0.002 m` proxy. Real `1×` и observation `0.1×` используют один physical path | Тот же `PlayerInputRouter` → `WeaponController` → `ProjectilePool` → swept `ImpactData` → тот же `IImpactReceiver` | **Stage 19 ballistic contract сохранён; Stage 22 интегрирует physical aperture/mark, exact verification remains in `PROJECT_STATE.md`** | Интерактивный end-to-end shot, standalone trajectory/GPU/audio/aspect capture и replay recorder остаются отдельными gates. Этот второй bullet fixture не заменяет collision или explosion scenario. |
| `DEMO-BULLET-03` | Pump Shotgun / physical pellets | `Polygon17`: `SHOTGUN // CLOSE (12 m)` ведёт к тому же deployed material exhibit; `PerformanceLab / Stage20 Shotgun Batch Lane` остаётся exact-count steel fixture | `PlayerInputRouter` → `WeaponController` → `10 × ProjectilePool` physical trajectories → `ImpactData.TryCreateKinetic` as `ImpactKind.Pellet` → тот же `IImpactReceiver` | **Stage 20 batching verified; Stage 22 даёт отдельную production close mark/gallery route, exact evidence in `PROJECT_STATE.md`** | Exact fixed-seed batching counters остаются Stage 20 evidence; Stage 22 layout должен отдельно подтвердить незаблокированную muzzle line. Shotgun остаётся bullet-family demonstration и не заменяет collision/explosion scenario. |
| `DEMO-COLLISION-01` | Сильный физический `Collision` | `Polygon17 / Collision Service Bay`: отдельный idle-by-default configurable `80 kg / 7 m/s` ram и статический T03 receiver вне основного маршрута. `PerformanceLab / Stage13 Collision Ram Demo` сохраняется как лабораторный fixture | `CollisionImpactEmitter` → `DeformationCollisionReceiver` → `IImpactReceiver` | **Producer implemented at Stage 13; Stage 22 authors production service zone, exact validation evidence in `PROJECT_STATE.md`** | Запуск остаётся явным; standalone PhysX/performance capture обязателен. Actual PhysX trajectory не объявляется межмашинно детерминированной, а ram не засчитывается как bullet/explosion. |
| `DEMO-EXPLOSION-01` | Grenade / Explosion | `Polygon17 / Grenade Arc & Blast Cell`: отдельная firing pad/arc guide, blast reference/footprint `4.25 m`, floor, roof, rear и side containment; shell проходит видимую swept gravity arc и взрывается по contact-or-fuse | `PlayerInputRouter` → `WeaponController` → pooled `GrenadeShell` → synchronous `ExplosionService` → `ImpactData.TryCreateEnergy(ImpactKind.Explosion)` → тот же `IImpactReceiver` | **Explosion path verified at Stage 21; Stage 22 integrates a contained production cell, exact test/render evidence in `PROJECT_STATE.md`** | One-shot/occlusion/dedup/fan-out остаются Stage 21 runtime contracts. Standalone performance/audio/device UX остаются отдельными gates; Collision ram не засчитывается как explosion. |

## 3. Трассировка collision-сценария этапа 13

| Требование | Реализация/контракт | Обязательное доказательство |
|---|---|---|
| FR-04: единая шина | Target-side `DeformationCollisionReceiver` является узким relay к настроенному `IImpactReceiver`; emitter не знает `DeformableMesh` | Spy receiver получает один `ImpactData` и production target продолжает использовать общий receiver path |
| FR-06: физическая величина | Полный `collision.impulse` и `relativeVelocity` формируют `ImpactMagnitudeMode.Impulse`; масса доступного source `Rigidbody` сохраняется в telemetry и nominal kinetic-energy расчёте; equivalent deformation energy остаётся `0.5 × impulse × |relative velocity|` | SI-поля, source mass/energy telemetry, orientation и effective energy проверяются отдельно от геометрии |
| FR-06: слабые контакты | Impact допускается только после настроенных порогов impulse и closing speed | Ниже любого обязательного threshold request отсутствует и sequence clock не расходуется |
| FR-06: contact aggregation | Один `OnCollisionEnter` выбирает одну representative contact point/normal и создаёт не более одного request независимо от числа contacts | Multi-contact fixture даёт один dispatch, а выбранная world point попадает в ожидаемую область target mesh |
| FR-06: resting-contact spam | Source-owned fixed-capacity cooldown хранится отдельно для receiver; `OnCollisionStay` не создаёт impacts; oldest-slot eviction остаётся считаемым | Повторный callback в cooldown подавляется, новый разрешённый collision после окна проходит, переполнение отражается `CooldownEvictionCount` |
| FR-04a: ordering/reproducibility | Timestamp/seed выдаются `SimulationClock` только после threshold/cooldown gates | Одинаковый extracted collision input и одинаковый fresh clock seed дают одинаковый `ImpactData`; actual PhysX replay не обещается |
| Physics ownership | Emitter управляет только принадлежащим ram `Rigidbody`; target остаётся статичным на authored primitive `StaticProxy` | Чужие colliders/`Rigidbody` не меняются; на target нет non-kinematic body или runtime concave `MeshCollider` |
| Наблюдаемость | Ram demo показывает настроенные mass/speed и nominal energy, а после контакта — measured impulse/relative speed/equivalent energy и counters | Telemetry не подменяет Profiler capture и не объявляет performance budget пройденным |

## 4. Граница детерминизма

Детерминированной является нормализация уже извлечённого collision input: выбор representative contact, orientation, threshold/cooldown decision и создание `ImpactData` при одинаковых данных и clock seed. Порядок и численные результаты реальной PhysX simulation между машинами не входят в это обещание. Будущий replay хранит наблюдаемое состояние, а не восстанавливает collision-деформацию повторным запуском rigidbody forces.

## 5. Трассировка projectile core этапа 16

| Требование | Реализация/контракт | Доказательство |
|---|---|---|
| Реальный projectile, не hitscan | `TrySpawn` активирует заранее созданный slot; fixed ticks сохраняют наблюдаемые intermediate positions | PlayMode проверяет active state до terminal и три последовательных previous/current samples |
| Fixed trajectory | Analytic constant gravity/linear-drag integrator использует `SimulationTickContext.FixedDeltaSeconds`; live simulation отключена вне `LiveRecording` | EditMode bit-stable repeat и exact zero-drag gravity arc |
| Tunneling | Previous→current `PhysicsScene.SphereCast` с physical radius, nearest manual selection и fail-closed saturation | Тонкая `0.002 m` wall принимает projectile при `1000 m/s` и `0.02 s` tick |
| Filters | PlayerWeapon 8/ReplayGhost 9 вычитаются из mask; owner hierarchy и processed collider проверяются отдельно | Owner и оба reserved layers пропускаются, следующий receiver получает один event |
| Impact units/order | Contact-time velocity, mass, kinetic energy, surface point/normal, ordered clock timestamp/seed и unique `ActivationId` | Spy проверяет валидность, velocity, energy, radius, tick/sequence/source и incoming orientation |
| Pool/lifecycle | Exact `128` warm config; hit/lifetime/range/overflow возвращают slot; stable `ProjectileId`, новая activation/generation; terminal sample сохраняется | Reuse возвращает тот же component без роста prewarmed count; lifetime/range terminal tests, trail clear test |
| Physical/visual split | Definition radius не зависит от mesh; root transform является physical center/head; prefab не имеет physics components | Four-prefab authoring audit и sample→visual position assertions |
| Replay-ready boundary | `ProjectileSample` содержит handle/archetype, previous/current state, age/range, tick, active/terminal reason, collider и hit fraction | На завершении Stage 16 sample был доступен после return без recorder; Stage 25 теперь сохраняет bounded spawn/fixed/impact/despawn tracks, playback остаётся будущим |

## 6. Трассировка weapon orchestration этапа 17

| Требование | Реализация/контракт | Доказательство |
|---|---|---|
| Четыре data-driven weapon | `WeaponDefinition` assets со stable IDs `1701…1704`; viewmodel/projectile references, state/ammo/timing/physics/spread/deformation/presentation fields | EditMode проверяет четыре assets, unique IDs, socket/prefab correspondence и authoring idempotence |
| Testable states без Animation Event | Pure `WeaponStateMachine` с absolute clock deadlines и exact six-state contract | EditMode проверяет equip/fire/cooldown/reload/unequip transitions и source/prefab audit подтверждает отсутствие Animation Events/Animator |
| Ammo/reload/cadence | Per-slot `AmmoState`; round списывается после принятого shot batch, reload transfer — только при clock completion; switch отменяет reload | EditMode/PlayMode проверяют debit, empty/full gates, exact cooldown, reload completion и cancellation |
| Muzzle и camera convergence | Aim ray задаёт convergence point; spawn position всегда factual `Muzzle`; отдельный bounded camera→muzzle query fail-closed блокирует ближайшую стену | PlayMode сравнивает spawn sample с socket, ожидаемое направление/impact и rejection при wall между camera/muzzle |
| Общий receiver | Weapon не знает `DeformableMesh`; per-shot launch overrides передаются pool, который создаёт kinetic `ImpactData` на swept hit | PlayMode spy получает actual mass/velocity/energy/radius через player weapon→pool path |
| Mode/input ownership | Общий player gate блокирует UI/Paused/Playback/Scrubbing; controller дополнительно требует `LiveRecording` и не подписывается на router event | Playback fire rejection и disable/re-enable one-edge/no-double-subscription tests |
| Selection | `1–4`, wheel next/previous; target `Q/E`; reload `R`; current restore `F`; all restore `Shift+F` с приоритетом modified chord | EditMode проверяет Input Actions paths/processors и сохранение UI map/action IDs |

## 6a. Детальный Pistol этапа 18

| Требование | Реализация | Доказательство |
|---|---|---|
| Один click — один projectile | SemiAutomatic, `PelletsPerShot=1`; input edge напрямую вызывает единственный controller transaction | Stage18 PlayMode: один ammo debit, один spawn, один feedback/event |
| Наблюдаемый physical path | `PV_PistolBullet` + tracer, factual Muzzle origin, fixed-tick samples и swept sphere collision | Stage18 PlayMode проверяет initial/intermediate position, active trail и terminal target hit |
| Полный receiver pipeline | Scene `CollisionProxy` relay → общий `IImpactReceiver`; profile math → batch/normals/bounds/collider → typed effect event | Stage18 PlayMode получает `Applied`, affected vertices, dirty collider и один valid `ImpactEffectEvent` |
| Пять material responses | Один `730.08 J`, `0.095 m`, fixed-seed input рассчитывается всеми пятью profiles | Stage18 EditMode требует пять уникальных radius/depth/falloff/anisotropy signatures; значения в `WEAPON_BALANCE.md` |
| Finished feedback без runtime churn | First-party flash/shell fixed pools `4/12`; approved CC0 clips на pre-existing AudioSource | Asset/prefab authoring validation, source hot-path audit и PlayMode pool counters |

## 6b. Детальный Sniper этапа 19

| Требование | Реализация | Доказательство |
|---|---|---|
| Long-range real projectile | SemiAutomatic `40 RPM`, cycle `1.5 s`, `5/25`, reload/equip `2.35/0.34 s`; один `0.0113 kg` projectile при `900 m/s` (`4576.5 J`) | EditMode структурно проверяет `Polygon17 / Stage19 Sniper Long Range` и factual `120 m`; isolated PlayMode проверяет definition-equivalent single debit/spawn и intermediate/terminal samples |
| High-speed thin-surface protection | Physical sphere radius `0.0025 m`, requested deformation radius `0.11 m`, previous→current sweep; visual head и trail (`0.002 s`) не меняют collision radius | EditMode структурно проверяет static `0.002 m` relay в `PerformanceLab`; isolated PlayMode проверяет one-impact swept hit через `0.002 m` wall и source audit подтверждает отсутствие hidden impact raycast |
| Distinct material response | Один `4576.5 J`, `0.11 m`, fixed-seed input рассчитывается всеми пятью production profiles | Пять exact q/radius/depth rows записаны в `WEAPON_BALANCE.md`; distinctness проверяется Stage 19 tests |
| Aim/presentation не создаёт второй gameplay path | `24°` FOV / `0.22 s`; passive non-interactive scope overlay использует существующую world camera. Нет второй camera, simulation, `AudioListener` или physics object | Player prefab authoring проверяет один scope, две существующие cameras, один listener, zero raycast interaction; aim/input-lock/FOV return проверяется Stage 19 tests |
| Bolt/recoil feedback без изменения source | `0.072 m / 11°` weapon recoil, `5.2°` camera kick с recovery `8°/s`; first-party procedural overlay выполняет bolt/reload motion поверх неизменного monolithic candidate | Source prefab immutability, procedural child contract и clock-normalized cooldown/reload motion проверяются Stage 19 tests; baked source bolt overlap и shot-time reuse Pistol casing остаются документированными visual compromises |
| Real/slow observation и replay boundary | `1×` и `0.1×` используют один fixed-tick/swept route; stable projectile/fire IDs и previous/current/terminal samples доступны recorder adapter | На завершении Stage 19 была проверена sample readiness без storage; Stage 25 добавил bounded recorder storage, playback не заявляется готовым |

## 6c. Детальный Pump Shotgun этапа 20

| Требование | Реализация/контракт | Требуемое доказательство |
|---|---|---|
| Один shell, десять физических pellets | SemiAutomatic `70 RPM`, tube/reserve `6/30`, per-shell reload `0.62 s`; accepted trigger делает ten-slot preflight, запускает `10` pooled projectiles и списывает один shell | Current Stage 20 PlayMode должен показать requested/spawned/pool delta `10`, один ammo debit, intermediate positions и десять terminal returns без runtime pool growth |
| Воспроизводимый spread и replay identity | Один SimulationEvent shot seed; pellet `i` получает derived non-zero seed и identity `(WeaponId, ShotSequence, PelletIndex, PelletSeed)`; spread cone `2.75°` не меняет global Unity random | EditMode/PlayMode должны подтвердить десять unique seeds/identities, повторяемые directions и сохранение identity в active/terminal samples и impact events |
| Реальная короткая ballistic envelope | Каждый pellet: `320 m/s`, `0.0032 kg`, gravity `1`, drag `0.035 s⁻¹`, lifetime/range `0.55 s / 45 m`, physical radius `0.003 m`; head/tracer только presentation | Visual/manual pass должен показать несколько отдельных flying traces; source/test audit — swept physical path без cone raycast impact |
| Predictable same-tick deformation | Target queue сохраняет `(TickIndex, SequenceId)` order; каждая `TickIndex` group суммирует deltas, затем один раз применяет cumulative clamp/triangle safety. Different due ticks являются отдельными mesh transactions | Fixed-seed PlayMode: same-target same-tick hits дают `MeshBatchCount delta=1`; отдельный mixed-tick fixture — `delta=2` при одном final normal/upload flush |
| Один normals/upload gate | Dirty closure всех due tick transactions объединяется; один containing flush делает не более одного normal solve и одного positions/normals upload | Сверить `NormalSolveCount`, `PositionUploadCount`, `NormalUploadCount` и batcher completed counters; `N` full `RecalculateNormals` запрещены |
| Effects/collider не масштабируются линейно по pellets | Raw applied effects считаются отдельно; emitted clusters ограничены `4` на target/tick/`(ImpactKind, StableEffectId)`. Production target использует `StaticProxy`, dynamic sync только post-upload policy | PlayMode должен получить raw pellet count, emitted `1…4`, `ColliderRecookCount delta=0` на production fixture и отсутствие PhysX cooking errors |
| Pump/reload и presentation | Per-shell transfer и `0.105 m` pump используют clock-normalized progress; weapon/camera recoil `0.09 m + 13°` / `3.8°`; pooled short feedback без Animation Events | EditMode/PlayMode должны проверить bounded shell-by-shell transfer, FPS-independent intermediate/terminal pump pose, Playback lock и pool reuse; visual/audio audition остаётся manual gate |

## 6d. Детальный Grenade Launcher / Explosion этапа 21

| Требование | Live runtime/authoring contract | Фактическое доказательство Stage 21 |
|---|---|---|
| Физически существующий shell и предсказуемая дуга | Один pooled shell: `32 m/s`, `0.23 kg`, gravity `1`, drag `0.04 s⁻¹`, lifetime/range `2.4 s / 80 m`, independent physical radius `0.024 m`; previous/current states проходят тот же bounded swept sphere path, что bullet/pellet | PlayMode подтвердил intermediate samples, analytic arc, swept contact без tunneling, один pool return и отсутствие скрытого raycast-only impact |
| Ровно один contact/fuse terminal | Authored policy `ContactOrFuse`, fuse `2.25 s`, minimum qualifying contact speed `2 m/s`; per-activation latch ставится до synchronous service call | Contact, fuse и совпавший contact/fuse fixtures дают один terminal `ExplosionEvent`, один return и ноль повторных blasts |
| Bounded bounce без Rigidbody nondeterminism | Authored launcher не отскакивает (`MaximumBounceCount=0`) и вращает `SpinRoot` со скоростью `720°/s`; reusable `FuseOnly` допускает только `0…2` analytic bounces с restitution `0.42`, friction `0.2` и deterministic rest | Проверены exact cap/state, spin и воспроизводимые value samples; projectile `Rigidbody`/collision callback не добавлены |
| Non-alloc fan-out и дедупликация | Один synchronous `OverlapSphereNonAlloc`; reusable overlap/LOS/receiver/`Rigidbody` buffers; child colliders агрегируются по receiver reference либо non-zero stable target ID и стабильно сортируются | Tests дали один request для нескольких child colliders, requests для нескольких unique targets, reuse тех же buffers/effects после warm-up и отдельные saturation counters |
| Distance falloff и profile-owned geometry | Blast radius `4.25 m`, peak explicit energy `2400 J`, exponent `1` (linear), requested local footprint `0.24 m`; каждый unique receiver получает не более одного радиального `ImpactKind.Explosion` | Проверены falloff/общий `IImpactReceiver`, три реальные `DeformableMesh` и profile cumulative caps; target вне радиуса не меняется, fracture/topology change отсутствует |
| Строгая occlusion | Representative surface contact подтверждается reusable `RaycastNonAlloc`; невидимый receiver получает `0` request, а LOS saturation fail-closed | Open/occluded/saturated fixtures сверили outcome counters; полностью скрытый target не получает deformation/force |
| Rigidbody force только по allow-mask | Некинематический body получает максимум один bounded `AddForceAtPosition` impulse только при попадании в explicit `rigidbodyForceLayerMask`; authored safe configuration использует нулевую mask | Zero-mask fixture дал `0` impulses, allowed unique body — один; интеграция не добавляет и не перенастраивает чужие Collider/Rigidbody |
| Pooling и fail-closed capacities | Runtime default overlap capacity `96`; Stage 21 setup задаёт `128`. LOS/unique receiver/unique Rigidbody capacities равны `32`, optional VFX/audio pool — `8`. Saturation overlap/receiver/body/LOS не разрешает частичный order-dependent результат | Two-pass setup подтвердил `128/32/32/32` и pool `8`; повторные blasts переиспользуют shell/query/effect instances, а saturation observable/fail-closed. Standalone full-frame GC не заявляется |
| Replay-ready событие | Shell сохраняет stable slot/activation/fire identity, previous/current state, spin/bounce/detonation state; `ExplosionEvent` хранит reason, center/parameters, clock timestamp/seed и bounded outcome counters, а per-target event — observed fan-out | Одинаковые analytic input/seed/ticks дают одинаковые flight/terminal value samples и stable target order. Stage 25 хранит bounded observed storage; playback остаётся будущим этапом |
| Отдельная безопасная демонстрация | `ImpactLabStage21GrenadeSetup` описывает `Stage21 Grenade Blast Zone`: firing mark, arc centerline, `4.25 m` footprint, backstop, berms и warning panels отдельно от bullet/collision fixtures | Idempotent setup/validation пройден; сохранённая `Polygon17` сцена реально отрендерена и просмотрена вместе с фактическим viewmodel |

## 6e. Production-layout интеграция этапа 22

| Требование Stage 22 | Реализация/граница | Обязательное доказательство |
|---|---|---|
| Bullet, collision и explosion остаются отдельными | Bullet family стреляет из Protected Firing Position в deployed gallery target; strong collision живёт только в Collision Service Bay; grenade запускается в отдельную contained Blast Cell. Каждый producer сохраняет собственный `ImpactKind`, lifecycle и fixture | Read-only scene report видит все зоны; отдельные producer tests продолжают получать события через один `IImpactReceiver`. Ни один fixture не засчитывается за два сценария |
| Пять material exhibits, а не 16 UI-позиций | `Polygon17TargetGalleryController` отображает пять roots на deployed/storage anchors и синхронизирует primary IDs `1001/2001/3001/4001/5001` с `TargetService` | Пять циклических selections возвращают исходный slot, не меняют object/runtime-Mesh IDs и сохраняют фактическую deformed vertex/statistics state |
| State сохраняется при выборе | Roots остаются active; выбор не вызывает `Instantiate`, `Destroy`, `SetActive`, restore или Mesh replacement. Один `Physics.SyncTransforms` выполняется после полной pose transaction | PlayMode сравнивает hierarchy count, active roots, mesh identity, target state и TargetService current ID до/после полного цикла |
| Безопасная физика карты | Environment/границы/containment используют primitive/compound colliders; targets физически статичны. Dynamic body принадлежит только explicit collision ram. Three muzzle lines должны быть физически свободны, grenade cell — закрыта по floor/sides/rear и открыта со стороны входа | Validator inventory + PlayMode walkthrough/rays; интерактивный fire/grenade pass остаётся manual gate, а environment `MeshCollider` запрещён |
| Производственное освещение deformable shells | Static environment отделён от non-Static targets; targets используют Light/Reflection Probes. Один shadowed mixed key, bounded non-realtime probes, moderate fog/Volume и dedicated `LS_Polygon17` baked-GI/Shadowmask configuration сохраняют читаемость dent без realtime cubemap | Structural validator проверяет flags/probes/Volume/fog/LightingSettings reference; rendered multi-view QA проверяет материалы/боковой свет. Выполненный bake/GPU verdict не следует из этих проверок |
| Лицензированная авторская навигация | World-space signs используют first-party preseeded Static TMP atlas из принятого Rajdhani source и локальный OFL notice; Kenney/Poly Haven source assets не редактируются, новых packs нет | Asset paths/license presence, Static population mode и required texts проверяются validator; manual QA подтверждает читаемость, а `REPLAY CONTROL` не считается готовым UI |
| Validator не является authoring | `Polygon17Validator` открывает scene additively при необходимости, формирует deterministic report и освобождает только свою lease; persistence APIs отсутствуют | Два запуска дают одинаковую signature и byte/mtime/editor-scene/dirty-state equivalence. Отдельный Stage 22 setup остаётся явно запускаемой owned-root authoring командой |

## 6f. Production HUD и logical gallery restore этапа 23

| Требование Stage 23 | Реализация/граница | Доказательство |
|---|---|---|
| Один authoritative HUD | `GameplayHudPresenter` читает gallery/inventory/controller/clock/pool; persistent callbacks и UI-owned game state отсутствуют | Authoring/source tests и scene validation |
| Пять direct slots и cycle | UI T01–T05, Previous/Next и Q/E проходят через один router/gallery path | PlayMode direct + full wrap, stable IDs |
| State preservation | Roots/runtime Mesh не заменяются; exact changed vertices сохраняются после switch | PlayMode factual impact, switch и identity/statistics assertions |
| Safe highlight/pointer | MPB tint без `sharedMaterial`; player-overlap transaction reject; smooth screen pointer | Source/authoring boundary и scene wiring |
| Logical restore | Current — selected group, включая 12 T05 shells; All — только 16 gallery tracks; one timestamp/stable order | EditMode group tests и PlayMode current/all assertions |
| Restore presentation | Immediate/Smooth shared keyboard/UI setting, terminal feedback и cooldown/pending spam gate | Router/presenter wiring и PlayMode repeated-command rejection |
| Weapon HUD | Four direct buttons, selected tint, ammo/reload/aim/scope/FOV, crosshair scope behavior | PlayMode four buttons и scope crosshair assertions |
| Input separation | Один `InputSystemUIInputModule`; HUD focus блокирует world input, whitelist не включает Fire | Authoring + PlayMode input-lock tests |
| Resolution/glyphs | CanvasScaler `1920×1080 / 0.5`, English static Rajdhani atlas | Three-resolution rendered audit and glyph validation |

## 6g. Pooled material/weapon feedback этапа 24

| Требование Stage 24 | Реализация/граница | Доказательство |
|---|---|---|
| Пять data-driven material profiles | Stable routes `801…805` однозначно соответствуют `Wood/Basalt/Steel/Concrete/SoftTarget`; каждый profile хранит отдельный VFX prefab, лицензированный clip, lifetime/scale/volume/pitch и fixed capacity | Asset validation требует полное уникальное покрытие и non-null presentation references; точный mapping — `IMPACT_EFFECT_MAPPING.md` |
| Вмятина остаётся geometry | `ImpactEffectPresenter` получает только уже применённый `ImpactEffectEvent`; geometry по-прежнему вычисляет `DeformationProfile` и изменяет собственную runtime Mesh instance | PlayMode одинаковым Pistol request подтверждает changed vertices у пяти реальных `DeformableMesh`; rejected/zero request не запускает presentation |
| Replay-ready identity | Presentation record сохраняет исходные timestamp/source/target и добавляет immutable `(StableEffectId, ImpactMaterialKind)` | PlayMode сверяет timestamp, source ID, target ID, material kind и effect route без вывода материала из renderer/shared material |
| Bounded pools и полный reset | Пять impact pools прогревают `42` instances; weapon feedback — четыре muzzle families `4×`, две shell families `12×` и `8` audio voices. Возврат очищает ParticleSystem, TrailRenderer, AudioSource, transform и MPB | Source hot-path audit плюс PlayMode object-ID/reuse/reset assertions; после warmup shot/impact не вызывает `Instantiate/Destroy/PlayOneShot` |
| Scrubbing не спамит one-shots | Replay modes `Full/VisualOnly/Suppressed`, hard gate `Scrubbing` и fixed-ring dedupe | PlayMode повторяет recorded event и slider-like callbacks, проверяя visual/audio suppression и отсутствие новой активации |
| Различимый weapon feedback без новой физики | Четыре отдельные muzzle prefabs, две pooled shell families, существующие distinct projectile/tracer/pellet looks, grenade smoke child/explosion clip; weapon-specific recoil дополняется малым render-only shake | Asset mapping/unique-family tests, pooled-state tests и input/replay lock tests; projectile/explosion owner и balance не меняются |
| Restore-safe marks | Decal references равны `null`; только короткоживущие world-space particles с lifetime `0.70…1.25 s` | Profile validation и lifecycle tests; persistent surface-following marks не заявлены |
| Лицензированный audio provenance | Kenney CC0 impacts, три OpenGameArt CC0 sources и four first-party fire derivatives имеют source URL/author/license/date/SHA/import list/local notice | `THIRD_PARTY_ASSETS.md`, notices и `IMPACT_EFFECT_MAPPING.md`; waveform audit записывает source clipping, human mix остаётся ручным gate |
| Пятисторонний A/B | Один controlled Pistol input применён к Wood/Basalt/Steel/Concrete/Soft fixtures | Rendered `before/after/contact` evidence и geometry/effect signature assertions; это controlled fixture, не standalone/full-scene performance sign-off |

## 6h. Bounded timeline backend этапа 25

| Требование Stage 25 | Реализация/граница | Доказательство |
|---|---|---|
| Единый порядок событий | Bootstrap-owned recorder коммитит weapon → spawn/sample → impact → deformation → explosion → restore → despawn; store сортирует timestamp + assigned session sequence. Валидный spawn наследует точные time/tick принятого FireRequest без `current-fixedDelta` reconstruction | EditMode same-time order/hash tests и PlayMode floating-boundary fire→spawn regression; полный формат — `TIMELINE_FORMAT.md` |
| Stable IDs без Unity instance ID | Runtime projectile ID назначается по `ProjectileHandle + ProjectileReplayIdentity`; authored target/weapon/source IDs имеют отдельные domains и session context. Bullet/Pellet/Explosion требуют projectile route, Collision/Debug остаются authored даже при numeric collision | EditMode registry idempotence/generation/domain/reflection tests; PlayMode callback integration проверяет все пять kinds и unresolved projectile rejection |
| Bounded projectile history | Reusable controlled-growing ring, fixed samples, `[spawn, despawn)`, Lerp/Slerp interpolation, `20 s` default / `30 s` maximum и memory counters | EditMode interpolation/visibility/history/capacity/clear tests |
| Deformation и restore без full Mesh snapshots | Записываются только factual patch metadata, effect route, changed counts/generation и restore before/after hashes; late/same-time patches стабильно сортируются, а coalesced multi-impact identity представляет первого contributor | JSON/track sort tests и source contract; exact reverse geometry намеренно не заявлена |
| Replay write gate | Playback/Scrubbing и `ReplayGenerated` writes отклоняются; повторная регистрация recorder/weapon source идемпотентна | EditMode rejection без sequence consumption; PlayMode mode/subscription lifecycle tests |
| Session lifecycle и память | Explicit clear закрывает outgoing summary/hash, переиспользует buffers/track objects и начинает `SessionChanged`; RestoreAll не очищает timeline; active Smooth Restore блокирует clear до terminal event; retained inactive pool samples становятся baseline без ghost events, active activation открывает новый track; внешняя mutation идёт только через recorder | EditMode repeated-session/capacity/one-shot-initial/API-visibility tests и PlayMode active-restore/terminal-baseline clear/reuse/teardown tests |
| Debug export | JSON содержит session metadata и compact events, `containsVertexSnapshots=false`; export не является hot-path/lossless save | EditMode JSON assertions; schema/limits/lifecycle в `TIMELINE_FORMAT.md` |

## 7. Граница детерминизма projectile/weapon

Integrator, slot traversal, deterministic pellet directions и bounded analytic grenade bounce/spin воспроизводимы для одинаковых definition/`FireRequest`/ticks на закреплённой runtime/platform configuration. Clock-issued fire/explosion sequence/seed и derived projectile seeds не используют `UnityEngine.Random`; Shotgun replay identity соединяет каждый pellet с shot transaction, а grenade identity — shell terminal sample с единственным `ExplosionEvent`. PhysX query ordering не считается межмашинно bit-exact: nearest distance выбирается вручную, но exact-distance tie использует session-local collider/receiver instance ID. Stage 25 сохраняет observed fire/spawn/fixed samples/impact/despawn, detonation, deformation metadata и restore outcomes; будущий playback обязан читать эти записи, а не повторно симулировать overlap/raycast/forces. Metadata-only patch не является exact vertex truth.

## 8. Связанные документы

- `TECH_SPEC_RU.md`: FR-04, FR-04a, FR-06 и FR-07.
- `ARCHITECTURE.md`: общий producer/receiver pipeline, Stage 13 collision adapter, synchronous Stage 21 explosion boundary, Stage 22 production-layout, Stage 23 HUD/input, Stage 24 pooled presentation и Stage 25 timeline backend.
- `DECISIONS.md`: D-005, D-025, D-033, D-036, D-037, D-040, D-041, D-042, D-043, D-044 и D-045.
- `TIMELINE_FORMAT.md`: точная Stage 25 schema, stable IDs, retention/memory limits и lifecycle.
- `COLLIDER_POLICY.md`: статичность production targets и компромисс `StaticProxy`.
- `PROJECT_STATE.md`: только фактические команды, результаты suites и ручная проверка текущего этапа.
