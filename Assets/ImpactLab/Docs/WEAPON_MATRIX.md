# IMPACT LAB // POLYGON 17 — матрица оружия

Статус: **weapon authoring-спецификация + реализованное Stage 16 projectile visual supplement**  
Дата: 2026-07-24  
Область: четыре визуально и конструктивно разные модели оружия и четыре отдельных projectile visuals  

Все размеры, triangle/texture budgets и hierarchy ниже — предлагаемые acceptance targets. Это не измеренные свойства ещё не выбранных моделей и не gameplay balance: документ не задаёт damage, cadence, recoil, projectile speed или animation timing.

Модель тела игрока не нужна. Руки не обязательны; если они появятся позже, это отдельный rigged/licensed asset и отдельный этап.

## 1. Общий пространственный контракт

- 1 Unity unit = 1 метр.
- Weapon root: `+Y` вверх, `+Z` вдоль bore/shot direction, `+X` вправо.
- Root pivot — центр primary-hand grip на центральной плоскости оружия.
- `ViewModelRoot` совпадает с authored weapon space; rotation `(0,0,0)`, scale `(1,1,1)`.
- Никаких baked `100×` FBX scales, negative или non-uniform transforms.
- Все sockets используют локальный `+Z` как своё функциональное направление.
- Moving parts — отдельные meshes/transforms с физически понятными pivots.
- Projectile visual — отдельный prefab/asset, не child оружия и не collision truth.

## 2. Обязательная prefab hierarchy

```text
WPN_<Class>
  ViewModelRoot
    Visual
      SM_<Class>_Body
      <signature moving parts>
    Muzzle
    AimReference
    ShellEject
    GripPrimary
    GripSupport
    TriggerPivot
```

Обязательные transforms:

| Transform | Положение и ориентация |
|---|---|
| `ViewModelRoot` | Нулевая rotation, единичный scale; оружие смотрит вдоль `+Z`. |
| `Muzzle` | Центр канала ствола на muzzle face; `+Z` — направление projectile/VFX spawn. |
| `AimReference` | Rear sight или optic eye-box; `+Z` — sight line, `+Y` — вверх при нулевом cant. |
| `ShellEject` | Ejection port/breech; его локальный `+Z` намеренно указывает направление выброса. |
| `GripPrimary` | Центр основной руки, совместим с root pivot. |
| `GripSupport` | Опорная рука; обязателен как reference даже без hand model. |
| `TriggerPivot` | Физическая ось trigger. |

`ShellEject` обязателен у всех четырёх моделей. У grenade launcher он задаёт extraction/ejection у открытого breech, даже если будущая анимация будет ручной.

## 3. Сводная матрица

Порядок размеров: `Z длина × X ширина × Y высота`.

| Slot | Модель | Предлагаемые bounds | Signature silhouette | Signature moving part | LOD0 triangle target |
|---|---|---:|---|---|---:|
| 1 | Pistol | `0.18–0.23 × 0.030–0.045 × 0.12–0.16 м` | compact slide, angled grip, short dust cover | `Slide` | до `35k` |
| 2 | Pump Shotgun | `0.85–1.10 × 0.05–0.09 × 0.15–0.23 м` | long barrel, tube magazine, broad fore-end | `Pump` | до `45k` |
| 3 | Bolt-Action Sniper | `1.05–1.30 × 0.06–0.12 × 0.20–0.32 м` с optic | long thin barrel, optic, cheek riser, asymmetric bolt | `BoltRoot/BoltHandle` | до `60k` |
| 4 | Single-Shot Grenade Launcher | `0.65–0.90 × 0.07–0.13 × 0.18–0.30 м` | oversized bore, chunky receiver, break-action breech | `BreechHinge` | до `45k` |

Triangle targets включают fixed configuration без VFX. Фактический count измеряется после Unity import; превышение требует визуально и memory обоснованного решения.

## 4. Pistol

### Силуэт и пропорции

- Compact block slide, angled grip, короткий barrel/dust cover.
- Длина заметно меньше остальных трёх классов.
- Не копировать узнаваемый branded service pistol receiver, logo или serial.

### Required hierarchy

- `Slide` — отдельный mesh, pivot/ось перемещения вдоль `-Z/+Z`.
- `MagazineSocket` — внутри grip, `+Y` вверх.
- `GripPrimary`, `GripSupport`, `TriggerPivot`.
- `Muzzle`, `AimReference` на rear sight, `ShellEject` у ejection port.

