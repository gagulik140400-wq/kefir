# IMPACT LAB // POLYGON 17 — математика runtime-деформации

Дата актуализации: 2026-07-23  
Область: этап 11 — spatial/topology caches, displacement seams, инкрементальные area-weighted normals и tangent policy.

## Системы координат и единицы

- Все геометрические кэши хранятся в локальных координатах деформируемого `MeshFilter`.
- Размеры, radius, depth и cumulative displacement выражаются в метрах; для деформируемого `Transform` обязателен ортонормальный world basis с единичным масштабом.
- World point переводится `worldToLocalMatrix.MultiplyPoint3x4`, направление — `MultiplyVector` с последующей безопасной нормализацией.
- `NaN`, `Infinity`, нулевой/отрицательный radius и невалидное направление отклоняются до изменения geometry state.

## Displacement groups и швы

`SeamDisplacementMap` копирует editor-baked CSR-представление:

- `vertexToGroup[v]`;
- `groupOffsets[g..g+1)`;
- плоский `groupVertices[]`.

Для группы `g` хранится одно абсолютное смещение `d_g`. Каждый её индекс получает

```text
p_current[v] = p_original[v] + d_g
```

Поэтому совпадающие вершины UV seam не расходятся геометрически. Индексы не свариваются: UV, tangents и authored hard edges остаются раздельными. Normal solver работает по индексам и не усредняет normals только из-за совпадения позиций.

## Uniform spatial hash

`MeshSpatialGrid` строится один раз по исходным центрам displacement groups. Для cell size `h` ключ равен

```text
cell(p) = (floor(p.x / h), floor(p.y / h), floor(p.z / h)).
```

Запрос перебирает только cells, пересекающие axis-aligned cube радиуса `R_search`, и пишет candidate group IDs в заранее выделенный массив. Точный анизотропный distance test выполняется затем по текущему representative vertex.

Индекс не перестраивается после каждой вмятины. Его полнота обеспечивается conservative margin. Пусть:

- `R` — impact radius;
- `Dmax` — жёсткий cap длины cumulative displacement;
- `Emax` — максимальное расстояние члена displacement group от её исходного центра.

Тогда

```text
|p_current - center_original| <= Dmax + Emax
R_search = R + Dmax + Emax.
```

Если текущий representative находится не дальше `R` от impact point, исходный центр обязательно попадёт в запрос `R_search`. При невалидном диапазоне или более `32768` cells используется считаемый full-scan fallback. Для meshes не более 24 groups разрешён отдельно считаемый linear fallback: на таком размере hash overhead может быть дороже измеряемого линейного прохода.

## Topology cache

`MeshTopologyCache` один раз объединяет triangle indices всех submeshes, не меняя сами submeshes. Он хранит:

- три vertex index для каждого triangle;
- CSR `vertex -> incident triangles`;
- исходный area-weighted face vector;
- исходную двойную площадь;
- исходную сумму face vectors у каждого vertex.

Для triangle `t=(a,b,c)`:

```text
f_t = (p_b - p_a) × (p_c - p_a)
|f_t| = 2 * area(t)
S_v = Σ f_t,  t incident to v
n_v = normalize(S_v).
```

Ненормализованный cross product даёт area weighting без отдельного умножения. Finite zero-area triangle хранит `f_t = (0,0,0)` и не создаёт `NaN`; он также пропускается в orientation/area backoff, потому что не имеет устойчивой исходной ориентации.

## Dirty normal solver

Mutable arrays принадлежат конкретному runtime mesh instance:

- текущий `f_t` для каждого triangle;
- текущий `S_v` для каждого vertex;
- stamp arrays и фиксированные buffers dirty vertices, dirty triangles и normal closure;
- buffers полного CPU reference solver.

После всех impacts одного simulation batch:

1. Фиксируются уникальные реально перемещённые vertex indices.
2. Через `vertex -> incident triangles` собираются уникальные dirty triangles.
3. Normal closure образуют все три индекса каждого dirty triangle.
4. Для каждого dirty triangle старый `f_old` вычитается из `S_a`, `S_b`, `S_c`.
5. По финальным positions вычисляется finite `f_new` и добавляется к тем же трём sums.
6. Нормализуются только vertices normal closure, но их `S_v` включает все incident faces, в том числе не dirty.

Удалённые normals остаются бит-в-бит прежними. Split indices на hard edge имеют разные incident-face sets и не сглаживаются. При нулевой или неfinite сумме используется нормализованная исходная normal; если и она невалидна, безопасный последний fallback — `Vector3.up`.

