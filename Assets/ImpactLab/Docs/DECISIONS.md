# IMPACT LAB // POLYGON 17 — журнал решений

Дата базовой фиксации: 2026-07-19  
Статусы: **Accepted**, **Proposed**, **Superseded**. Изменение Accepted-решения требует новой записи, а не молчаливой правки истории.

## D-001 — закрепить Unity 6000.3.17f1

**Статус:** Accepted  
**Решение:** проект создаётся и проверяется Editor `6000.3.17f1`, revision `cf0352b38e81`. Автоматическая миграция на другой Editor запрещена.  
**Причина:** единая сериализация assets/packages и воспроизводимая диагностика.  
**Следствие:** изменение версии возможно только отдельным согласованным migration-этапом с backup и полным прогоном тестов.

## D-002 — использовать URP из закреплённого Editor

**Статус:** Accepted  
**Решение:** Universal Render Pipeline `17.3.0`; default Graphics asset — `PC_RPAsset.asset`.  
**Причина:** требование проекта и пригодность для Windows technical demo.  
**Следствие:** render pipeline/package не обновляется ради incidental fixes без доказанной необходимости.

## D-003 — Windows x86_64 и New Input System only

**Статус:** Accepted  
**Решение:** активная и целевая платформа v1 — Standalone Windows x86_64. `activeInputHandler: 1`; legacy Input Manager не используется новым кодом. Development baseline использует текущий default Standalone backend Mono.  
**Причина:** подтверждённая локальная конфигурация и отсутствие необходимости расширять platform matrix в v1.  
**Следствие:** release IL2CPP остаётся отдельным decision gate после проверки установленного module/build time; Android IL2CPP setting не означает Android scope.

## D-004 — только static mesh vertex displacement

**Статус:** Accepted  
**Решение:** поддерживаются только `MeshFilter + MeshRenderer`; topology cutting, fracture, новые vertices/indices и `SkinnedMeshRenderer` исключены.  
**Причина:** сфокусировать v1 на надёжной runtime-деформации и измеримых hot paths.  
**Следствие:** недостаточно плотная сетка является content/validation issue, а не поводом незаметно внедрить remeshing.

## D-005 — единый `ImpactData` / `IImpactReceiver`

**Статус:** Accepted  
**Решение:** projectile, qualifying Collision и explosion являются producers одного immutable impact contract.  
**Причина:** единая validation, тестируемость и отсутствие трёх расходящихся deformation paths.  
**Следствие:** producer modules не зависят от concrete `DeformableMesh`.

## D-006 — per-instance runtime mesh ownership

**Статус:** Accepted  
**Решение:** каждый `DeformableMesh` создаёт и хранит собственную runtime mesh-копию; imported/shared source читается, но никогда не изменяется.  
**Причина:** независимость экземпляров и защита first-party/third-party assets.  
**Следствие:** runtime copy учитывается в memory budget и явно уничтожается владельцем.

## D-007 — кэши и один upload за кадр

**Статус:** Accepted  
**Решение:** topology/spatial caches строятся заранее; impacts одного объекта аккумулируются; upload positions/normals выполняется максимум один раз за render frame.  
**Причина:** полный vertex scan и upload на каждую дробину не масштабируются.  
**Следствие:** потребуются dirty buffers, bounded candidate queues и instrumentation upload count.

## D-008 — seam-aware displacement и partition-aware normals

**Статус:** Accepted  
**Решение:** coincident render vertices на UV/material seams перемещаются согласованно, но normals усредняются только в своей smoothing partition.  
**Причина:** иначе появляются геометрические трещины либо теряются hard edges.  
**Следствие:** topology cache хранит geometric groups и adjacency/smoothing metadata; нужны специальные EditMode fixtures.

## D-009 — proxy collider по умолчанию

**Статус:** Accepted  
**Решение:** reference targets используют stable primitive/compound/low-poly collider. Per-pellet `MeshCollider` recook запрещён; default reference scenario имеет 0 runtime recooks после init.  
**Причина:** collider cooking может создавать CPU spikes и разрушить frame budget.  
**Следствие:** визуальная вмятина может немного расходиться с collision surface; это принимается и проверяется дизайном.

## D-010 — swept collision для быстрых projectile

**Статус:** Accepted  
**Решение:** hit query покрывает segment/swept volume между previous и next positions; видимый projectile отделён от collision truth.  
**Причина:** дискретное перемещение допускает tunneling.  
**Следствие:** нужны тесты на тонкую цель, высокую скорость и несколько hits на пути.

## D-011 — bounded state replay

**Статус:** Accepted  
**Решение:** bounded replay хранит projectile samples в ring buffer; default 20 s/1200 ticks, hard cap 64 MiB. Geometry keyframes/deltas остаются целевым state design для exact rewind: Stage 25 по D-045 намеренно хранит только factual patch metadata/hashes и не заявляет обратимое состояние вершин.  
**Причина:** PhysX не гарантирует нужную детерминированность, а полные vertex snapshots каждого tick неограниченно расходуют память.  
**Следствие:** projectile interpolation и bounded retention реализованы; accuracy/quantization, geometry keyframe interval и compact delta layout должны быть измерены до exact geometry playback. При лимите удаляются только данные по явно описанной retention/capacity policy.

## D-012 — assembly boundaries до реализации

**Статус:** Accepted  
**Решение:** Core, Deformation, Projectiles, Weapons, Explosions, TargetGallery, Replay, Editor, EditMode Tests и PlayMode Tests получают явные assembly definitions по схеме `ARCHITECTURE.md`.  
**Причина:** Editor API не должен попадать в player; направления зависимостей должны проверяться компилятором.  
**Следствие:** на этапе 1 код/asmdefs не создаются; это первый инфраструктурный шаг следующего явно запрошенного этапа.

## D-013 — не добавлять зависимость без доказательства

**Статус:** Accepted  
**Решение:** несколько строк математики/collections не являются основанием для нового package. Jobs/Burst/Collections рассматриваются только после baseline profiling и decision record.  
**Причина:** снизить package risk и сохранить понятную сборку.  
**Следствие:** первая корректная реализация может быть managed/preallocated; оптимизация следует данным Profiler.

## D-014 — только лицензированные сторонние assets

**Статус:** Accepted  
**Решение:** разрешены подтверждённые CC0, CC BY или явно совместимые лицензии с официальной страницы. Для каждого asset обязателен полный provenance record и локальный notice/license.  
**Причина:** исключить ripped/editorial/NC/неопределённые assets.  
**Следствие:** login/purchase/manual acceptance не обходятся; импорт блокируется до предоставления файла пользователем.

