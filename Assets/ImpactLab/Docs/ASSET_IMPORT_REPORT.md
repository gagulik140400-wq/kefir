# IMPACT LAB // POLYGON 17 — отчёт selective import, этап 6

Дата: **2026-07-20**  
Unity Editor: **6000.3.17f1 (cf0352b38e81)**  
Render pipeline: **URP 17.3.0**  
Статус: **Stage 6 complete; candidate assets only**

## 1. Область и источники истины

Импорт выполнен только для `19` Recommended ID, которые Stage 5 признал безопасными. Ничего дополнительно не скачивалось; `.unitypackage`, GLB importer, scripts, DLL и package dependency не добавлялись.

| Артефакт | SHA-256 |
|---|---|
| `work/vendor_staging/_reports/stage5_audit.json` | `f4623cac1e5ee3ea4981693ec1c18bb4349207bc6b5332bd24348681d576b1b8` |
| `work/stage6/tools/stage6_selective_import.json` | `240f8ef5d5f647957789887bfd4f6d2c2837885b3e7459fc799ae452b66d9d3d` |
| `work/stage6/reports/selective_import_report.json` | `d2988967f5e0d53514942fed88d5e72adea490389bbff3e16a4f6dcdc11c508c` |
| `work/stage6/reports/vendor_integrity_after_unity.json` | `5330e3312c0672ae69b82719e9418c9f02b7bcfab4832a702261156fec05126f` |
| `work/stage6/reports/candidate_validation.json` | `3c4933940a1b04460c72a3b8486d0d055cc54d1356dfd20b914f630994266c5e` |

## 2. Результат копирования

- Content: `87` файлов, лицензии/notices: `13`, всего `100` файлов / `112 079 854` bytes.
- Расширения content: `30 FBX`, `30 JPG`, `2 PNG`, `1 EXR`, `21 OGG`, `3 TTF`.
- Первый завершённый selective pass: `84 Copied`, `16 ReusedIdentical`. Эти `16` появились после остановившегося предварительного прохода; hash/size совпали, поэтому скрипт не перезаписывал их.
- После всех Unity reimport и построения candidates повторно пересчитаны hash и length: `100/100 Match`, mismatch `0`.
- Unity-generated `.meta` не являются vendor payload и не входят в эти `100` файлов.
- Единственный imported content-файл ≥ 10 MiB: `Quarry01/Source/HDRI/quarry_01_4k.exr`, `19 149 118` bytes.

Полный exact imported-file list находится в таблице `THIRD_PARTY_ASSETS.md`; brace-записи там определены как конечные списки, не glob.

## 3. Что намеренно исключено

- Остальные модели Toon Shooter Game Kit и Ultimate Gun Pack.
- Все невыбранные Factory/City models, GLB, OBJ, MTL, previews, samples, HTML overview и `.url`.
- ambientCG `.blend`, MaterialX, Godot/Tres, USD, NormalDX, Displacement и preview.
- Все невыбранные OGG, включая punch fallback.
- Google Fonts `METADATA.pb`; OFL notices сохранены отдельно.
- Vendor scripts, DLL, shaders, packages, executables, nested archives и symlinks: не импортировались и в одобренном subset отсутствуют.
- Никакая готовая карта не импортирована; Polygon 17 позже собирается из небольшого набора модулей.

## 4. Фактические importer settings

### FBX — все 30 файлов

- `globalScale = 1`, `useFileScale = true`, `useFileUnits = true`, `bakeAxisConversion = true`.
- Normals импортируются из source.
- Mikk tangents вычисляются для Poly Haven и Kenney meshes с UV. Для четырёх weapon FBX и `SackTrench.fbx`, у которых UV не подтверждены, tangents отключены.
- Финальный Unity inventory: `30` FBX / `42` Mesh; normals `42/42`, triangle-only submeshes `42/42`, UV0+tangents `37/42`. Ровно пять Mesh без UV0/tangents — `SackTrench` и четыре Quaternius weapon donors; это явная policy, не silent import failure.
- `Read/Write = false` у всех vendor FBX в финальном состоянии.
- Animation/rig, blend shapes, cameras, lights, constraints, visibility, secondary UV, generated LOD и generated collider отключены.
- Material import отключён; отсутствующие EXR dependencies Poly Haven не разрешаются автоматически.
- Mesh compression отключена, vertices/polygons не оптимизируются, чтобы импорт оставался предсказуемым.
- Ни один pack не получил автоматический `MeshCollider` или `LODGroup`.

Unity 6000.3 не предоставляет публичного `ModelImporter.importPhysicalCameras`; при `importCameras=false` камеры фактически не создаются. Остаточная YAML-строка importer не означает импорт Camera component.

### Textures — 33 файла

