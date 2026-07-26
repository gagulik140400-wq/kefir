# IMPACT LAB // POLYGON 17 — готовность target meshes

Дата проверки: 2026-07-20 (Europe/Volgograd)  
Unity Editor: `6000.3.17f1` (`cf0352b38e81`)  
Этап: **7 — production target authoring без runtime-деформации**  
Актуальный machine report: `D:\Кеф\work\stage7\reports\mesh_readiness.json`  
Machine report generated UTC: `2026-07-20T20:48:51.0154746Z`

## Итог

Подготовлены ровно пять production-authoring target prefabs с разными silhouettes, материалами, topology и collider proxies. Ни один редкий Stage 6 source/reference mesh не принят как рабочая поверхность только из-за внешнего вида: вся деформируемая geometry находится в first-party assets под `Assets/ImpactLab/Art/FirstParty/GeneratedMeshes`.

| Target | Итоговый gate | Краткое основание |
|---|---|---|
| T01 Wooden Gate | **PASS — directional density** | 7 closed boards; `4.67` rings поперёк и `5.27` вдоль волокна |
| T02 Basalt Boulder | **PASS с UV-layout limitation** | `6 144 / 11 532`; typical `5.90`; closed manifold shell |
| T03 Corrugated Steel Door | **PASS** | реальная corrugation; `4.71 / 5.00` rings |
| T04 Concrete Jersey Barrier | **PASS с intentional-boundary limitation** | typical `6.49`; `156` торцевых boundaries закрыты rigid plates; non-manifold `0` |
| T05 Soft Target | **PASS с документированным total-budget отклонением** | 12 независимых bags по `486` vertices, отдельный bake track на bag; total `5 832` на `2.8%` ниже nominal `6k`, per-bag contract выполнен |

Runtime deformation, per-instance Mesh clone, normal solver, impact pipeline, restore/replay и runtime collider policy на этом этапе **не подключались**.

## Созданные assets

В `GeneratedMeshes` находится `35` first-party `.asset`:

- `16` readable shell Mesh: по одному для T01–T04 и `12` для T05;
- `16` `DeformationMeshBakeData`: отдельный track для каждого shell Mesh;
- `3` rigid helper Mesh: steel frame, concrete end plates и soft-target pallet/support.

| ID | Shell Mesh assets | Bake-data assets | Shell count |
|---|---|---|---:|
| T01 | `.../WoodenGate/SM_TGT_WoodenGate_DeformableShell.asset` | тот же stem + `_BakeData.asset` | `1` |
| T02 | `.../BasaltBoulder/SM_TGT_BasaltBoulder_DeformableShell.asset` | тот же stem + `_BakeData.asset` | `1` |
| T03 | `.../CorrugatedSteelDoor/SM_TGT_CorrugatedSteelDoor_DeformableShell.asset` | тот же stem + `_BakeData.asset` | `1` |
| T04 | `.../ConcreteJerseyBarrier/SM_TGT_ConcreteJerseyBarrier_DeformableShell.asset` | тот же stem + `_BakeData.asset` | `1` |
| T05 | `.../SoftTarget/SM_TGT_Sandbag_01_DeformableShell.asset` … `SM_TGT_Sandbag_12_DeformableShell.asset` | соответствующие 12 stems + `_BakeData.asset` | `12` |

Префикс `...` в таблице означает `Assets/ImpactLab/Art/FirstParty/GeneratedMeshes`.

## Prefab contract

Пять существующих prefab paths сохранены для сохранения GUID. Суффикс `_Candidate` — историческое имя файла этапа 6; содержимое является production-authoring output этапа 7.

```text
TargetRoot
  RigidVisual
  DeformableShell
  CollisionProxy
  VFXAnchors
    ImpactCenter
    PrimaryVfxOrigin
    DecalReference
```