## D-015 — performance claims только после измерения

**Статус:** Accepted  
**Решение:** budgets являются целями, а не результатами. Отчёт обязан содержать raw data, hardware, build, resolution, quality, warmup, duration и percentile method.  
**Причина:** Editor FPS и оценочные числа не подтверждают production performance.  
**Следствие:** этап 1 не заявляет достигнутые 60 FPS/0 B GC; он фиксирует метод проверки.

## D-016 — четыре aggregate assemblies для каркаса

**Статус:** Accepted; уточняет D-012  
**Решение:** на этапе 2 создаются ровно `ImpactLab.Runtime`, `ImpactLab.Editor`, `ImpactLab.Tests.EditMode` и `ImpactLab.Tests.PlayMode`. Domain-каталоги согласованы сразу, но отдельные Core/Deformation/Projectiles/etc. assemblies появляются только вместе с реальным кодом и тестами соответствующего этапа.  
**Причина:** текущий промпт требует надёжную границу Runtime/Editor/Tests; пустые assembly islands увеличили бы граф и maintenance без изоляции фактической функциональности.  
**Следствие:** целевое разбиение D-012 не отменено, но является будущим проверяемым рефакторингом. Runtime уже не может ссылаться на Editor/Tests, циклов нет, Editor API исключён из player graph.

## D-017 — managed scenes создаёт только idempotent Editor tool

**Статус:** Accepted  
**Решение:** `Bootstrap`, `Polygon17` и `PerformanceLab` создаются, обновляются, валидируются и сохраняются через `ImpactLabProjectSetup` и Unity Editor APIs. Ручное конструирование scene/prefab YAML запрещено.  
**Причина:** Unity serialization содержит GUID/fileID и version-sensitive data; API-путь надёжнее, позволяет exact-count validation и повторный запуск.  
**Следствие:** setup должен сохранять посторонние Build Settings entries, не удалять неоднозначные пользовательские дубликаты, поддерживать Undo в интерактивном режиме и выполнять root path guard перед записью.

## D-018 — переиспользовать подтверждённые Input/UI зависимости

**Статус:** Accepted  
**Решение:** UI infrastructure использует New Input System `1.19.0`, существующий `Assets/InputSystem_Actions.inputactions`, uGUI `2.0.0` и TextMeshPro из уже установленного Unity package. Импортируются официальные TMP Essential Resources; новые packages или дублирующий actions asset не добавляются.  
**Причина:** эти зависимости уже зафиксированы проектом и полностью покрывают минимальный status self-check.  
**Следствие:** `InputSystemUIInputModule` привязан к существующей UI map; legacy Input Manager и будущий gameplay input на этапе 2 не создаются.

## D-019 — bootstrap остаётся минимальным и проверяемым

**Статус:** Accepted  
**Решение:** bootstrap владеет только singleton lifecycle, persistence, переходом в main scene и health/status self-check. `Polygon17` и `PerformanceLab` получают только identity и camera/audio infrastructure, необходимую для открытия и визуальной проверки.  
**Причина:** этап 2 не должен маскировать отсутствие gameplay временными managers, кубами, HUD-кнопками или benchmark stubs.  
**Следствие:** будущие сервисы добавляются отдельными этапами; текущие PlayMode tests фиксируют duplicate rejection, переход, persistence и TMP health output.

## D-020 — авторский layout важнее происхождения отдельных модулей

**Статус:** Accepted  
**Решение:** Polygon 17 строится как компактный промышленный полигон у карьера с собственной координатной схемой, дистанциями, светом, навигацией, центральным стендом и зонами реакции. Сторонние environment assets могут заполнять роли, но не определяют layout и не смешиваются случайным набором паков.  
**Причина:** цельный semi-realistic stylized образ должен сохраняться при замене любого отдельного ассета.  
**Следствие:** все кандидаты проверяются против `ART_BIBLE_RU.md`; масштаб, roughness, детализация и палитра приводятся first-party композицией и производными материалами.

## D-021 — пять целей являются пятью самостоятельными authoring contracts

**Статус:** Accepted  
**Решение:** canonical IDs следуют порядку ТЗ: `T01 Wooden Gate`, `T02 Basalt Boulder`, `T03 Corrugated Steel Door`, `T04 Concrete Jersey Barrier`, `T05 Soft Target`. Они получают разные силуэты, рабочие области, сетки, rigid parts, collider proxies, deformation profiles и material-specific feedback. Один prefab с заменой mesh/material не считается реализацией пяти целей.  
**Причина:** демонстрация должна показывать различие материалов и геометрии, а не пять косметических вариантов одного поведения.  
**Следствие:** приёмка выполняется отдельно по каждой строке `TARGET_MATRIX.md`; density gate `h_max ≤ R_work_min / 4` проверяется численно, а редкая или разорванная декоративная topology исправляется отдельным first-party `DeformableShell`. Spatial station name не переопределяет canonical target ID.

## D-022 — единая система координат и сокетов оружия

**Статус:** Accepted  
**Решение:** Pistol, Pump Shotgun, Bolt-Action Sniper и Single-Shot Grenade Launcher используют метрический масштаб, root scale `1,1,1`, локальный forward `+Z` и обязательные `ViewModelRoot`, `Muzzle`, `AimReference`, `ShellEject`. Projectile visual является отдельным объектом/asset.  
**Причина:** единый контракт устраняет индивидуальные компенсационные повороты и неоднозначность точки выстрела, прицеливания и выброса гильзы.  
**Следствие:** отличия оружия выражаются силуэтом, moving parts, боеприпасом и будущей симуляцией, а не нарушением общей иерархии.

## D-023 — вариант Soft Target выбирается после лицензионно-технической приёмки

**Статус:** Accepted  
**Решение:** допустимы полимерный дорожный барьер либо набор мешков с песком. Окончательный вариант не фиксируется до сравнения лицензии, силуэта, topology, material cost и сложности collider proxy по `ASSET_REQUIREMENTS.md`.  
**Причина:** на этапе без поиска нельзя честно заявить качество и доступность конкретной лицензированной модели.  
**Следствие:** текущий статус `Unresolved by design` не блокирует художественное и техническое планирование; будущий исследователь обязан зафиксировать выбор отдельным provenance record.

## D-024 — сторонний исходник неизменяем, приёмка проходит через семь ворот