- BaseColor/diffuse и Kenney colormaps: `sRGB = true`.
- NormalGL: `TextureImporterType.NormalMap`, `sRGB = false`.
- ARM, Roughness и EXR: linear (`sRGB = false`).
- JPG/PNG: max `2048`, EXR: max `4096`; mipmaps включены, `CompressedHQ`, Read/Write выключен.
- Vendor ARM/Roughness bytes не перепаковывались. Корректный URP mask/smoothness derivative остаётся отдельной first-party задачей; Stage 6 materials не интерпретируют ARM как несовместимую карту.

### Audio — 21 OGG

- `CompressedInMemory`, Vorbis quality `0.75`, preserve sample rate, preload enabled, background load enabled.
- Клипы импортированы технически, но не прослушаны; filename selection не является художественным approval.

### Fonts — 3 TTF

- Source TTF не изменены; OFL notices находятся в `Docs/Licenses`.
- TMP font assets на этом этапе не создавались. Rajdhani остаётся Latin-only, Inter — русский/Latin candidate до реальной TMP rasterization проверки.

## 5. First-party производные и материалы

Vendor FBX временно переводился в readable только внутри guarded Editor operation. Геометрия копировалась и нормализовалась в first-party `.asset`; `finally` всегда возвращал исходному importer прежнее `Read/Write = false`. Post-build tests подтверждают финальное состояние всех `30` FBX.

Созданы:

- `7` target Mesh assets под `Assets/ImpactLab/Art/FirstParty/Derived/Targets`;
- `6` weapon/kitbash Mesh assets под `Assets/ImpactLab/Art/FirstParty/Derived/Weapons`;
- `9` URP/Lit materials под `Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates`;
- `5` target prefabs под `Assets/ImpactLab/Prefabs/Targets`;
- `4` weapon prefabs под `Assets/ImpactLab/Prefabs/Weapons`.

Source transforms, unit conversion и target dimensions запечены в vertex data. Prefab root, grouping nodes и visual children имеют identity/uniform transforms. Это first-party derivative adaptation, не изменение vendor source.

## 6. Target prefab candidates

Каждый root содержит ровно `RigidVisual`, `DeformableCandidate`, `CollisionProxy`. Ни один объект не Static; runtime scripts, missing scripts, `SkinnedMeshRenderer` и `MeshCollider` отсутствуют. Collider proxies состоят только из primitive/compound colliders и не рендерятся.

| Prefab | Фактические renderer bounds, м (`X × Y × Z`) | Render vertices | Readable meshes | Collider proxy | Статус |
|---|---:|---:|---:|---:|---|
| `TGT_WoodenGate_Candidate.prefab` | `2.400 × 2.100 × 0.180` | `10 846` total; leaves `9 900` | `2` leaf donors | 5 boxes | Видимый source candidate. Frame rigid; two leaf donors deformable. Не семь production boards и выше target vertex budget. |
| `TGT_BasaltBoulder_Candidate.prefab` | `1.450 × 1.150 × 1.200` | `5 818` | `1`, LOD3 only | 1 capsule | Лучший текущий deform candidate; равномерность и 4–6 rings ещё должны пройти topology/density tool. |
| `TGT_CorrugatedSteelDoor_Candidate.prefab` | `1.300 × 2.300 × 0.180` | `670` | `0` | 3 boxes | Только clean non-graffiti rigid reference. `DeformableCandidate` намеренно пуст: нужен procedural corrugated shell `6k–11k`. |
| `TGT_ConcreteJerseyBarrier_Candidate.prefab` | `3.050 × 0.810 × 0.610` | `6 454`, LOD1 only | `0` | 2 boxes | Rigid donor/reference. Source ниже `8k–14k`, нужная Jersey topology/locked zones требуют first-party shell. |
| `TGT_SoftTarget_Candidate.prefab` | `1.500 × 0.900 × 0.550` | `3 612` | `0` | 2 boxes | Sandbag silhouette reference. Source имеет 14 bag islands и no UV; individual readable bag shells ещё не созданы. |

Только действительно будущие runtime-deform donors T01 leaves и T02 LOD3 оставлены readable. Rigid references и weapon derivatives CPU-readable не остаются.

## 7. Weapon prefab candidates

Общая hierarchy:

```text
WPN_<Class>_Candidate
  ViewModelRoot
    Visual
    Muzzle
    AimReference
    ShellEject
```

Anchors пустые, без компонентов кроме `Transform`; `ViewModelRoot` identity. Оружейная geometry запечена вдоль local `+Z`, collider/runtime scripts отсутствуют. `Muzzle` и `AimReference` смотрят вдоль weapon `+Z`; `ShellEject +Z` осмысленно направлен наружу (`+X`) как ejection direction.