T01–T04 имеют один `MeshFilter + MeshRenderer` непосредственно на `DeformableShell`. У T05 этот owner renderer-free и содержит `Bag_01` … `Bag_12`; каждый child имеет собственные Mesh, renderer и BakeData track. Все deformable transforms имеют scale `(1,1,1)`, не Static и не используют `SkinnedMeshRenderer`.

`CollisionProxy` состоит только из primitives; `MeshCollider` отсутствует. Collider counts: T01 `10`, T02 `3`, T03 `5`, T04 `3`, T05 `3`. Три course boxes T05 имеют размер `1.64 × 0.30 × 0.62 м`, центры по Y `0.145 / 0.435 / 0.725 м` и покрывают aggregate shell bounds `1.521 × 0.870 × 0.560 м`. EditMode fixture проверяет containment каждого bag bounds соответствующим course collider, а не только aggregate AABB.

## Алгоритмы baker

### Displacement groups

Authoring epsilon — `0.00001 м` (`9.999999747378752e-6` в serialized float). Spatial lookup проверяет 27 соседних cells, но membership использует **complete-link**, а не transitive union-find: новый vertex входит в группу только когда находится в epsilon от каждого её участника. Поэтому цепочка `A≈B`, `B≈C`, но `A–C>epsilon` не может схлопнуть плотную поверхность в одну группу.

Совпадающие UV/hard-edge vertices перемещаются вместе, однако indices, UV и normals не свариваются. `DeformationMeshBakeData` возвращает cached read-only `IReadOnlyList<int>` views; repeated getters не создают новые wrappers. Authoring setter `SetBakedData` заключён в `#if UNITY_EDITOR`, поэтому player assembly не предоставляет API изменения baked arrays.

### Topology diagnostics

- edge с использованием более двух раз считается non-manifold;
- edge, использованный двумя triangles в одинаковом направлении, также считается подозрительным: это ловит duplicate/same-direction winding defect;
- отдельная проверка vertex fan считает connected components соседей и обнаруживает bow-tie vertex даже тогда, когда edge incidence сама по себе выглядит допустимой;
- degenerate triangles, boundary edges, UV seams и hard-normal groups считаются отдельно.

### Ring и cost interpretation

- `Conservative rings = impact radius / max geometric edge`;
- `Typical rings = impact radius / median geometric edge`;
- max включает triangle diagonals и локальные outliers, поэтому conservative value не является самостоятельным verdict;
- T01 проверяется по двум направлениям согласованного elliptical falloff;
- normal/collider work — относительные work units, не выдуманные milliseconds. `NormalWorkUnits = 3 × triangles + vertices`.

## Полный donor-before audit

Stage 6 donor/reference meshes прочитаны через read-only Editor MeshData API; importer и source asset этим не изменяются.

| Key | Mesh | Readable | Vertices | Triangles | Submeshes | Bounds X × Y × Z, м |
|---|---|---|---:|---:|---:|---:|
| T01-L | `SM_TGT_WoodenGate_LeftLeaf_Donor` | yes | `4 614` | `5 439` | `1` | `1.146051168 × 1.978963375 × 0.100160375` |
| T01-R | `SM_TGT_WoodenGate_RightLeaf_Donor` | yes | `5 286` | `6 321` | `1` | `1.156428576 × 1.979385614 × 0.161748052` |
| T02 | `SM_TGT_BasaltBoulder_LOD3_Donor` | yes | `5 818` | `8 264` | `1` | `1.450000048 × 1.149999976 × 1.200000048` |
| T03 | `SM_TGT_CorrugatedDoor_SourceReference` | no | `670` | `552` | `1` | `1.299999952 × 2.300000191 × 0.180000007` |
| T04 | `SM_TGT_ConcreteBarrier_LOD1_Donor` | no | `6 454` | `10 890` | `1` | `3.050000191 × 0.810000062 × 0.610000014` |
| T05 | `SM_TGT_SandbagWall_SourceReference` | no | `3 612` | `7 168` | `1` | `1.500000000 × 0.899999976 × 0.549999952` |

