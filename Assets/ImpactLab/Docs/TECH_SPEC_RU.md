# IMPACT LAB // POLYGON 17 — техническое задание v1

Статус: **утверждённая спецификация первой версии**  
Дата: 2026-07-19  
Актуализация реализации: 2026-07-24 — Stage 14 добавил Bootstrap-owned target registry, exact immediate restore и clock-driven smooth restore; passive profile recovery, recorder/replay UI, bullet/explosion producers и полный DoD v1 ещё не достигнуты  
Движок: Unity `6000.3.17f1`, URP `17.3.0`  
Целевая платформа v1: Windows x86_64, standalone

## 1. Назначение

`IMPACT LAB // POLYGON 17` — компактная техническая FPS-демонстрация runtime-деформации статических mesh-объектов. Проект должен показывать производственный подход: единый поток impact-событий, контролируемое изменение вершин без разрезания топологии, восстановление состояния, двунаправленный replay, authoring tools, автоматические тесты и измеренную производительность.

Главная ценность v1 — не количество контента, а воспроизводимая и проверяемая mesh-деформация с понятной архитектурой и честными ограничениями.

## 2. Границы первой версии

### Входит в v1

1. Ровно пять одновременно доступных целей разных форм и с визуально различимыми материалами.
2. Цели используют только `MeshFilter + MeshRenderer`; у деформируемого экземпляра есть собственная runtime-копия mesh.
3. Деформация выполняется displacement существующих вершин; topology, indices, submeshes и UV не режутся и не перестраиваются во время игры.
4. Ровно четыре вида оружия с различимым поведением и видимыми projectile на протяжении полёта.
5. Попадания projectile, сильные физические `Collision` и explosions создают один нормализованный `ImpactData` и проходят через единый `IImpactReceiver` pipeline.
6. Мгновенное восстановление исходной геометрии и плавное восстановление с настраиваемой длительностью.
7. Replay полёта projectile и состояния геометрии с воспроизведением назад, вперёд, паузой и переходом к доступному времени в пределах буфера.
8. Компактная FPS-карта с коротким путём от spawn к галерее всех пяти целей.
9. Editor-инструменты для настройки/валидации деформируемых целей и автоматические EditMode/PlayMode tests.
10. Профилирование reference scenario по протоколу `PERFORMANCE_BUDGET.md` с сохранением фактических результатов.

### Не входит в v1

- `SkinnedMeshRenderer`, blend shapes и деформация skinned meshes.
- Runtime cutting, boolean operations, fracture, разрыв triangles, создание новых vertices/indices или физически отделяемых осколков.
- Multiplayer, сетевой replay и authoritative server simulation.
- Полноценная система здоровья, AI-враги, inventory economy, campaign или сохранение игры.
- Runtime-модификация исходных imported FBX/OBJ/GLB, текстур или package assets.
- Обязательная детерминированность PhysX между разными машинами; replay должен сохранять наблюдаемое состояние, а не полагаться только на повторный запуск физики.

## 3. Функциональные требования

### FR-01. Деформируемая цель

- Компонент принимает только readable static mesh из `MeshFilter`.
- При инициализации сохраняются immutable исходные vertices/normals/bounds и создаётся отдельный runtime mesh экземпляра.
- Ни один imported/shared source mesh не изменяется.
- Несколько экземпляров одного asset деформируются независимо.
- Невалидная конфигурация выдаёт ясное сообщение в Inspector/Console и не портит asset.

### FR-02. Vertex displacement

- Raw `ImpactData` задаёт world-space point, surface normal, incoming direction, velocity, один physical driver (mass/energy/impulse), requested radius в метрах, kind, clock-issued `SimulationTimestamp` (seconds/tick/sequence/seed) и numeric source ID.
- Signed displacement не входит в producer contract: bounded radius/depth/direction сначала вычисляет `ImpactResponseCalculator` по surface-only `DeformationProfile`, после чего solver выбирает displacement groups из `MeshSpatialGrid` и применяет profile falloff.
- Несколько impacts одного объекта за кадр аккумулируются до одного geometry commit: один `SetVertices` и один `SetNormals`; tangent rebuild считается отдельно по profile policy.
- Деформация ограничивается профилем, чтобы исключить NaN/Infinity и неограниченный drift.
- Topology, UV и submesh assignment остаются неизменными.

### FR-03. Нормали и визуальная целостность