| Prefab | Bounds, м (`X × Y × Z`) | Source / отличие | Muzzle local Z | Статус |
|---|---:|---|---:|---|
| `WPN_Pistol_Candidate.prefab` | `0.036 × 0.131 × 0.205` | `Pistol_1`, 5 submeshes | `0.167` | Компактный отдельный silhouette; 5 slots превышают hard max 4 и требуют будущего consolidation. |
| `WPN_PumpShotgun_Candidate.prefab` | `0.050 × 0.190 × 1.050` | `Shotgun_1`, 4 submeshes | `0.765` | Длинный pump-shotgun silhouette; pump пока не отделён moving part. |
| `WPN_BoltActionSniper_Candidate.prefab` | `0.076 × 0.244 × 1.200` | `SniperRifle_1`, 5 submeshes | `0.864` | Самый длинный silhouette; bolt/optic parts ещё не авторены отдельно. |
| `WPN_GrenadeLauncher_DonorCandidate.prefab` | `0.140 × 0.219 × 0.854` | `Shotgun_ShortStock` donor + first-party open tube and chunky orange breech | `0.780` | Явный CC0 kitbash candidate, не утверждение о наличии launcher в vendor pack. Требует финального hard-surface authoring и moving breech. |

Sorted mesh-path signatures всех четырёх prefab уникальны. Это не четыре копии одного prefab. Projectile visuals и gameplay/runtime logic намеренно не создавались на этапе 6.

## 8. Визуальная проверка

Batch-rendered previews созданы через реальный URP Camera render с PreviewScene culling mask:

- `D:\Кеф\work\stage6\reports\stage6_targets.png` — пять target candidates в одном scale-oriented листе;
- `D:\Кеф\work\stage6\reports\stage6_weapons.png` — четыре weapon candidates с честным относительным метрическим масштабом.

Оба изображения фактически открыты и просмотрены. Все девять candidates видимы; полностью пустой первый render был отклонён, после исправления Scene culling mask кадры содержат geometry. Pink/error shaders, missing materials и null material slots в candidates: `0`; unsupported/error shaders: `0`.

Это проверка candidate visibility, silhouette, orientation и gross scale. Она не заменяет close-up Prefab Mode inspection UV seams, точного hand grip или topology density.

## 9. Unity validation и тесты

Все запуски использовали Editor `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, `-projectPath D:\Кеф`, `-giCustomCacheLocation D:\Кеф\work\stage6\env\GiCache`, перенаправленные environment/temp paths и root-contained `-perfTestResults`.

| Запуск | Результат |
|---|---|
| Writable-location probe | exit `0`; `allActualStage6WritesContained=true`; потенциальный Windows `persistentDataPath` явно отмечен внешним, но Stage 6 туда не писал. |
| Final candidate build, второй/повторный idempotence pass | exit `0`; `IMPORT_BASELINE=PASS`, `CANDIDATE_BUILD=PASS`; duplicate hierarchy/assets не появились. |
| EditMode canary | Passed `1/1`; внешний legacy `TestResults.xml`, Unity layout и system GI cache не изменились. |
| Full EditMode | Final Passed `11/11`, failed `0`, skipped `0`, duration `4.511 s`; UV0/tangent/topology assertions included. |
| Full PlayMode | Passed `2/2`, failed `0`, skipped `0`, duration `0.538 s`. |
| Post-Unity vendor integrity | `100/100 Match`, mismatch `0`. |

Final build/test logs содержат `0` `error CS`, `0` `Compiler errors`, `0` `Import Error`, `0` `NullReferenceException`, `0` `MissingReferenceException`. На машине остаются неблокирующие environment diagnostics: Unity Licensing client не смог обновить access token, один TLS `Curl error 35` при обращении к Unity service и D3D12 info-queue message. Они не вызвали package fetch/upgrade, compile/import failure или test failure; поэтому Console нельзя буквально назвать полностью пустой.

## 10. Project/source preservation

- `ProjectSettings/ProjectVersion.txt`: `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`, без изменения.
- `Packages/manifest.json`: `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`, без изменения.
- `Packages/packages-lock.json`: `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`, без изменения.
- Git по-прежнему не инициализирован (`git -C D:\Кеф status --short` → exit `128`), поэтому сохранность проверялась hashes, allowlist и раздельными first-party paths.
- Известные внешние Unity-owned файлы, появившиеся ещё до этапа 6, остались с прежними timestamp/hash; новые фактические outputs и кэши этапа направлены в `D:\Кеф`.

## 11. Реальные ограничения и следующий gate

- Stage 6 даёт clean source candidates, import policy, provenance и validation; runtime deformation/gameplay не реализованы.
- Production `DeformableShell` всё ещё нужен для T01, T03, T04 и T05; T02 требует density/topology acceptance.
- Pistol/Sniper submesh consolidation, moving parts и точный viewmodel/grip authoring впереди.
- Launcher остаётся явно first-party donor-kitbash candidate, не готовой vendor-моделью.
- ARM/roughness conversion, TMP atlases, audio audition и HDRI/scene integration не завершены.
- Environment modules импортированы, но не превращены в готовую карту или prefab library.
- Фактические runtime performance budgets на этом этапе не измерялись.

Проект готов к следующему **отдельно указанному** этапу без догадок: точные approved sources, import policy, candidate hierarchy, known shell work и тестовые gates зафиксированы. Самостоятельно начинать следующую крупную подсистему нельзя.