### Materials и mesh

- 1–3 URP/Lit material slots; hard max 4.
- Различие slide/grip читается roughness и формой, не лишними submeshes.
- Hard edges на slide контролируемы; grip может иметь baked/normal detail.
- Один 2K texture set — исходный target; 4K требует отдельного обоснования.

### Projectile visual

- Отдельный `PV_Pistol`.
- Визуальный diameter `8–12 мм`, length `35–60 мм`, приблизительно `48–160 triangles`.
- Copper/amber core и короткий warm tracer для читаемости; exaggeration только visual.
- Root в center of mass, flight `+Z`, `TrailOrigin` сзади по `-Z`.
- Без Collider/`MeshCollider`; swept query остаётся simulation truth.

## 5. Pump Shotgun

### Силуэт и пропорции

- Long barrel, видимый under-barrel tube и широкое translating fore-end.
- Pump geometry должна быть достаточно крупной, чтобы читаться в first-person crop.
- Нельзя получить shotgun удлинением pistol или заменой ствола на общем receiver.

### Required hierarchy

- `Pump` — отдельный transform с travel axis вдоль `Z`.
- `PumpGrip` может совпадать с `GripSupport`.
- `LoadingPort`, `ChamberSocket`, `GripPrimary`, `TriggerPivot`.
- `Muzzle` в bore center; `AimReference` по bead/rib; `ShellEject` у receiver port.

### Materials и mesh

- Receiver/barrel и fore-end различаются материалом/roughness без excessive submeshes.
- Tube magazine и pump rails сохраняют silhouette в LOD1.
- Предлагаемый LOD0 cap `45k triangles`; moving part pivots одинаковы во всех LOD.

### Projectile visuals

- Отдельный pooled `PV_ShotgunPellet`, а не одна гигантская «пуля».
- Визуальный diameter pellet `10–18 мм`, `32–96 triangles`.
- Каждый pellet получает короткий warm streak; будущая bounded cloud presentation может группировать visuals, но не collision events.
- Root +Z flight; collider отсутствует.
- Количество pellets и spread — gameplay data будущего этапа, не часть model acceptance.

## 6. Bolt-Action Sniper

### Силуэт и пропорции

- Самый длинный и тонкий класс.
- Long barrel, fixed optic, cheek riser и асимметричный bolt handle.
- Scope не должен быть единственным отличием от shotgun; receiver mass distribution и stock silhouette различаются.

### Required hierarchy

- `BoltRoot` — pivot/axis вдоль bore.
- `BoltHandle` — отдельная деталь с физической осью поворота.
- `ScopeMount`, `MagazineSocket`, `GripPrimary`, `GripSupport`, `TriggerPivot`.
- `AimReference` в optic eye-box; `Muzzle` в bore; `ShellEject` у open action.

### Materials и mesh

- Optic lenses — отдельный ограниченный material; прозрачность используется только при доказанной необходимости.
- Scope mount и bolt сохраняют silhouette.
- Предлагаемый LOD0 cap `60k triangles`; это верхняя граница среди четырёх моделей.

### Projectile visual

- Отдельный `PV_Sniper`.
- Visual diameter `10–16 мм`, length `80–140 мм`, `64–200 triangles`.
- Long cool-white/cyan tracer approximately `0.25–0.45 м` визуальной длины; не влияет на collision radius.
- Root +Z; `TrailOrigin` rear, optional `ImpactOrigin` nose.
- Visual interpolation не заменяет swept hit detection.

## 7. Single-Shot Grenade Launcher

### Силуэт и пропорции

- Oversized bore, chunky breech/receiver и break-action barrel.
- Короче sniper/shotgun, но заметно массивнее pistol.
- Должен читаться как single-shot launcher без копирования узнаваемого branded receiver.

### Required hierarchy

- `BreechHinge` — физическая ось открытия.
- `BarrelAssembly` — child hinge.
- `ChamberSocket`, `GripPrimary`, `GripSupport`, `TriggerPivot`.
- `Muzzle` в центре крупного bore.
- `AimReference` на sight/ladder rail.
- `ShellEject` у открытого breech с local `+Z` по extraction direction.

### Materials и mesh

- Chunky receiver и barrel сохраняют hard-surface bevels.
- Не более 1–3 preferred, hard max 4 submeshes.
- Предлагаемый LOD0 cap `45k triangles`.