| Key | Mean edge, м | Median, м | Max, м | Conservative rings | Typical rings | Degenerate | Non-manifold edges / vertices | Boundary |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| T01-L | `0.022352863` | `0.005383444` | `1.758218169` | `0.113751531` | `37.150943756` | `0` | `24 / 0` | `461` |
| T01-R | `0.020737326` | `0.004644094` | `1.980232120` | `0.100998260` | `43.065452576` | `0` | `24 / 0` | `477` |
| T02 | `0.041795991` | `0.036068462` | `0.420489132` | `0.451854706` | `5.267759800` | `0` | `0 / 0` | `0` |
| T03 | `0.164653480` | `0.005563640` | `2.013366461` | `0.158937782` | `57.516300201` | `0` | `2 / 0` | `234` |
| T04 | `0.035946712` | `0.023862677` | `0.571785986` | `0.384759337` | `9.219418526` | `0` | `0 / 0` | `0` |
| T05 | `0.047662795` | `0.046944886` | `0.078706585` | `3.176354408` | `5.325393677` | `0` | `0 / 0` | `0` |

| Key | Coincident groups / vertices / duplicates | UV-seam groups | Hard-normal groups |
|---|---:|---:|---:|
| T01-L | `1 251 / 2 889 / 1 638` | `1 097` | `1 243` |
| T01-R | `1 432 / 3 281 / 1 849` | `1 238` | `1 425` |
| T02 | `1 412 / 3 096 / 1 684` | `1 395` | `0` |
| T03 | `232 / 496 / 264` | `92` | `230` |
| T04 | `992 / 2 003 / 1 011` | `992` | `0` |
| T05 | `0 / 0 / 0` | `0` | `0` |

T01 leaves имеют extreme long edges, boundaries и по `24` non-manifold edges. T03 одновременно имеет median `5.6 мм`, max `2.01 м`, `2` non-manifold edges и `234` boundaries. Эти sources не признаны production-ready несмотря на отдельные приемлемые scalar values.

## Актуальные after metrics

Все значения перенесены из текущего `mesh_readiness.json`. Для T05 counts и topology суммированы по 12 независимым shells.

| ID | Shells | R, м | Vertices | Triangles | Submeshes | Bounds X × Y × Z, м |
|---|---:|---:|---:|---:|---:|---:|
| T01 | `1` | `0.200000003` | `5 334` | `8 288` | `1` | `1.799999952 × 1.700000286 × 0.059999999` |
| T02 | `1` | `0.189999998` | `6 144` | `11 532` | `1` | `1.450000525 × 1.150000572 × 1.200000405` |
| T03 | `1` | `0.319999993` | `8 704` | `8 444` | `1` | `1.049999952 × 2.049999952 × 0.041999996` |
| T04 | `1` | `0.219999999` | `8 342` | `14 976` | `1` | `3.009999990 × 0.810000002 × 0.610000014` |
| T05 | `12` | `0.250000000` | `5 832` (`486` each) | `9 216` (`768` each) | `12` | `1.521269441 × 0.870000005 × 0.559724331` |

| ID | Mean edge, м | Median, м | Max, м | Conservative rings | Typical rings | Directional A / B |
|---|---:|---:|---:|---:|---:|---:|
| T01 | `0.049932167` | `0.053125024` | `0.080139093` | `2.495661020` | `3.764704227` | `4.666666985 / 5.270587921` |
| T02 | `0.033695996` | `0.032201108` | `0.067125328` | `2.830526114` | `5.900418282` | `0 / 0` |
| T03 | `0.049240217` | `0.064062476` | `0.067873381` | `4.714661121` | `4.995123863` | `0 / 0` |
| T04 | `0.036891650` | `0.033888906` | `0.046744246` | `4.706461430` | `6.491799831` | `0 / 0` |
| T05 | `0.041998725` | `0.039748475` | `0.084082507` | `2.973270178` | `6.289549351` | `0 / 0` |

