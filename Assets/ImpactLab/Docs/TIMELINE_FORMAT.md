# IMPACT LAB // POLYGON 17 — Timeline Format

## Статус и назначение

Этот документ фиксирует backend-контракт этапа 25 для `ReplaySession`,
`TimelineRecorder`, `ReplayEventStore`, `RuntimeIdRegistry`,
`ProjectileTrack` и `DeformationTrack`.

- Идентификатор диагностического JSON: `impact-lab-timeline-1`.
- Реализация записывает projectiles, weapon events, фактически применённые
  deformation patches, explosions и restoration.
- Этап 25 не содержит slider UI и не является готовым playback/apply слоем.
- Полный `Mesh` на каждом кадре или fixed tick не сохраняется.

Числовые значения `ReplayEventKind` являются частью формата. Новые типы
добавляются с новыми значениями; переиспользовать существующее значение с другой
семантикой запрещено.

## Время, sequence и общий порядок

Каждая запись содержит:

1. `SimulationTimestamp` с `TimeSeconds`, `TickIndex`, source
   `SequenceId` и source `DeterministicSeed`;
2. назначенный хранилищем session-local `ReplayEventRecord.SequenceId`;
3. копию producer sequence в `ReplayEventRecord.SourceSequenceId`;
4. явный non-zero `DeterministicSeed`;
5. относящиеся к виду события stable target/projectile/source IDs.

Два sequence имеют разное назначение:

| Поле | Владелец | Семантика |
|---|---|---|
| `SourceSequenceId` | producer / `SimulationTimestamp` | Порядок авторитетных producer events. Для наблюдаемых recorder-событий используется отдельный synthetic domain. |
| `SequenceId` | `ReplayEventStore` | Строго возрастающий порядок захвата внутри текущей `ReplaySession`. Назначается только при успешной записи. |

`ReplayEventStore` сортирует записи по
`(Timestamp.TimeSeconds, SequenceId)`. `TickIndex` и
`SourceSequenceId` сохраняются как данные, но не заменяют этот ключ сортировки.
Поэтому события с одинаковым временем остаются в фактическом recorder capture
order.

Авторитетные weapon/impact/deformation/explosion/restore producers передают свои
clock-issued timestamps. Наблюдаемые `ProjectileSpawn`, fixed-tick
`ProjectileSample`, `ProjectileDespawn` и session lifecycle records получают
synthetic timestamp через `ReplaySession.CreateObservedTimestamp`:

- synthetic source sequence является session-local;
- используется зарезервированный high-bit domain
  `0x8000000000000000...`;
- `SimulationClock.CreateEventTimestamp()` не вызывается, поэтому recorder не
  расходует global clock sequence или clock seed stream;
- seed вычисляется целочисленно из session seed, stable ID, tick и event kind;
- `UnityEngine.Random.state` не участвует.

При одном и том же initial seed, порядке входов и числовом payload
`CalculateEventHash()` даёт одинаковый FNV-1a hash. Hash считается по всем
числовым полям records, а не по JSON-тексту, culture-dependent строкам или
`GetHashCode()`.

## Canonical recorder order

`TimelineRecorder` работает в `SimulationTickPhase.Recorder = 400`, после
projectile simulation, impact batching и logical mesh commit. На каждой live
границе pending данные записываются в следующем порядке:

1. все pending `WeaponFired`;
2. snapshot projectile pool в стабильном порядке slots: для новой activation
   `ProjectileSpawn` непосредственно предшествует её первому
   `ProjectileSample`, для уже известной activation пишется только новый fixed
   sample;
3. все pending `ProjectileImpact`;
4. все pending `DeformationPatch`;
5. все pending `Explosion`;
6. все pending `Restore`;
7. все обнаруженные `ProjectileDespawn`.

`SessionStarted`, `SessionCleared` и `SessionChanged` создаются lifecycle
операциями и не являются дополнительными fixed-tick phases.