- После изменения positions обновляются normals затронутой области либо выполняется обоснованный полный пересчёт.
- Дубликаты vertices на UV seams, material borders и hard edges должны перемещаться согласованно как одна геометрическая точка, но normal smoothing partitions не должны самопроизвольно сливаться.
- Решение проверяется на seam-тестовом mesh и на mesh с hard edges.
- Stage 11 `DirtyNormalSolver` инкрементально обновляет area-weighted contributions incident triangles и нормализует только closure vertices; удалённые normals не переписываются. Full CPU normal fallback/reference compare диагностируются, Unity `RecalculateNormals` в runtime не используется. Tangents управляются `Off/Debounced/OnImpactEnd/FullReference` policy и всё ещё требуют visual/performance проверки.

### FR-04. Единый impact pipeline

- Projectile hit, qualifying `Collision` и explosion не вызывают внутренние методы деформации напрямую.
- Каждый источник создаёт `ImpactData` и передаёт его найденному `IImpactReceiver`.
- Receiver сам решает, поддерживает ли он деформацию, визуальную реакцию или игнорирование события.
- Одинаковый impact при одинаковом исходном mesh/profile даёт одинаковое геометрическое смещение в пределах заданной численной погрешности.
- Bullet, Collision и Explosion имеют три раздельных демонстрационных сценария по `REQUIREMENTS_TRACEABILITY.md`; наличие реализованного collision ram не считается реализацией projectile или explosion producer.

### FR-04a. Simulation clock и ordering

- Единственный Bootstrap-owned `SimulationClock` имеет собственные time/tick и режимы `LiveRecording`, `Paused`, `Playback`, `Scrubbing`; consumers получают `ISimulationClock` façade без owner-only `Advance`/`Dispose`, отдельный mutable clock singleton запрещён.
- Clock получает `Time.unscaledDeltaTime`, но не читает/не изменяет `Time.timeScale`. `Paused` останавливает simulation ticks, сохраняя отдельный unscaled UI time.
- Seek разрешён только в `Playback`/`Scrubbing` и только между fixed ticks; mode transition также не меняет Clock посреди callback. Обычный PhysX world не перематывается назад. Timeline управляет projectiles, weapon/replay events и наблюдаемым состоянием деформируемых meshes.
- События одного времени различаются global `SequenceId` и deterministic seed. Canonical tick order: projectile simulation → impact batching → logical mesh commit → recorder; физический Unity Mesh upload коалесцируется после catch-up и остаётся ≤ 1/object/render frame.

### FR-05. Projectile и оружие

- Inventory содержит четыре явно определённых weapon slots/configurations.
- Projectile видим между spawn и hit/despawn; visual не является источником collision truth.
- Быстрые projectile используют swept query между предыдущей и новой позициями, а не только дискретный overlap в конечной точке.
- Projectile и связанные visual instances переиспользуются после прогрева; hot path не расширяет коллекции каждый кадр.

### FR-06. Сильные Collision

- Collision считается impact только при одновременном прохождении настраиваемых minimum impulse и closing-speed thresholds; слабые касания не расходуют timestamp/seed и не создают deformation request.
- Source-side producer использует `collision.impulse`, `relativeVelocity` и массу доступного `Rigidbody`. Один `OnCollisionEnter` детерминированно выбирает одну representative contact point/normal и формирует не более одного `ImpactKind.Collision`, независимо от числа contacts.
- Outward normal, incoming direction и знак relative velocity приводятся к общему orientation contract. Timestamp и seed берутся только из Bootstrap-owned `SimulationClock`; material response остаётся исключительно данными target `DeformationProfile`.
- `OnCollisionStay` не является producer path. Fixed-capacity per-source/per-receiver cooldown подавляет bounce/re-entry spam в течение настраиваемого окна, но разрешает новое сильное столкновение после его завершения.
- Collision adapter передаёт событие через `IImpactReceiver`, не вызывает concrete deformation API, не изменяет чужие colliders/`Rigidbody` и не запускает collider recook. Production targets остаются физически статичными на primitive/compound `StaticProxy`.
- `PerformanceLab` содержит отдельный idle-by-default ram scenario с явным launch, настраиваемыми mass/speed и telemetry nominal energy/measured impulse/equivalent energy. Это служебная демонстрация требования, а не placeholder основной карты и не доказательство standalone performance.
- Все designer-facing параметры threshold/cooldown/mass/speed/radius имеют tooltip, диапазон, единицы и validation.

### FR-07. Explosion

- Explosion service выполняет bounded non-alloc overlap query, применяет distance falloff и формирует `ImpactData` для каждого уникального receiver.
- Один receiver получает не более одного агрегированного explosion impact за explosion event, если специфика оружия явно не требует другого.
- Размер буфера overlap ограничен и диагностирует переполнение.

