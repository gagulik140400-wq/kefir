# IMPACT LAB // POLYGON 17 — матрица целей

Статус: **поисковая и authoring-спецификация этапа 3**  
Дата: 2026-07-19  
Область: ровно пять static `MeshFilter + MeshRenderer` целей v1  

Все размеры, mesh density и vertex ranges — предлагаемые acceptance baselines в метрах и render vertices. Они не описывают ещё не выбранные модели. После лицензирования каждый кандидат получает фактический Unity import report; несовпадение с baseline означает адаптацию через разрешённый first-party derivative или отклонение, а не молчаливый scale/stretch.

Порядок bounds в документе: `X ширина/длина × Z глубина × Y высота`.

## 1. Общий технический контракт

- Корень цели: pivot на полу по центру, `+Y` вверх, локальный `+Z` обращён к firing line.
- Root, RigidVisual и deformable children имеют rotation `(0,0,0)`, scale `(1,1,1)`; negative/non-uniform scale запрещён.
- Размер и ориентация запекаются в first-party derivative, исходный third-party asset не изменяется.
- Deformable geometry использует только static `MeshFilter + MeshRenderer`; `SkinnedMeshRenderer` не допускается.
- Считаются фактические render vertices после UV seams, hard-edge splits и material borders.
- От ближайшей точки impact до nominal radius должно быть минимум 4, типично примерно 4–6 колец вершин (welded geometric sample bands). Дубли seam vertices логически объединяются и не увеличивают ring count.
- Для каждого допустимого профиля действует измеримый gate: максимальный шаг рабочей сетки `h_max ≤ R_work_min / 4`; предпочтительный authoring target — около `R_work / 5`. `R_work` — внешний радиус геометрического falloff, а не меньший core/decal radius.
- Два крайних edge rings у rigid boundary блокируются; следующие два могут использоваться для плавного weight transition.
- Предпочтителен один submesh на deformable child, hard maximum — два при доказанной material border.
- UV/submesh/index buffers не меняются runtime.
- Normals разделены только по реальным hard edges. Tangents finite, `w = ±1`; normal-mapped surface должна иметь принятую tangent-update policy.
- Collider — отдельный stable primitive/compound/low-poly proxy. Runtime deform mesh никогда не переназначается в `MeshCollider`; reference scenario требует 0 recooks после init.
- Vertex colors допускаются как first-party mask: `R = deformability`, `G = boundary blend`; `B/A` резервируются и документируются.
- Source/shared mesh immutable; каждый deformable instance владеет собственной runtime-копией.

## 2. Сводная матрица

| ID | Цель | Номинальные bounds | Nominal impact footprint | Deformable render vertices | Основная реакция | Debug |
|---|---|---:|---:|---:|---|---|
| T01 | Wooden Gate | `2.40 × 0.18 × 2.10 м` | эллипс `0.14 × 0.28 м` | `5k–8k` | вытянутая по волокну остаточная вмятина | orange `#E69F00` |
| T02 | Basalt Boulder | `1.45 × 1.20 × 1.15 м` | `0.16–0.22 м` | `5k–9k` | компактная жёсткая шумная воронка | violet `#7B61A8` |
| T03 | Corrugated Steel Door | `1.30 × 0.18 × 2.30 м` | `0.32–0.42 м` | `6k–11k` | широкая плавная plastic dent | cyan `#00A6D6` |
| T04 | Concrete Jersey Barrier | `3.05 × 0.61 × 0.81 м` | `0.22–0.30 м` | `8k–14k` | средняя granular/crushing dent | sand `#D9C27A` |
| T05 | Soft Target | polymer `1.20 × 0.45 × 0.75 м` или bags `1.50 × 0.55 × 0.90 м` | `0.25–0.40 м` | `6k–11k` | глубокое продавливание с частичным возвратом | magenta `#CC79A7` |

Верхние границы остаются ниже `20k` vertices на одну цель и `100k` суммарно из `PERFORMANCE_BUDGET.md`. Это только content gate; performance pass требует фактического standalone capture.

## 3. T01 — Wooden Gate

### Размер и силуэт