Для projectile с валидным `ProjectileReplayIdentity` recorder сопоставляет spawn
с принятым на этой boundary `FireRequest` по `(WeaponId, ShotSequence)` и
дословно переиспользует его `TimeSeconds`/`TickIndex`; seed spawn выводится из
`PelletSeed`. Поэтому `WeaponFired` и `ProjectileSpawn` имеют одну точную
simulation boundary, а assigned replay sequence гарантирует порядок fire раньше
spawn даже в IEEE-754 cancellation case. Fallback для наблюдаемого projectile без
такого fire transaction использует закэшированную точную предыдущую recorder
boundary, а не вычисляет её как `currentTime - fixedDelta`.

## Session metadata

Активная `ReplaySession` хранит:

| Поле | Тип | Правило |
|---|---|---|
| `SessionId` | `uint` | Non-zero, увеличивается при явном начале новой session. |
| `SessionSeed` | `uint` | Non-zero deterministic root текущей session. |
| `Label` | `string` | Диагностическая подпись session. |
| `IsActive` | `bool` | Разрешает session-level append; режим дополнительно проверяется store. |
| `FixedTickSeconds` | `double` | Шаг clock, использованный для sample limits и synthetic sample time. |
| `HistorySeconds` | `double` | Retention window; production default `20 s`, maximum `30 s`. |
| `LastCompletedSummary` | value | ID, event/track counts, event hash и причина закрытия предыдущей session. |

Stable IDs являются session-local. Полная ссылка на runtime projectile должна
рассматриваться как `(SessionId, StableProjectileId)`, а не как один `uint`.

## `ReplayEventRecord`

`ReplayEventRecord` — компактный union. Неиспользуемые конкретным event kind
поля остаются значениями по умолчанию.

| Поле | Тип | Значение |
|---|---|---|
| `Kind` | `ReplayEventKind` | Вид события. |
| `Origin` | `ReplayEventOrigin` | `LiveSimulation` или `ReplayGenerated`. Последний запрещён для записи в live store. |
| `Timestamp` | `SimulationTimestamp` | Simulation time, tick, producer/synthetic source sequence и source seed. |
| `SequenceId` | `ulong` | Session-local replay capture sequence. |
| `SourceSequenceId` | `ulong` | Копия `Timestamp.SequenceId`. |
| `StableTargetId` | `uint` | Authored stable target ID, если применимо. |
| `StableProjectileId` | `uint` | Session-local runtime projectile ID, если применимо. |
| `StableSourceId` | `uint` | Stable producer/source route, если применимо. |
| `DeterministicSeed` | `uint` | Non-zero seed записи. |
| `WeaponId` | `uint` | Authored weapon identity. |
| `ShotSequence` | `ulong` | Weapon-local shot transaction sequence. |
| `PelletIndex` | `int` | Pellet index либо default sentinel. |
| `ProjectileArchetype` | enum | Projectile family. |
| `PositionMeters` | `Vector3` | Position, impact point, explosion origin или restore bounds center. |
| `Rotation` | `Quaternion` | Projectile orientation. |
| `VelocityMetersPerSecond` | `Vector3` | Projectile/sample/impact velocity. |
| `Active` | `bool` | Projectile active flag. |
| `DespawnReason` | enum | Terminal projectile reason. |
| `ImpactKind` | enum | Bullet/pellet/explosion/collision kind. |
| `SurfaceNormalOrDirection` | `Vector3` | Surface normal, deformation direction либо restore bounds extents. |
| `RadiusMeters` | `float` | Requested/response/explosion radius. |
| `Magnitude` | `float` | Event-specific mass, energy, depth или restore duration. |
| `Count` | `int` | Event-specific primary count. |
| `SecondaryCount` | `int` | Event-specific secondary count. |
| `GeometryGeneration` | `long` | Target geometry generation after recorded operation. |
| `StateHashBefore` | `ulong` | Restore pre-state position hash. |
| `StateHashAfter` | `ulong` | Restore post-state position hash. |
| `ExplosionReason` | enum | Grenade detonation reason. |
| `RestoreScope` | enum | Restore command scope. |
| `RestoreMode` | enum | `Immediate` или `Smooth`. |
| `RestoreOutcome` | enum | Factual restore outcome. |
| `SessionReason` | enum | Причина lifecycle transition. |
| `RelatedSessionId` | `uint` | Предыдущая связанная session, если применимо. |