### Projectile visual

- Отдельный `PV_Grenade`.
- Diameter `35–50 мм`, length `0.10–0.18 м`, `300–1200 triangles`.
- Уникальная grooved/chunky body, читаемое вращение и короткий restrained smoke trail.
- Root — center of mass, forward `+Z`; `TrailOrigin` сзади.
- Projectile visual не содержит physics collider; explosion simulation живёт отдельно.

## 8. UV, normals, tangents и submeshes

Для всех моделей:

- outward winding, finite vertices, стабильная triangulation;
- нет holes, degenerate triangles, NaN/Infinity;
- custom split normals импортируются осознанно; hard edges соответствуют конструкции;
- tangents импортированы или MikkTSpace, без flipped normal-map seams;
- UV0 packed с padding; overlap допускается только как документированное intentional mirroring;
- uncontrolled overlap и UV вне допустимого диапазона запрещены;
- BaseColor — sRGB; normal maps помечены как normal; metallic/occlusion/smoothness — linear и packing документирован;
- preferred `1–3` material slots, hard max `4`;
- moving parts разделяются hierarchy, не лишними material slots;
- Read/Write выключен у weapon/projectile meshes, если последующий измеренный runtime requirement не требует другого.

Предлагаемый initial texture cap: один 2K set на weapon, до 512 для projectile. Это asset budget, не memory measurement.

## 9. LOD и collider policy

### View model

- Использует LOD0, чтобы near-camera geometry не переключалась.
- Не содержит gameplay collider.
- Near clipping и first-person crop проверяются отдельно.

### World representation

- Может использовать `LODGroup`.
- Начальные transition targets: около 20% / 8% / 2% relative screen height, затем обязательная visual QA.
- LOD1 ориентир ≤50% LOD0 triangles; LOD2 ≤20%.
- Sockets и pivots должны совпадать во всех LOD.

### Collider

- Только для optional world interaction: до 6, hard max 8 primitive/convex compound shapes.
- View model collider отключён/отсутствует.
- Concave `MeshCollider` запрещён.
- Projectile visuals collider не имеют.

## 10. Arms/body policy

- Player body model не требуется.
- Arms model не является условием принятия weapon asset.
- Weapon geometry не должна содержать слитые с оружием чужие руки.
- Если arms появятся, они импортируются отдельно с собственными author/license records, skeleton/animation validation и могут быть отключены без потери weapon model.

## 11. Проверка уникальности

Четыре side/three-quarter чёрных силуэта должны распознаваться:

- в квадрате 256 px;
- без цвета, материалов, VFX и текста;
- в типичном first-person crop;
- по overall length class, mass distribution и signature moving part.

Минимальные различия:

| Модель | Length class | Центр массы | Signature |
|---|---|---|---|
| Pistol | very short | grip/slide center | reciprocating slide |
| Shotgun | long | receiver + tube/front | broad pump |
| Sniper | longest/slender | receiver/optic, long barrel | bolt + optic |
| Launcher | medium/chunky | oversized breech | break-action barrel |

Color/material swap, same base mesh with rescaling или один modular receiver с четырьмя barrels не проходят acceptance.

## 12. Acceptance checklist

- [ ] Official source/license/provenance complete.
- [ ] Unity measured bounds попадают в диапазон либо deviation обоснован.
- [ ] Root/`ViewModelRoot` identity transforms; scale `(1,1,1)`.
- [ ] `+Z` bore direction проверен gizmo.
- [ ] `Muzzle`, `AimReference`, `ShellEject` присутствуют и ориентированы.
- [ ] Signature moving parts отделены и имеют физические pivots.
- [ ] Full travel не вызывает mesh intersections.
- [ ] Materials/submeshes/texture sizes в gate.
- [ ] Normals/tangents/seams чисты под вращающимся light.
- [ ] LOD silhouette и sockets стабильны.
- [ ] View model collider отсутствует; world collider primitive/compound.
- [x] Отдельный Stage 16 projectile visual имеет identity physical root, +Z visual и root `TrailRenderer`, чей head совпадает с physical position. Legacy rear `TrailOrigin` больше не является emitter contract.
- [ ] Four-way silhouette test пройден без цвета.
- [ ] Нет trademarks/logos/serials/узнаваемого branded copy.
- [ ] Нет встроенных player arms/body.
- [ ] URP показывает no pink/missing materials.
- [ ] Никакие gameplay values не зашиты в model prefab.