**Статус:** Accepted; уточняет D-014  
**Решение:** каждый кандидат проходит identity, license, integrity, staging, format, technical, derivation и documentation gates из `ASSET_REQUIREMENTS.md`. Исходные сторонние файлы хранятся неизменными; рабочая сетка, pivot fixes, материалы, collider proxies и prefab-композиции являются отдельными first-party derivatives.  
**Причина:** воспроизводимость и лицензионная трассируемость важны не меньше визуального качества.  
**Следствие:** без официального URL, автора, лицензии, даты получения, SHA-256, imported-file list и локального notice ассет не получает статус `Approved`.

## D-025 — единый Bootstrap-owned SimulationClock вместо Time.timeScale/обратного PhysX

**Статус:** Accepted  
**Решение:** project timeline использует один fixed-step `SimulationClock`, которым владеет primary `ServiceBootstrap`. Consumers получают `ISimulationClock` façade без owner-only `Advance`/`Dispose`. Clock получает unscaled delta, имеет режимы `LiveRecording / Paused / Playback / Scrubbing`, global event sequence и deterministic seed stream. Seek/mode transition являются boundary-only operations. Canonical tick order: projectile simulation → impact batching → logical mesh commit → recorder; физический Mesh upload позже коалесцируется до одного на object/render frame. Clock не имеет собственного singleton и не использует `Time.timeScale` как единственный pause mechanism.  
**Причина:** projectiles, impacts, mesh state и replay должны разделять воспроизводимый порядок, тогда как Unity render frame и PhysX world не предоставляют безопасную обратную симуляцию.  
**Следствие:** seek разрешён только replay-режимам; обычный PhysX не запускается назад. Будущие runtime producers используют clock-issued `SimulationTimestamp`, а reverse replay читает observed projectile/geometry tracks. Destroy Bootstrap dispose-ит registrations/subscriptions; development status в PerformanceLab не создаёт второй clock.

## D-026 — per-instance RuntimeMeshData и fail-closed transform basis

**Статус:** Accepted  
**Решение:** каждый `DeformableMesh` создаёт и владеет отдельной dynamic runtime-копией readable source Mesh, хранит original/current streams и immutable topology, а source asset использует только для валидации/fingerprint. Stage 10 принимает только unit, orthogonal, positive world basis; impact pose преобразуется и фиксируется в local space в момент успешного queue.  
**Причина:** mutable `sharedMesh` связывает экземпляры и портит asset; deferred conversion при движении target меняет смысл уже принятого hit; неподдержанный non-uniform/sheared basis искажает метры и spherical falloff.  
**Следствие:** source Mesh восстанавливается в `MeshFilter`, owned Mesh освобождается при destroy, два prefab instance независимы. Scale необходимо запекать editor-time; добавление arbitrary world metric потребует отдельного решения и тестов.

## D-027 — Stage 10 binding является patch-only и защищает производные assets

**Статус:** Accepted; принято после preservation incident  
**Решение:** `ImpactLabStage10DeformationSetup` открывает существующие target prefabs через Unity API и меняет только отсутствующие/неверные ссылки profile, BakeData и stable target ID. Он не вызывает Stage 7 rebuild, выполняет два idempotence pass и сравнивает protected file hashes.  
**Причина:** ранний повторный запуск Stage 7 builder перезаписал deterministic generated assets и historical evidence; без Git старые bytes восстановить невозможно.  
**Следствие:** новые runtime bindings не должны использовать генератор authoring meshes как побочный механизм. Incident и изменившиеся historical hashes сохранены в `PROJECT_STATE.md`/`KNOWN_ISSUES.md`; current audit подтверждает `5` prefabs, `16` bindings и `94` protected files без дальнейших изменений.

## D-028 — full normals/tangents остаются измеряемым reference fallback

**Статус:** Superseded after Stage 11; historical Stage 10-only decision  
**Решение:** после coalesced positions commit Stage 10 может выполнить один full `Mesh.RecalculateNormals()` и один full `RecalculateTangents()` согласно surface profile. Этот путь не объявляется финальным normal solver и не считается прошедшим performance budget.  
**Причина:** этап требует production-quality ownership/dent/upload основы, но явно разрешает reference normals; premature partial solver увеличил бы риск неверного smoothing на UV/material/hard-edge seams.  
**Следствие:** решение описывает только историческое состояние Stage 10. Stage 11 заменяет full-normal runtime path решением D-030; full tangent rebuild остаётся только явной policy по D-031.

## D-029 — immutable spatial hash использует консервативную область запроса

**Статус:** Accepted  
**Решение:** `MeshSpatialGrid` строится один раз по исходным центрам displacement groups и после деформации не перестраивается. Query radius равен как минимум `impact radius + maximum cumulative displacement + maximum group extent`; окончательный distance test использует current positions. Малые meshes используют считаемый linear fallback, чрезмерный/невалидный cell range — безопасный full scan.  
**Причина:** max cumulative displacement уже ограничен profile contract, поэтому консервативная граница исключает false negatives без mutable hash updates и hot-path allocations.  
**Следствие:** чрезмерный displacement cap может ухудшить selectivity и должен измеряться counters; произвольный unbounded motion vertices запрещён. Порог linear fallback и лимит cell visits являются диагностируемой policy, а не скрытой сменой алгоритма.

## D-030 — normals обновляются инкрементально по area-weighted face contributions

**Статус:** Accepted  
**Решение:** `MeshTopologyCache` хранит `vertex → incident triangles`, исходные face vectors и vertex sums. Per-instance `DirtyNormalSolver` для batch вычитает старые contributions dirty triangles, пересчитывает cross products, добавляет новые и нормализует только closure vertices. Split vertex indices не объединяются; degenerate faces дают нулевой вклад. При dirty ratio `>= 60%` либо невалидной сумме разрешён считаемый full CPU fallback.  
**Причина:** алгоритм сохраняет hard edges, не переписывает удалённые normals и ограничивает работу фактически изменённой topology, одновременно сохраняя полный reference для сравнения.  
**Следствие:** runtime больше не вызывает `Mesh.RecalculateNormals`; reference comparison выключен по умолчанию и использует заранее выделенные CPU buffers. Positions и normals отправляются один раз на объект за coalesced render-frame commit. Visual lighting и standalone p95 всё ещё требуют отдельного измерения.

## D-031 — tangent rebuild управляется явной quality policy