Если dirty-triangle coverage достигает настроенного порога (production default `60%`) или incremental sums становятся неfinite, face vectors и sums перестраиваются полностью. Даже в этом fallback в выходной normal buffer записывается только normal closure, чтобы не переписать удалённые authored normals. Каждый fallback считается.

## Reference comparison

Development toggle не вызывает `Mesh.RecalculateNormals` и не выполняет второй Mesh upload. В заранее выделенных CPU buffers заново суммируются все area-weighted face vectors, после чего reference сравнивается с incremental result только на normal closure.

Тестовые fixtures используют евклидову ошибку normal vector не более `2e-5` и отдельно требуют конечную длину `1 ± 1e-4` для невыражденной геометрии. Отдельное сравнение с Unity `RecalculateNormals` допустимо только в тесте на совместимой topology; production path остаётся собственным solver, чтобы контролировать dirty scope, seams и allocations.

## Mesh commit и порядок

Порядок одного logical update:

```text
impact requests
  -> displacement groups
  -> triangle safety/backoff
  -> dirty normal solve
  -> MeshUpdateBatcher
  -> SetVertices once + SetNormals once
  -> optional policy-controlled tangent rebuild
```

Несколько impacts одного tick дают один CPU normal solve и один planned geometry commit. Несколько simulation ticks до одного `LateUpdate` дополнительно coalesce в один реальный render-frame commit. `SetVertices` и `SetNormals` являются двумя необходимыми channel calls внутри одного project commit; второй positions commit для tangents запрещён.

## Tangent quality policy

Числовые значения enum являются serialized contract:

| Значение | Policy | Поведение |
|---:|---|---|
| `0` | `Off` | сохранять существующие tangents, rebuild не выполнять |
| `1` | `Debounced` | один full rebuild после настраиваемого числа тихих simulation ticks |
| `2` | `FullReference` | один измеряемый full rebuild внутри coalesced geometry commit |
| `3` | `OnImpactEnd` | rebuild только после явной границы окончания impact burst |

Unity не обновляет tangents при изменении normals. Поэтому разрешённый rebuild вызывает `RecalculateTangents` не чаще границы policy, а не на каждую дробину. Он имеет отдельные counter и timing.

## Allocation contract и диагностика

После инициализации query/solve используют только массивы, stamps и dictionary lookups по value-type key; LINQ и создаваемые на impact коллекции отсутствуют. Initialization allocations включают runtime mesh clone, topology/grid dictionaries и фиксированные work buffers.

Development diagnostics публикуют:

- candidates и visited cells последнего spatial query;
- linear/full spatial fallback counts;
- dirty moved vertices, dirty triangles и normal closure;
- normal full-fallback/reference counts и maximum reference error;
- positions, normals и tangent channel counters;
- `Stopwatch` ticks spatial query, normal solve/reference, Mesh commit и tangent rebuild.

EditMode zero-allocation fixture является scoped evidence только для прогретого project CPU hot path. Он не заменяет standalone Development Build capture и сам по себе не доказывает общий бюджет `0 B/frame`, 60 FPS или p95/p99.

## Reversible replay geometry (этапы 26–28)

Для patch с отсортированным множеством изменённых render vertices `I` состояние
локальных positions задаётся абсолютным присваиванием, а не повторным вычислением
impact-функции:

`P_forward[i] = P_after[i]`, `P_backward[i] = P_before[i]`, для каждого
`i ∈ I`.

Поэтому десять циклов forward/backward возвращают exact recorded before state:
ошибка не накапливается из-за повторного применения displacement. Перед каждым
направлением сверяется hash ожидаемого входного state; несоответствие
останавливает seek и запускает rollback уже применённых patches.

Для изменения множества вершин `V` dirty normal closure строится как
`T = { triangle | triangle содержит v, v ∈ V }`, затем нормали affected render
vertices собираются из adjacent triangle normals и нормализуются. Нулевой или
некорректный результат заменяется безопасной normal и проверяется на finite
компоненты. Checkpoint/full-source путь rebuilds все normals, тогда как
incremental patch сохраняет partial solver. Bounds — консервативная оболочка
текущих positions; collider получает лишь dirty generation до coalesced commit.

Этот contract воспроизводит recorded mesh state на данном runtime и не заявляет
cross-platform bit-exact PhysX: projectile impact/explosion остаются observed
timeline facts, а не повторно вычисленной физикой.