- Общие bounds: `2.40 × 0.18 × 2.10 м`.
- Рабочее полотно: приблизительно `1.82 × 0.06 × 1.70 м`.
- Семь самостоятельных вертикальных досок с настоящими промежутками.
- Читаются наружная рама, стойки, перекладины/раскос, петли и крепёж.
- Плоская цель с нарисованными досками не принимается.

### Deformable / RigidVisual

- Deformable: семь отдельных closed plank meshes; допустим один combined renderer с семью disconnected islands, только если runtime ownership/restore остаётся однозначным.
- RigidVisual: наружная рама, перекладины, раскос, петли, bolts и крепёж.
- Рамная geometry не должна попадать в deformable mask.

### Рабочая сетка

- Шаг поперёк волокна: `25–35 мм`.
- Шаг вдоль волокна: `45–60 мм`.
- Nominal elliptical radius: `0.14 м` поперёк и `0.28 м` вдоль.
- Не менее 4, типично примерно 4–6 колец вершин по короткой полуоси; вдоль волокна falloff вытягивается.
- Две locked perimeter rings на каждой доске.
- Суммарно `5k–8k` deformable render vertices; rigid geometry ориентировочно `1.5k–3k`.

### Pivot, UV, normals, tangents, submeshes, scale

- Root pivot: bottom-center gate footprint.
- Pivot доски: геометрический центр; local `+Y` — явная grain axis.
- UV0: grain строго вдоль local `+Y`; seam на тыльной грани или узком ребре.
- Лицевая поверхность — одна smoothing partition; front/side/back edges жёсткие.
- Tangents соответствуют grain-oriented UV и проверяются под вращающимся боковым светом.
- Один wood submesh на доску; frame/hardware — отдельные renderers.
- Scale всех узлов `(1,1,1)`.

### Collider proxy

- Отдельный thin `BoxCollider` на каждую доску и boxes на раму.
- Один общий leaf collider запрещён: он закроет реальные промежутки.
- Collider shape не обновляется при dent/replay.

### Материальная реакция

- Вытянутая вдоль волокна inward dent.
- Предлагаемая depth baseline: `0.025–0.045 м`.
- Deterministic grain breakup/noise: `5–12%` от глубины.
- Почти полностью остаточная форма; explicit instant/smooth restore возвращает исходный mesh.

### VFX / decal / sound / debug

- VFX: pooled splinter flecks и сухая древесная пыль, без настоящих topology fragments.
- Decal: продольная тёмная царапина или светлый скол, ориентированный по grain axis.
- Audio: короткий dry knock; при сильном impact добавляется layered crack.
- Debug: orange `#E69F00`.

### Fallback DeformableShell

Процедурно перестроить каждую доску как отдельный closed grid box, shrinkwrap/align к исходной silhouette. Original board surface не рендерится одновременно с shell. Рама остаётся исходным RigidVisual.

## 4. T02 — Basalt Boulder

### Размер и силуэт

- Bounds: `1.45 × 1.20 × 1.15 м`.
- Асимметричный силуэт со смещённой вершиной и 5–8 крупными planes/protrusions.
- Узнаваемая sphere/icosphere симметрия запрещена.
- Визуальный центр массы может не совпадать с pivot.

### Deformable / RigidVisual

- Deformable: одна замкнутая irregular outer shell.
- Rigid/locked: нижняя контактная область и два соседних rings; отдельный невидимый ground anchor допустим как infrastructure.

### Рабочая сетка

- Quasi-uniform triangles с edge spacing `30–40 мм`.
- Nominal radius `0.16–0.22 м`; типично примерно 4–6 колец вершин, минимум четыре welded adjacency bands даже на выпуклых рёбрах.
- `5k–9k` deformable render vertices.

### Pivot, UV, normals, tangents, submeshes, scale

- Pivot: center ground-contact footprint.
- UV0 seam снизу или в тыльной складке.
- Smooth areas сохраняются, крупные faceted breaks остаются раздельными smoothing partitions.
- Полное сглаживание rock silhouette после impact запрещено.
- Tangents обязательны только при tangent-space normal map; normal intensity остаётся умеренной.
- Один basalt submesh; scale `(1,1,1)`.

### Collider proxy

- Один immutable convex low-poly proxy приблизительно `80–160 triangles` либо измеренно близкий compound.
- Назначается один раз; runtime recook запрещён.

### Материальная реакция