**Статус:** Accepted  
**Решение:** serialized значения закреплены как `Off=0`, `Debounced=1`, `FullReference=2`, `OnImpactEnd=3`. Unity `RecalculateTangents` допускается только при срабатывании выбранной policy, имеет отдельные planned/completed counters и не вызывается для каждой дробины. `OnImpactEnd` привязывает boundary к sequence последнего queued request, независимо от незавершённой tangent-работы предыдущего burst.  
**Причина:** Unity не обновляет tangents вместе с normals, но full tangent solve на каждый pellet разрушает coalescing budget. Сохранение чисел предотвращает переинтерпретацию существующих profile assets.  
**Следствие:** `FullReference` остаётся дорогим измеряемым режимом; `Debounced` и `OnImpactEnd` могут создавать отдельный tangent-only commit, но не повторно отправляют positions/normals. Численная оценка tangent quality и стоимость на пяти production targets остаются profiling/visual gates.

## D-032 — bounds и collider sync являются отдельными coalesced post-solve контрактами

**Статус:** Accepted  
**Решение:** render Mesh получает заранее вычисленный conservative bounds `original ± profile maximum cumulative displacement`; impacts не вызывают `RecalculateBounds`, а reset возвращает exact original bounds вместе с original geometry commit. Collision policy имеет стабильные serialized значения `StaticProxy=0`, `ThrottledMeshCollider=1`, `OnDeformationEnd=2`, `ImmediateReference=3`. Dynamic policies владеют отдельной runtime collider Mesh и синхронизируются только после render upload; non-kinematic `Rigidbody` отклоняется при initialization и повторно перед каждым sync.  
**Причина:** локальная вмятина не должна исчезать из frustum, а shotgun burst не должен превращаться в N дорогостоящих PhysX cooks. Разделение render/collider instances исключает неучтённый cook при каждом visual `SetVertices`.  
**Следствие:** все пять production targets остаются физически статичными на primitive `StaticProxy` с `0` runtime recooks; visual/collider divergence принимается и диагностируется. Dynamic path этапа 12 является reference-only и использует topology source render mesh; production mapping на отдельную упрощённую deformable collision topology и standalone cook profiling остаются будущими gates. Reset динамической fixture форсирует один post-upload sync, StaticProxy reset не recook-ит уже исходный proxy.

## D-033 — Collision является source-owned агрегированным live producer

**Статус:** Accepted  
**Решение:** `CollisionImpactEmitter` размещается только на принадлежащем источнику динамическом `Rigidbody` и преобразует один `OnCollisionEnter` максимум в один `ImpactData`. Producer использует полный `collision.impulse`, `relativeVelocity` и массу source body, требует прохождения minimum impulse и closing-speed thresholds, детерминированно выбирает representative contact и один раз приводит normal/velocity к outward-normal/incoming-direction convention. Target-side `DeformationCollisionReceiver` только перенаправляет событие настроенному `IImpactReceiver`; он не содержит material/object-specific response. `OnCollisionStay` не создаёт impacts, а fixed-capacity cooldown emitter-а хранится per receiver и проверяется до выдачи clock timestamp. PerformanceLab получает отдельный idle-by-default ram fixture с явным launch и telemetry; его T03 target остаётся статичным на authored primitive `StaticProxy`.

**Причина:** обработка каждого contact/stay создала бы несколько глубоких вмятин из одного физического события, расходовала бы sequence и связывала target с producer logic. Source-owned cooldown соответствует формулировке «per-source», а общая relay-граница сохраняет D-005 и позволяет проверять producer через spy без concrete `DeformableMesh`. Отдельный ram даёт воспроизводимо управляемую служебную демонстрацию сильного Collision, не превращая основную карту или production target в динамический concave-collider сценарий.

**Следствие:** слабые касания и повторный вход того же source/receiver в cooldown намеренно не создают request; после истечения окна новый `OnCollisionEnter` разрешён. Collision producer не изменяет чужие colliders/`Rigidbody`, не recook-ит collider и не добавляет body к target. Clock timestamp/seed выдаются только принятому событию. Воспроизводима нормализация одинакового extracted collision input, но фактические contacts/impulse/trajectory PhysX не объявляются bit-exact между машинами и позже должны записываться как observed state для replay. Bullet и explosion остаются отдельными future producers/scenarios по `REQUIREMENTS_TRACEABILITY.md`; collision fixture не засчитывается за них.

## D-034 — restore является clock-driven переходом instance state, а не обратным impact

**Статус:** Accepted  
**Решение:** primary `ServiceBootstrap` владеет единственным fixed-capacity `TargetService`. Он регистрирует активные `DeformableMesh` напрямую по уникальному `StableTargetId`, поддерживает current target и предоставляет `RestoreCurrentTarget`, `RestoreTarget(targetId)` и `RestoreAllTargets`, не владея vertex buffers. Стабильные serialized contracts: `RestoreMode.Immediate=0`, `RestoreMode.Smooth=1`, `RestoreTimingMode.Duration=0`, `RestoreTimingMode.Speed=1`. Immediate и legacy `ResetDeformation` используют один exact-original core. Smooth один раз сохраняет factual start positions и на fixed ticks `SimulationClock` вычисляет `original + (start-original) × (1-progress)`; duration задаётся напрямую либо выводится как `maximumStartDisplacement / speed`. Terminal sample всегда копирует exact original streams. Restore command очищает более старые pending impacts и создаёт ordered timestamp boundary. Только полностью валидированный новый impact отменяет active restore без snap и продолжает solver из factual partial state. Один object сохраняет общий coalesced upload/collider path и максимум один positions/normals commit за render frame.

**Причина:** cumulative clamp, deterministic noise, triangle backoff и overlapping impacts необратимы, поэтому восстановление повторным применением отрицательных impact events некорректно. Итеративный lerp предыдущего sample зависит от частоты обновления и накапливает asymptotic drift. Bootstrap-owned registry отделяет target selection от geometry ownership, а normalized Clock progress задаёт проверяемый pause/order contract для будущего replay.

**Следствие:** `RestoreAllTargets` выдаёт один timestamp и обходит registry в stable-ID order; unavailable targets дают наблюдаемый partial result. Завершённый restore возвращает exact positions/normals/tangents/bounds, mutable normal/spatial/deformation statistics и dirty/collider state; source/shared mesh и immutable topology не меняются. Lifetime profiler/upload/recook counters остаются монотонными. `RestoreStateSnapshot`, `RestorePatch` и terminal `RestoreEvent` являются immutable future timeline contracts без alias mutable arrays, но Stage 14 не реализует recorder, GeometryTrack playback или replay UI. Explicit TargetService restore не запускает profile-driven `DeformationRecoveryMode`; passive material recovery остаётся отдельной будущей подсистемой. Smooth RestoreAll имеет CPU/upload cost, пропорциональный активной geometry, и остаётся standalone profiling gate.

## D-035 — first-person player использует один Input System boundary и render-only URP viewmodel