| ID | Coincident groups / vertices / duplicates | UV seam | Hard normal | Degenerate | Non-manifold edges / vertices | Boundary | Groups total |
|---|---:|---:|---:|---:|---:|---:|---:|
| T01 | `1 120 / 2 296 / 1 176` | `1 106` | `1 120` | `0` | `0 / 0` | `0` | `4 158` |
| T02 | `368 / 744 / 376` | `368` | `0` | `0` | `0 / 0` | `0` | `5 768` |
| T03 | `4 224 / 8 704 / 4 480` | `317` | `4 224` | `0` | `0 / 0` | `0` | `4 224` |
| T04 | `776 / 1 552 / 776` | `776` | `776` | `0` | `0 / 0` | `156` | `7 566` |
| T05 | `1 104 / 2 304 / 1 200` | `1 104` | `0` | `0` | `0 / 0` | `0` | `4 632` |

| ID | Readable / renderer / Static | Negative / non-uniform scale | Normal work / band | Collider work / band | Colliders | Geometry fingerprint |
|---|---|---|---:|---:|---:|---|
| T01 | yes / `MeshRenderer` / no | no / no | `30 198` / Low | `37 296` / Medium | `10` | `2aeb42b1751a3a7efe6bf4acaae799b68f09c3b8a4d9239ce25f064477fbbf52` |
| T02 | yes / `MeshRenderer` / no | no / no | `40 740` / Low | `51 894` / Medium | `3` | `2a7a3df79a8029fc46f6aff03959534d2888fc9cb4454551f896e21fb8a1e429` |
| T03 | yes / `MeshRenderer` / no | no / no | `34 036` / Low | `37 998` / Medium | `5` | `cb154b2bacd37009d85c66d238f20d517219bc39063f26543487a2daa8683d87` |
| T04 | yes / `MeshRenderer` / no | no / no | `53 270` / Medium | `67 470` / Medium | `3` | `494b8517f938f9134e3463b0fd03970701f2b215d72062e8c300a377ec9b60ca` |
| T05 | yes / `12 x MeshRenderer` / no | no / no | `33 480` / Low | `41 472` / Medium | `3` | `305c0a689dd58a836ba5e0e315ff5b48ad2cc1be2e4f8353d4d3cfbebe92dd71` |

### Density interpretation

- **T01:** scalar `2.50 / 3.76` использует круг `R=0.20 м`, но профиль elliptical. `0.14 / 0.030 = 4.67` rings поперёк; `0.28 / 0.053125 = 5.27` вдоль.
- **T02:** переработанная shell имеет typical `5.90`, внутри принятого authoring band `4.0–6.6`. Conservative `2.83` обусловлен max diagonal/outlier `67 мм`, не редкой median sampling.
- **T03:** `4.71 / 5.00` — прямой PASS; поперечная sampling намеренно разрешает `100 мм` corrugation.
- **T04:** typical `6.49` находится у верхней границы принятого `4.0–6.6`. `156` boundary edges — только два торца working strip под rigid plates; non-manifold edges/vertices `0`.
- **T05:** typical `6.29`; grid соблюдён. Total `5 832` на `168` vertices (`2.8%`) ниже nominal `6k`, но каждый из 12 bags имеет `486` vertices и выполняет approved `450–900` per-bag band. Отдельные children/BakeData tracks устраняют прежнюю неоднозначность одного общего replay track.

## Защита original assets

Пять vendor FBX имеют одинаковые SHA-256 до/после builder:

| Source | SHA-256 | Статус |
|---|---|---|
| Large Castle Door | `427686baf056d489120000b150c7fe6bbe59ed3b0e299d4f9a8ab2eb8c31c7d6` | unchanged |
| Boulder 01 | `b1125cd1e08a425fa89bc62b96279b40e9a921618e12bfbbe0d575cb78f53c95` | unchanged |
| Roller Shutter Door | `b47380af9bb0fdf287cb95e7963deb3de28791a07d193da88a25532be26ca30e` | unchanged |
| Concrete Road Barrier | `f6a9c2a0a7bc9cc22468f1eda214490b981a12ddc5cbcc2dc8af6c29a3db366e` | unchanged |
| Sack Trench | `c38129f5f2805c9ee759faf3a2576deee71c6466e5f396a90234be9aec98f9b7` | unchanged |