Record считается допустимым только для известного kind, известного origin,
clock-shaped timestamp, non-zero seed, конечных float/vector/quaternion значений
и обязательных для данного kind stable IDs:

- `WeaponFired` — weapon и source;
- spawn/sample/impact/explosion/despawn — projectile и source;
- `DeformationPatch` — target и source;
- `Restore` — target;
- lifecycle records не имеют object identity, а `SessionChanged` требует
  non-zero `RelatedSessionId`.

## Event kinds и payload

| Число | Kind | Значимые поля текущей реализации |
|---:|---|---|
| `0` | `SessionStarted` | timestamp, sequence, seed, `SessionReason=InitialStart` |
| `100` | `WeaponFired` | source/weapon ID, shot sequence, archetype, muzzle position, launch velocity/direction, requested radius, projectile mass, pellet count, weapon slot |
| `200` | `ProjectileSpawn` | projectile/source ID, weapon/shot/pellet identity, archetype, spawn state, `Active=true` |
| `300` | `ProjectileSample` | projectile/source ID, weapon/shot/pellet identity, position, rotation, velocity, active/despawn state |
| `400` | `ProjectileImpact` | target/projectile/source ID, weapon/shot/pellet identity, impact point/velocity/kind/normal, requested radius, effective energy |
| `500` | `DeformationPatch` | target/source ID и optional projectile ID для projectile-origin patch, impact kind, point, displacement direction, response radius/depth, affected vertex count, contributing impact count, geometry generation |
| `600` | `Explosion` | projectile/source ID, weapon/shot/pellet identity, origin, normal hint, radius, peak energy, receiver/rigidbody counts, detonation reason |
| `700` | `Restore` | target ID, render bounds center/extents, effective duration, vertex/pending-request counts, geometry generation, before/after position hashes, scope/mode/outcome |
| `800` | `ProjectileDespawn` | projectile/source ID, weapon/shot/pellet identity, terminal transform/velocity, `Active=false`, despawn reason |
| `900` | `SessionCleared` | timestamp, sequence, seed, session reason |
| `1000` | `SessionChanged` | timestamp, sequence, new session seed, reason, previous `RelatedSessionId` |

`StableEffectId` не является полем общего `ReplayEventRecord` версии 1.
Он сохраняется в `DeformationPatchRecord` внутри `DeformationTrack` вместе с
material/impact route metadata. Это различие нужно учитывать будущему playback
adapter.

## `RuntimeIdRegistry`

`RuntimeIdRegistry` не сериализует `UnityEngine.Object.GetInstanceID()` и не
использует collider instance ID как replay identity.

Projectile registry:

- назначает non-zero `uint` IDs монотонно в детерминированном порядке первой
  регистрации;
- ключом регистрации служит полный `ProjectileHandle` вместе с
  `ProjectileReplayIdentity = (WeaponId, ShotSequence, PelletIndex, PelletSeed)`;
- позволяет default replay identity только для диагностических projectiles,
  сохраняя полный handle;
- отдельно разрешает lookup по activation ID, который live impact pipeline
  использует как source ID;
- повторная регистрация того же composite key идемпотентна;
- конфликт одного activation ID с другим composite key отклоняется.

Authored IDs для targets, weapons и generic sources хранятся в трёх отдельных
domains. Projectile source не занимает authored-source domain: он использует
собственный session-local `StableProjectileId`, который одновременно сохраняется
как source route. Поэтому одинаковое числовое значение authored source и
projectile различается по заполненному `StableProjectileId`.

Provenance deformation определяется не одним числом `SourceId`, а закрытым
контрактом `ImpactKind`:

- `Bullet`, `Pellet`, `Explosion` обязаны разрешиться через projectile registry;
  неизвестный activation/source отклоняется и не падает обратно в authored domain;
- `Collision`, `Debug` всегда регистрируются в authored Source domain и получают
  `StableProjectileId = 0`, даже если такое же число занято projectile;
- неизвестное значение enum отклоняется fail-closed.

При новой session registry очищает logical entries, возвращает
`StableProjectileId` allocator к `1`, увеличивает `SessionGeneration` и сохраняет
уже выделенные arrays. Поэтому ID никогда нельзя интерпретировать без session
контекста.

Production-границы registry внутри `ReplaySession`:

- `4096` projectiles на session;
- `1024` authored IDs в каждом из target/weapon/source domains.

Standalone `RuntimeIdRegistry` принимает явные maximum capacities до общего
class guard `1048576`; это не меняет более узкие production limits session.

## `ProjectileTrack`

Каждый track связан с одним session-local projectile ID и source ID.

### Storage

- Samples находятся в reusable ring buffer.
- Начальная capacity задаётся session и растёт геометрически только до
  рассчитанного maximum.
- Production session задаёт maximum samples как
  `ceil(HistorySeconds / FixedTickSeconds) + 2`.
- При `20 s` и `60 Hz` это `1202` sample slots на track.
- Standalone default `ProjectileTrack` равен `25 s`; `ReplaySession` явно
  переопределяет его production default на `20 s`.
- Допустимое верхнее окно — `30 s`; абсолютный class-level maximum —
  `65536` samples.
- Новые samples вытесняют старейшие по history window и затем по capacity.
- `Clear()` очищает logical state, но сохраняет backing array для повторного
  использования pooled track.

### Spawn/despawn и visibility

Track имеет явные spawn time/tick и optional despawn time/tick. Видимость
определяется полуинтервалом:

```text
[spawnTime, despawnTime)
```

Spawn включён, despawn исключён. Terminal inactive sample может оставаться в
buffer для диагностики, но projectile уже не видим в точке despawn.

Track не экстраполирует состояние вне retained sample range. Если старые samples
вытеснены, историческая spawn metadata может оставаться известной, но оценить
transform раньше первого retained sample нельзя.

### Interpolation

Для точного sample time возвращается сохранённое состояние. Между соседними
fixed samples используются:

- `Vector3.Lerp` для position;
- `Quaternion.Slerp` для rotation;
- `Vector3.Lerp` для velocity;
- active flag нижнего sample.

Оценка невозможна до spawn, на/после despawn и вне диапазона retained samples.

### Reuse

`ReplaySession` заранее создаёт track objects. `TimelineRecorder` прогревает
количество projectile tracks по prewarmed projectile pool, но не выше session
limit `256`. При исчерпании object limit переиспользуется только глобально самый
старый completed track, у которого
`despawnTime < newestSpawnTime - HistorySeconds`. Active и ещё retained completed
tracks не вытесняются: acquire fail-closed возвращает `false`, увеличивает
`RejectedProjectileTrackAcquireCount`, а recorder учитывает отказ в diagnostics.

## `DeformationTrack`

`DeformationTrack` записывает только metadata фактически применённого patch:

- source timestamp и replay sequence;
- stable target/source IDs и optional stable projectile ID для projectile route;
- deterministic seed;
- `ImpactKind` и `StableEffectId`;
- world point и displacement direction;
- response radius/depth;
- affected vertex count и contributing impact count;
- geometry generation.

`DeformableMesh` может coalesce-ить несколько contributors одного
`(ImpactKind, StableEffectId)` в aggregate patch. При
`ContributingImpactCount > 1` source/projectile identity является canonical
представителем первого contributor в stable encounter order, а point/direction,
radius/depth и counts описывают весь фактически применённый aggregate. Добавление
`SourceId` в effect-coalesce signature намеренно не выполняется: это изменило бы
проверенный presentation batching этапов 20/24.