- Маленькая жёсткая crater/depression.
- Core crater radius `0.10–0.14 м`; внешний геометрический `R_work = 0.16–0.22 м`, depth `0.015–0.040 м`.
- Deterministic high-frequency noise `20–35%` от depth.
- Почти нулевая пассивная упругость.

### VFX / decal / sound / debug

- VFX: тёмно-серые cosmetic chips и короткий плотный dust puff.
- Decal: светлая свежая порода в центре и короткий radial spall; cracks только визуальные.
- Audio: sharp stone chip поверх короткого низкого thud.
- Debug: slate violet `#7B61A8`.

### Fallback DeformableShell

Irregular isotropic remesh/shrinkwrap с locked underside, сохранёнными крупными planes и first-party UV. Допустимая silhouette error — ориентир `≤5–10 мм`.

## 5. T03 — Corrugated Steel Door

### Размер и силуэт

- Bounds с рамой: `1.30 × 0.18 × 2.30 м`.
- Рабочая панель: около `1.05 × 0.03 × 2.05 м`.
- Высокая thin door с реальной corrugation, тяжёлой рамой, петлями и ручкой.
- Corrugation pitch `80–120 мм`, amplitude `12–18 мм`.
- Плоский box с normal-map рифлением не выполняет silhouette/topology requirement.

### Deformable / RigidVisual

- Deformable: front corrugated sheet; границы скрыты рамой.
- RigidVisual: frame, rear support, hinges, handle и threshold.
- Rear surface обязана иметь достаточный clearance для максимальной dent.

### Рабочая сетка

- На волну 4–6 samples: `15–25 мм` поперёк рифления.
- Вдоль рифления `55–75 мм`.
- Nominal radius `0.32–0.42 м`; радиальный falloff содержит примерно 4–6 колец вершин, а поперёк геометрических волн samples может быть больше шести.
- `6k–11k` deformable render vertices.

### Pivot, UV, normals, tangents, submeshes, scale

- Root pivot: bottom-center frame.
- Optional `HingeAxis` — только authoring reference, не gameplay animation.
- UV0: planar alignment по панели, seam на задней/краевой полосе.
- Rounded ribs smooth; резкие creases и frame boundary — отдельные partitions.
- Tangents обязательны для brushed/painted normal mapping и валидируются после normal update.
- Один painted-steel submesh на panel; frame/hardware отдельны.
- Scale `(1,1,1)`.

### Collider proxy

- Thin panel box плюс четыре frame boxes.
- Swept projectile query обязателен из-за малой толщины.
- Collider не следует за широкой dent.

### Материальная реакция

- Широкая smooth plastic dent.
- Core dent radius `0.28–0.32 м`, внешний геометрический `R_work = 0.32–0.42 м`, depth `0.06–0.12 м`.
- Noise менее `5%`.
- Passive springback `5–20%`, затем остаточная форма; explicit restore возвращает 100%.

### VFX / decal / sound / debug

- VFX: короткие sparks только при достаточно энергичном impact и мелкие paint flakes.
- Decal: chipped paint с открытым холодным металлом; нарисованная сквозная дырка запрещена.
- Audio: bright clang с коротким resonant tail.
- Debug: cyan `#00A6D6`.

### Fallback DeformableShell

First-party procedural corrugated sheet строится внутри измеренного frame aperture. Original coincident panel отключается. Если backside виден, нужен согласованный paired-thickness derivative, а не растянутый closed box.

## 6. T04 — Concrete Jersey Barrier

### Размер и силуэт

- Bounds: `3.05 × 0.61 × 0.81 м`.
- Длинный massive wedge: широкое основание, наклонные боковины и узкая верхняя полка.
- Silhouette нельзя получать масштабированием обычного cube.

### Deformable / RigidVisual

- Deformable: одна concrete outer shell.
- Locked: bottom `0.08 м`, торцевые зоны около `0.15 м` и два переходных rings.
- RigidVisual: underside/ground interface, reflector/connector hardware.
- Collision proxy полностью rigid.

### Рабочая сетка

- Edge spacing `40–55 мм`.
- Nominal radius `0.22–0.30 м`.
- В типичном радиусе сохраняется примерно 4–6 колец вершин, включая переход sloped face → top ledge.
- Плотность сохраняется на переходе sloped face → top ledge.
- `8k–14k` deformable render vertices.