**Статус:** Accepted  
**Решение:** player root содержит `CharacterController`, `FirstPersonPlayerController`, `PlayerInputRouter`, `PlayerWeaponViewmodel` и `FirstPersonCameraRig`, но не `Rigidbody` и не third-person body. Существующий `Assets/InputSystem_Actions.inputactions` содержит ровно `Gameplay` и `UI`: UI IDs/bindings сохранены, legacy `Player` map удалён, все Stage 15 gameplay actions разрешаются и кэшируются напрямую через Input System. UI map остаётся enabled; `PlayerInputGate` запрещает world commands при UI focus, slider drag, application unfocus и `Paused/Playback/Scrubbing`, но позволяет timeline controls выйти из blocked timeline mode. Cursor lock/visibility является следствием того же gate. World camera является URP Base и единственным владельцем `AudioListener`; отдельная Overlay camera рендерит только `PlayerWeapon`. Этот layer исключён из world culling и всех physics layer pairs. Четыре лицензированно одобренных weapon candidates используются только как floating render-only slots без colliders, body, legs или rigged hands. Polygon17 и PerformanceLab получают по одному prefab instance и постоянному solid commissioning deck для safe spawn/walk/jump проверки.

**Причина:** смешивание Legacy Input/Input System дублирует ownership, а выключение action asset целиком при UI focus ломает UI navigation. Общий pure gate делает fire-during-drag и timeline mode transitions проверяемыми. URP camera stack решает near-world clipping без второго listener и без внесения viewmodel geometry в projectile physics. `CharacterController` соответствует статичному target/lab окружению и не требует конфликтующего dynamic Rigidbody. Commissioning deck необходим, потому что текущие managed scenes не являются наполненной production map и до Stage 15 не имели гарантированной walkable surface.

**Следствие:** `Move/Look/Jump/Sprint/Aim`, slots/wheel, target cycling и restore commands функциональны в live gameplay; pause/replay toggles подключены к существующему `SimulationClock` как future-facing controls. Fire/Reload на этапе 15 являются только typed command + visual presentation boundary: projectile, ammo, ballistic hit и explosion не реализованы и не должны подразумеваться. Target cycling пока адресует stable-ID order 16 mesh tracks, а не logical grouping пяти exhibits. Base+Overlay добавляет отдельный render pass/draw-call cost и требует standalone profiling. Два commissioning decks и floating candidates являются служебной player acceptance surface/art, а не готовой картой или финальным weapon art.

## D-036 — один central fixed-tick projectile pool отделяет физику от визуала

**Статус:** Accepted  
**Решение:** Bootstrap владеет одним `ProjectilePool`, зарегистрированным как один participant в `SimulationTickPhase.ProjectileSimulation`. Он прогревает fixed slots для четырёх archetypes до общего budget `128`, хранит previous/current state и использует analytic gravity/linear-drag integration плюс bounded swept `PhysicsScene.SphereCast`. Physical radius/center принадлежат definition/state; first-party mesh и root trail могут быть крупнее, но не имеют Collider/Rigidbody. Stable `ProjectileId` обозначает prewarmed slot, а уникальный per-shot `ActivationId` является `ImpactData.SourceId`; terminal sample сохраняется после возврата.

**Причина:** отдельный `MonoBehaviour`/registration/Instantiate на каждую пулю создавал бы lifecycle churn и усложнил deterministic ordering. Hitscan не показывает существующий во времени объект и не решает tunneling физического projectile. Разделение physical/visual scale сохраняет корректный collision path и одновременно делает быстрые пули наблюдаемыми.

**Следствие:** после warm-up shot path не вызывает `Instantiate/Destroy`, не создаёт per-tick collections и fail-closed диагностирует exhaustion/query saturation. PlayerWeapon/ReplayGhost layers и shooter hierarchy исключаются явно; timestamp/seed расходуются только на валидный receiver hit. Slow motion масштабирует ballistic `dt`, а не превращает путь в raycast. Pool симулирует только `LiveRecording`; Playback позже должен читать samples, а не повторно спрашивать PhysX. Equal-distance tie по `Collider.GetInstanceID` стабилен только в текущей loaded session, поэтому cross-session replay обязан записывать observed projectile/impact outcome. Render interpolation, конкретные weapon stats/ammo/cadence и отдельная firearm lane намеренно не входят в Stage 16.

## D-037 — weapon orchestration является data-driven clock transaction с muzzle-origin spawn

**Статус:** Accepted  
**Решение:** четыре `WeaponDefinition` содержат stable identity, ammo/cadence/timing, projectile family и реальные per-shot physical/deformation overrides, deterministic pellet policy и procedural presentation data. `WeaponInventory` владеет отдельными `AmmoState`/`WeaponStateMachine` для четырёх slots; machine использует абсолютное время `SimulationClock` и exact states `Unequipped`, `Equipping`, `Idle`, `Firing`, `Cooldown`, `Reloading`, без Animation Events. `PlayerInputRouter` вызывает единственный `WeaponController` напрямую для Fire/Reload/switch; controller не подписывается на общий `CommandIssued`. Fire является транзакцией: mode/equip/cooldown/ammo, camera→muzzle obstruction и capacity preflight проходят до spawn; projectile создаётся только в factual `Muzzle`, а направление сходится к безопасной camera aim point. Один round списывается после успешного полного pellet batch.  
**Причина:** хранение gameplay values в viewmodel или Animator связало бы визуальный asset с симуляцией и сделало transitions зависимыми от FPS/клипов. Spawn из camera center был бы hitscan-подобной подменой и позволял бы стрелять сквозь ближайшую к стволу стену. Двойной event subscription создавал бы два projectile batches и два ammo debit на один input edge. Per-shot launch overrides необходимы, чтобы mass/drag/gravity и deformation multipliers `WeaponDefinition` реально управляли Stage 16 pool, а не оставались косметическими полями.  
**Следствие:** Pistol, Shotgun, Sniper Rifle и Grenade Launcher используют один projectile/impact receiver pipeline, но сохраняют раздельные state/ammo/config и UI/replay-facing value events. Fire вне `LiveRecording` отклоняется независимо от input gate. Переключение отменяет незавершённый reload, а transfer rounds происходит только на terminal clock boundary. Текущие числа являются стартовыми authoring defaults; детальный баланс, muzzle VFX/audio, signature moving-part animation, HUD и recorder/playback остаются последующими этапами. Если неожиданная ошибка возникнет после успешного capacity preflight внутри pellet loop, pool не предоставляет rollback уже активированных slots; production path считает такую ситуацию invariant violation и сообщает partial spawn failure.

## D-038 — Pistol является эталонным pooled feedback/pipeline weapon

