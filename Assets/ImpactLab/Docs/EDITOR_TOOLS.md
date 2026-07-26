# Impact Lab Editor Tools

## Scope

Этапы 29–31 добавляют минимальный operational набор. Он не создаёт новых
deformation, replay или persistent-editor-state subsystems.

## Impact Lab Window

Открыть: `Impact Lab/Impact Lab Window`.

Окно показывает `DeformableMesh` только загруженных сцен: stable target ID,
profile, vertices/triangles, текущее число изменённых vertices, runtime-copy
readiness, последние normal/mesh/collider timings и replay memory. `Test Dent`
работает вне Play Mode с radius/depth controls. `Restore Selected` и `Restore
All` возвращают только editor preview state.

## Inspector и SceneView

`DeformableMesh` Inspector показывает profile, bake, mesh, stable ID, dynamic
collider requirement, runtime copy и static flags. Safe Fix существует только
для однозначного случая: добавить отсутствующий MeshCollider, когда текущий
profile требует dynamic collider. Остальные элементы можно только Select.

После Test Dent SceneView показывает impact point, normal, incoming direction и
radius. Это display-only gizmo, не paint mode. Preview использует instance-owned
runtime Mesh и Unity Undo; source FBX/mesh asset и shared material не меняются.

## Validator

Запуск: `Impact Lab/Validate Project (Read Only)` или batch method
`ImpactLab.Editor.Validation.ImpactLabProjectValidator.RunBatch`.

Validator не сохраняет сцену. Он проверяет existing scaffold/Polygon17 rules,
missing scripts/references, stable IDs, collider readiness и ровно один
ServiceBootstrap, EventSystem и AudioListener в Bootstrap + Polygon17.