Он не содержит `Mesh`, full vertex snapshot или массив изменённых vertices.
`RestoreEvent` также хранит только factual metadata и before/after state hashes.
Хэши позволяют проверять transition, но не содержат данных, достаточных для
восстановления произвольного vertex buffer.

Следствие: Stage 25 не обещает exact reverse geometry playback. Для такого
playback позже потребуется отдельный bounded geometry state слой с измеренными
keyframes/deltas или compact changed ranges. Повторное применение impacts в
обратном порядке не является корректной заменой из-за clamp, overlap,
triangle-safety и недетерминированности physics.

Track использует controlled-growing reusable ring:

- standalone default history `25 s`, production session history `20 s`,
  maximum `30 s`;
- initial production capacity `8`;
- maximum `256` patches на target track в `ReplaySession`;
- maximum `128` deformation target tracks;
- stable sorted insertion использует
  `(Timestamp.TimeSeconds, ReplaySequenceId)`, поэтому допустимы late arrivals и
  несколько событий одного времени;
- duplicate key и запись старше retained window отклоняются и считаются;
- при capacity сохраняются newest retained records: старейший вытесняется, а
  incoming record старше уже retained oldest отклоняется;
- diagnostics отдельно считают append, history/capacity eviction,
  duplicate/outside-window/capacity rejection и retained allocation.

## Event store retention

`ReplayEventStore` использует controlled-growing ring buffer:

- initial session capacity — `1024` records;
- configured session maximum — до `90000` records;
- `131072` — общий default ceiling, которым `ReplaySession` ограничивает
  запрошенный session maximum; standalone `ReplayEventStore` принимает свой явный
  maximum в конструкторе;
- retention default — `20 s`, maximum — `30 s`;
- сначала удаляются records старше
  `latestAcceptedTime - HistorySeconds`;
- на maximum capacity вытесняется старейший retained record;
- incoming record старше уже вытесненной границы отклоняется как
  `OutsideRetainedHistory` или `CapacityRejected`;
- `Clear()` сбрасывает count, replay sequence и dropped counter, но сохраняет
  выделенный array.

Event store, projectile tracks и deformation tracks имеют самостоятельные
retention buffers. Debug event history поэтому не следует считать lossless
архивом, когда окно уже вытеснило ранние records.

## Memory limits и counters

Production defaults `ReplaySession`:

| Параметр | Default / limit |
|---|---:|
| History | `20 s` default, `30 s` maximum |
| Replay memory budget | `64 MiB` default и maximum; `8 MiB` minimum |
| Event records | `90000` requested maximum, дополнительно ограничивается budget |
| Projectile tracks | `256` maximum |
| Deformation tracks | `128` maximum |
| Patches per deformation track | `256` maximum |
| Runtime projectile IDs | `4096` maximum |

До создания buffers session консервативно резервирует budget для maximum track
payload и overhead, затем уменьшает effective event maximum. Если minimum event
capacity `1024` не помещается, конфигурация отклоняется.

Публикуются:

- event count/capacity/maximum/dropped/estimated allocated bytes;
- registry counts/capacities/estimated used и capacity payload;
- projectile track/sample counts и conservative allocated bytes;
- `RejectedProjectileTrackAcquireCount` для отказов, сохраняющих retained window;
- deformation track/patch counts и estimated allocated payload;
- aggregate estimated replay bytes и configured budget.

Это консервативные capacity-based оценки managed payload, а не точный снимок
Unity/Mono/IL2CPP allocator headers. Очистка session уменьшает logical counts,
но намеренно не освобождает прогретые arrays; повторный workload в уже достигнутых
capacity bounds не должен увеличивать retained replay capacity.

## Lifecycle

### Initial start

`BeginInitial` принимает non-zero session ID/seed, включает store в
`LiveRecording` и добавляет `SessionStarted`. Один объект `ReplaySession`
поддерживает только один initial start: после `End` повторный `BeginInitial`
fail-closed возвращает `false` без изменения metadata/store. Для новой initial
ветки создаётся новый объект; внутри активного lifecycle используется
`ClearAndBeginNew`.

### Live recording