## 13. Причины отклонения

- Неясная или несовместимая лицензия.
- Ripped/editorial/NC/ND asset.
- Executable-only distribution.
- Невозможность получить метрический scale без destructive source edit.
- Оружие смотрит не по `+Z` и имеет baked non-identity hierarchy, которую нельзя безопасно исправить derivative prefab.
- Moving parts слиты без права/возможности derivative separation.
- Один и тот же base mesh предлагается для нескольких slots.
- Silhouette зависит только от color/optic/barrel swap.
- Sockets нельзя разместить физически корректно.
- Excessive submeshes/materials или broken normals/tangents.
- Projectile visual объединён с simulation collider.

## 14. Реализованное дополнение этапа 16

Созданы четыре first-party render-only prefab:

| Archetype | Prefab | Визуальный размер | Physical radius | Warm slots | Trail |
|---|---|---:|---:|---:|---|
| Pistol Bullet | `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_PistolBullet.prefab` | capsule около `10 × 52 mm` | `4.5 mm` | 32 | тёплый короткий |
| Sniper Bullet | `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab` | capsule около `12 × 110 mm` | `4 mm` | 16 | длинный cyan |
| Shotgun Pellet | `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab` | sphere около `15 mm` | `3 mm` | 64 | короткий amber |
| Grenade Shell | `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab` | capsule около `45 × 144 mm` | `20 mm` | 16 | короткий orange |

Visible scale намеренно может превышать physical swept sphere: быстрый реальный projectile иначе почти не читается. Prefab root не имеет Collider/Rigidbody и остаётся physical center. `TrailRenderer` расположен на root, `autodestruct=false`; pool очищает его на return и перед rent. Для всех четырёх meshes локальный forward `+Z`. Direct contact grenade shell на этом этапе создаёт `ImpactKind.Bullet`; отдельный explosion producer/falloff ещё не реализован.

Эти assets не задают конкретные muzzle speed, cadence, damage, spread или ammo. Такие значения принадлежат будущим weapon configurations; Stage 16 core принимает initial world position/velocity через `ProjectileSpawnRequest`.

## 15. Реализованное дополнение этапа 17

Созданы четыре first-party `WeaponDefinition` и подключены к существующим render-only slots player prefab:

| Slot / stable ID | Definition | Projectile family | Рабочая конфигурация этапа 17 |
|---|---|---|---|
| 1 / `1701` | `WD_Pistol` | Pistol Bullet | semi-auto, `300 RPM`, `12 + 72`, `340 m/s`, `0.008 kg`, 1 projectile |
| 2 / `1702` | `WD_Shotgun` | Shotgun Pellet | semi-auto, `75 RPM`, `6 + 36`, `370 m/s`, `0.0035 kg`, 10 pellets, `3.5°` half-angle |
| 3 / `1703` | `WD_SniperRifle` | Sniper Bullet | semi-auto, `45 RPM`, `5 + 25`, `850 m/s`, `0.0113 kg`, 1 projectile |
| 4 / `1704` | `WD_GrenadeLauncher` | Grenade Shell | semi-auto, `30 RPM`, `1 + 12`, `65 m/s`, `0.23 kg`, 1 projectile |

Значения являются валидированными стартовыми defaults, а не финальным балансом. Definition также хранит drag/gravity/lifetime/range, requested deformation radius/energy multipliers, reload/equip duration, deterministic spread policy, recoil/sway/aim FOV и optional VFX/audio references. Gameplay fields находятся вне model prefab.

`WeaponInventory` использует уже существующие `Muzzle` и `AimReference`; source candidate prefabs не изменены и по-прежнему не содержат runtime scripts, Animator или physics components. Procedural equip/reload/recoil/sway заменяет отсутствующие клипы без пустых Animator states. Все projectile рождаются в `Muzzle`, camera используется только для convergence aim; ближайшая стена перед стволом блокирует fire fail-closed.

Unity `Camera.Render` audit сохранён в `D:\Кеф\work\stage17\visual`: Pistol, Shotgun и Sniper читаются как отдельные floating viewmodels без pink materials. Grenade Launcher отрендерен корректно, но сохраняет известный rough tube/breech kitbash silhouette; это Stage 6/15 content limitation, а не повод менять лицензированный source prefab в системном этапе.