**Статус:** Accepted  
**Решение:** Pistol Stage 18 фиксирует semi-auto `1 projectile / trigger edge`, physical `Muzzle` spawn и отдельный camera convergence aim. Muzzle flash и shell являются first-party render-only prefabs в fixed `4/12` feedback pool; один pre-existing `AudioSource` воспроизводит уже одобренные Kenney CC0 clips. Production target prefabs остаются неизменными, а Polygon17 scene instances получают явный `DeformationCollisionReceiver` на sibling primitive proxies. После фактически применённой геометрии `DeformableMesh` испускает typed allocation-free `ImpactEffectEvent` со stable material effect ID.  
**Причина:** null feedback references и per-shot presentation lifecycle не соответствуют finished reference weapon. Collision proxy как sibling не реализует `IImpactReceiver` через обычный parent lookup, поэтому явный scene relay необходим для настоящего projectile→deformation pipeline. Effect должен запускаться после solver acceptance, иначе miss/no-vertex request мог бы создать ложный feedback.  
**Следствие:** один Pistol click проходит input/state/pool/sweep/impact/profile/batch/normals/collider/effect boundary. `StaticProxy` намеренно не повторяет мелкую вмятину физически. Other weapons не получают Pistol balance/feedback автоматически. Standalone GC/p95/GPU и physical-device visual audition остаются отдельными gates.

## D-039 — Sniper scope не создаёт второй gameplay path

**Статус:** Accepted  
**Решение:** Sniper Stage 19 сохраняет единственный muzzle-origin pooled projectile и
previous→current swept collision как единственный источник impact. Zoom изменяет FOV существующих
Base/Overlay cameras по clock-normalized transition и включает пассивный non-interactive
`ScreenSpaceOverlay`; отдельная scope camera, physics scene, raycast impact и второй
`AudioListener` запрещены. High-speed balance отделяет physical sweep radius `0.0025 m`, visual
head/tracer и deformation request radius `0.11 m`. Bolt/cooldown/reload presentation вычисляется
из абсолютного progress и возвращается в exact cached rest pose, не зависит от Animation Event.

**Причина:** render-to-texture scope или второй simulation path увеличили бы camera/GPU cost и
могли бы разойтись с записываемым projectile state. Увеличение collision/deformation radius ради
видимости скрывало бы tunneling и недостаточную density. Absolute mechanism progress устраняет
FPS-dependent drift и позволяет тестировать terminal boundaries без анимационного клипа.

**Следствие:** `900 m/s` Sniper остаётся измеримо существующим во времени, записываемым и
проверяется тем же Stage 16 pool/receiver contract. `0.1×` меняет только ballistic step и не
является hitscan или performance optimization. Монолитный approved source prefab не изменяется;
first-party bolt overlay, фиксированный `16:9` scope raster и переиспользованные warmed Pistol
feedback visuals остаются документированными art/UX ограничениями. Recorder, standalone
performance capture и интерактивный end-to-end проход обеих authored lanes остаются отдельными
gates.

## D-040 — Pump Shotgun сохраняет физическую идентичность pellets, а mesh commit группируется по simulation tick

**Статус:** Accepted  
**Решение:** Stage 20 Pump Shotgun списывает один shell и синхронно запускает ровно `10`
prewarmed physical pellets после family-capacity preflight. Один shot seed детерминированно
порождает отдельный non-zero seed каждого pellet; replay identity фиксируется как
`(WeaponId, ShotSequence, PelletIndex, PelletSeed)` и сопровождает его trajectory/sample/impact.
Receiver сохраняет strict `SequenceId` order, но geometry transaction определяется точным
`SimulationTimestamp.TickIndex`: spatial queries могут выполняться отдельно, accumulated deltas
всей tick-группы получают cumulative clamp и triangle-safety backoff после полной группы.
Несколько due tick-групп коммитятся отдельно, а их dirty-normal closure и positions/normals upload
коалесцируются один раз на содержащий flush/render gate. Applied effects coalesce-ятся по target,
tick и `(ImpactKind, StableEffectId)` с hard cap `4` emitters на signature. Collider recook
выполняется только post-upload согласно `ColliderUpdatePolicy`, никогда per pellet.

**Причина:** замена pellets массивом raycasts нарушила бы требование существующего во времени
projectile и лишила replay отдельных trajectories. Последовательное применение clamp после каждого
pellet сделало бы результат зависимым от промежуточных commits, а десять normal uploads/effect
emitters/collider cooks уничтожили бы batching budget. Tick transaction сохраняет ordered input и
одновременно задаёт предсказуемую cumulative material boundary.

**Следствие:** Shotgun family резервирует `64` prewarmed slots; runtime expansion,
`Instantiate/Destroy` и shot-time collections запрещены. Исчерпание capacity наблюдаемо отклоняет
полный shell. Неожиданная invariant-ошибка после успешного synchronous preflight всё ещё не имеет
reservation rollback и считается диагностируемым partial-spawn failure, а не корректным выстрелом.
`DeformationBatchDiagnostics`, shot/pool counters и существующие weapon/projectile/deformation
ProfilerMarkers являются обязательным измерительным контрактом. Exact counts, отсутствие GC и
визуальная читаемость должны быть подтверждены финальными Unity tests/Profiler/manual pass; само
Accepted-решение не является результатом такого измерения.

## D-041 — grenade detonation является synchronous one-shot fan-out через общий ExplosionService

**Статус:** Accepted  
**Решение:** Grenade Launcher сохраняет один pooled kinematic shell, existing fixed-tick analytic
integration и swept sphere как единственный flight/contact authority. Authoring default равен
`ContactOrFuse`: первый qualifying swept contact или exact `2.25 s` fuse endpoint ставит
per-activation detonation latch до synchronous вызова Bootstrap-owned `ExplosionService`, поэтому
contact/fuse одного шага не создают двойной event. Default weapon не отскакивает; reusable
`FuseOnly` допускает `0…2` bounded analytic bounces с restitution/friction и deterministic rest,
без live projectile `Rigidbody`. Один terminal blast сохраняет handle, activation/fire replay
identity, reason и clock-issued timestamp/seed.

`ExplosionService` выполняет один preallocated `OverlapSphereNonAlloc`, дедуплицирует child
colliders по receiver reference/non-zero stable target ID, стабильно сортирует candidates и
доказывает visibility reusable `RaycastNonAlloc`. Каждый уникальный receiver получает максимум
один explicit-energy `ImpactKind.Explosion` с radial direction и distance falloff; strict
occlusion даёт ноль request. Rigidbody impulse разрешён только explicit allow-mask и не изменяет
чужие components. Saturation overlap/receiver/rigidbody/LOS buffers fail-closed и считается
отдельно. VFX/audio создаются только в fixed warm pool.