Recorder подписывается на projectile impact, explosion, applied deformation,
restore и зарегистрированные weapon sources один раз. Повторная регистрация той
же `WeaponController` reference идемпотентна. `Dispose()` снимает subscriptions
и clock registration.

Callback queues имеют фиксированные capacities:

- weapon fires: `128`;
- impacts: `512`;
- deformation events: `512`;
- explosions: `64`;
- restores: `256`.

Переполнение наблюдаемо увеличивает dropped counter и не расширяет hot-path
collections.

### Paused

Fixed simulation/projectile sampling не продвигается. Terminal restore callback
может быть записан немедленно, чтобы выполненная в pause команда не потерялась.
Явное начало новой session также разрешено из `Paused`, но только когда ни у
одной зарегистрированной цели нет active Smooth Restore.

### Playback и Scrubbing

При уходе из `LiveRecording` recorder сначала коммитит текущую live boundary.
Затем:

- `TimelineRecorder` перестаёт принимать live callbacks и fixed samples;
- pending queues очищаются при входе в `Playback`/`Scrubbing`;
- `ReplaySession` отклоняет event/session boundaries, runtime-ID registrations,
  projectile/deformation mutations и observed timestamp issuance;
- `ReplayEventStore` дополнительно отклоняет writes, clear и manual prune;
- record с `Origin=ReplayGenerated` отклоняется независимо от режима;
- scrubbing не создаёт новую ветку live history.

Read-only lookup, interpolation, counters, hash и debug JSON остаются доступны.
Это не позволяет replay-generated events повторно записаться и размножиться при
playback или частых cursor callbacks.

### RestoreAll и новая session

`RestoreAllTargets` — logical restore текущей session. Он создаёт factual
`Restore` records и не очищает timeline, не сбрасывает IDs и не начинает новую
session.

Только явный timeline clear/global reset/replacement через
`TimelineRecorder.ClearAndBeginNewSession` вызывает `ClearAndBeginNew`. Перед
любой мутацией recorder проверяет `TargetService.HasActiveRestore`: пока Smooth
Restore активен, команда fail-closed отклоняется, увеличивает
`RejectedSessionClearCount`, а session ID/events/sequence остаются прежними.
Terminal `RestoreEvent` сохраняет timestamp исходной команды и сначала должен
быть записан в прежнюю session. После этого clear выполняет:

1. в outgoing store добавляется `SessionCleared`;
2. фиксируется `LastCompletedSummary` с event hash и counts;
3. reusable stores/tracks/registry логически очищаются без освобождения arrays;
4. `SessionId` увеличивается, новый seed детерминированно выводится из старого;
5. новая store history начинается с `SessionChanged`, содержащего previous
   `RelatedSessionId`.

Сразу после clear recorder перечитывает prewarmed projectile slots. Сохранённые в
pool inactive terminal samples помечаются как уже наблюдавшийся baseline и не
создают ghost spawn/sample/despawn в новой session. Активная на boundary
activation, наоборот, остаётся ненаблюдавшейся и открывает новый track на
session boundary; следующая новая activation того же pooled slot записывается
обычно.

После очистки детальные outgoing records больше не находятся в активном store;
сохраняется только `LastCompletedSummary`, если JSON не был экспортирован заранее.

Lifecycle mutation имеет один внешний owner: application code вызывает публичный
`TimelineRecorder.ClearAndBeginNewSession`. `ReplaySession.BeginInitial`,
`ClearAndBeginNew`, `End`, mutators store/registry и append/clear mutators tracks
являются assembly-internal, поэтому внешний UI/playback presenter не может обойти
recorder gate и напрямую переписать session state.

### Shutdown

В `LiveRecording`/`Paused` штатный `End` добавляет `SessionCleared` с причиной
shutdown и сохраняет summary. Shutdown из `Playback`/`Scrubbing` не синтезирует
новое live event.

## Debug JSON

`ReplaySession.ExportDebugJson()` создаёт диагностический JSON только по явному
вызову; это не hot path и вызов выделяет строку.