EditMode suite также проверяет exact source `.meta` hashes и `ModelImporter.isReadable == false`. Builder не меняет vendor importer.

## Idempotence

Каждый `BuildProductionTargetsBatch` выполняет два внутренних passes и сравнивает GUID/hierarchy manifest.

- Current manifest SHA-256: `f0dbea46a5d6102bd937c2e832c6bfe3dc6fe6f850276d099c6ef044bc397589`.
- Независимое финальное сравнение outputs build 8 → build 9: `85/85` byte-identical.
- Эти `85` файлов: `35` generated `.asset`, `40` generated asset/folder `.meta`, `5` target prefabs и `5` prefab `.meta`.
- Duplicate assets/nodes и GUID drift: `0`.

## Визуальная проверка

Финальные sheets реально открыты и просмотрены:

- `D:\Кеф\work\stage7\reports\stage7_targets_front.png`;
- `D:\Кеф\work\stage7\reports\stage7_targets_oblique.png`;
- `D:\Кеф\work\stage7\reports\stage7_targets_seam_stress.png`.

Видны пять distinct silhouettes/material responses: seven-board gate, asymmetric boulder, corrugated steel door, Jersey barrier и трёхрядная стена из 12 bags. Финальный preview использует orthographic size `3.85`, поэтому gate полностью попадает в кадр. Pink/missing materials, z-fighting и visible seam gaps не обнаружены. Seam-stress использует только временные Mesh clones и общий displacement на complete-link groups; serialized source/generated Mesh не изменяется.

## Актуальные команды и результаты

Все processes получили root-contained child environment/temp/GI/test/log paths и запускались через `Start-Process -Wait`. `-nographics` не использовался; visual builds использовали `-force-d3d11`.

```powershell
$root = 'D:\Кеф'
$stage = 'D:\Кеф\work\stage7'
$unity = 'D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe'
$env:USERPROFILE = "$stage\env\UserProfile"
$env:APPDATA = "$stage\env\UserProfile\AppData\Roaming"
$env:LOCALAPPDATA = "$stage\env\UserProfile\AppData\Local"
$env:TEMP = "$stage\env\Temp"
$env:TMP = "$stage\env\Temp"

$editModePostCollider = Start-Process -FilePath $unity -ArgumentList @(
  '-batchmode','-runTests','-testPlatform','EditMode','-projectPath',$root,
  '-testResults',"$stage\tests\stage7-editmode-post-collider.xml",
  '-perfTestResults',"$stage\tests\stage7-editmode-post-collider-perf.json",
  '-logFile',"$stage\logs\stage7-editmode-post-collider.log",
  '-giCustomCacheLocation',"$stage\env\GiCache"
) -WindowStyle Hidden -Wait -PassThru

$playMode = Start-Process -FilePath $unity -ArgumentList @(
  '-batchmode','-runTests','-testPlatform','PlayMode','-projectPath',$root,
  '-testResults',"$stage\tests\stage7-playmode-final.xml",
  '-perfTestResults',"$stage\tests\stage7-playmode-final-perf.json",
  '-logFile',"$stage\logs\stage7-playmode-final.log",
  '-giCustomCacheLocation',"$stage\env\GiCache"
) -WindowStyle Hidden -Wait -PassThru

$build8 = Start-Process -FilePath $unity -ArgumentList @(
  '-batchmode','-quit','-force-d3d11','-projectPath',$root,
  '-executeMethod','ImpactLab.Editor.ImpactLabStage7TargetBuilder.BuildProductionTargetsBatch',
  '-logFile',"$stage\logs\stage7-build-8-visual-final.log",
  '-giCustomCacheLocation',"$stage\env\GiCache"
) -WindowStyle Hidden -Wait -PassThru

$build9 = Start-Process -FilePath $unity -ArgumentList @(
  '-batchmode','-quit','-force-d3d11','-projectPath',$root,
  '-executeMethod','ImpactLab.Editor.ImpactLabStage7TargetBuilder.BuildProductionTargetsBatch',
  '-logFile',"$stage\logs\stage7-build-9-idempotence-final.log",
  '-giCustomCacheLocation',"$stage\env\GiCache"
) -WindowStyle Hidden -Wait -PassThru
```