### Pivot, UV, normals, tangents, submeshes, scale

- Pivot: ground-center; длинная ось `+X`.
- UV0 seam снизу и на одном торце; обе наклонные стороны имеют сопоставимую texel density.
- Major planes стабильны; silhouette corners и торцы — отдельные smoothing partitions.
- Tangents finite; при слабой normal map допустим measured no-tangent-update profile.
- Один concrete submesh, hardware отдельно.
- Scale `(1,1,1)`.

### Collider proxy

- Один immutable convex Jersey proxy примерно `12–48 triangles`.
- Box stack допустим, если silhouette/shot acceptance лучше.
- Runtime recook запрещён.

### Материальная реакция

- Средняя крошащаяся dent без fracture.
- Core crushing radius `0.18–0.22 м`, внешний геометрический `R_work = 0.22–0.30 м`, depth `0.035–0.085 м`.
- Deterministic granular noise `10–20%`.
- Пассивного восстановления нет; explicit restore поддерживается.

### VFX / decal / sound / debug

- VFX: светло-серая пыль и небольшие cosmetic chips.
- Decal: светлый spall patch и короткие surface cracks; geometry остаётся целой.
- Audio: плотный concrete thud плюс короткий crumble layer.
- Debug: sand yellow `#D9C27A`.

### Fallback DeformableShell

Retopologized outer wedge shell с locked bottom/end zones, отдельными hard-edge partitions и first-party UV. Silhouette error — ориентир `≤5–10 мм`.

## 7. T05 — Soft Target

После лицензирования выбирается **ровно один** вариант. Оба одновременно не используются.

### Вариант A — Polymer Road Barrier

#### Размер и силуэт

- Bounds: `1.20 × 0.45 × 0.75 м`.
- Rounded hollow body, molded ribs, handle recess, wide feet и connector lugs.

#### Deformable / RigidVisual

- Deformable: центральная rounded polymer shell.
- RigidVisual: feet, lugs, fill cap и нижняя опорная полоса.

#### Mesh contract

- Grid `45–70 мм`, nominal `R_work = 0.28–0.40 м`, примерно 4–6 колец вершин.
- `6k–11k` render vertices.
- Root pivot ground-center; UV seam сзади/снизу; один polymer submesh.
- Smooth molded body, hard partitions только на реальных ribs/cutouts.
- Tangents валидны для polymer normal map; scale `(1,1,1)`.
- Collider: 3–6 boxes/capsules по body/feet.

#### Реакция и feedback

- Smooth depth `0.12–0.22 м`, noise менее `5%`.
- Passive recovery `60–85%` за `1.5–3.5 s`; explicit restore возвращает 100%.
- VFX: редкие polymer flecks/stress mist без твёрдых осколков.
- Decal: dark scuff и светлое stress-whitening.
- Audio: hollow plastic thump с коротким squeak/rattle.

#### Fallback

Rounded first-party shell со скрытой rear seam и locked lower band; original body surface отключается. Silhouette error — ориентир `≤5–10 мм`.

### Вариант B — Sandbag Wall

#### Размер и силуэт

- Bounds: `1.50 × 0.55 × 0.90 м`.
- 3–4 смещённых courses, 8–12 individual bags, scalloped forms и неровная верхняя линия.

#### Deformable / RigidVisual

- Deformable: 8–12 exposed bag meshes.
- RigidVisual: rear support и pallet/ground base.

#### Mesh contract

- Grid на bag `40–60 мм`, nominal `R_work = 0.25–0.35 м`, примерно 4–6 колец вершин на доступной рабочей поверхности.
- `6k–10k` render vertices суммарно, приблизительно `450–900` на bag.
- Pivot bag — его центр; root — ground-center.
- Один burlap submesh на bag, seam снизу/сзади; tangents follow weave UV.
- Collider: rounded box/capsule per bag либо проверенный compound по courses.
- Scale `(1,1,1)`.

#### Реакция и feedback

- Asymmetric depth `0.10–0.18 м`, granular noise `10–18%`.
- Passive recovery `20–45%` за `3–6 s`; explicit restore возвращает 100%.
- VFX: sand puff и короткие cosmetic fibers.
- Decal: тёмная abrasion/tear mark без runtime-разрыва.
- Audio: muffled fabric thump и короткий sand hiss.