Root metadata. Ниже приведён структурный excerpt, а не буквальный результат
`BeginInitial`: активная initial session всегда уже содержит минимум один
`SessionStarted`, поэтому её фактические `eventCount`, `eventHash` и `events`
будут непустыми.

```json
{
  "format": "impact-lab-timeline-1",
  "sessionId": 1,
  "sessionSeed": 170017,
  "label": "Live recording",
  "historySeconds": 20,
  "eventCount": 0,
  "eventHash": "CBF29CE484222325",
  "containsVertexSnapshots": false,
  "events": []
}
```

Каждый JSON event содержит диагностический subset:
`type`, `time`, `tick`, `sequence`, `sourceSequence`, `sourceSeed`, `seed`,
target/projectile/source/weapon IDs, `shotSequence`, `active`, `position`,
`velocity`, `radius`, `magnitude`, `count`, `geometryGeneration`,
`stateHashBefore` и `stateHashAfter`.

`tick`, `sequence`, `sourceSequence`, `shotSequence`, `geometryGeneration` и
hashes записываются строками там, где это защищает точность больших integers.
Floats форматируются invariant round-trip. JSON не содержит vertex arrays и не
является lossless production save format для всех union fields; canonical event
hash считается по полному in-memory record.

## Replay apply и ограничения этапов 26–28

### Обратимый `DeformationPatch`

Каждый patch несёт stable target ID, `SimulationTimestamp` (time, tick и
sequence), собственный monotonic patch sequence, event group ID, kind,
уникальные строго возрастающие vertex indices, пары exact `before`/`after`
local positions и hashes состояния до/после. Capture превращает scratch-данные
deformer в owned bounded payload до следующего mutation; запись не ссылается
на mutable runtime vertex buffer.

`ApplyForward` записывает `after`, `ApplyBackward` — `before`, и оба пути
проверяют ожидаемый hash/target layout перед commit. Изменяется только
инстансный runtime mesh, никогда source `sharedMesh`. Partial normal closure,
bounds и collider-dirty state вычисляются тем же deformer; checkpoint и
возврат в исходное source state используют полный normal rebuild. Pellets с
одного tick образуют один physical batch patch; fan-out одного explosion event
нескольким targets делит один event group, но не сливает неродственные impacts.

### Seek, checkpoints и live end

Geometry timeline удерживает ограниченные per-target patch и checkpoint rings.
Небольшое расстояние от cursor проходится вперёд/назад patch-by-patch; большой
переход восстанавливает ближайший допустимый checkpoint и затем применяет
отсортированные deltas. Seek — транзакционный: при несовпадении hash или
отказе target частично применённые patches откатываются к seek start. Повторный
seek в одно время обязан дать одинаковый mesh hash.

Collider recook не является событием Slider: patches помечают dirty state, а
реальная работа coalesce до release/commit boundary. `Return to Live` не
создаёт branch и не симулирует прошлое: он reconstructs только сохранённый
последний live-end из bounded geometry tracks и recorded presentation state.

### Playback presentation

`ReplayController` различает LIVE, PAUSED, PLAYBACK и SCRUBBING. Slider и
transport UI используют unscaled time; world input, weapon fire и live
collisions выключены в scrub/playback. `ProjectileTrackPlayer` читает
наблюдённые samples, линейно интерполирует position/rotation/trail и держит
ghost невидимым до spawn и после despawn. Скорости transport: `0.25x`, `0.5x`,
`1x`, `2x`; physics timeline остаётся fixed-tick, а UI не зависит от
`Time.timeScale`.

- Нет полного или обратимого snapshot всей Unity Physics scene.
- Не записываются NPC, произвольные rigidbodies и свободное движение игрока.
- Camera track отсутствует; камера остаётся текущей.
- PhysX не запускается назад и не переигрывается как источник mesh truth.
- Event history ограничена временем, count и memory budget; это rolling replay
  window, а не бесконечный архив.
- Возврат из прошлого к `LiveRecording` не создаёт branching history.