**Причина:** deferred explosion после projectile phase мог бы нарушить global Clock order:
более поздний direct hit уже поставил бы receiver timestamp с большим `SequenceId`, а старый blast
стал бы `OutOfOrder`. Обработка каждого child collider дублировала бы deformation/force; unbounded
collections, `AddExplosionForce` с повторным built-in falloff и per-detonation effect objects
нарушили бы воспроизводимость и performance contract. Kinematic analytic bounce сохраняет bounded
state/replay sampling и не обещает межмашинную детерминированность Rigidbody PhysX.

**Следствие:** canonical Stage 21 balance равен `24 RPM`, `1/10`, reload/equip `2.35/0.38 s`,
shell `32 m/s`, `0.23 kg`, gravity `1`, drag `0.04 s⁻¹`, lifetime/range `2.4 s / 80 m`, physical
radius `0.024 m`, spin `720°/s`; blast — `4.25 m`, `2400 J`, linear falloff и `0.24 m` local
deformation footprint. Profile caps остаются окончательной geometry boundary, fracture не
добавляется. Bullet, collision и explosion считаются только тремя отдельными demonstrations
поверх одного `IImpactReceiver`. Stage 21 authoring/tests/rendered visual checks и safe Polygon17
blast zone функционально приняты; это не является standalone CPU/GPU/GC/IL2CPP, physical-input
или audio-device sign-off, для которых по-прежнему нужны raw measurement evidence.

## D-042 — Polygon17 является авторским компактным production layout с пятью постоянно живыми exhibits

**Статус:** Accepted  
**Решение:** основная сцена получает один явно owned root `Stage 22 Polygon17 Production` из
двенадцати именованных зон. Layout строится только из уже принятых Kenney Factory Kit/City Kit
Industrial meshes, Poly Haven textures/HDRI и first-party derivative materials/wrappers; готовая
чужая карта и новые packs не импортируются. Метрический маршрут объединяет safe spawn/intro
corridor, protected firing position, центральный Material Test Bay, factual `12/28/120 m`
shotgun/pistol/sniper lines, contained grenade cell, отдельный strong-collision service bay,
reserved replay console, quarry edge/industrial backdrop и видимые closed boundaries.

Пять production target roots не выгружаются при выборе. Scene-owned
`Polygon17TargetGalleryController` перемещает выбранный root между центральным deployed anchor и
пятью storage anchors, оставляет все roots active, не создаёт/уничтожает objects, не заменяет
runtime Mesh и делает один `Physics.SyncTransforms` после полной pose transaction. Primary stable
IDs `1001/2001/3001/4001/5001` синхронизируются с `TargetService`; T05 сохраняет двенадцать
независимых per-instance shells внутри одного logical exhibit. `PlayerInputRouter` использует
gallery для `Q/E` только когда reference присутствует, иначе сохраняет прямой registry fallback
для лабораторных сцен.

Environment получает только primitive/compound colliders и static flags; deformable shells
остаются non-Static, physically static и получают Light/Reflection Probes. Production lighting
ограничено одним shadowed mixed Directional key, unshadowed rake/fill, non-coplanar light-probe
lattice, двумя non-realtime custom reflection probes, moderate linear fog, bounded URP Volume и
dedicated `LS_Polygon17` с baked-GI/Shadowmask authoring parameters. Authorial signage использует
first-party preseeded static TMP atlas из уже лицензированного Rajdhani и локальный OFL notice.

`ImpactLabStage22PolygonSetup` может идемпотентно пересобрать только собственный Stage 22 root и
first-party derivative assets. Отдельный `Polygon17Validator` является строго read-only:
additive inspection не сохраняет scene/assets, не меняет dirty state/editor setup и выдаёт
детерминированный semantic report по references, layout, physics, lighting, signage и layers.

**Причина:** деактивация или повторное создание целей разрушало бы runtime registration/lifecycle
и рисковало потерять накопленную деформацию; прямой цикл по шестнадцати mesh tracks не соответствует
пяти материалам, воспринимаемым игроком. Realtime reflection probes, множество shadowed lights,
environment MeshCollider и unconstrained grenade/collision fixtures сделали бы compact demo
дороже и менее безопасным. Validator, совмещённый с authoring, не мог бы доказать сохранность
ручной сценовой работы.

**Следствие:** все пять exhibits и их runtime state постоянно присутствуют в памяти/регистре;
selection сохраняет state, но не является streaming optimization. `TargetService.CurrentTargetId`
остаётся representative mesh ID, поэтому current-target restore для multi-shell T05 не означает
логический restore всех двенадцати bags; `RestoreAllTargets` проходит весь active registry — в
текущем production layout это минимум 21 track с учётом long-range/blast/service receivers.
Stored active targets могут быть физически доступны только в своих защищённых storage positions.
Dedicated LightingSettings существует, но фактический lightmap bake, standalone
CPU/GPU/draw-call/GC capture, physical-input walkthrough, replay recorder/UI и окончательная
художественная приёмка остаются отдельными gates.
Фактические Unity команды, test counts и visual evidence публикуются в `PROJECT_STATE.md`, а не
следуют автоматически из принятия этого решения.

## D-043 — production HUD является presenter-слоем, а restore цели — bounded logical group command

**Статус:** Accepted; уточняет D-042

**Решение:** Polygon17 получает один scene-owned `GameplayHudPresenter` и один
`ScreenSpaceCamera` Canvas поверх существующего Bootstrap-owned
`InputSystemUIInputModule`. Presenter не владеет weapon, target, clock, projectile
или restore state: он читает authoritative snapshots/events и направляет все Button
callbacks через `PlayerInputRouter`. Persistent UnityEvents и отдельный UI gameplay
path запрещены. UI command whitelist никогда не включает Fire и действует только в
`LiveRecording`.

`Polygon17TargetGalleryController` остаётся единственным gallery controller. Он
сохраняет пять stable slots, roots, anchors и runtime Mesh instances, добавляя exact
metrics, `MaterialPropertyBlock` highlight, player-overlap rejection и плавный
screen-space pointer. Перемещение player/camera к target не выполняется.

Для logical restore `TargetService` получает append-only scope `TargetGroup=3` и
status `InvalidTargetGroup=9`. Group состоит только из pre-cached exact registered
instances, получает один clock timestamp и обходится в registry stable-ID order без
LINQ и transient collections. Current restore T05 охватывает двенадцать shells;
gallery Restore All охватывает только шестнадцать gallery tracks, не global registry.