### FR-08. Восстановление

- Единственный Bootstrap-owned `TargetService` предоставляет public commands `RestoreCurrentTarget`, `RestoreTarget(targetId)` и `RestoreAllTargets`; registry использует уникальные `DeformableMesh.StableTargetId`, а service не владеет mesh buffers.
- `RestoreMode` имеет стабильные значения `Immediate=0` и `Smooth=1`. `RestoreTimingMode` для smooth выбирает `Duration=0` либо `Speed=1`; immutable `RestoreOptions` валидирует finite duration `0.001–120 s` или speed `0.0001–100 m/s`.
- Restore command получает clock-issued timestamp, является ordered state boundary и очищает более старые pending impacts своего target. `RestoreAllTargets` использует один timestamp и stable-ID order; invalid/unknown/unavailable target даёт typed result, а не silent success.
- Immediate restore за один logical application step копирует exact original positions/normals/tangents, сбрасывает mutable incremental-normal/displacement state, spatial diagnostics, current deformation statistics и dirty flags, возвращает exact original bounds и согласует collider policy через существующий post-upload path.
- Smooth restore один раз сохраняет factual start positions и на fixed ticks `SimulationClock` вычисляет normalized progress от start к original. Duration задаётся явно либо как `maximumStartDisplacement / speed`; lerp от предыдущего sample запрещён. Pause не продвигает smooth restore, а terminal sample делает exact original copy без накопления drift.
- Intermediate smooth samples используют существующие dirty normals, tangent quality, conservative bounds и collider policy; несколько catch-up ticks coalesce-ятся, сохраняя максимум один positions/normals upload на object/render frame. `StaticProxy` не recook-ится; dynamic policy считается завершённой только после exact final collider sync.
- Только полностью валидированный новый impact отменяет active restore своего target. Cancellation не делает snap: impact продолжает deformation из factual partial state; другие targets изолированы. Повторная restore command завершает предыдущую как superseded.
- `RestoreStateSnapshot`, `RestorePatch` и terminal `RestoreEvent` являются immutable future timeline contracts и не alias-ят mutable vertex arrays. Recorder, GeometryTrack playback и replay UI в Stage 14 отсутствуют.
- Explicit `TargetService` restore не активирует `DeformationProfile.RecoveryMode`; profile-driven passive recovery остаётся отдельным будущим поведением.
- Завершённое восстановление совпадает с exact original vertex streams; source/shared mesh, topology, UV и submeshes неизменны. Повторные restore cycles не накапливают drift.

### FR-09. Replay

- Replay buffer имеет фиксированный верхний предел времени и памяти.
- `ProjectileTrack` воспроизводит spawn/despawn и trajectory samples.
- `GeometryTrack` воспроизводит фактические состояния/дельты mesh, включая restore, без зависимости от повторной детерминированности PhysX.
- Forward и reverse playback не записывают новые live impacts и не изменяют source assets.
- Выход из replay возвращает систему к явно выбранному live state: последнему записанному кадру либо сохранённому pre-replay state; политика едина для всей сессии.

### FR-10. Галерея и FPS-карта

- Все пять целей доступны без загрузки другой сцены.
- Spawn, зона безопасной стрельбы, цели и средства проверки explosions размещены компактно и читаемо.
- UI показывает выбранное оружие, состояние replay и команды restore без отладочной перегрузки.
- В production-сцене нет временных кубов, пустых кнопок и объектов-заглушек, выдаваемых за готовый контент.

### FR-11. Editor tools и validation

- Inspector объясняет единицы и допустимые диапазоны designer-facing параметров.
- Validator проверяет readable mesh, наличие `MeshFilter/MeshRenderer`, vertex/triangle counts, scale, collider policy, профиль и ожидаемую плотность vertices.
- Отладочная визуализация может показывать impact radius, выбранные vertices и плотность mesh, но Editor API находится только в Editor assembly.

## 4. Нефункциональные требования

- Runtime, Editor, EditMode Tests и PlayMode Tests разделены assembly definition файлами.
- Editor API не попадает в player build.
- В projectile/deformation hot paths не используются LINQ, per-frame создаваемые коллекции, boxing или замыкания.
- После прогрева steady-state GC allocations в этих hot paths равны `0 B/frame` в standalone Development Build.
- На один деформируемый объект допускается максимум один upload positions/normals в кадр.
- `MeshCollider` не recook-ится на каждую дробину; reference implementation по умолчанию использует stable proxy collider.
- Replay ограничен по времени и памяти; default/hard limits описаны в `PERFORMANCE_BUDGET.md`.
- Любые фактические значения FPS, CPU/GPU time, GC и memory записываются только после измерения.
- Новая зависимость добавляется лишь после решения в `DECISIONS.md`; существующие package versions не обновляются автоматически.