#### Fallback

Отдельная shrinkwrapped/retopologized shell на каждый bag; нельзя накрыть всю стену одной резиновой плоскостью.

### Критерий выбора Soft Target

Решение принимается после сравнения:

1. явной совместимой лицензии и права на derivatives;
2. качества silhouette без texture-only деталей;
3. static topology и возможности выполнить `h_max ≤ R_work_min / 4` с примерно 4–6 welded bands;
4. стоимости first-party shell;
5. количества runtime mesh instances/replay tracks;
6. collider divergence при глубокой dent;
7. material readability рядом с Wood/Concrete.

Если оба кандидата не проходят, поиск остаётся `Blocked`; нельзя выбирать слабую модель ради заполнения пятого slot.

Debug обоих вариантов: reddish purple `#CC79A7`.

## 8. Почему это не один prefab

| Цель | Уникальная hierarchy | Уникальный collider | Уникальный deformation invariant |
|---|---|---|---|
| Wooden Gate | 7 board shells + rigid frame | boxes по доскам/раме | anisotropic grain axis |
| Basalt Boulder | 1 irregular closed shell | convex rock proxy | compact deterministic high-frequency noise |
| Steel Door | thin corrugated sheet + frame | thin panel + frame boxes | broad low-noise plastic dent |
| Concrete Jersey | massive wedge shell + hardware | convex Jersey proxy | locked base/end zones + granular dent |
| Soft Polymer/Sandbags | elastic body либо 8–12 bags | compound capsules/boxes | partial passive recovery |

Они различаются числом runtime mesh copies, boundary masks, collider topology, pivot rules, passive recovery, profile data и validation signature. Общими остаются только `ImpactData`, `IImpactReceiver`, restore/replay contracts и instrumentation.

Предлагаемые независимые profile assets:

- `DP_Wood_Anisotropic`
- `DP_Basalt_RigidNoisy`
- `DP_Steel_WidePlastic`
- `DP_Concrete_Granular`
- `DP_Soft_Polymer` либо `DP_Soft_Sandbag`

## 9. Общий DeformableShell fallback

Fallback создаётся как first-party derived Mesh и использует тот же `DeformableMesh` runtime path.

Shell обязателен или кандидат отклоняется, если source:

- имеет менее четырёх sample bands более чем на 5% разрешённой hit zone;
- объединяет rigid frame и deformable face в непригодную topology;
- содержит non-manifold/degenerate или очень длинные thin triangles;
- имеет разрушающие seams/hard-edge splits;
- превышает `20k` render vertices после санитарной обработки;
- является skinned mesh;
- требует non-uniform/negative runtime scale.

Правила:

1. Source asset остаётся неизменным.
2. Лицензия разрешает derivative work.
3. Shell сохраняется отдельно в `Art/FirstParty` с provenance исходника.
4. Retopology/shrinkwrap получает примерно 4–6 колец вершин (welded bands), fixed submeshes/UV и нужные smoothing partitions.
5. Boundary закрывается sidewall/back cap или скрывается RigidVisual; два крайних rings фиксируются.
6. Coincident source surface не рендерится вместе с shell.
7. Collider остаётся отдельным proxy.
8. Если монолитный source нельзя корректно разделить, asset отклоняется или создаётся полная разрешённая derivative replacement.

## 10. Риски и validation

- Wood anisotropy использует явную board-local grain axis, не случайный tangent seam.
- Basalt/concrete noise deterministic от source signature + impact ID; runtime random нарушит replay.
- Steel не пересекает rear geometry на максимальной depth.
- Sandbags увеличивают число runtime meshes/replay tracks и требуют отдельного profiling.
- Deformable-shell overlay не должен создавать z-fighting.
- Tangents после normal update не остаются stale на normal-mapped material.
- Decals при restore/replay должны быть target-local, reprojectable или синхронно воспроизводиться/исчезать.
- LOD switching deformable meshes в v1 запрещён: разные vertex layouts несовместимы с replay.
- Collider/render divergence особенно проверяется на Steel и Soft.
- Density heatmap считает welded geometric bands, а не raw seam vertices.
- Фактические bounds, render vertex count, sample bands и collider counts записываются только после Unity import.