**Причина:** один controller/presenter path сохраняет согласованность keyboard и UI
commands, не дублирует game state, не меняет shared materials и не сбрасывает
unrelated production receivers. Group contract устраняет несоответствие между
воспринимаемыми игроком пятью exhibits и шестнадцатью runtime mesh tracks.

**Следствие:** D-042 остаётся верным для representative
`TargetService.CurrentTargetId`, но его прежнее следствие о невозможности logical T05
restore больше не описывает gallery HUD. Все пять roots остаются resident. Canvas
rebuild/overdraw, physical-device UX, non-16:9 aspect ratios и standalone performance
остаются отдельными gates.

## D-044 — impact/weapon feedback является bounded observer, а не вторым physics path

**Статус:** Accepted; дополняет D-038…D-043

**Решение:** persistent результат попадания по-прежнему создаётся только
существующим projectile/collision/explosion producer и `DeformableMesh` apply.
`ImpactEffectPresenter` наблюдает только accepted `ImpactEffectEvent`, сохраняет его
ordered timestamp, source и target identity и добавляет presentation signature
`(StableEffectId, ImpactMaterialKind)`. Пять material profiles являются
data-driven, заранее прогревают fixed pools и не меняют `DeformationProfile`,
`sharedMesh`, `sharedMaterial`, collider policy или balance.

Recorded presentation имеет explicit `Full/VisualOnly/Suppressed`; scrubbing
подавляет тяжёлые one-shots, а fixed ring дедуплицирует повторный slider event. Все
particles, trails, audio, transforms и MPB очищаются при возврате. Decals на этом
этапе отсутствуют: restore-safe mark policy ограничена короткоживущими particles.

Weapon presentation строит четыре muzzle families, две shell families и fixed audio
voice pool из authoritative `WeaponDefinition`. Малый fire/explosion camera shake
является render-only, сбрасывается до gameplay/replay sample и запрещён вне
`LiveRecording` либо при UI input lock. Grenade smoke/explosion остаются частью
существующего pooled projectile/`ExplosionService` lifecycle.

**Причина:** вывод материала из renderer, отдельный presentation raycast или
неограниченный `Instantiate/Destroy/PlayOneShot` path разошлись бы с реально
применённой geometry, создали бы replay spam и скрытые allocations. Persistent decal
без surface-following/restore policy зависал бы в воздухе после восстановления.
Feedback, меняющий authoritative aim/camera state, нарушил бы существующий
aim/replay contract.

**Следствие:** одинаковый accepted Pistol request по пяти profiles различается и по
реальной geometry response, и по signature/VFX/audio, но VFX не считается
доказательством deformation. Fixed saturation приводит к observable reuse/truncation,
а не runtime growth. Human audio mix, standalone CPU/GPU/full-frame GC, IL2CPP и
target-device camera feel остаются отдельными gates. Authoring идемпотентен по
структуре/mapping, но не обязан быть byte-stable для recreated particle child
fileIDs. Exact mapping и provenance записаны в `IMPACT_EFFECT_MAPPING.md`.

## D-045 — timeline записывает bounded observed truth, а не полные Mesh/PhysX snapshots

**Статус:** Accepted; конкретизирует D-011, D-025, D-034 и D-040…D-044

**Решение:** один bootstrap-owned `TimelineRecorder` работает в canonical
`Recorder` phase после projectile/impact/mesh phases и пишет в `ReplaySession`
события оружия, projectile spawn/fixed samples/impact/despawn, фактически
применённые deformation patches, explosions, restores и явные session boundaries.
`ReplayEventStore` назначает session-local sequence и стабильно сортирует
`(SimulationTimestamp.TimeSeconds, SequenceId)`; producer sequence сохраняется
отдельно. Synthetic observed timestamps не вызывают
`SimulationClock.CreateEventTimestamp()` и поэтому не меняют authoritative clock
sequence. Spawn с валидной replay identity дословно наследует time/tick принятого
`FireRequest`, сопоставленного по weapon/shot; fallback использует сохранённую
предыдущую boundary без floating-point вычитания.

Projectile identity задаётся `RuntimeIdRegistry` по полному
`ProjectileHandle + ProjectileReplayIdentity`; target/weapon/source используют
authored stable IDs в раздельных domains. Unity instance/collider ID не является
сохраняемым ID. `ProjectileTrack` хранит bounded fixed samples и явный
`[spawn, despawn)` interval. `DeformationTrack` хранит только применённую patch
metadata, effect route, counts и generation; restore хранит factual hashes, но ни
один tick не сохраняет полный Mesh или vertex array.
Deformation provenance задаётся `ImpactKind`: `Bullet/Pellet/Explosion` обязаны
разрешиться через projectile registry, `Collision/Debug` всегда принадлежат
authored Source domain, неизвестная identity отклоняется. Совпавшее числовое
значение двух domains не объединяет их.

Store/tracks являются controlled-growing reusable rings с default окном `20 s`,
максимумом `30 s` и общим conservative budget `64 MiB`. Явный clear/global reset
закрывает outgoing session, сохраняет summary/hash, логически очищает buffers без
потери прогретой capacity и начинает новую session. `RestoreAllTargets` сам по себе
не является session clear. Playback/Scrubbing и `ReplayGenerated` events не могут
попасть обратно в live store. Пока Smooth Restore активен, recorder отклоняет
session clear до любой мутации: delayed terminal restore с timestamp команды
сначала записывается в прежнюю session. Completed projectile track перерабатывается
только после выхода из retention window; capacity pressure не стирает ещё
retained track. После clear inactive terminal samples текущего pool считаются
baseline без ghost events, а active activation начинает свежий track. Публичную
session mutation предоставляет только `TimelineRecorder`; mutators самой session,
store/registry и tracks остаются internal.

**Причина:** повторная симуляция PhysX и сохранение полного Mesh на каждом tick либо
недетерминированы, либо нарушают memory/GC budget. Observed event/sample truth
достаточна для projectile/weapon timeline и дальнейшего выбора presentation, а
geometry требует отдельного измеренного state design.

**Следствие:** Stage 25 даёт backend записи, stable ordering, interpolation,
debug JSON и memory telemetry, но не обещает slider UI, готовый playback applicator,
exact reverse deformation, rewind NPC/player/free rigidbodies или camera track.
Будущий geometry playback обязан добавить bounded keyframes/deltas либо compact
changed ranges и проходить через существующий instance-owned mesh upload gate.
Точный формат зафиксирован в `TIMELINE_FORMAT.md`.