## 5. Координаты, единицы и данные

- Расстояния и radius: метры.
- Время: секунды. В `LiveRecording` simulation time/tick монотонны; impact и restore command ordering используют `SimulationTimestamp(TimeSeconds, TickIndex, SequenceId, DeterministicSeed)`. Smooth restore принимает normalized samples только на live fixed ticks; seek назад является replay cursor operation и не сбрасывает global sequence текущего clock lifetime.
- Направления и normals в `ImpactData`: нормализованный world space; surface normal направлена наружу, incoming direction — по движению к receiver. Factory принимает событие только при `dot(incoming, outwardNormal) < -0.0001`; ненулевая velocity должна быть согласована с incoming direction: `dot(normalize(velocity), incoming) >= 0.5`. Unity Collision adapter обязан привести representative contact normal к стороне target receiver и один раз закрепить знак `relativeVelocity` под эту convention.
- Point: world space. Receiver отвечает за корректное преобразование в local space.
- Velocity: `m/s`; mass: `kg`; kinetic energy: `E=1/2 m|v|²`, Joules.
- Collision impulse: `N·s`; его Stage 8 full-stop energy estimate использует `E_equiv=1/2 J|v_relative|`. Explicit explosion energy задаётся непосредственно в Joules.
- Requested/response radius и displacement depth: метры. Невалидные SI inputs отклоняются; calculator caps не подменяют input validation.
- Non-uniform scale не должен молча искажать сферический world-space radius: до появления доказанной world-metric поддержки деформируемый transform обязан иметь запечённый unit/orthogonal positive basis, а текущий runtime fail-closed отклоняет non-unit, mirrored и sheared basis.
- Designer-facing поля обязаны иметь `[Tooltip]`, разумные `[Min]`/`[Range]`, единицы в имени/tooltip и `OnValidate` для зависимых ограничений.

Текущая граница Stage 14: поверх per-instance deformation/collider/collision foundation реализованы Bootstrap-owned `TargetService`, direct stable-ID registry, one/current/all commands, Immediate/Smooth duration/speed restore, exact terminal state, impact cancellation, current-epoch statistics reset и immutable `RestoreEvent`/`RestorePatch` contracts. Profile-driven passive recovery, recorder/replay tracks/UI, bullet/projectile и explosion producers, production map/HUD, rendered five-target lighting acceptance и standalone performance capture не входят в этот этап и не считаются готовыми.

## 6. Definition of Done v1

v1 готова только при одновременном выполнении всех пунктов:

1. Проект открывается и компилируется в Unity `6000.3.17f1` без C# errors.
2. Production-сцена запускается standalone на Windows x86_64 и содержит ровно пять требуемых статических целей и четыре рабочих оружия.
3. Projectile hits, qualifying Collision и explosions проходят через один impact contract; это подтверждено автоматическими тестами и instrumentation.
4. Каждая цель имеет независимый runtime mesh; source/shared mesh hashes до и после Play Mode одинаковы.
5. Vertex displacement визуально и тестами подтверждён; runtime topology cutting/fracture отсутствует.
6. Instant и smooth restore возвращают геометрию с указанной точностью.
7. Projectile/geometry replay работает вперёд и назад в пределах bounded buffer и не вызывает необратимого изменения source assets.
8. EditMode и PlayMode test suites содержат содержательные тесты и завершаются без failed/ignored-by-default критических тестов.
9. Reference scenario измерен по `PERFORMANCE_BUDGET.md`; приложены raw results, build configuration и hardware. Никакие цифры не подставлены оценочно.
10. После прогрева подтверждены `0 B/frame` GC в целевых hot paths, максимум один mesh upload/object/frame и отсутствие per-pellet `MeshCollider` recook.
11. Все сторонние assets имеют source URL, author, license, license URL, acquisition date, archive SHA-256, imported-file list и локальный notice/license.
12. Документы состояния, решений, рисков и известных ограничений синхронизированы с фактической реализацией; ручная визуальная проверка пройдена.

## 7. Критерий этапа 1

Этап 1 считается завершённым, когда подтверждены файлы версии/pipeline, описаны однозначные границы и DoD, зафиксированы архитектура/риски/budgets, проект после документации снова импортирован и следующий этап не требует придумывать базовые контракты. Реализация требований FR-01…FR-11 не является частью этапа 1.