| Проверка | Фактический результат | Ограничение трактовки |
|---|---|---|
| Final post-docs EditMode | `work/stage7/tests/stage7-final-editmode.xml`: Passed `24/24`, failed `0`, skipped `0`, duration `4.7449574 s` | включает per-course/per-bag containment, epsilon-chain, winding и bow-tie regressions |
| Final post-docs PlayMode | `work/stage7/tests/stage7-final-playmode.xml`: Passed `2/2`, failed `0`, skipped `0`, duration `0.5243636 s` | выполнен после окончательной документации и collider patch |
| Build 8 visual | exit `0`; два внутренних passes; final sheets созданы с ortho `3.85` | выполнен после collider patch; gate не обрезан |
| Build 9 idempotence | exit `0`; два внутренних passes; current JSON/manifest | выполнен после collider patch; build8→9 `85/85` byte-identical |
| Final post-docs import/compile | `work/stage7/logs/stage7-final-post-docs-compile.log`: exit `0`; report `.meta` импортирован | `0` C# compiler/import/null/missing-reference/assertion/render-pass patterns |
| Error scan | `0` project compiler/import/null/missing-reference patterns в build 8/9, final compile, EditMode и PlayMode logs | Unity cloud-connectivity diagnostics не являются project compile/test failures |
| Packages/settings | Unity/URP/packages/ProjectSettings upgrade отсутствует | `ProjectVersion`, manifest и lock не менялись |

## Ручная проверка в Unity

1. Открыть `D:\Кеф` только Unity `6000.3.17f1`.
2. Выполнить `Tools > Impact Lab > Stage 7 > Deformation Mesh Baker`; выбрать shells каждой цели и проверить radius/epsilon, counts, bounds, edge/ring, seams, topology и scale.
3. Открыть пять prefabs в `Assets/ImpactLab/Prefabs/Targets`; подтвердить четыре direct groups, unit scale, non-Static shells и primitive-only `CollisionProxy`.
4. У T05 проверить renderer-free `DeformableShell`, 12 children `Bag_01`…`Bag_12`, отдельный Mesh/BakeData track на каждый и покрытие silhouette тремя course colliders.
5. В wireframe проверить семь отдельных досок, asymmetric boulder, геометрические corrugations, Jersey rigid ends и 12 отдельных bags.
6. Сравнить front/oblique/seam-stress sheets. Попадания пока не должны деформировать Mesh: runtime pipeline отсутствует намеренно.

## Реальные ограничения и следующий gate

- T04 имеет `156` intentional end boundaries; будущая hit zone обязана исключать rigid end plates.
- T05 total `5 832` находится немного ниже nominal `6k`, но его 12 independent `486`-vertex shells выполняют более содержательный per-bag contract и имеют отдельные tracks.
- BakeData описывает topology, но не выполняет deformation. Будущий `DeformableMesh` обязан создавать отдельную runtime-копию Mesh на экземпляр и никогда не менять sharedMesh.
- Runtime normals/tangents, one-upload/object/frame, steady-state GC `0`, collider recook и replay memory budgets не реализованы и не измерены.
- Финальный post-docs цикл завершён: import/compile exit `0`, EditMode `24/24`, PlayMode `2/2`; новых project compile/import errors не обнаружено.

Этап 7 готов к следующему отдельно указанному промпту. Самостоятельно подключать runtime deformation, impacts, projectiles, weapons, recovery/replay или карту запрещено.
