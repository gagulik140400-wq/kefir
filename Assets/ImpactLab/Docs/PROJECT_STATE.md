# IMPACT LAB // POLYGON 17 — состояние проекта

Дата фиксации: 2026-07-26 (Europe/Volgograd)  
Текущий этап: **35 — publication and final readiness**  
Статус этапа: **Этапы 32–35 завершены минимальным production pass: delta license audit, warmed authored-scene profiling, visual/UX evidence, product metadata и publication README. Финальные Unity suites: EditMode `207/207`, PlayMode `83/83`; Project Validator: `0` errors, `0` warnings; standalone hardware/IL2CPP profiling остаётся отдельным release gate.**  
Обязательный корень: `D:\Кеф`

## Постоянный рабочий контракт

- `D:\Кеф` является непосредственным корнем Unity-проекта. `Assets`, `Packages` и `ProjectSettings` находятся прямо в нём.
- Вложенный Unity-проект не создаётся.
- Все временные данные, загрузки, кэши задачи, логи и результаты тестов размещаются внутри `D:\Кеф`; рабочая staging-зона — `D:\Кеф\work`, будущие сборки — `D:\Кеф\Builds`.

## Этапы 26–28 — Replay

- `DeformationPatch` — фактическая обратимая геометрия: stable target ID,
  timestamp/sequence, event group, уникальные отсортированные vertex indices и
  exact before/after local positions. Forward/backward меняют только runtime
  mesh экземпляра; `sharedMesh` остаётся source asset.
- Одновременный shotgun capture остаётся одним batch patch. Explosion fan-out
  нескольких целей делит общий event group. Restore записывается как обратимый
  patch и может быть пройден назад.
- Малый seek применяет deltas инкрементально; дальний seek стартует с bounded
  checkpoint. Hash validation, rollback частичного seek и coalesced collider
  work защищают результат от повторных Slider callbacks.
- `ReplayController`, ghost pool, projectile player и Slider presenter дают
  LIVE/PAUSED/PLAYBACK/SCRUBBING, Play/Pause, Start/End, Step ±, скорости
  `0.25x/0.5x/1x/2x` и UI на unscaled time. Во время scrub input и live
  collisions заблокированы; ghost интерполируется по recorded samples.
- `Return to Live` восстанавливает последний сохранённый live-end. Нет
  branching, camera/NPC rewind или полной обратной PhysX simulation.

### Финальная проверка этапов 26–28

- targeted EditMode: `6/6`; targeted PlayMode: `4/4`;
- полный EditMode: `205/205`, `0` failed/skipped/inconclusive, `113.8671289 s`;
- полный PlayMode: `81/81`, `0` failed/skipped/inconclusive, `32.8689864 s`;
- Polygon17 Slider visual pass: до impact видны ghost/trail без dent; после
  impact ghost скрыт и mesh hash подтверждает dent. Evidence: `work/stage28/visual`.

## Этапы 29–31 — минимальные Editor Tools и аудит

- `Impact Lab Window` показывает только открытые scene `DeformableMesh`: stable
  target ID, material profile, vertices/triangles, текущее число изменённых
  vertices, runtime-copy status, существующие normal/mesh/collider timings и
  replay memory. `Test Dent`, Restore Selected и Restore All работают с
  instance-owned runtime mesh; radius/depth редактируются в окне.
- `DeformableMesh` custom Inspector проверяет profile, bake, MeshFilter/mesh,
  stable ID, dynamic MeshCollider, runtime copy, mismatch и static flags.
  Единственный Fix — добавить явно обязательный отсутствующий MeshCollider;
  profile/ID/mesh не угадываются. Select buttons не изменяют данные.
- SceneView визуализирует последнюю preview impact точку, normal, incoming
  direction и radius. Editor preview вызывает существующий deformer, пишет
  только его clone и зарегистрирован в Unity Undo; source FBX/mesh asset и
  `sharedMaterial` не меняются.
- `ImpactLabProjectValidator` объединяет существующий scaffold/Polygon17
  validation с read-only проверкой missing scripts/references, stable IDs,
  collider readiness и ровно одного ServiceBootstrap/EventSystem/AudioListener.
- Аудит не нашёл P0/P1: runtime mesh/collider dispose, subscriptions/pools и
  Polygon17 scene reload покрыты existing и новым integration evidence. LINQ не
  находится в runtime hot paths; найденные Instantiate/Destroy ограничены
  warmup/initialization или teardown/dispose.

### Финальная проверка этапов 29–31

- Project Validator: `PASSED`, `0` errors, `0` warnings;
- targeted EditMode editor tools: `2/2`;
- targeted PlayMode lifecycle/reload: `1/1`;
- полный EditMode: `207/207`, `0` failed/skipped/inconclusive,
  `148.2877669 s`;
- полный PlayMode: `82/82`, `0` failed/skipped/inconclusive,
  `35.416115 s`.
- Перед каждой записью абсолютный путь должен быть равен `D:\Кеф` либо начинаться с `D:\Кеф\`.
- Пользовательские и несвязанные изменения не откатываются и не перезаписываются. На момент начала этапа корень был пуст, Git-репозиторий отсутствовал.
- Исходные сторонние модели, текстуры и package-файлы напрямую не изменяются. Производные first-party assets должны храниться отдельно.

## Подтверждённая конфигурация

| Параметр | Фактическое значение | Источник |
|---|---|---|
| Unity Editor | `6000.3.17f1` | `ProjectSettings/ProjectVersion.txt` |
| Revision | `cf0352b38e81` | `ProjectSettings/ProjectVersion.txt`, свойства `Unity.exe` |
| Project template | встроенный `3D URP`, package `com.unity.template.urp-blank`, template `17.0.14` | установленный Editor |
| Render pipeline | Universal Render Pipeline `17.3.0` | `Packages/manifest.json`, `Packages/packages-lock.json` |
| Default Graphics pipeline asset | `Assets/Settings/PC_RPAsset.asset` | GUID `4b83569d67af61e458304325a23e5dfd` в `ProjectSettings/GraphicsSettings.asset` |
| Quality pipeline assets | `Mobile_RPAsset.asset` и `PC_RPAsset.asset` | `ProjectSettings/QualitySettings.asset` и `.meta` GUID |
| Active build target | `Standalone`, `Win64`, `x64` | `Library/EditorUserBuildSettings.asset` |
| Standalone scripting backend | значение не сериализовано, поэтому действует default `Mono` (`0`) | `ProjectSettings/ProjectSettings.asset` |
| Android scripting backend | `IL2CPP` (`1`), но Android не является активной целью | `ProjectSettings/ProjectSettings.asset` |
| Input handling | New Input System only (`activeInputHandler: 1`) | `ProjectSettings/ProjectSettings.asset` |
| Input actions | `Assets/InputSystem_Actions.inputactions` подключён в Editor Build Settings | `ProjectSettings/EditorBuildSettings.asset` |
| API compatibility | сериализованное значение `apiCompatibilityLevel: 6` | `ProjectSettings/ProjectSettings.asset` |
| Product settings | `Gagik Davtyan`, product `Impact Lab // Polygon 17`, version `1.0.0`; default resolution `1024 × 768` | `ProjectSettings/ProjectSettings.asset` |

Проект не мигрировался: до этапа Unity-проекта в `D:\Кеф` не было. Он создан указанной версией Editor непосредственно в обязательном корне. Самовольного обновления Editor, render pipeline или пакетов не выполнялось.

## Прямые package dependencies

Фактически зафиксированные версии из `Packages/manifest.json` и lock-файла:

| Package | Version |
|---|---:|
| `com.unity.ai.navigation` | `2.0.12` |
| `com.unity.collab-proxy` | `2.12.4` |
| `com.unity.ide.rider` | `3.0.40` |
| `com.unity.ide.visualstudio` | `2.0.26` |
| `com.unity.inputsystem` | `1.19.0` |
| `com.unity.multiplayer.center` | `1.0.1` |
| `com.unity.render-pipelines.universal` | `17.3.0` |
| `com.unity.test-framework` | `1.6.0` |
| `com.unity.timeline` | `1.8.12` |
| `com.unity.ugui` | `2.0.0` |
| `com.unity.visualscripting` | `1.9.11` |

Также явно перечислены стандартные built-in modules Unity `1.0.0`: accessibility, adaptiveperformance, ai, androidjni, animation, assetbundle, audio, cloth, director, imageconversion, imgui, jsonserialize, particlesystem, physics, physics2d, screencapture, terrain, terrainphysics, tilemap, ui, uielements, umbra, unityanalytics, unitywebrequest и его assetbundle/audio/texture/www-модули, vectorgraphics, vehicles, video, vr, wind и xr. Новые зависимости ради этапа 1 не добавлялись.

## Аудит содержимого

- В `Assets` до документации было 34 файла, одна сцена — `Assets/Scenes/SampleScene.unity`; она включена в Build Settings. Это исходная сцена официального шаблона, а не production-сцена проекта.
- C#-файлов два: шаблонные `Assets/TutorialInfo/Scripts/Readme.cs` и `Assets/TutorialInfo/Scripts/Editor/ReadmeEditor.cs`.
- В `Assets` было 0 `.asmdef`, 0 `.asmref`, 0 тестовых классов и 0 файлов размером 10 MiB или больше.
- Applicable `AGENTS.md` в `D:\`, корне проекта, `Assets`, `Packages` и `ProjectSettings` не найден.
- `.git` отсутствует; `git status` неприменим и возвращает `fatal: not a git repository`. Git не инициализировался без отдельного указания пользователя.
- Вне импортируемого `Assets` крупные файлы ожидаемо находятся в `work` и `Library`: официальный installer около 3.88 GiB, локальная установка Editor и download fragments; в `Library` есть package cache. Они не являются игровыми assets и не должны попадать в VCS.
- Сторонние художественные assets не загружались и не импортировались.

## Что завершено на этапе 1

- Установлен и проверен официальный Windows Editor `6000.3.17f1` в `D:\Кеф\work\UnityEditors\6000.3.17f1`.
- Создан URP-проект прямо в `D:\Кеф` из встроенного шаблона указанного Editor.
- Подтверждены версия, revision, pipeline, активная платформа, backend, Input System, пакеты, сцены, assembly definitions, C#-файлы, тесты, Git и крупные binaries.
- Зафиксированы границы v1, Definition of Done, архитектура, решения, известные проблемы, риски и performance budgets.
- Gameplay, runtime-деформация, оружие, replay, production-сцена и editor tools не реализовывались — это осознанная граница этапа.

## Проверки этапа

| Проверка | Результат | Артефакт |
|---|---|---|
| Создание/первичный импорт проекта | Unity return code `0` | `work/logs/unity-create-project.log` |
| Повторная batchmode-компиляция | Unity return code `0`; `0` C# compiler errors; `0` compilation failures; `0` unhandled exceptions | `work/logs/unity-compile-check.log` |
| EditMode Test Runner | `Passed`; total `0`, passed `0`, failed `0`, skipped `0` | `work/TestResults/editmode.xml` |
| PlayMode Test Runner | `Passed`; total `0`, passed `0`, failed `0`, skipped `0` | `work/TestResults/playmode.xml` |
| Контрольный импорт документации | Unity return code `0`; импортированы 6/6 `.md`; `0` C# compiler errors; `0` unhandled exceptions | `work/logs/unity-stage1-final.log` |
| Проверка стабильности shutdown | один повтор с `-nographics` импортировал 2 обновлённых `.md`, затем завершился `Crash!!!` без return-code-0; финальный retry без `-nographics` завершился OS/Unity exit code `0`, `0` C# compiler errors и `0` unhandled exceptions | `work/logs/unity-stage1-doc-update.log`, `work/logs/unity-stage1-final-verified.log` |

Пустой набор тестов не доказывает корректность будущей функциональности. Он только подтверждает, что Test Runner запускается и текущий шаблон компилируется.

Batchmode фиксирует инфраструктурные сообщения: недоступен access token для обновления Unity Licensing, встречаются `Curl error 35` при проверке сертификата и `Curl error 42: Callback aborted`, а headless-запуски пишут `GetVirtualKey`. Один повторный запуск с `-nographics` действительно упал на shutdown после успешной компиляции/импорта; финальный retry без `-nographics` завершился кодом `0`. Поэтому Console нельзя объявлять полностью чистой, хотя текущие assets импортированы и C# errors отсутствуют. Детали — в `KNOWN_ISSUES.md`.

## Ручные действия

- Пользователь подтвердил UAC-запрос Windows для официального подписанного installer.
- Интерактивная визуальная проверка сцены на этапе 1 не выполнялась: этап не является визуальным и production-сцены ещё нет.

## Историческая передача после этапа 1

Только после отдельного пользовательского промпта можно начать этап 2. Подготовленная архитектура позволяет без повторного выбора создать first-party assembly definitions и базовые контракты `ImpactData`, `IImpactReceiver`, `DeformationProfile`, затем покрыть их EditMode tests. К gameplay, пяти целям, оружию, explosions, replay или production-карте самостоятельно переходить нельзя.

## Что завершено на этапе 2

- Создана согласованная структура `Assets/ImpactLab`: один Runtime-корень с каталогами `Core`, `Deformation`, `Impacts`, `Projectiles`, `Weapons`, `Explosions`, `Player`, `Replay`, `Targets`, `UI`, `VFX`; отдельно `Editor`, EditMode/PlayMode tests, `Data`, first-party/third-party art, `Prefabs`, `Scenes` и `Docs`.
- Созданы четыре assembly definitions с root namespace `ImpactLab`: `ImpactLab.Runtime`, `ImpactLab.Editor`, `ImpactLab.Tests.EditMode` и `ImpactLab.Tests.PlayMode`. Runtime зависит только от TextMeshPro и не ссылается на Editor/Tests. Editor ограничен платформой Editor; test assemblies ограничены `UNITY_INCLUDE_TESTS`.
- Реализован базовый `ServiceBootstrap`: единственный зарегистрированный instance, безопасное отклонение дубликата, `DontDestroyOnLoad`, идемпотентная инициализация и lightweight health report. Gameplay-сервисы в него не добавлялись.
- `BootstrapSceneLoader` переводит `Bootstrap` в `Polygon17` по подтверждённому build index. `SceneIdentity` и `ImpactLabProjectPaths` задают проверяемую идентичность и пути трёх managed scenes.
- Подготовлена только инфраструктура uGUI + TextMeshPro: persistent overlay `SYSTEM // READY`, `EventSystem` и `InputSystemUIInputModule`, привязанный к существующему `Assets/InputSystem_Actions.inputactions`. Legacy Input Manager не используется.
- Импортированы официальные TMP Essential Resources из уже установленного package `com.unity.ugui` в `Assets/TextMesh Pro`. Manifest/lock-файл и исходный package cache не изменялись; сторонние художественные assets не скачивались.
- Созданы реальные сцены Unity API, без ручного редактирования YAML:
  - `Assets/ImpactLab/Scenes/Bootstrap.unity` — service root, переход, status UI и Input System UI;
  - `Assets/ImpactLab/Scenes/Polygon17.unity` — identity и минимальная camera/audio infrastructure, без gameplay/окружения;
  - `Assets/ImpactLab/Scenes/PerformanceLab.unity` — identity и изолированная camera/audio infrastructure, без benchmark-логики до профильного этапа.
- Build Settings: index 0 `Bootstrap`, index 1 `Polygon17`, index 2 `PerformanceLab`; исходная `Assets/Scenes/SampleScene.unity` сохранена и остаётся следующей записью. Существующие сцены не удалялись.
- Editor setup tool `Tools/Impact Lab/Setup Project` создаёт/обновляет инфраструктуру через Unity API, проверяет обязательный root, сохраняет сцены, поддерживает Undo в интерактивном режиме, сохраняет посторонние Build Settings entries и при неоднозначных дубликатах останавливается с ошибкой. Batch entry выполняет два прохода и затем полную validation.
- Добавлен `Tools/Impact Lab/Run Bootstrap Self-Check` для открытия `Bootstrap` и реального Play Mode перехода.

Domain gameplay-код, `ImpactData`, `IImpactReceiver`, `DeformableMesh`, оружие, projectile simulation, explosions, replay, цели, FPS player, HUD и benchmark на этапе 2 **не создавались**. Пустые domain-каталоги являются только согласованными границами будущих модулей, а не заглушками готовой функциональности.

## Фактический dependency graph этапа 2

| Assembly | Прямые project/package references | Ограничение |
|---|---|---|
| `ImpactLab.Runtime` | `Unity.TextMeshPro` | `autoReferenced: false`; нет Editor/Tests |
| `ImpactLab.Editor` | Runtime, Input System, uGUI, TextMeshPro | Editor only |
| `ImpactLab.Tests.EditMode` | Runtime, Editor, Unity test runner assemblies, NUnit | Editor only, `UNITY_INCLUDE_TESTS` |
| `ImpactLab.Tests.PlayMode` | Runtime, UnityEngine TestRunner, TextMeshPro, NUnit | `UNITY_INCLUDE_TESTS`; нет Editor reference |

Целевое доменное разбиение из `ARCHITECTURE.md` остаётся дальнейшей эволюцией. На этапе каркаса четыре aggregate assemblies исключают циклы и преждевременное дробление пустых модулей; решение зафиксировано как D-016.

## Проверки этапа 2

Все команды использовали Editor `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe` и project path `D:\Кеф`, без `-nographics`.

| Проверка | Результат | Артефакт |
|---|---|---|
| Baseline до изменений | import/compile exit code `0`; EditMode `0/0`; PlayMode `0/0` | `work/stage2/logs`, ранние XML в `work/stage2/tests` |
| Финальный setup | `RunBatch` выполнил два идемпотентных прохода и validation; Unity завершился кодом `0` | `work/stage2/logs/setup-pass-5.log` |
| Финальная компиляция | exit code `0`; `0` C# errors, `0` C# warnings, `0` unhandled exceptions/crashes/assertions | `work/stage2/logs/final-compile.log` |
| EditMode tests | `Passed`, total `6`, passed `6`, failed/skipped `0` | `work/stage2/tests/final-editmode.xml`, `work/stage2/logs/final-editmode.log` |
| PlayMode tests | `Passed`, total `2`, passed `2`, failed/skipped `0` | `work/stage2/tests/final-playmode.xml`, `work/stage2/logs/final-playmode.log` |
| Реальный GUI Play Mode | `Bootstrap` перешёл в `Polygon17`; service root виден в `DontDestroyOnLoad`; камера рендерит; зелёный `SYSTEM // READY` виден | `work/stage2/visual/bootstrap-self-check-final.png`, `work/stage2/logs/bootstrap-self-check-final.log` |
| Post-audit hardening setup | После усиления Cancel/ownership/Undo tool снова скомпилировался, выполнил два прохода и validation; `0` C# errors/warnings/exceptions/crashes/assertions; Unity записал return code `0`. Внешняя оболочка успела завершиться timeout 60 s уже на shutdown, поэтому результат подтверждён концом Unity log и отсутствием процесса. | `work/stage2/logs/post-audit-setup.log` |

EditMode suite проверяет загрузку runtime assembly, отсутствие Editor/Tests в player dependency graph, два прохода setup и открытие/сохранение каждой managed scene. PlayMode suite проверяет отклонение duplicate bootstrap и полный переход `Bootstrap → Polygon17` с persistent healthy service, активным TMP status label и созданной text geometry.

Финальные XML suites были получены до трёх post-audit изменений только в Editor tool: отказ от входа в Play Mode после Cancel, проверка ownership инфраструктуры и полный Undo для layer/tag. Runtime и тестовый код после XML не менялись; post-audit compile + `RunBatch` прошли. TestRunner намеренно не запускался повторно, чтобы после обнаружения KI-014 сознательно не обновлять внешний LocalLow-файл.

## Принятые решения этапа 2

- Четыре aggregate assemblies используются как минимальная фактическая граница каркаса; дальнейшее domain-разбиение выполняется вместе с реальным кодом и тестами, а не пустыми assembly islands.
- Scene/prefab YAML вручную не создаётся. Managed scenes формирует и валидирует идемпотентный Editor tool.
- Существующий Input Actions asset переиспользуется; новая input dependency или дублирующий actions asset не добавляется.
- TMP Essentials импортируются из официального установленного Unity package; package-файлы напрямую не меняются.
- `Polygon17` и `PerformanceLab` получают только минимальную camera/audio infrastructure, необходимую для открытия и визуальной проверки. Это не gameplay и не benchmark implementation.

## Известные ограничения и отклонения

- Git по-прежнему отсутствует; `git status` возвращает `fatal: not a git repository`. Инициализация Git без отдельного разрешения не выполнялась.
- Player build на этапе 2 не создавался; PlayMode tests выполнялись Editor runner, не standalone player.
- Performance budgets не измерялись: hot paths ещё не реализованы, поэтому заявления о 60 FPS/0 B GC не делаются.
- Batchmode продолжает писать прежние инфраструктурные TLS/licensing сообщения; финальные проектные логи не содержат новых compile/test errors.
- При первом GUI-открытии после официального TMP Essentials import Unity показал штатный URP material-upgrade prompt. После подтверждения проект повторно импортирован, скомпилирован и визуально проверен.
- Unity Test Framework, несмотря на явный `-testResults D:\Кеф\work\stage2\tests\...`, дополнительно обновил внутренний файл `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml`; интерактивный Editor сохранил layout в `C:\Users\GAGIK\AppData\Roaming\Unity\Editor-5.x\Preferences\Layouts\current\default-6000.dwlt`. Это Unity-owned записи вне обязательного корня и нарушение root-контракта. Внешние файлы не удалялись и не изменялись вручную, потому что операции вне `D:\Кеф` запрещены. Перед следующим автоматизированным test/GUI запуском требуется подобрать root-contained strategy либо получить отдельное решение пользователя. Детали — KI-014.

## Ручная проверка

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`.
2. Выполнить `Tools > Impact Lab > Setup Project` дважды; после каждого запуска в Hierarchy/Build Settings не должно появляться дубликатов.
3. Выполнить `Tools > Impact Lab > Run Bootstrap Self-Check`.
4. Убедиться, что активной становится `Polygon17`, в Hierarchy появляется `DontDestroyOnLoad`, а Game View показывает зелёный `SYSTEM // READY`.
5. Открыть `Window > General > Test Runner` и сверить 6 EditMode и 2 PlayMode tests. До решения KI-014 новый CLI-прогон PlayMode может снова записать промежуточный XML в LocalLow.

## Историческая передача после этапа 2

Проектный каркас готов к следующему **отдельно указанному номеру промпта**: assemblies компилируются, сцены существуют и открываются, setup идемпотентен, dependency graph и lifecycle bootstrap покрыты тестами. Самостоятельно начинать gameplay, mesh deformation, weapons, targets, explosions, replay или production-map запрещено. Перед будущим автоматизированным PlayMode-прогоном необходимо учитывать KI-014.

## Что завершено на этапе 3

- Создан `ART_BIBLE_RU.md`: зафиксирован цельный semi-realistic stylized URP-язык промышленного полигона у карьера, авторская планировка, координаты, sightlines, signage, материалы, тёплый боковой key, прохладный fill, туман/пыль, модульность и неизмеренные authoring guardrails.
- Создан `TARGET_MATRIX.md`: пять независимых target contracts — Wooden Gate, Basalt Boulder, Corrugated Steel Door, Concrete Jersey Barrier и Soft Target. Для каждой цели заданы реальные bounds, силуэт, Deformable/RigidVisual части, примерно 4–6 колец вершин в типичном радиусе, pivot/UV/normals/tangents/submeshes/scale, vertex range, collider proxy, уникальные VFX/decal/audio/debug и отдельный `DeformableShell` fallback.
- Создан `WEAPON_MATRIX.md`: четыре различимых weapon contracts — Pistol, Pump Shotgun, Bolt-Action Sniper и Single-Shot Grenade Launcher. Зафиксированы метрический масштаб, forward `+Z`, `ViewModelRoot`, `Muzzle`, `AimReference`, `ShellEject`, moving pivots, LOD/material/collider требования и отдельные projectile visuals.
- Создан `ASSET_REQUIREMENTS.md`: определены совместимые лицензии, запреты, root-contained staging, provenance schema, SHA-256/imported-file requirements, семь последовательных ворот приёмки, правила неизменяемых third-party sources и отдельных first-party derivatives.
- В `DECISIONS.md` добавлены D-020…D-024: авторский layout, независимые contracts целей, общий weapon socket/axis contract, отложенный выбор Soft Target и asset gate.
- В `KNOWN_ISSUES.md` область обновлена до этапа 3; KI-016 явно фиксирует, что параметры не измерены на конкретных моделях и Soft Target пока `Unresolved by design`.

На этапе 3 не создавались и не менялись C#-файлы, asmdef, сцены, prefab, материалы, mesh, textures, packages или ProjectSettings. Gameplay не реализовывался. Художественные ассеты не искались, не скачивались и не импортировались.

## Принятые решения этапа 3

- Рабочая система карты: `+Z` в направлении стрельбы, firing line `Z=0`, playable bounds `52 × 68 м`; target distances `12 / 28 / 46 м`.
- Canonical IDs следуют порядку ТЗ: `T01 Wood`, `T02 Basalt`, `T03 Steel`, `T04 Concrete`, `T05 Soft`. Пространственные station sockets именуются по роли/дистанции и не переопределяют target ID.
- Пять station sockets разнесены по силуэту и дистанции; blast cell отделена справа, replay console находится позади линии огня, quarry backdrop физически объясняет дальнюю границу.
- Визуальная целостность обеспечивается first-party layout, светом, signage и material reactions, а не случайным смешиванием паков.
- Один общий prefab с заменой mesh/material не удовлетворяет требованиям ни пяти целей, ни четырёх оружий.
- Soft Target выбирается между polymer road barrier и sandbags только после лицензионной и технической приёмки конкретных кандидатов.
- Все численные art/mesh/LOD guardrails являются предлагаемыми acceptance baselines. Фактические значения должны быть измерены после законного получения и Unity import.

## Проверки этапа 3

Этап изменяет только Markdown, поэтому Unity Editor и TestRunner намеренно не запускались. Причина — открытая KI-014: доступные Unity CLI/GUI paths создают Unity-owned файлы вне `D:\Кеф`, что противоречит обязательному root-контракту. Следовательно, на этапе 3 нет новых заявлений о чистой Console, визуальном качестве сцены или новом compile/test pass.

Последним фактическим подтверждением кода остаётся этап 2:

- `work/stage2/logs/post-audit-setup.log`: два setup passes и validation, Unity return code `0`, 0 C# errors/warnings и 0 exceptions/crashes/assertions;
- `work/stage2/tests/final-editmode.xml`: Passed `6/6`;
- `work/stage2/tests/final-playmode.xml`: Passed `2/2`.

Статические проверки текущего этапа:

| Команда / проверка | Результат |
|---|---|
| UTF-8 strict-read четырёх обязательных `.md`, проверка отсутствия U+FFFD, всех 5 target names, 4 weapon names, 4 sockets, зон карты, `4–6 колец вершин` и `DeformableShell` | `STATIC_CONTENT_ASSERTIONS=PASS` |
| `rg -n` по target/weapon/map vocabulary | Все обязательные термины найдены в соответствующих документах |
| Числовая проверка `h_max ≤ R_work_min / 4` для Wood по двум осям, Basalt, Steel, Concrete и обоих Soft-вариантов | `DENSITY_GATE=PASS`; минимально `4.00–4.67` rings при максимальном шаге |
| Проверка canonical ID mapping против порядка ТЗ и независимых spatial station names | `T01 Wood / T02 Basalt / T03 Steel / T04 Concrete / T05 Soft`; конфликтов ID нет |
| `Get-FileHash -Algorithm SHA256` для `ProjectVersion.txt` | `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`, без изменения |
| `Get-FileHash -Algorithm SHA256` для `Packages/manifest.json` | `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`, без изменения |
| `Get-FileHash -Algorithm SHA256` для `Packages/packages-lock.json` | `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`, без изменения |
| ThirdParty file count / `work/AssetStaging` | `0` / отсутствует: загрузок и import staging не было |
| Unity/Hub/PackageManager process count | `0` |
| Файлы `Assets` размером ≥ 10 MiB | `0` |
| `git -C D:\Кеф status --short` | `fatal: not a git repository`; существующие данные сохранены, Git не инициализирован |
| Сортировка `Assets/ImpactLab` по LastWriteTime | После начала этапа изменялись только семь Markdown-файлов в `Docs` |

Размеры и SHA-256 четырёх обязательных документов после content-проверки:

| Файл | Строк | Bytes | SHA-256 |
|---|---:|---:|---|
| `ART_BIBLE_RU.md` | 270 | 20 516 | `EBF9DF8AECA0C12E9717D851B0B654CC40EE73B12EC5F0DC7E0D2EAE6E5E57BC` |
| `ASSET_REQUIREMENTS.md` | 340 | 28 418 | `F46B550006AFC3DCA1A2F7EB4FD12405018DB0F10CB3CD2DD4CEAD2B3B3D9C56` |
| `TARGET_MATRIX.md` | 407 | 25 309 | `A454108B5D990867726E401B21EB03F366A3B120CF7C62F294DA87C9BCB36AC0` |
| `WEAPON_MATRIX.md` | 282 | 15 840 | `C03C45DC85A79090E3CA646DD211AD862B2CD28BEDCD065DAA8869AB580A84CC` |

Хэши относятся к финальному состоянию четырёх обязательных документов после устранения неоднозначности target IDs и математической проверки density gate; сами четыре файла после этого замера не менялись.

## Ручные действия этапа 3

- Ручных загрузок, входов на площадки, покупок и принятия лицензий не требовалось.
- Для проверки документации Unity не нужен: открыть четыре файла в `Assets/ImpactLab/Docs` и сверить layout, target и weapon matrices.
- Если пользователь всё же открывает проект в Unity, использовать Editor `6000.3.17f1`; новые Markdown assets должны появиться в Project view после импорта. Изменений Hierarchy, сцен и Game view от этапа 3 быть не должно.

## Ограничения этапа 3

- Ни одна модель или лицензия конкретного кандидата не исследована; provenance records пока отсутствуют.
- Размеры, vertex ranges, density, LOD, lighting и performance guardrails не измерены на фактическом контенте и не должны цитироваться как достигнутые показатели.
- Вариант Soft Target намеренно не выбран до лицензионно-технического сравнения.
- Визуальная сцена не обновлялась и не проверялась в Unity на этапе 3.
- Поскольку Unity не запускался, новые Markdown assets ещё не получили созданные Editor импорт-метаданные `.meta`; их должен создать следующий разрешённый Unity import.
- KI-014 остаётся открытой: следующий автоматизированный TestRunner/GUI запуск требует root-contained strategy либо отдельного решения пользователя.

## Следующий допустимый этап

Этап 3 готов. Следующий исследователь может без догадок искать конкретные роли по `ASSET_REQUIREMENTS.md`, `TARGET_MATRIX.md` и `WEAPON_MATRIX.md`, если это будет прямо предписано следующим пользовательским промптом. Самостоятельно начинать загрузки, gameplay, deformation, production-map assembly или другие крупные подсистемы запрещено.

## Что завершено на этапе 4

- Создан `ASSET_SHORTLIST.md` — актуальный на 2026-07-20 shortlist только по официальным страницам авторов и официальных площадок. На каждой реально открытой карточке заново проверена заявленная лицензия и открыт соответствующий license URL.
- Для каждой из пяти целей записано по три кандидата (`15` stable target IDs). Для каждой позиции указаны exact title/author/source/license, опубликованные formats/size либо честное `не опубликовано`, art fit, вероятная пригодность topology, обязательность remesh/`DeformableShell`, code/package uncertainty, возможность company transfer/public repository, конкретный риск и fallback.
- Зафиксированы два независимых оружейных pack-кандидата: Quaternius `Ultimate Guns Pack / 50+ LowPoly Guns` как Recommended visual donor и Drummyfish `Oldschool AFPS Weapons` как Conditional category fallback.
- Расхождение Quaternius `40` против `50+` отмечено как одна pack lineage, которую должен разрешить будущий archive manifest. Pistol/shotgun/sniper подтверждены только как общие категории. Наличие grenade launcher у Quaternius **не заявлено**.
- Для требуемого Single-Shot Grenade Launcher утверждён только безопасный путь: явно first-party break-action kitbash из отдельно Approved CC0-компонентов. Drummyfish перечисляет grenade launcher, но не подтверждает single-shot mechanism; pump shotgun и bolt-action sniper тоже требуют будущей проверки/переработки.
- Зафиксированы два малых environment kit: Kenney `Factory Kit v3` как основной donor промышленного оборудования и `City Kit (Industrial) v1` как дополнительный donor building shells. Готовая карта не выбиралась; весь Polygon 17 layout, quarry, stand, replay console и signage остаются first-party.
- Записаны 8 PBR material candidates, 2 optional quarry HDRI, 2 OFL UI fonts и 5 audio candidates. Maps, font files и audio должны импортироваться выборочно после отдельного gate, а не целыми библиотеками.
- Проверены границы Unity Asset Store EULA. Asset Store оставлен только reserve: обычная Standard EULA не подходит для публичного source repository с доступными raw asset files; передачу отдельной компании нельзя основывать на личной лицензии исполнителя.
- Explicit reject policy охватывает ripped/NC/ND/editorial/unknown-license content, mirrors, EXE/MSI downloaders, готовые карты, чужие demo projects/shaders и raw Asset Store files в public repository.

Этап 4 изменяет только два Markdown-документа: создан `ASSET_SHORTLIST.md` и дополнен этот `PROJECT_STATE.md`. Не менялись C#, asmdef, scenes, prefabs, meshes, materials, textures, audio, fonts, packages или ProjectSettings. Ничего не скачивалось, не распаковывалось и не импортировалось; `Assets/ImpactLab/Art/ThirdParty` остаётся пустым, `work/AssetStaging` отсутствует.

## Решения этапа 4

- Все найденные позиции имеют статус `Candidate`, даже если помечены **Recommended**. `Approved` возможен только после отдельного download/provenance/archive/import gate.
- Ни один source mesh не признан готовым для runtime deformation. Каждая цель получает first-party `DeformableShell`/равномерный remesh; рамам, петлям, крепежу и декору отводится роль `RigidVisual`.
- Recommended target donors: `t01-ph-large-castle-door`, `t02-ph-boulder-01`, `t03-ph-rollershutter-door`, `t04-ph-concrete-road-barrier`, `t05-pp-sack-trench`. У каждого сохранён обязательный technical fallback; ни один из них не должен импортироваться без inspection.
- Soft Target предварительно направлен в sandbag route через CC0 `Sack Trench`, потому что его licensed silhouette яснее. Это не окончательное production-утверждение: polymer route остаётся fallback до archive/mesh comparison.
- Для Unity предпочтителен FBX и обычные PBR maps. Наличие glTF/GLB не является основанием добавлять importer dependency. Чужие scripts, DLL, shaders, Unity packages и demo scenes не импортируются автоматически.
- Poly Haven/ambientCG downloadable assets и Kenney/Quaternius game assets допускают company transfer/public repository по CC0; Poly Haven web previews/site metadata не являются asset payload. Единственный CC BY candidate требует полноценной атрибуции и change notice.
- Rajdhani выбран для technical headings/signage, Inter — для body/HUD; до импорта необходимо проверить Cyrillic glyph coverage и TMP atlas behavior.
- `Quarry 01` выбран только как optional HDRI candidate; Directional Light должен совпадать с HDRI sun direction либо HDRI используется только для ambient/reflections.

## Проверки этапа 4

Unity Editor и TestRunner намеренно не запускались: этап является web/documentation-only, gameplay/content import отсутствуют, а KI-014 по-прежнему запрещает известные Unity paths, создающие Unity-owned записи вне `D:\Кеф`. Поэтому на этапе 4 нет новых утверждений о Console, scene visuals, compile pass или test pass.

Последний фактический code baseline не изменился и остаётся этапом 2:

- `work/stage2/logs/post-audit-setup.log`: два setup passes и validation, Unity return code `0`, 0 C# errors/warnings и 0 exceptions/crashes/assertions;
- `work/stage2/tests/final-editmode.xml`: Passed `6/6`;
- `work/stage2/tests/final-playmode.xml`: Passed `2/2`.

Статические и workspace-проверки текущего этапа:

| Команда / проверка | Результат |
|---|---|
| Strict UTF-8 decode `ASSET_SHORTLIST.md`, required-ID/phrase assertions, URL count | `STATIC_CONTENT_ASSERTIONS=PASS`; `23` ключевых IDs, `15` unique target candidate IDs, `60` official/license URL occurrences |
| `rg -n "drive\\.google|mega\\.nz|mediafire\\.com|assetstore\\.unity\\.com/packages|\\.exe\\)|\\.msi\\)" Assets/ImpactLab/Docs/ASSET_SHORTLIST.md` | `FORBIDDEN_SOURCE_URLS=0` |
| `Get-FileHash -Algorithm SHA256 Assets/ImpactLab/Docs/ASSET_SHORTLIST.md` | `5114CA85FB2B12EC8710FE69A7A825C7F577E7B6BB5EDDFA85FFA15A472E3C9C`; `188` lines, `41 625` bytes |
| `Get-FileHash -Algorithm SHA256 ProjectSettings/ProjectVersion.txt` | `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`, без изменения |
| `Get-FileHash -Algorithm SHA256 Packages/manifest.json` | `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`, без изменения |
| `Get-FileHash -Algorithm SHA256 Packages/packages-lock.json` | `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`, без изменения |
| SHA-256 `ART_BIBLE_RU.md`, `ASSET_REQUIREMENTS.md`, `TARGET_MATRIX.md`, `WEAPON_MATRIX.md` | Совпадают с финальными hashes этапа 3; исходное ТЗ/матрицы не менялись |
| ThirdParty file count / `work/AssetStaging` | `0` / `absent`: download/import не выполнялись |
| Unity/Hub/PackageManager process count | `0` |
| Файлы `Assets` размером ≥ 10 MiB | `0` |
| `git -C D:\Кеф status --short` | exit `128`, `fatal: not a git repository`; Git не инициализировался, существующие данные сохранены |

## Ручная проверка этапа 4

1. Открыть `Assets/ImpactLab/Docs/ASSET_SHORTLIST.md` обычным Markdown viewer; Unity для проверки результата не нужен.
2. Сверить раздел 17: у пяти целей, weapons, environment, PBR, HDRI, fonts и audio есть Recommended решение и fallback/ограничение.
3. Перейти по source и license links интересующего кандидата. До отдельного следующего промпта не нажимать Download и не переносить файлы в `Assets`.
4. Для Quaternius убедиться, что документ не заявляет наличие grenade launcher; для Drummyfish — что общая категория не выдана за single-shot production model.
5. Если проект всё же открывается в Unity, использовать только Editor `6000.3.17f1`; от этапа 4 не должно быть изменений Hierarchy/Game View. Новый Markdown может получить Unity-generated `.meta`, но сам Unity в рамках этапа не запускался.

## Ограничения и риски этапа 4

- Архивы не скачивались: SHA-256, точные manifests, executable/script/DLL/shader content, embedded licenses, model units, UV/submeshes, normals/tangents, pivots и importer warnings неизвестны.
- Некоторые страницы не публикуют размер или pack-specific formats; эти поля намеренно оставлены `не опубликовано`. Размеры Poly Haven относятся к payload, выбранному на странице во время проверки, а не к гарантированному будущему архиву.
- Triangle counts и topology estimates по web-карточке не заменяют mesh inspection. Все target meshes требуют first-party shell/remesh; performance и memory цифры ещё не измеряются.
- `Basalt` пока означает художественный basalt-style: карточки rock models не подтверждают геологический состав.
- Soft Target route предварительный; Plastic Barrier platform metadata выглядит противоречиво и требует особой проверки.
- Audio не прослушивалось и не анализировалось; material coverage, clipping, loudness и вариативность неизвестны.
- Font glyph coverage/TMP import не проверялись; Rajdhani может потребовать Inter fallback для русского текста.
- Лицензионные выводы являются производственным due-diligence, не юридической консультацией. CC0 не очищает trademarks/patents/privacy rights; weapon names/markings должны быть вымышленными.
- Unity не запускался, поэтому `ASSET_SHORTLIST.md` ещё не получил Unity-generated `.meta`; Console и visual state на этапе 4 не проверялись.
- KI-014 остаётся открытой, Git отсутствует.

## Следующий допустимый этап после этапа 4

Этап 4 готов. Проект готов к **следующему отдельно указанному номеру промпта** без догадок: shortlist имеет stable IDs, источники, лицензии, риски и fallbacks. Следующий asset-acquisition этап, если он будет явно запрошен, должен начать с одного утверждённого небольшого batch в `D:\Кеф\work\AssetStaging`, затем зафиксировать SHA-256, license/notice и полный inventory до любого selective import.

Самостоятельно начинать download, asset import, gameplay, deformation, weapons, targets, production-map assembly или другие крупные подсистемы запрещено.

## Что выполнено на этапе 5

- Завершены все `19` Recommended ID: `17` CC0 и два staged-only OFL 1.1 font ID. Директива пользователя завершить readiness трактована как разрешение получить оба Recommended font source; Conditional/fallback ID не использовались.
- Создана изолированная staging-зона `D:\Кеф\work\vendor_staging`. В `Assets` не скопирован ни один mesh, texture, audio, font, archive, shader, script или package.
- С официальных страниц/endpoints получены source/license/API evidence, requested/final URLs, дата, размеры и hashes. `50` payloads занимают `134 092 000` bytes.
- `t05-pp-sack-trench` разрешён через официальный анонимный Poly Pizza author-bundle flow: exact `SackTrench.fbx` найден внутри Toon Shooter Game Kit, bundle ZIP безопасно проинспектирован и распакован без reCAPTCHA bypass.
- `wpn-qtr-ultimate-guns-2019` разрешён через публичную Drive-distribution, на которую напрямую ведёт сайт Quaternius. Получены только `Pistol_1.fbx`, `Shotgun_1.fbx`, `SniperRifle_1.fbx`, `Shotgun_ShortStock.fbx` и author `License.txt`; grenade launcher в полном 40-file FBX inventory отсутствует.
- Rajdhani Regular/SemiBold и Inter variable TTF получены из официального `google/fonts` repository вместе с `OFL.txt` и metadata. Проверка cmap показала: Rajdhani — только Latin signage, Inter — русский/Latin HUD.
- Безопасно распакованы `6` ZIP. Для каждого до извлечения выполнены path resolution, traversal/root/drive/colon/escape checks, symlink/reparse detection, case-insensitive collision check и extension/category inventory.
- Обнаружены `10` Kenney `.url`; они остались только внутри immutable ZIP и не извлечены. Vendor code, DLL, shaders, packages, package manifests, nested archives и executables не обнаружены.
- First-party audit tool расширен DirectFiles signature/SHA gate, expected length/SHA gate для новых ZIP, byte-for-byte сверкой уже извлечённых файлов с ZIP entries, запретом лишних файлов в extract root и защитой от reuse после изменения manifest URL.
- Обновлены `STAGING_AUDIT.md` и `THIRD_PARTY_ASSETS.md`; полный machine-readable источник истины — `work/vendor_staging/_reports/stage5_audit.json`.

## Результаты этапа 5 по ID

| Статус | Количество | ID |
|---|---:|---|
| `StagedSafeDirectFiles` | 13 | четыре Poly Haven target donors, weapon donor subset, Rajdhani, Inter, пять PBR map sets и Quarry HDRI |
| `StagedSafeExtracted` | 6 | `t05-pp-sack-trench`, два Kenney environment kits, ambientCG Plastic010, два Kenney audio packs |
| Blocked / manual / failed | 0 | — |

## Решения этапа 5

- Staging status не равен production approval. Vendor originals остаются неизменными; любые URP mask/smoothness conversions, remesh, `DeformableShell`, material instances, prefabs и notices создаются позже как first-party derivatives.
- Poly Haven target FBX используются только как visual/bake donors. Ни один не признан готовым runtime-deformable mesh.
- `SackTrench.fbx` также только silhouette donor: его `7 168` triangulated faces и отсутствие UV не доказывают нужную равномерность; first-party shell/collider обязательны.
- Quaternius FBX не содержат external texture dependency, но scale, +Z, pivots, material import и moving-part separation проверяются только в Unity. `Shotgun_ShortStock.fbx` не является grenade launcher; Single-Shot GL остаётся явно first-party kitbash.
- Rajdhani запрещён для русского текста из-за отсутствия Cyrillic glyphs. Inter назначен источником русского UI, но variable-TTF/TMP import ещё не подтверждён.
- Poly Haven ARM maps требуют first-party channel repack/inversion для URP/Lit; Plastic010 roughness требует smoothness conversion. Исходные карты не редактируются.
- Для Kenney импортируется только FBX-представление выбранных модулей. Factory Kit не превращается в готовую карту; City Kit используется только как недоступный background без gameplay colliders.
- Audio filename-based selection не считается художественным approval. До import/mapping обязателен audition; текущий Impact Sounds pack не закрывает explosion и weapon SFX.
- `.url` допускаются только внутри неизменного provenance ZIP и никогда не извлекаются/не запускаются.
- Для нестабильного системного DNS использовался first-party fallback через `dns.google` A-record и `curl --resolve`, сохраняя официальный HTTPS URL/SNI. Проверка сертификата не отключалась; `--ssl-revoke-best-effort` использовался только при недоступном Windows revocation server.

## Проверки этапа 5

Финальный first-party audit tool:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\Кеф\work\vendor_staging\tools\Invoke-Stage5VendorAudit.ps1" -ManifestPath "D:\Кеф\work\vendor_staging\tools\stage5_manifest.json"
```

Результат: exit code `0`; `13 StagedSafeDirectFiles`, `6 StagedSafeExtracted`, blockers `0`.

Независимая read-only перепроверка всех отчётов и bytes:

| Проверка | Результат |
|---|---|
| Retrieval records | `121/121` существуют; пересчитанные SHA-256, MD5 и length совпадают, mismatch `0` |
| Payloads | `50`, `134 092 000` bytes; missing hash/final URL `0`, integrity mismatch `0` |
| ZIP | `6` ZIP, `1 270` entries; unsafe path/symlink/reparse/case collision `0` |
| Извлечённые файлы | `1 178/1 178` hash/length совпадают; missing/unreported `0` |
| Direct signatures | `12/12` exact weapon/font files имеют ожидаемые FBX/TTF/text signatures; mismatch `0` |
| Final read-only closeout | `PASS`; documented report hash совпадает, missing retrievals `0`, expected-SHA mismatch `0`, extracted code/nested archive/URL `0`, `.part` `0`, manual inbox files `0`, files в `Assets/ImpactLab/Art/ThirdParty` `0` |
| Блокирующие категории | executable/script/DLL/Unity code/package/shader/package manifest/nested archive: `0` |
| Исключения | `10` `.url` inventory entries; extracted `.url` `0` |
| Остатки/граница | `.part` files `0`; paths outside `D:\Кеф` `0`; `Assets/ImpactLab/Art/ThirdParty` files `0` |
| Global report | SHA-256 `f4623cac1e5ee3ea4981693ec1c18bb4349207bc6b5332bd24348681d576b1b8` |
| Project configuration | `ProjectVersion.txt`, `manifest.json`, `packages-lock.json` hashes совпадают с этапом 4 |
| Git | `git -C D:\Кеф status --short` → exit `128`, `fatal: not a git repository`; Git не инициализирован |

`121/121` retrieval rows финального idempotent rerun повторно использовали локальные bytes и поэтому не содержат повторных HTTP headers/response date/content type; requested/final URL, `RetrievedUtc`, size, SHA-256 и MD5 сохранены. Это provenance-metadata caveat, не content-integrity mismatch.

Unity Editor на этапе 5 **не запускался**: asset import, C#, asmdef, scenes, prefabs, packages и ProjectSettings не менялись, а KI-014 запрещает известный Unity path, создающий Unity-owned записи вне `D:\Кеф`. Поэтому новые утверждения о Console, ModelImporter, visual quality или tests не делаются. Последний фактический code baseline остаётся этапом 2: EditMode `6/6`, PlayMode `2/2`, setup/compile return code `0`.

## Ручные действия для завершения этапа 5

Не требуются. `manual_inbox` пуст, download-blocker закрыты официальными неинтерактивными endpoints. До следующего отдельного промпта ничего из staging не импортировать.

## Ограничения и риски этапа 5

- Unity ModelImporter ещё не проверил scale, +Z, pivots, UV, normals, tangents, submeshes, bounds, animation или vertex/triangle counts.
- Audio не прослушано; loudness/clipping/material fit неизвестны.
- Runtime mesh density/topology не проверена; first-party target shell/remesh обязателен.
- Rajdhani не содержит кириллицу; Inter variable TTF требует реальной TMP import/rasterization проверки.
- Weapon/explosion SFX не staged: соответствующие shortlist позиции были Conditional/non-Recommended и не разрешались автоматически.
- Kenney kits low-poly и atlas-based; semi-realistic stylized look требует first-party layout, URP materials, lighting, signage и grime.
- HDRI alignment/memory и будущие texture import settings не измерялись.
- KI-014 и отсутствие Git остаются открытыми.

## Следующий допустимый этап после этапа 5

Этап 5 закрыт, и проект **готов к следующему номеру промпта**. Следующий допустимый gate — контролируемый selective import exact файлов из `STAGING_AUDIT.md`, создание локальных notices и first-party derivatives, затем Unity ModelImporter/TMP/audio/visual validation.

Самостоятельно начинать asset import, gameplay, deformation, weapon implementation, target prefabs или production-map assembly без следующего промпта запрещено.

## Что выполнено на этапе 6

- В `Assets/ImpactLab/Art/ThirdParty` selective-imported ровно `87` файлов из Stage 5 allowlist: `30 FBX`, `30 JPG`, `2 PNG`, `1 EXR`, `21 OGG`, `3 TTF`. Полные packs, лишние форматы, vendor code, DLL, shaders, packages, executables и demo content не переносились.
- В `Assets/ImpactLab/Docs/Licenses` размещены точные `13` license/notice copies. Реестр `THIRD_PARTY_ASSETS.md` обновлён всеми обязательными полями для `19` Internal ID.
- Vendor bytes после всех Unity операций совпадают с source audit: `100/100` payload+notice hashes/length совпали, mismatch `0`. Unity создавал только `.meta`/import settings; vendor source-файлы не редактировались.
- Все `30` FBX получили безопасный ModelImporter contract: meter/file units, baked axis conversion, no animation/rig/blendshape/camera/light/constraints/visibility/generated LOD/generated collider, no material import, final `Read/Write=false`.
- Все texture/audio importer roles зафиксированы и покрыты EditMode tests. BaseColor/colormap — sRGB; NormalGL — NormalMap/linear; ARM/Roughness/EXR — linear; OGG — Vorbis `0.75`, CompressedInMemory.
- Созданы отдельные first-party derivatives: `7` target Mesh assets, `6` weapon/launcher-kitbash Mesh assets и `9` URP/Lit materials. Vendor FBX временно становился readable только внутри guarded copy operation и гарантированно возвращался в unreadable state.
- Созданы clean prefab candidates без runtime logic:
  - targets: Wooden Gate, Basalt Boulder, Corrugated Steel Door, Concrete Jersey Barrier, Soft/Sandbag Target;
  - weapons: Pistol, Pump Shotgun, Bolt-Action Sniper, explicit Grenade Launcher donor-kitbash candidate.
- Target hierarchy разделена на `RigidVisual`, `DeformableCandidate`, `CollisionProxy`; collision proxy содержит только primitive/compound colliders, `MeshCollider` отсутствует, deformable objects не Static.
- Weapon root и `ViewModelRoot` имеют identity transforms; geometry запечена вдоль `+Z`, обязательные пустые anchors `Muzzle`, `AimReference`, `ShellEject` присутствуют. Four-way mesh signatures уникальны.
- Editor setup idempotent: повторные полные runs обновляют те же assets/prefabs без duplicate hierarchy и завершаются `CANDIDATE_BUILD=PASS`.
- Реальный URP visual QA выполнен batch-rendered Camera через PreviewScene culling mask. Превью всех пяти целей и четырёх оружий открыты и просмотрены; missing materials/pink/error shaders в candidates `0`.
- Создан `ASSET_IMPORT_REPORT.md` с exact import, importer policies, actual bounds/vertices, visual/test evidence и ограничениями.

## Решения этапа 6

- Только будущие deform donors Wooden Gate leaves и Boulder LOD3 остаются CPU-readable first-party Mesh. Vendor meshes, weapon derivatives и rigid references unreadable.
- `TGT_WoodenGate_Candidate` честно содержит два source leaf donors, не выдаётся за финальные семь board shells. Production shell/retopology обязателен.
- Boulder использует только `boulder_01_LOD3`; остальные LOD не инстанцируются и `LODGroup` не создаётся.
- Roller Shutter использует только clean mesh, graffiti sibling исключён. Его `DeformableCandidate` пуст до procedural corrugated shell.
- Concrete использует только LOD1 как rigid source reference. Source density ниже target contract, поэтому deform shell обязателен.
- Sack Trench использует только rigid silhouette reference; individual bag shells и UV ещё не созданы.
- `Shotgun_ShortStock` не переименован в vendor grenade launcher: first-party open tube/chunky breech явно образуют donor-kitbash candidate. Финальный hard-surface/moving-breech authoring остаётся будущим этапом.
- Vendor ARM/Roughness не интерпретируются молча как URP mask. First-party repack/inversion выполняется только на отдельном материальном этапе.
- TMP atlas, audio audition, HDRI scene assignment, projectile visuals и runtime/gameplay не входят в этап 6.
- KI-014 смягчён для batch runs: `-perfTestResults` и `-giCustomCacheLocation`, а также child environment/temp paths направлены внутрь `D:\Кеф`. Потенциальный Windows `persistentDataPath` остаётся внешним, но canary/full tests не изменили внешние legacy files.

## Проверки этапа 6

| Проверка | Команда / артефакт | Результат |
|---|---|---|
| Selective copy | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\Кеф\work\stage6\tools\Invoke-Stage6SelectiveImport.ps1 -ManifestPath D:\Кеф\work\stage6\tools\stage6_selective_import.json` | `STAGE6_SELECTIVE_IMPORT=PASS`; content `87`, licenses `13`, copied `84`, reused-identical `16` |
| Root-contained Unity probe | `ProbeWritableLocationsBatch` + explicit GI/perf/env redirects | exit `0`; `allActualStage6WritesContained=true` |
| Candidate build/import | `ImpactLab.Editor.ImpactLabStage6CandidateBuilder.BuildCandidateAssetsBatch` | final repeat exit `0`; `IMPORT_BASELINE=PASS`, `CANDIDATE_BUILD=PASS` |
| Visual validation | `work/stage6/reports/stage6_targets.png`, `stage6_weapons.png` | 9 candidates visible; missing/pink/error shaders `0` |
| EditMode canary | exact Stage 6 payload test | Passed `1/1`; external legacy TestResults/layout/GI cache unchanged |
| Full EditMode | `-runTests -testPlatform EditMode` | Final Passed `11/11`, failed `0`, skipped `0`, duration `4.511 s`; UV0/tangent/topology assertions included |
| Full PlayMode | `-runTests -testPlatform PlayMode` | Passed `2/2`, failed `0`, skipped `0`, duration `0.538 s` |
| Vendor integrity after Unity | `work/stage6/reports/vendor_integrity_after_unity.json` | `100/100 Match`, mismatch `0` |
| Project/package hashes | ProjectVersion/manifest/lock | совпадают с baseline; Editor/URP/packages не обновлялись |
| Compile/import error scan | final build + EditMode + PlayMode logs | `0` C# errors, compiler failures, import errors, null/missing-reference exceptions |
| Git | `git -C D:\Кеф status --short` | exit `128`, repository отсутствует; Git не инициализирован |

В логах остаются неблокирующие сообщения окружения Unity Licensing/TLS и D3D12 info queue. Все фактические build/test processes завершились кодом `0`, но Console поэтому нельзя буквально назвать абсолютно пустой.

## Ручная проверка этапа 6

1. Открыть проект только Editor `6000.3.17f1` из `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`.
2. В Project Browser открыть `Assets/ImpactLab/Prefabs/Targets`; последовательно открыть пять prefabs в Prefab Mode и проверить три root groups, scale `(1,1,1)`, видимый Mesh и primitive `CollisionProxy`.
3. Открыть `Assets/ImpactLab/Prefabs/Weapons`; у четырёх prefabs включить transform gizmo и подтвердить: body/bore идут по blue `+Z`, `Muzzle` находится впереди, `AimReference` на sight line, `ShellEject` у port/breech.
4. У `WPN_GrenadeLauncher_DonorCandidate` убедиться, что крупный first-party open barrel и orange breech читаются как kitbash; не считать moving parts готовыми.
5. Открыть `work/stage6/reports/stage6_targets.png` и `stage6_weapons.png` для сравнения silhouettes/relative scale. В Console отфильтровать project/import errors; не путать известные Licensing/TLS environment messages с asset failures.

## Ограничения и риски этапа 6

- Production deformation geometry не готова у T01/T03/T04/T05; T02 ещё требует density/adjacency validation. Наличие prefab не означает готовый `DeformableMesh`.
- T01 leaves дают `9 900` deform vertices и не соответствуют семи независимым board shells. T03 имеет `670`, T04 LOD1 `6 454`, T05 `3 612` source vertices — ниже/вне их production contracts.
- Source Sack Trench не имеет UV; individual bag runtime ownership/replay tracks не решены.
- Weapon moving parts не отделены; Pistol/Sniper имеют по `5` submeshes против hard max `4`. Anchor placement измерено/проверено на candidate level, но close-up hand/grip authoring ещё нужен.
- First-party launcher kitbash — честный технический candidate, не финальный production model.
- ARM/smoothness conversions, TMP atlases, audio audition и HDRI/scene lighting integration не сделаны.
- Runtime performance, mesh upload, collider recook, replay memory и GC budgets на этапе 6 не измерялись.
- Git отсутствует. Интерактивный Unity может записать layout вне root; строгие автоматизированные проверки используют только зафиксированный batch contract.

## Следующий допустимый этап после этапа 6

Этап 6 закрыт, проект готов к **следующему отдельно указанному номеру промпта**. Для будущего topology/deformation authoring доступны exact source donors, first-party candidate bounds, readable-isolation и автоматические gates; исследователю не надо угадывать выбор LOD, статус shell или лицензию.

Самостоятельно начинать runtime deformation, projectile/weapon gameplay, production-map assembly, replay или следующий крупный content-authoring этап запрещено.

## Что выполнено на этапе 7

- Созданы `DeformationMeshBakerWindow` и общий editor-only `DeformationMeshAnalysis`. Они показывают vertex/triangle/submesh counts, meter bounds, mean/median/max geometric edge, conservative/typical ring estimates, coincident/duplicate vertices, UV seams, hard-normal splits, degenerates, boundary/non-manifold edges, readability, renderer/static/scale diagnostics и относительные normal/collider work units.
- Создан runtime-safe data container `ImpactLab.Deformation.DeformationMeshBakeData`. Он хранит authoring metadata и displacement groups через кэшированные read-only views; authoring setter компилируется только в Editor и отсутствует в player. Контейнер не выполняет runtime deformation и не меняет Mesh.
- Создан idempotent `ImpactLabStage7TargetBuilder`. Один invocation выполняет два внутренних passes, сохраняет те же GUID и hierarchy и проверяет hashes пяти vendor FBX до/после.
- В `Assets/ImpactLab/Art/FirstParty/GeneratedMeshes` создано `35` `.asset`: `16` readable shell Mesh, `16` BakeData assets и `3` rigid helper Mesh. У T05 каждая из 12 мешочных оболочек имеет собственные Mesh и BakeData. Vendor/source FBX и их importer settings builder не изменяет.
- Пять существующих target prefab paths сохранены для сохранения GUID. Исторический filename suffix `_Candidate` остаётся, но prefab contents заменены production-authoring hierarchy:

```text
TargetRoot
  RigidVisual
  DeformableShell
  CollisionProxy
  VFXAnchors
```

- Все deformable transforms имеют scale `(1,1,1)`, non-Static, используют `MeshFilter + MeshRenderer`; `SkinnedMeshRenderer` и `MeshCollider` отсутствуют. T01–T04 используют один renderer под владельцем `DeformableShell`; у T05 владелец renderer-free, а `Bag_01`–`Bag_12` являются 12 независимыми shell children. Primitive collider counts: T01 `10`, T02 `3`, T03 `5`, T04 `3`, T05 `3`; три course colliders T05 имеют размер `1.64 × 0.30 × 0.62 м` и центры по Y `0.145 / 0.435 / 0.725 м`. Новый EditMode test проверяет containment каждого bag bounds соответствующим course collider.
- Displacement groups построены с epsilon `0.00001 м` методом complete-link: новая вершина входит в группу, только если находится в пределах epsilon от каждого её участника. Это блокирует transitive-chain merge; совпадающие seam/hard-edge positions двигаются вместе без сварки indices, UV или normals.
- Topology audit считает non-manifold не только для рёбер с incidence `> 2`, но и для пары граней, использующих ребро в одном направлении; отдельная fan-connectivity проверка выявляет bow-tie vertices.
- Создан подробный `Assets/ImpactLab/Docs/MESH_READINESS_REPORT.md` и machine report `work/stage7/reports/mesh_readiness.json`.
- Добавлены EditMode fixtures для точных grid metrics, UV/hard-normal seams, degenerate/non-manifold topology, scale diagnostics, deterministic group coverage, clone displacement, BakeData fingerprint, prefab contracts и exact source FBX/`.meta` hashes.

Runtime impact pipeline, actual vertex displacement, per-instance Mesh copy, normal solver, restore/replay, projectiles, weapons и runtime collider policy в этап 7 не входят.

## Решения этапа 7

- Sparse/неподходящие source meshes не подключаются к будущему runtime. Все рабочие поверхности — отдельные first-party derivatives; original models остаются reference/provenance assets.
- T01 построен как семь closed board islands с направленной сеткой: `30 мм` поперёк при `R=0.14 м` (`4.67` rings) и `53.125 мм` вдоль при `R=0.28 м` (`5.27` rings). Один круговой scalar estimate не используется как ложный FAIL для elliptical profile.
- T02 использует детерминированную asymmetric first-party shell, а не неаудированный vendor LOD. Текущая оболочка имеет `6 144` vertices, `11 532` triangles и typical ring estimate `5.90`; UV сохраняется как first-party projection с отдельным задокументированным визуальным компромиссом.
- T03 имеет реальную corrugated geometry; sampling поперёк волн намеренно плотнее, а по рабочему coarse direction даёт `4.71–5.00` rings.
- T04 — parametric Jersey working strip с отдельными rigid end plates. `156` open boundary edges находятся на закрытых торцах вне разрешённой hit zone; non-manifold `0`.
- T05 — 12 независимых rounded bag shell children: каждый имеет `486` vertices, `768` triangles, собственные Mesh/BakeData и должен получить отдельный runtime bake/replay track. Aggregate — `5 832` vertices, `9 216` triangles и `12` submeshes; общий bounds `1.521 × 0.870 × 0.560 м`.
- Normal/collider cost публикуется только как относительные work units, не как выдуманные milliseconds. Фактические runtime budgets будут измеряться Profiler после появления runtime pipeline.

## Target readiness этапа 7

| ID | Shell vertices / triangles | Rings audit | Topology | Статус |
|---|---:|---:|---|---|
| T01 Wooden Gate | `5 334 / 8 288` | generic `2.50 / 3.76`; directional `4.67 / 5.27` | degenerate `0`, non-manifold `0`, boundary `0` | PASS directional |
| T02 Basalt Boulder | `6 144 / 11 532` | `2.83 / 5.90` | degenerate `0`, non-manifold `0`, boundary `0` | PASS |
| T03 Corrugated Steel | `8 704 / 8 444` | `4.71 / 5.00` | degenerate `0`, non-manifold `0`, boundary `0` | PASS |
| T04 Concrete Jersey | `8 342 / 14 976` | `4.71 / 6.49` | degenerate `0`, non-manifold `0`, intentional boundary `156` | PASS WITH DENSE MEDIAN |
| T05 Sandbag Wall | aggregate `5 832 / 9 216` (`12 × 486 / 768`) | `2.97 / 6.29` | degenerate `0`, non-manifold `0`, boundary `0` | PASS; independent tracks |

Полные bounds, edge metrics, displacement/seam counts, fingerprints, source hashes и ограничения находятся в `MESH_READINESS_REPORT.md`.

## Проверки этапа 7

Все Unity processes использовали Editor `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, exact project root `D:\Кеф`, root-contained environment/temp/GI/test/log paths, `Start-Process -Wait` и **не** использовали `-nographics`.

| Проверка | Артефакт / команда | Результат |
|---|---|---|
| Baseline compile | `work/stage7/logs/baseline-compile.log` | exit `0`; Stage 6 baseline не сломан до изменений |
| Baseline EditMode | `work/stage7/tests/baseline-editmode.xml` | Passed `11/11` |
| Production build 1 | `ImpactLab.Editor.ImpactLabStage7TargetBuilder.BuildProductionTargetsBatch`; `stage7-build-1.log` | exit `0`; два внутренних idempotence passes |
| Production build 8 / visual | тот же method; `stage7-build-8-visual-final.log` | exit `0`; актуальная геометрия и CollisionProxy сформированы; preview ortho `3.85`, gate не обрезан |
| Production build 9 / independent idempotence | тот же method; `stage7-build-9-idempotence-final.log` | exit `0`; manifest SHA `f0dbea46a5d6102bd937c2e832c6bfe3dc6fe6f850276d099c6ef044bc397589` |
| Independent output preservation | hashes 35 generated `.asset`, 40 generated asset/folder `.meta`, 5 target prefabs и 5 prefab `.meta` после build 8 и build 9 | `85/85` byte-identical |
| Production build 3 / donor-before audit | тот же method; `stage7-build-3-before-audit.log` | exit `0`; два внутренних passes; 6 donor/reference meshes audited read-only; manifest unchanged |
| Standalone compile/import | `work/stage7/logs/stage7-compile-1.log` | exit `0` |
| EditMode post-collider | `work/stage7/tests/stage7-editmode-post-collider.xml` | Passed `24/24`, failed `0`, skipped `0`, duration `4.5113614 s`; включает per-course/per-bag containment test, но не является финальной post-doc проверкой |
| PlayMode, до последней collider patch | `work/stage7/tests/stage7-playmode-final.xml` | Passed `2/2`, failed `0`, skipped `0`, duration `0.5067934 s`; это не финальная post-doc проверка |
| Source preservation | пять before/after SHA-256 pairs в `mesh_readiness.json` | все unchanged; EditMode также проверил exact source `.meta` hashes и unreadable importers |
| Error scan | `stage7-build-8-visual-final.log`, `stage7-build-9-idempotence-final.log`, post-collider EditMode и PlayMode logs | `0` compiler/import/null/missing-reference errors |
| Visual QA | `stage7_targets_front.png`, `stage7_targets_oblique.png`, `stage7_targets_seam_stress.png` | все три открыты и просмотрены; ortho `3.85`, gate не обрезан; 5 distinct silhouettes/materials, pink/missing/z-fighting/visible seam gaps `0` |
| Packages/settings | ProjectVersion/manifest/lock/ProjectSettings | Unity/URP/packages/settings upgrade не выполнялся |
| Final post-docs import/compile и tests | `stage7-final-post-docs-compile.log`, `stage7-final-editmode.xml`, `stage7-final-playmode.xml` | `FINAL_POST_DOCS_VERIFY: PASS`; compile exit `0`; EditMode `24/24` за `4.7449574 s`; PlayMode `2/2` за `0.5243636 s`; project error-pattern count `0` |

## Ручная проверка этапа 7

1. Открыть `D:\Кеф` только Unity `6000.3.17f1`.
2. Выполнить `Tools > Impact Lab > Stage 7 > Deformation Mesh Baker`; выбрать `DeformableShell` каждой цели и проверить radius/epsilon, counts, bounds, edge/ring, seams, topology и scale.
3. Открыть пять prefabs в `Assets/ImpactLab/Prefabs/Targets`; подтвердить четыре direct groups, unit scale, non-Static shell, primitive-only `CollisionProxy` и 12 независимых shell children у T05.
4. В wireframe проверить семь отдельных досок, asymmetric boulder, геометрические corrugations, Jersey end plates и двенадцать отдельных bags без видимых щелей.
5. Открыть front/oblique/seam-stress PNG в `D:\Кеф\work\stage7\reports`.
6. Попадания не должны деформировать mesh: runtime deformation на этом этапе отсутствует намеренно.

## Ограничения и риски этапа 7

- T02 использует first-party UV projection, которую нужно проверить на конкретном production-материале; это визуальный риск, а не topology FAIL.
- T04 допускает impacts только вне rigid end plates; открытые boundary edges нельзя включать в деформируемую hit zone.
- Aggregate T05 на `5 832` vertices на `2.8%` ниже номинальной нижней границы `6 000`, но каждый из 12 самостоятельных элементов находится в целевом диапазоне `450–900` vertices и имеет рабочий шаг сетки порядка `40–60 мм`. Будущий runtime обязан вести 12 независимых ownership/restore/replay tracks и сохранять bounded representation.
- BakeData и Editor tooling не доказывают runtime correctness. Следующий runtime этап обязан создавать отдельный Mesh per instance и не менять sharedMesh.
- Runtime normals/tangents, spatial query, one-upload/object/frame, steady-state GC `0`, collider recook и replay memory budgets ещё не реализованы и не измерены.
- Git отсутствует. Batch automation остаётся единственным подтверждённым способом соблюдать строгий root-only write contract на этой машине.
- Финальный post-documentation import/compile выполнен с exit `0`; последняя редакция Markdown импортирована, project error-pattern count `0`.

## Следующий допустимый этап после этапа 7

Authoring результат этапа 7 сформирован, final post-doc verify пройден, и проект готов к **следующему отдельно указанному номеру промпта**: пять exact shell/bake-data/prefab contracts и реальные ограничения зафиксированы без догадок.

Самостоятельно начинать runtime deformation, impact/projectile/weapon pipeline, recovery, replay, production-map assembly или другой крупный этап запрещено.

## Что выполнено на этапе 8

- В существующей aggregate assembly `ImpactLab.Runtime` созданы namespaces `ImpactLab.Impacts` и расширен `ImpactLab.Deformation`; новых package dependencies и преждевременного domain asmdef split нет.
- Реализован `ImpactKind` с пятью стабильными значениями `Bullet`, `Pellet`, `Collision`, `Explosion`, `Debug`.
- Реализован non-serializable immutable `readonly struct ImpactData`. Он содержит world point, outward surface normal, incoming direction, velocity, discriminated physical driver, requested radius, simulation-clock timestamp, deterministic seed, stable numeric source ID и kind. Ссылок на `GameObject`, `Material`, Mesh или producer components нет.
- Три fail-closed factory: `TryCreateKinetic`, `TryCreateEnergy`, `TryCreateImpulse`. `default(ImpactData)`, NaN/Infinity, отрицательные/нулевые SI values, source ID `0`, excessive raw inputs, неверная orientation и velocity mismatch отклоняются typed flags `ImpactValidationError`; silent repair/clamp входа не выполняется.
- Зафиксированы SI formulas: kinetic `E=1/2 m|v|²`; explicit energy в Joules; collision full-stop estimate `E_equiv=1/2 J|v_relative|` при `J` в `N·s`.
- Реализован единый `IImpactReceiver.ReceiveImpact(in ImpactData)`. Все пять kinds проходят один тип; producers не знают `DeformableMesh`.
- Реализован `DeformationProfile : ScriptableObject` только с surface-response data: hardness, radius/depth multipliers, maximum cumulative displacement, falloff, rim, deterministic noise amplitude/frequency, local anisotropy, normal/direction blend, recovery, tangent quality, collider policy и typed material-effect reference. Designer fields имеют tooltip, ranges/units и `OnValidate`; runtime дополнительно строит validated immutable snapshot.
- Реализован pure `ImpactResponseCalculator`. Он переводит физические данные в monotonic normalized energy, bounded radius/depth/direction, uncapped diagnostics и cap flags. Calculator не читает Mesh/Transform/Time/global Random и не изменяет profile asset.
- Deterministic geometry noise использует только event seed и fixed physical stream; effect ID не влияет на геометрию. `DeterministicImpactRandom.SampleUnitDisk(seed, pelletIndex)` подготовлен как allocation-free primitive будущего shotgun spread и не меняет `UnityEngine.Random.state`.
- Создан data-only `MaterialImpactEffectProfile` со stable numeric ID, debug color и typed optional VFX/decal/audio references. Optional content refs намеренно пусты до соответствующих stages.
- Idempotent Editor tool `Tools > Impact Lab > Stage 8 > Create or Update Surface Profiles` создаёт/обновляет assets через Unity API, выполняет два passes и сравнивает GUID + serialized signature.
- Созданы ровно пять `DeformationProfile` assets и пять one-to-one effect assets:

| Surface | Profile | Effect ID | Ключевая конфигурация |
|---|---|---:|---|
| Wood | `DP_Wood_Anisotropic` | `801` | grain `+Y`, anisotropy `0.60`, depth cap `0.045 m`, noise `8%` |
| Basalt | `DP_Basalt_RigidNoisy` | `802` | `H=900 J`, sharp compact response, depth cap `0.040 m`, noise `28%` |
| Steel | `DP_Steel_WidePlastic` | `803` | radius multiplier `1.70`, depth cap `0.120 m`, noise `3%`, partial set recovery `12%` |
| Concrete | `DP_Concrete_Granular` | `804` | medium response, depth cap `0.085 m`, noise `16%` |
| Soft Sandbag | `DP_Soft_Sandbag` | `805` | radius multiplier `1.55`, depth cap `0.180 m`, noise `14%`, linear recovery `35%` at `0.012 m/s` |

- `ARCHITECTURE.md` и `TECH_SPEC_RU.md` синхронизированы: raw ImpactData больше не содержит готовый signed displacement; он является результатом bounded calculator.

Stage 8 **не** создаёт `DeformableMesh`, не меняет vertices/normals/collider, не добавляет runtime components в пять target prefabs, не реализует projectile/collision/explosion adapters, weapon logic, recovery solver или replay.

## Математика и решения этапа 8

Для валидных `E>0`, profile hardness `H>0` и requested radius `R`:

```text
q = E / (E + H)
r_raw = R * radiusMultiplier * sqrt(q)
d_raw = R * depthMultiplier * q
r = clamp(r_raw, 0.001 m, 2.0 m)
d = min(d_raw, profile.maxCumulativeDisplacement, 0.5 m, 0.75*r)
direction = normalize(lerp(incoming, -surfaceNormal, normalDirectionBlend))
```

- `q`, radius и depth монотонны по энергии до cap. Профильный cumulative limit используется как fail-safe event ceiling; будущий stateful solver обязан дополнительно учитывать уже накопленный displacement.
- Geometry noise сохраняется отдельным signed displacement и clamp-ится так, чтобы `base depth + noise` оставались в диапазоне `[0, response depth limit]`.
- Orientation convention: `dot(incoming, outwardNormal) < -0.0001`; ненулевая velocity должна удовлетворять `dot(normalize(velocity), incoming) >= 0.5`.
- Если direction blend взаимно уничтожает vectors, fallback — deterministic inward `-surfaceNormal`.
- `SourceId` — producer-owned `uint`, zero invalid; имена объектов/materials и `GetInstanceID()` не являются dispatch keys.
- Soft Target окончательно следует фактическому Stage 7 sandbag authoring: profile `DP_Soft_Sandbag`, а не нерешённый polymer placeholder.
- Collider policy всех пяти assets — `StableProxy`; per-impact MeshCollider recook по-прежнему запрещён.

## Изменённые first-party файлы этапа 8

Runtime:

- `Assets/ImpactLab/Runtime/Impacts/ImpactKind.cs`
- `Assets/ImpactLab/Runtime/Impacts/ImpactValidation.cs`
- `Assets/ImpactLab/Runtime/Impacts/ImpactData.cs`
- `Assets/ImpactLab/Runtime/Impacts/IImpactReceiver.cs`
- `Assets/ImpactLab/Runtime/Impacts/DeterministicImpactRandom.cs`
- `Assets/ImpactLab/Runtime/Impacts/MaterialImpactEffectProfile.cs`
- `Assets/ImpactLab/Runtime/Deformation/DeformationProfile.cs`
- `Assets/ImpactLab/Runtime/Deformation/ImpactResponseCalculator.cs`

Editor/tests/docs:

- `Assets/ImpactLab/Editor/ImpactLabStage8ProfileSetup.cs`
- `Assets/ImpactLab/Tests/EditMode/Stage8ImpactContractTests.cs`
- `Assets/ImpactLab/Docs/ARCHITECTURE.md`
- `Assets/ImpactLab/Docs/TECH_SPEC_RU.md`
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`

Data assets:

- `Assets/ImpactLab/Data/DeformationProfiles/DP_Wood_Anisotropic.asset`
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Basalt_RigidNoisy.asset`
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Steel_WidePlastic.asset`
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Concrete_Granular.asset`
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Soft_Sandbag.asset`
- `Assets/ImpactLab/Data/ImpactEffects/FXP_Wood.asset`
- `Assets/ImpactLab/Data/ImpactEffects/FXP_Basalt.asset`
- `Assets/ImpactLab/Data/ImpactEffects/FXP_Steel.asset`
- `Assets/ImpactLab/Data/ImpactEffects/FXP_Concrete.asset`
- `Assets/ImpactLab/Data/ImpactEffects/FXP_Soft_Sandbag.asset`

Unity автоматически создал соответствующие `.meta` и два folder `.meta`. Сторонние assets, Stage 7 Mesh/BakeData/prefabs, scenes, asmdef, packages и ProjectSettings не редактировались.

## Проверки этапа 8

Все Unity processes использовали Editor `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, exact project root `D:\Кеф`, root-contained `USERPROFILE/APPDATA/LOCALAPPDATA/TEMP/TMP`, `-giCustomCacheLocation` и test/performance outputs внутри `D:\Кеф\work\stage8`; `-nographics` не использовался.

| Проверка | Артефакт / команда | Результат |
|---|---|---|
| Pre-change compile | `-batchmode -quit -projectPath D:\Кеф`; `work/stage8/logs/baseline-compile.log` | exit `0` |
| Pre-change EditMode | `-runTests -testPlatform EditMode`; `baseline-editmode.xml` | Passed `24/24`, failed/skipped `0`, `5.0823615 s` |
| First runtime compile | `work/stage8/logs/stage8-runtime-compile-1.log` | success marker `1`, compiler/error patterns `0` |
| Initial profile build | `ImpactLab.Editor.ImpactLabStage8ProfileSetup.CreateOrUpdateSurfaceProfilesBatch`; `stage8-profile-build-1.log` | exit `0`; two-pass signature `5fbbbc...d58fd` до recovery refinement |
| Intermediate EditMode | `stage8-editmode-1.xml` | Passed `34/34`; затем review расширил guards/tests |
| Honest failed gate | `stage8-profile-build-2.log` | exit `1`: ambiguous NUnit/Unity `RangeAttribute` в новом reflection test; исправлено explicit `UnityEngine.RangeAttribute` |
| Final profile build | тот же executeMethod; `stage8-profile-build-3.log` | exit `0`; error patterns `0`; two-pass signature `9fa7492f0c35a2e39ab7644b85857e327d4edd97e6bf23ccad694205f52b4a85` |
| Final EditMode | `stage8-editmode-final.xml`, `stage8-editmode-final.log` | Passed `38/38`, failed/skipped `0`, `4.8816169 s`, error patterns `0` |
| Final PlayMode regression | `stage8-playmode-final.xml`, `stage8-playmode-final.log` | Passed `2/2`, failed/skipped `0`, `0.5797188 s`, error patterns `0` |
| Profile manifest | `work/stage8/reports/profile_manifest.json` | 5 profiles + 5 effects; report SHA-256 `49d24567f7c0fc218b4280b01ebb047462b8167372739b183e0e6542f1c86b42` |
| Stage 7 preservation | `work/stage7/reports/mesh_readiness.json` | SHA-256 `b4e5ae1f24c400d66f7d09fea878905820ce8cd20c6832d57c6c6e0288703b31`; manifest `f0dbea46...397589`; 5 prefabs/35 generated assets preserved |
| Third-party preservation | Stage 6/7 allowlist audit | `87/87`, missing/extra/hash mismatch `0` |
| Project/packages | ProjectVersion/manifest/lock | hashes unchanged: `e2800d...`, `b0cf98...`, `8699f1...`; no upgrade |
| Git | `git -C D:\Кеф status --short` | repository absent; Git не инициализирован |
| Final post-docs import/compile | `-batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage8\logs\stage8-post-docs-compile-1.log -giCustomCacheLocation D:\Кеф\work\stage8\env\GiCache` | `FINAL_POST_DOCS_VERIFY: PASS`; Unity return code `0`, success marker `1`, project compile/import error patterns `0` |
| Дополнительный confirmation attempt | `work/stage8/logs/stage8-final-post-docs-confirm.log` | не принят: после успешных script compile/initial AssetDatabase refresh Unity упал именно на shutdown (`Crash!!!`, process exit `-1073741819` / `0xC0000005`); compiler/import error patterns до shutdown `0`. Ограниченный retry выполняется без `-nographics` |
| Принятый confirmation retry | `work/stage8/logs/stage8-final-post-docs-retry.log` | exit `0`, success marker `1`, crash markers `0`, project compile/import error patterns `0`; latest Stage 8 docs импортированы |

Новые EditMode tests проверяют readonly contract/assembly, точные kinds, SI formulas/normalization, one-receiver dispatch, deterministic response/spread без global Random mutation, monotonic energy radius/depth для пяти profiles, impulse monotonicity, exact five-profile/effect mapping/IDs/colors/ranges, invalid/default/extreme inputs, null/malformed profile, name independence, VFX-ID/geometry separation, idempotence/GUID preservation, asset non-mutation и Inspector metadata.

## Ручная проверка этапа 8

1. Открыть `D:\Кеф` только Unity `6000.3.17f1`.
2. В `Assets/ImpactLab/Data/DeformationProfiles` последовательно выбрать пять assets; проверить tooltips/units, разные hardness/radius/depth/noise/anisotropy/recovery и non-null `Effect Profile`.
3. Для Wood проверить axis `Y`, amount `0.60`; для Basalt noise `0.28`; для Steel radius multiplier `1.70`; для Concrete noise `0.16`; для Soft recovery `Partial Linear`, `0.012 m/s`, fraction `0.35`.
4. В `Assets/ImpactLab/Data/ImpactEffects` проверить IDs `801…805` и разные debug colors; VFX/decal/audio refs должны быть пустыми на этом этапе.
5. Выполнить `Tools > Impact Lab > Stage 8 > Create or Update Surface Profiles`; в Console должен появиться `PROFILE_SETUP=PASS` с signature `9fa7492f...b4a85`, без duplicate assets.
6. Запустить полный EditMode suite. Target prefabs при попаданиях не должны деформироваться: solver намеренно отсутствует.

## Ограничения и риски этапа 8

- `ImpactResponse` — data plan, не доказательство runtime deformation. Per-instance Mesh copy, spatial/topology query, displacement application, normals/tangents, upload gate и actual cumulative clamp не реализованы.
- Projectile, Collision и Explosion producers ещё не формируют `ImpactData` в gameplay; единый interface/contract готов для них, но integration не выполнена.
- Impulse-to-energy `1/2 J|v_relative|` является осознанной full-stop оценкой. Будущий Collision adapter должен подтвердить Unity sign convention и измерить tuning на реальных contacts.
- `SimulationTimestampSeconds` задаёт simulation clock, но global event ordering/sequence ID и bounded queue появятся вместе с producer pipeline.
- Geometry noise primitive детерминирован на закреплённой runtime/platform configuration; межплатформенная bitwise гарантия для будущих trigonometric/spatial operations не заявляется.
- Optional VFX/decal/audio references пусты; реальные material reactions, pooling и audio audition не входят в этот этап.
- Profile cumulative cap пока применяется как maximum single response/noise envelope; только будущий stateful solver знает already accumulated displacement.
- Runtime performance budgets (`0 B/frame`, upload/object/frame, collider recook, FPS) на этом data-only этапе не измерялись и не объявляются выполненными.
- Git отсутствует. Root-contained batch strategy остаётся обязательной; интерактивный Editor может писать layout вне root.

## Следующий допустимый этап после этапа 8

Контракты и пять surface profiles готовы для следующего отдельно указанного номера промпта. Следующий этап может принимать `ImpactData` через один `IImpactReceiver` и строить per-instance Mesh deformation, не придумывая единицы, name-based dispatch или weapon branches заново.

Самостоятельно начинать final mesh solver, projectile/weapon/collision/explosion adapters, recovery/replay, production map или другой крупный этап запрещено.

## Что выполнено на этапе 9

- Реализован один `ImpactLab.Simulation.SimulationClock` с собственными `SimulationTimeSeconds`, `TickIndex`, fixed tick и отдельным `UnscaledUiTimeSeconds`. Clock не читает и не изменяет `Time.timeScale`.
- Зафиксированы четыре режима: `LiveRecording`, `Paused`, `Playback`, `Scrubbing`. Live time монотонно; pause не продвигает simulation и не накапливает paused wall time; seek разрешён только replay-режимам. Возврат из прошлого в live восстанавливает последний live frontier.
- Seek и mode transition являются операциями границы timeline: вызов из `Advance`/tick callback возвращает `false`. Это не позволяет поздним фазам одного fixed tick получить timestamp, расходящийся с immutable `SimulationTickContext`.
- Bootstrap сериализует default fixed tick `1/60 s`, максимум `64` ticks за `Update` и root seed `170017`. Лимит ограничивает работу render frame, а оставшийся catch-up debt сохраняется; variable tick и молчаливое отбрасывание времени не используются.
- Введён `ISimulationTickable` и стабильный порядок `(TickPhase, TickOrder, registrationOrdinal)`: `ProjectileSimulation=100` → `ImpactBatching=200` → logical `MeshUpload=300` → `Recorder=400`. Двойная регистрация отклоняется. Регистрация/отмена во время callback применяются на границе tick, не создавая частично выполненный participant set.
- `MeshUpload` на этом этапе является только logical dirty-ready/commit phase. Будущий физический Unity Mesh upload обязан применить финальный CPU state после всех catch-up ticks и остаться в budget `≤1 upload/object/render frame`.
- `CreateEventTimestamp()` выдаёт immutable `SimulationTimestamp(TimeSeconds, TickIndex, SequenceId, DeterministicSeed)`. Sequence глобален в пределах Clock lifetime, начинается с `1`, не сбрасывается seek; seed формируется integer-only SplitMix64-derived sequence и не меняет `UnityEngine.Random.state`.
- `ImpactData.TryCreateKinetic/Energy/Impulse` получили overload с `in SimulationTimestamp`; ordered contract сохраняет seconds/tick/sequence/seed и fail-closed отклоняет default/нулевой sequence. Stage 8 overloads seconds/seed оставлены только для source compatibility и не предназначены новым producers.
- Primary `ServiceBootstrap` единолично создаёт, продвигает и уничтожает concrete Clock. Runtime consumers получают `ISimulationClock` façade без owner-only `Advance` и `Dispose`; duplicate Bootstrap не создаёт второй Clock.
- `BootstrapHealthReport` включает readiness Clock. `PerformanceLab` содержит ровно один development-only `SimulationClockStatusView`; он подписывается/отписывается по lifecycle, корректно rebind-ится при замене Bootstrap и при прямом запуске показывает `CLOCK // BOOTSTRAP REQUIRED`, не создавая локальный singleton.
- Idempotent `ImpactLabProjectSetup` повторно формирует/валидирует managed scenes через Unity API. `Bootstrap`, `Polygon17` и `PerformanceLab` сохранены; build order не менялся: Bootstrap → Polygon17 → PerformanceLab → сохранённая SampleScene.
- Setup теперь fail-closed проверяет и восстанавливает active/enabled Bootstrap root, service, loader, status UI, EventSystem/Input module, `persistAcrossScenes=true` и `loadMainSceneOnStart=true`. Успешный retry `ServiceBootstrap.Initialize()` после исправления hierarchy/configuration повторно включает owner `Update`.

Этап 9 **не** реализует projectile movement, weapon inventory/events, impact queue, runtime vertex displacement, normals/tangents solver, реальный Mesh upload, collider recook, recorder tracks, reverse playback или полноценный HUD. PhysX не перематывается назад: будущий replay читает записанные projectile/geometry tracks.

## Изменённые first-party файлы этапа 9

Новые Runtime contracts и соответствующие Unity `.meta`:

- `Assets/ImpactLab/Runtime/Core/SimulationMode.cs`
- `Assets/ImpactLab/Runtime/Core/SimulationTick.cs`
- `Assets/ImpactLab/Runtime/Core/SimulationTimestamp.cs`
- `Assets/ImpactLab/Runtime/Core/SimulationClock.cs`
- `Assets/ImpactLab/Runtime/Core/ISimulationClock.cs`
- `Assets/ImpactLab/Runtime/UI/SimulationClockStatusView.cs`

Изменённый Runtime:

- `Assets/ImpactLab/Runtime/Core/ServiceBootstrap.cs`
- `Assets/ImpactLab/Runtime/Core/BootstrapHealth.cs`
- `Assets/ImpactLab/Runtime/Impacts/ImpactData.cs`
- `Assets/ImpactLab/Runtime/Impacts/ImpactValidation.cs`

Editor, scenes и tests:

- `Assets/ImpactLab/Editor/ImpactLabProjectSetup.cs`
- `Assets/ImpactLab/Scenes/Bootstrap.unity`
- `Assets/ImpactLab/Scenes/Polygon17.unity` — повторно сохранена idempotent setup без новой gameplay-семантики
- `Assets/ImpactLab/Scenes/PerformanceLab.unity`
- `Assets/ImpactLab/Tests/EditMode/ProjectScaffoldSmokeTests.cs`
- `Assets/ImpactLab/Tests/EditMode/Stage9SimulationClockTests.cs` и `.meta`
- `Assets/ImpactLab/Tests/PlayMode/ServiceBootstrapPlayModeTests.cs`

Документация:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`
- `Assets/ImpactLab/Docs/TECH_SPEC_RU.md`
- `Assets/ImpactLab/Docs/DECISIONS.md`
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md`
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`

Assembly definitions, packages, render pipeline, ProjectVersion и сторонние исходные assets не изменялись. Stage 8 profile-idempotence tests могут повторно сохранять десять canonical profile/effect assets с теми же значениями; этап 9 не меняет их конфигурацию.

## Проверки этапа 9

Перед изменениями полностью прочитаны применимые project docs/settings и относящийся код; `AGENTS.md` не найден. Git repository отсутствует, поэтому `git status` возвращает `fatal: not a git repository`; Git не инициализирован. Все Unity processes использовали Editor `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, exact project root `D:\Кеф`, root-contained `USERPROFILE/APPDATA/LOCALAPPDATA/TEMP/TMP`, `-giCustomCacheLocation D:\Кеф\work\stage9\env\GiCache` и outputs только в `D:\Кеф\work\stage9`; `-nographics` не использовался.

| Проверка | Артефакт / команда | Результат |
|---|---|---|
| Pre-change compile/import | `Unity.exe -batchmode -quit -projectPath D:\Кеф -giCustomCacheLocation ... -logFile ...`; `work/stage9/logs/baseline-compile.log` | Unity exit `0`; compiler error patterns `0` |
| Pre-change EditMode | `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults ...`; `work/stage9/tests/baseline-editmode.xml` | Passed `38/38`, failed/skipped `0`, `4.6400309 s` |
| Pre-change PlayMode | та же команда с `-testPlatform PlayMode`; `work/stage9/tests/baseline-playmode.xml` | Passed `2/2`, failed/skipped `0`, `0.5256852 s` |
| Core compile | `work/stage9/logs/stage9-core-compile-1.log` | script compile success; compiler error patterns `0` |
| Honest failed setup gate | `-executeMethod ImpactLab.Editor.ImpactLabProjectSetup.RunBatch`; `stage9-setup-1.log` | compiler gate остановлен из-за ambiguous `UnityEngine.SimulationMode`/project enum в test; исправлено explicit alias |
| Idempotent scene setup | тот же executeMethod; `stage9-setup-3.log` | два setup passes + validation; `Exiting batchmode ... return code 0`; C# errors `0` |
| Intermediate EditMode | `stage9-editmode-2.xml` | Passed `54/54`; затем review расширил ownership/numeric/lifecycle guards |
| Honest failed deferred-unregister gate | `stage9-editmode-final-v2.xml` | Passed `55/56`, failed `1`: новый test обнаружил неверные Execute/compaction conditions; исправлено, zombie registration исключена |
| Current-source EditMode | `stage9-editmode-final-v3.xml`, `stage9-editmode-final-v3.log` | Unity Test Runner Passed `59/59`, failed/skipped `0`, `5.2142059 s`, `Test run completed. Exiting with code 0`; внешний `Start-Process -Wait` завис уже после завершения/исчезновения Unity и был остановлен tool timeout `180 s` |
| Current-source PlayMode | `stage9-playmode-final-v3.xml`, `stage9-playmode-final-v3.log` | process exit `0`; Passed `7/7`, failed/skipped `0`, `1.6311065 s`; project error patterns `0` |
| Final post-docs setup/import/compile | `Unity.exe -batchmode -quit -projectPath D:\Кеф -giCustomCacheLocation D:\Кеф\work\stage9\env\GiCache -executeMethod ImpactLab.Editor.ImpactLabProjectSetup.RunBatch -logFile D:\Кеф\work\stage9\logs\stage9-setup-final.log` | process exit `0`; two idempotent passes + validation; success markers `1`, compiler/exception patterns `0`; `FINAL_POST_DOCS_VERIFY: PASS` |
| Root-contract incident in v4 | команды v4 содержали root `-testResults`, но по ошибке не содержали `-perfTestResults` | Unity Performance Testing callback обновил внешний legacy `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` (mtime `2026-07-21T18:27:08+03:00`, SHA-256 `621dd6de...acd3`). После обнаружения внешний файл не изменялся/не удалялся; v4 не считается root-safe acceptance |
| Root-safe confirmation before final review | v5 EditMode/PlayMode с `-perfTestResults D:\Кеф\work\stage9\test-results\...-performance.json` | exit `0`; Passed `59/59` и `7/7`; external legacy hash и mtime unchanged в обоих runs |
| Final idempotent setup after boundary fixes | `stage9-setup-final-v2.log`; `-executeMethod ImpactLab.Editor.ImpactLabProjectSetup.RunBatch` | process exit `0`; two setup passes + strict validation; success marker `1`, compiler/exception patterns `0` |
| Final root-safe EditMode acceptance | `Unity.exe -batchmode -projectPath D:\Кеф -giCustomCacheLocation ... -runTests -testPlatform EditMode -testResults ...\stage9-editmode-final-v7.xml -perfTestResults ...\stage9-editmode-final-v7-performance.json -logFile ...\stage9-editmode-final-v7.log` | process exit `0`; Passed `60/60`, failed/skipped `0`, `8.1625091 s`; error patterns `0`; external canary hash/mtime unchanged |
| Final root-safe PlayMode acceptance | та же команда с `-testPlatform PlayMode`, `stage9-playmode-final-v7.xml`, `stage9-playmode-final-v7.log` | process exit `0`; Passed `8/8`, failed/skipped `0`, `1.5733496 s`; error patterns `0`; external canary hash/mtime unchanged |
| Project/package preservation | SHA-256 ProjectVersion / manifest / lock | unchanged: `e2800d2b...f810`, `b0cf9832...9c5e`, `8699f1cf...27d`; upgrade отсутствует |

EditMode coverage включает live monotonic time, frame partition, pause/UI time и потерю `double`-точности UI delta, replay-only seek, decimal fixed-boundary mapping (`0.58/0.02 → tick 29`), live frontier, stable phases/order, boundary-only seek/mode transitions, event sequence/seed, timestamp comparison, catch-up cap/debt, duplicate/deferred registration lifecycle, dispose/subscription cleanup, invalid numeric/config guards, strict Bootstrap scene reject/repair, отсутствие mutable singleton/`Time.timeScale` side effect и ordered `ImpactData`. PlayMode coverage включает duplicate Bootstrap, failed-initialize retry/re-enable, scene transition/persistence/health, unscaled Clock при `Time.timeScale=0`, PerformanceLab status binding/disable/re-enable/direct launch/replacement и Bootstrap-owned disposal.

## Ручная проверка этапа 9

1. Открыть `D:\Кеф` только Unity Editor `6000.3.17f1`.
2. Выполнить `Tools > Impact Lab > Setup Project`; повторить второй раз. В Console должен появиться `Batch scaffold setup passed two idempotent runs and validation`/эквивалентный успешный setup message, без новых duplicate roots/components.
3. Запустить `Assets/ImpactLab/Scenes/Bootstrap.unity` в Play Mode. Убедиться, что открывается `Polygon17`, health overlay показывает `SYSTEM // READY`, а persistent Bootstrap присутствует в единственном экземпляре.
4. Не останавливая Play Mode, открыть `PerformanceLab` через Build Settings/SceneManager-переход. В левом верхнем development box должны читаться mode, `SIM`, `TICK`, `SEQ`, `UI`, `FIXED`; `SIM/TICK` растут при `Time.timeScale=0`, потому что owner использует unscaled delta.
5. Остановить Play Mode и запустить `PerformanceLab` напрямую. Box должен показать `CLOCK // BOOTSTRAP REQUIRED`, не создавать Bootstrap/Clock и не выдавать exception.
6. Запустить полные EditMode и PlayMode suites. Никакой projectile, деформация или reverse PhysX визуально появляться не должны — это осознанная граница этапа.

Интерактивная визуальная проверка Editor в автоматическом прогоне не выполнялась: strict root-only contract не разрешает недоказанные external layout writes интерактивного Editor. Сцены реально импортированы/открыты/сохранены setup tool, а status behavior проверен PlayMode tests; указанные выше визуальные шаги остаются ручной проверкой пользователя.

## Ограничения и риски этапа 9

- Реальные projectiles, impact batching, mesh state и replay recorder ещё не зарегистрированы в phases. Тесты подтверждают scheduler contract, а не будущую физику/деформацию.
- Playback пока автоматически идёт только вперёд; Scrubbing задаёт cursor. Reverse rate и bounded replay tracks отсутствуют. PhysX world не является частью обратимого timeline.
- Legacy Stage 8 factories всё ещё позволяют valid `ImpactData` с `SequenceId=0` ради source compatibility. Любой новый production producer обязан использовать clock-issued overload; удаление legacy API возможно только после миграции callers.
- Catch-up work ограничена `64` ticks на Bootstrap `Update`, но accumulated debt не имеет временного cap. Длительная перегрузка требует будущей измеренной telemetry/policy; Stage 9 не выдумывает hardware numbers и не скрывает потерю simulation time.
- `MeshUpload` phase не является реальным Mesh API upload. Будущая реализация обязана coalesce финальное состояние после catch-up; upload первого substep или несколько uploads/object/render frame нарушат budget.
- Steady tick code не использует LINQ или создаваемые каждый tick collections; однако `0 B/frame` и FPS не заявляются измеренными — profiler benchmark появится вместе с реальными projectile/deformation hot paths.
- Development status строит строки с заданным interval и исключается из non-development player compilation; это диагностическая UI, не production HUD.
- Глобальный sequence является lifetime-local для одного Clock. Сравнение stamps разных clocks детерминировано value fields, но production event stream не должен смешивать разные Clock owners.
- Git отсутствует. Известный Unity/Windows batch shutdown wrapper может задерживаться уже после успешного Test Runner exit; принимать нужно XML + Unity runner status + фактический process exit, не скрывая tool timeout.
- Один v4 test run до исправления процедуры обновил внешний legacy `TestResults.xml`, потому что отсутствовал обязательный `-perfTestResults`. Файл оставлен нетронутым после обнаружения. Финальные v5–v7 runs доказали неизменность его SHA-256/mtime при явном root-contained performance output; этот флаг обязателен для всех следующих test commands.

## Следующий допустимый этап после этапа 9

Clock/timeline contract готов для следующего отдельно указанного номера промпта: будущие projectile simulation, impact batching, mesh commit и recorder могут регистрироваться в одном воспроизводимом порядке и формировать `ImpactData` с clock-issued timestamp без догадок о времени/seed.

Самостоятельно начинать projectile/weapon system, runtime deformation solver, recovery, replay tracks, explosion/collision adapters, production HUD/map или другой крупный этап запрещено.

## Что завершено на этапе 10

- Добавлены `RuntimeMeshData`, `DeformableMesh`, `DeformationRequest`, `DeformationResult`, `DeformationSolverMath`, `MeshUpdateBatcher` и именованные `ProfilerMarker` для initialization, queue, spatial query, solve, triangle safety, upload и reference normals/tangents.
- `DeformableMesh` валидирует profile/BakeData, stable ID `1…Int32.MaxValue`, readable triangle topology, geometry fingerprint, complete-link displacement groups, unit/orthogonal positive world basis и UV0 для профилей с tangent rebuild. Он клонирует `MeshFilter.sharedMesh`, вызывает `MarkDynamic`, хранит original/current vertices, normals, tangents, bounds и triangles всех submeshes, подменяет только instance `MeshFilter` и освобождает owned Mesh при `OnDestroy`.
- Hit point и direction атомарно фиксируются в receiver-local space при приёме request. Solver использует bounded spatial grid, exact radius test, smoothstep-like falloff, profile direction blend, rim, deterministic spatial noise, anisotropy, magnitude clamp от original positions и bounded half-step backoff при triangle inversion/collapse.
- Запросы одного simulation tick накапливаются в fixed-capacity array. `ImpactBatching` меняет CPU state; `MeshUpdateBatcher` хранит одну pending entry на target и в `LateUpdate` делает один positions commit после всех catch-up ticks. Disable/re-enable, deferred clock registration, dirty reschedule и exception isolation не оставляют target с зависшим scheduled flag.
- Runtime player отклоняет requests без живого registered `SimulationClock`; queue epoch не смешивает stamps разных Clock owners. Повторная registration в том же tick отменяет deferred removal без duplicate tick.
- В Bootstrap добавлен owner-controlled `MeshUpdateBatcher`. Только `PerformanceLab` получил Stage 10 development diagnostics `MESH READY`, pending/planned/completed upload counters; это не production HUD. Общий `BootstrapStatusView` в Bootstrap сохранён.
- Пять target prefabs подключены без изменения source Mesh: T01–T04 имеют по одному `DeformableMesh` с IDs `1001/2001/3001/4001`; T05 имеет 12 independent bag tracks `5001…5012`. Каждый использует typed surface profile и matching `DeformationMeshBakeData`.
- Создан patch-only `ImpactLabStage10DeformationSetup`. Два прохода дали `0/0` modified prefabs, signature `eae4fccccd981efad8ebbecc9e94a8996e631ca836ef120a0de14a960e2cc594`; 94 protected Mesh/BakeData/profile/meta/Stage 7 evidence files остались byte-identical. Machine report: `work/stage10/reports/deformation_binding_audit.json`, SHA-256 `0a9dfb2f36b00c3690da18254ec44080fe61da1f075b7c5487ead0d146f70306`.
- `ARCHITECTURE.md`, `TECH_SPEC_RU.md`, `DECISIONS.md`, `KNOWN_ISSUES.md` и `PERFORMANCE_BUDGET.md` синхронизированы с фактической Stage 10 границей: base solver/upload отмечены реализованными, а final normals, gameplay producers, recovery/replay и измеряемые performance gates не выданы за готовые.

## Изменённые файлы этапа 10

Новый Runtime/Editor код:

- `Assets/ImpactLab/Runtime/AssemblyInfo.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationProfiler.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationRequest.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationResult.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationSolverMath.cs`;
- `Assets/ImpactLab/Runtime/Deformation/RuntimeMeshData.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformableMesh.cs`;
- `Assets/ImpactLab/Runtime/Deformation/MeshUpdateBatcher.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage10DeformationSetup.cs`.

Изменённая интеграция:

- `Assets/ImpactLab/Runtime/Core/ServiceBootstrap.cs`, `BootstrapHealth.cs`, `SimulationClock.cs`;
- `Assets/ImpactLab/Runtime/UI/SimulationClockStatusView.cs`;
- `Assets/ImpactLab/Editor/ImpactLabProjectSetup.cs`, `ImpactLabStage7TargetBuilder.cs`;
- пять `Assets/ImpactLab/Prefabs/Targets/TGT_*_Candidate.prefab`;
- `Assets/ImpactLab/Scenes/Bootstrap.unity`, `PerformanceLab.unity`.

Тесты:

- новые `Assets/ImpactLab/Tests/EditMode/Stage10DeformableMeshTests.cs` и `Assets/ImpactLab/Tests/PlayMode/Stage10DeformableMeshPlayModeTests.cs`;
- изменены `Stage9SimulationClockTests.cs`, `Stage6AssetImportTests.cs`, `Stage7DeformationMeshBakerTests.cs`, `ServiceBootstrapPlayModeTests.cs`;
- Unity-созданные `.meta` для новых файлов.

Документы: `PROJECT_STATE.md`, `ARCHITECTURE.md`, `TECH_SPEC_RU.md`, `DECISIONS.md`, `KNOWN_ISSUES.md`, `PERFORMANCE_BUDGET.md`.

## Проверки этапа 10

Все Unity commands использовали `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, `-batchmode`, exact `-projectPath D:\Кеф`, root-contained environment/cache/log/result paths и не использовали `-nographics`. Каждый test run передавал и `-testResults`, и `-perfTestResults` в `work/stage10/tests`.

| Проверка | Точная команда / артефакт | Результат |
|---|---|---|
| Baseline | `-batchmode -quit -projectPath D:\Кеф`; baseline EditMode/PlayMode в `work/stage10` | compile exit `0`; EditMode `60/60`; PlayMode `8/8` |
| Final compile/import | `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage10\logs\stage10-compile-hardening-3.log` | `Tundra build success`; compiler errors `0`; Unity log завершился return code `0`. Host wrapper истёк на `600.8 s` почти одновременно из-за `Curl error 35`/package-service delay; Unity process фактически завершился штатно |
| Post-documentation compile/import | `Unity.exe -batchmode -quit -projectPath D:\Кеф -giCustomCacheLocation D:\Кеф\work\stage10\env\GiCache -logFile D:\Кеф\work\stage10\logs\stage10-post-docs-compile.log` | exit `0`; `Tundra build success`; compiler errors/compilation failures `0`; clean batchmode shutdown. Log SHA-256 `27333d0fc4edf2ec3130285b098477aa434e6c27df533d9faee674ab1e57fe2f` |
| Preservation binder | `-executeMethod ImpactLab.Editor.ImpactLabStage10DeformationSetup.BindAndAuditFromCommandLine` | exit `0`; 5 prefabs/16 bindings; pass1/pass2 changes `0/0`; 94 protected files unchanged |
| Targeted EditMode | `-runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage10DeformableMeshTests` | exit `0`; Passed `15/15`, failed/skipped `0`, duration `1.6925643 s` |
| Honest PlayMode test failure | `stage10-targeted-playmode-final.xml` | exit `2`; `1/1` failed: `WaitForEndOfFrame` не исполняется в batchmode. Test исправлен на two-frame `yield return null`; runtime error не подавлялся |
| Targeted PlayMode retry | `-runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage10DeformableMeshPlayModeTests`; `stage10-targeted-playmode-final-2.xml` | exit `0`; Passed `1/1`, failed/skipped `0`, duration `0.1063243 s`; actual player-loop `LateUpdate`, disable/re-enable, two impacts/one upload, deferred `OnDestroy` covered |
| Full EditMode acceptance | `-runTests -testPlatform EditMode`; `stage10-full-editmode-final.xml` | exit `0`; Passed `76/76`, failed/skipped `0`, duration `10.6368431 s` |
| Full PlayMode acceptance | `-runTests -testPlatform PlayMode`; `stage10-full-playmode-final.xml` | exit `0`; Passed `9/9`, failed/skipped `0`, duration `1.4795268 s` |
| External-state canary | `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` read-only before/after каждого accepted run | SHA-256 `621dd6de06afe5f9d51208bd7938b669926b754e152dd32e279867c555a6acd3`, length `8667`, UTC ticks `639202444281132478`: unchanged |
| Project/packages | SHA-256 `ProjectVersion.txt` / `manifest.json` / `packages-lock.json` | `e2800d2b...f810` / `b0cf9832...9c5e` / `8699f1cf...8d27d`: unchanged; Editor/URP/packages upgrade отсутствует |
| Post-import preservation recheck | текущие файлы против `protectedSourceHashes` из `deformation_binding_audit.json` | `94` checked; missing/length/hash mismatches `0` |

EditMode покрывает instance ownership, 16 production sources, rotation/moving pose capture, radius/falloff, cumulative clamp, invalid request/profile/topology/fingerprint/readability/UV/scale/shear, seam groups/submeshes, nonzero rim/noise/anisotropy, triangle backoff, source hashes, batching/upload plan и clock deferred re-registration. PlayMode доказывает actual `Awake/OnEnable`, service registration, CPU dirty state при suspended uploader, one real `LateUpdate`, renderer-visible vertices и owned Mesh destruction.

## Ручная проверка этапа 10

1. Открыть `D:\Кеф` только Unity `6000.3.17f1`; дождаться import/compile без новых Console errors.
2. Открыть `Bootstrap.unity`, запустить Play Mode и перейти в `PerformanceLab`. Development status должен показать `CLOCK`, `MESH READY`, pending/planned/completed counters; другие сцены не должны получить этот Stage 10 diagnostics view.
3. Открыть пять `Prefabs/Targets/TGT_*_Candidate.prefab`: проверить `RigidVisual / DeformableShell / CollisionProxy / VFXAnchors`, unit scale/non-Static, typed profile/BakeData и IDs `1001`, `2001`, `3001`, `4001`, `5001…5012`.
4. Запустить `Tools > Impact Lab > Stage 10 > Bind And Audit Deformable Targets`. Console должна сообщить о 5 prefabs, 16 tracks и unchanged protected bytes; в JSON оба `ModifiedPrefabCount` должны быть `0`.
5. В Test Runner запустить `Stage10DeformableMeshTests` и `Stage10DeformableMeshPlayModeTests`. Полноценного gameplay emitter/HUD на этом этапе нет, поэтому ручное «пострелять» ещё не является критерием этапа.

## Ограничения и риски этапа 10

- Stage 10 использует один full `RecalculateNormals` и, если требует profile, full `RecalculateTangents` после batch. Это измеряемый reference fallback, а не финальный dirty-partition solver; split UV vertices могут дать lighting seam, хотя geometric displacement groups не расходятся. `RecalculateAffected` пока намеренно использует тот же full reference tangent path.
- Functional counters/tests доказывают coalescing до одного positions commit/object/frame, но standalone hardware capture для 60 FPS, p95 CPU/GPU, steady-state GC и стоимости full normals/tangents не выполнялся; budget не объявляется passed.
- Collider policy остаётся `StableProxy`; runtime `MeshCollider` recook не добавлен. Recovery, restore commands, recorder/replay, projectiles, weapon/collision/explosion producers, gameplay UI и production map не реализованы.
- Реальный interactive rendered dent screenshot не создавался. Геометрия проверена в Unity EditMode и в actual PlayMode player loop, включая renderer Mesh readback; оценка финального lighting остаётся ручной.
- В начале этапа для первичной привязки был ошибочно повторно запущен Stage 7 builder: он перезаписал `work/stage7/reports/mesh_readiness.json` и три preview PNG, а также deterministic generated Mesh/BakeData/prefabs. Прежний report hash `b4e5ae1f...703b31`, зафиксированный в исторической секции Stage 8, больше не совпадает с current file `67b1b13b...404b95`; старые bytes не восстанавливались. После обнаружения создан отдельный patch-only Stage 10 binder; он и final suites подтвердили current 94 protected files без дальнейших byte changes. Это нарушение preservation evidence зафиксировано откровенно.
- Git repository в `D:\Кеф` по-прежнему отсутствует. Unity package-service иногда ждёт network timeout после successful local compilation (`Curl error 35`); XML/log/process status нужно оценивать совместно.

## Следующий допустимый этап после этапа 10

Базовый deformation owner/solver/upload contract готов к следующему отдельно указанному номеру промпта. Следующий этап может использовать typed `IImpactReceiver`, Clock phases, stable target IDs и one-frame upload gate без догадок. Самостоятельно начинать projectiles, recovery, replay, final normal solver, collider recook или production gameplay запрещено.

## Что завершено на этапе 11

- Добавлен `SeamDisplacementMap`: editor-baked complete-link группы копируются в per-instance CSR arrays; совпадающие render vertices получают одинаковый абсолютный displacement, но сохраняют собственные indices/normals/tangents. Artistic hard edges не свариваются.
- Добавлен immutable `MeshTopologyCache`: плоские triangles всех submeshes, CSR `vertex → incident triangles`, исходные area-weighted face vectors, double areas, vertex face sums и безопасный нулевой вклад degenerate triangles строятся один раз.
- Добавлен `MeshSpatialGrid`: uniform local-space hash по исходным центрам displacement groups, query в caller-owned buffer без LINQ/managed allocations, точный distance test по current geometry и консервативный margin `radius + max cumulative displacement + maximum group extent`. Малые meshes используют считаемый linear fallback; чрезмерный/невалидный cell range — считаемый full scan.
- Добавлен per-instance `DirtyNormalSolver`: после batch он собирает incident dirty triangles, вычитает старые face contributions, пересчитывает cross products, добавляет новые sums и нормализует только normal closure. Удалённые normals остаются byte-identical; invalid/degenerate geometry не создаёт `NaN`. При dirty triangle ratio `>= 60%` или невалидной сумме разрешён диагностируемый full CPU fallback.
- Runtime `Mesh.RecalculateNormals()` удалён. Optional full area-weighted reference comparison использует заранее выделенные CPU buffers и выключен по умолчанию. `RuntimeMeshData` сохраняет исходные normals без перезаписи и валидирует их finite/unit tolerance, поэтому Stage 10 exact-original invariant сохранён.
- Geometry commit выполняет один `SetVertices` и один `SetNormals` на объект за coalesced render frame. `MeshUpdateBatcher` отдельно считает planned/completed positions, normals и tangent channels, включая добавление tangent policy к уже запланированному geometry commit.
- Закреплён serialized enum contract: `Off=0`, `Debounced=1`, `FullReference=2`, `OnImpactEnd=3`. Tangents не пересчитываются на каждую дробину. `OnImpactEnd` sequence-latched к последнему queued request и не теряется, даже если параллельно выгружается tangent work предыдущего burst; `Debounced` по умолчанию ждёт три тихих simulation ticks.
- Добавлены `ProfilerMarker` для spatial cells, dirty collect/solve, normals upload, reference compare и tangent policy/reference. Development-only `PerformanceLab` status расширен counters dirty vertices/triangles/normal closure, fallbacks, positions/normals/tangents и spatial/normal/upload timings; полноценный HUD/emitter не добавлялся.
- `DEFORMATION_MATH.md` фиксирует coordinate/units contract, conservative-grid доказательство, area-weighted incremental math, reference tolerance, commit order, tangent policies и честную область allocation evidence.

## Изменённые first-party файлы этапа 11

Runtime:

- `Assets/ImpactLab/Runtime/Deformation/DeformationProfile.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationProfiler.cs`;
- `Assets/ImpactLab/Runtime/Deformation/RuntimeMeshData.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformableMesh.cs`;
- `Assets/ImpactLab/Runtime/Deformation/MeshUpdateBatcher.cs`;
- новые `SeamDisplacementMap.cs`, `MeshSpatialGrid.cs`, `MeshTopologyCache.cs`, `DirtyNormalSolver.cs`;
- `Assets/ImpactLab/Runtime/UI/SimulationClockStatusView.cs`.

Editor/tests:

- `Assets/ImpactLab/Editor/ImpactLabStage8ProfileSetup.cs` — только актуальные symbols tangent enum;
- `Assets/ImpactLab/Tests/EditMode/Stage10DeformableMeshTests.cs` — positions/normals channel assertions и symbols;
- `Assets/ImpactLab/Tests/PlayMode/Stage10DeformableMeshPlayModeTests.cs` — symbol compatibility;
- новые `Assets/ImpactLab/Tests/EditMode/Stage11DirtyNormalSolverTests.cs` и `Stage11TangentPolicyTests.cs`;
- Unity-созданные `.meta` для шести новых `.cs` и нового документа.

Документация/evidence:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`, `TECH_SPEC_RU.md`, `DECISIONS.md`, `KNOWN_ISSUES.md`, `PERFORMANCE_BUDGET.md`, `PROJECT_STATE.md`;
- новый `Assets/ImpactLab/Docs/DEFORMATION_MATH.md`;
- `work/stage11/reports/final_audit.json`, valid JSON, SHA-256 `15b1af5fcc877968f813da5b3a8efda6a1836d5058626c286e6a9a0d81e58b9b`.

Пять profile assets, пять target prefabs, generated Mesh/BakeData, три сцены, сторонние исходники, `ProjectSettings` и package files содержательно не изменялись. Unity scene tests могли обновить filesystem timestamps, но финальные artifact IDs трёх сцен совпадают с Stage 10; защищённые content hashes проверены отдельно.

## Проверки этапа 11

Все принятые финальные Unity commands использовали exact Editor `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, `-projectPath D:\Кеф`, `-batchmode` без `-nographics`, root-contained environment/temp/GI/log/result paths. Test commands передавали одновременно `-testResults` и `-perfTestResults` внутри `work/stage11`; performance JSON не создаётся, когда набор не содержит Unity Performance Tests, но explicit path запрещает внешний fallback.

| Проверка | Точная команда / evidence | Результат |
|---|---|---|
| Final compile/import | `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage11\logs\final-compile.log -giCustomCacheLocation D:\Кеф\work\stage11\gi-cache` | process exit `0`; compiler errors `0`; C# warnings `0` |
| Targeted Stage 11 | `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter "ImpactLab.Tests.EditMode.Stage11DirtyNormalSolverTests;ImpactLab.Tests.EditMode.Stage11TangentPolicyTests" -testResults D:\Кеф\work\stage11\tests\targeted-editmode-03.xml -perfTestResults D:\Кеф\work\stage11\tests\targeted-editmode-03-performance.json -logFile D:\Кеф\work\stage11\logs\targeted-editmode-03.log -giCustomCacheLocation D:\Кеф\work\stage11\gi-cache` | exit `0`; Passed `16/16`, failed/skipped `0`, duration `0.7906154 s` |
| Full EditMode | `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage11\tests\final-editmode.xml -perfTestResults D:\Кеф\work\stage11\tests\final-editmode-performance.json -logFile D:\Кеф\work\stage11\logs\final-editmode.log -giCustomCacheLocation D:\Кеф\work\stage11\gi-cache` | exit `0`; Passed `92/92`, failed/skipped `0`, duration `11.223095 s`; error patterns `0` |
| Full PlayMode | та же команда с `-testPlatform PlayMode`, `final-playmode.xml`, `final-playmode-performance.json`, `final-playmode.log` | exit `0`; Passed `9/9`, failed/skipped `0`, duration `1.4334534 s`; error patterns `0` |
| Managed allocation regression | `CpuTopologyHotPath_AfterWarmupAllocatesNoManagedMemory` и `RuntimeMeshDataApplyAndNormalFinalize_AfterWarmupAllocateNoManagedMemory` в final EditMode XML | после `64` warmup и `256` measured iterations exact current-thread delta `0 B`; scope не включает Mesh API/native/player/IL2CPP |
| Static hot-path audit | `rg` по `Assets/ImpactLab/Runtime/Deformation` | LINQ matches `0`; `RecalculateNormals` matches `0`; `runtimeMesh.SetVertices` call sites `1`; `runtimeMesh.SetNormals` call sites `1` |
| Stage 10 protected bytes | current SHA/length против `protectedSourceHashes` из `work/stage10/reports/deformation_binding_audit.json` | `94` checked; missing/length/hash mismatches `0`; manifest SHA-256 `0a9dfb2f...f70306` |
| Stage 6 imported/vendor bytes | current SHA/length против `work/stage6/reports/selective_import_report.json` | `100` checked; mismatches `0` |
| Project/packages | SHA-256 `ProjectVersion.txt` / `manifest.json` / `packages-lock.json` | `e2800d2b...f810` / `b0cf9832...9c5e` / `8699f1cf...8d27d`; Unity/URP/packages upgrade отсутствует |
| External-state canary after corrected procedure | read-only `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` до/после targeted/final runs | length `10869`, UTC ticks `639204040253859215`, SHA-256 `3f3968bf...ab5e3eb`: unchanged после исправления команды |
| Workspace/process | `git -C D:\Кеф status --short`; `Get-Process Unity` | Git repository отсутствует; после acceptance Unity processes `0` |

Честно обнаруженные и исправленные промежуточные failures:

- `integration-compile-02.log`: новые tests использовали отсутствующий в закреплённом NUnit `Assert.Multiple`, compilation дала `CS0117`; заменено локальным helper без делегата в measured region, следующая compilation чистая.
- `full-editmode-01.xml`: `90/91`, Stage 10 exact-original-normal test выявил нормализацию source copy. Исправлено сохранением исходных normals byte-exact и отдельной finite/unit validation; `full-editmode-02.xml` прошло `91/91`, а финальный suite после нового regression test — `92/92`.
- `targeted-editmode-02.xml`: `15/16` после OnImpactEnd hardening; новый тест правильно дошёл до второго geometry commit, но старый helper ожидал cumulative positions/normals count `1`. Assertion исправлен на точные cumulative `2/2/2`; runtime behavior не ослаблялся, retry `16/16`.
- Первые Stage 11 full test commands по ошибке пропустили обязательный `-perfTestResults` и Unity обновила внешний legacy `TestResults.xml` до SHA-256 `3f3968bf...ab5e3eb`. Внешний файл не откатывался, не удалялся и после обнаружения не изменялся. Все повторные acceptance runs с явным root-contained `-perfTestResults` сохранили canary неизменным. Инцидент отражён также в `KNOWN_ISSUES.md` и audit JSON.

## Ручная проверка этапа 11

1. Открыть `D:\Кеф` только Unity `6000.3.17f1`; дождаться import/compile и убедиться, что Console не содержит новых errors.
2. В Test Runner запустить `Stage11DirtyNormalSolverTests` и `Stage11TangentPolicyTests`; ожидать `16/16`.
3. Для однозначного runtime-перехода запустить PlayMode test `ServiceBootstrapPlayModeTests.PerformanceLabStatusBindsToPersistentBootstrapClock` и поставить debugger breakpoint после загрузки `PerformanceLab`, до отключения status view. Test сам выполняет `Bootstrap → Polygon17 → PerformanceLab` через `SceneManager.LoadSceneAsync`, сохраняя persistent services. В Game view overlay должен показать `POS/NRM/TAN`, `dirty v/t/n`, fallback counters и spatial/normal/upload milliseconds; без impact emitter значения законно остаются нулевыми.
4. Для runtime mesh inspection запустить PlayMode test `DirtyGeometryReschedulesAfterDisableUploadsInLateUpdateAndOwnedMeshDiesWithTarget` с debugger breakpoint после `LateUpdate`, выбрать временный `Stage10 PlayMode Deformable` и осмотреть runtime Mesh в Shaded Wireframe/Mesh Preview. Не сохранять временную сцену. Numeric seam/hard-edge fixtures являются основным автоматическим acceptance evidence.
5. Не запускать `Stage 7 > Build Production Targets` ради проверки: это authoring rebuild tool. Stage 11 не требует и не выполняет повторную генерацию target assets.

## Ограничения и риски этапа 11

- Интерактивный rendered lighting pass на всех пяти production prefabs не выполнялся: в `PerformanceLab` нет impact emitter/visual fixture, а добавлять gameplay-заглушку в этот этап запрещено. Математика, runtime upload и renderer lifecycle проверены Unity tests; финальное освещение под косым светом остаётся ручным visual gate.
- `0 B` доказано только для двух прогретых managed CPU scopes текущего EditMode thread. Mesh API, component/batcher целиком, native allocations, worker threads, player build и IL2CPP не входят в measurement. 60 FPS и p95/p99 не заявлены.
- Immutable grid безопасен в пределах profile cumulative cap, но большой cap расширяет query и снижает selectivity. Small-mesh linear fallback и `32 768`-cell full fallback считаются, однако worst-case five-target timing ещё не снят.
- Full-normal fallback при `>= 60%` dirty triangles и `RecalculateTangents` для разрешённых policies могут дать spike; counters/markers готовы, standalone Profiler capture отсутствует. Численная tangent quality отдельно не сравнивалась с авторским reference.
- Stable proxy collider сохранён; runtime MeshCollider recook не добавлен. Recovery/restore, projectiles, weapons, collision/explosion producers, replay tracks, production map/HUD по-прежнему вне этапа.
- Git repository отсутствует. Второй зафиксированный внешний TestResults incident показывает, что будущие test wrappers обязаны всегда включать root-contained `-perfTestResults`; интерактивный Editor может писать layout вне root и не является strict root-safe без дополнительной изоляции.

## Следующий допустимый этап после этапа 11

Stage 11 готов к следующему отдельно указанному номеру промпта: будущие producers/recovery/replay могут использовать единый impact contract, clock order, stable target IDs, spatial/topology caches и one-frame positions/normals commit без догадок. Самостоятельно начинать следующий этап, projectiles, replay, recovery, collider recook, production map/HUD или package upgrade запрещено.

## Что завершено на этапе 12

- `RuntimeMeshData` хранит exact `OriginalBounds` и один conservative envelope, расширенный на `2 × MaximumCumulativeDisplacementMeters`. Geometry upload использует `DontRecalculateBounds`; после batch envelope назначается только при переходе из reset-состояния, а не на каждую pellet.
- `ResetDeformation` очищает queued/boundary state, восстанавливает original vertices/normals/tangents и mutable dirty-normal accumulators, возвращает exact source bounds в том же frame-gated upload. Успешный return означает, что batcher действительно принял commit; при недоступном/full batcher CPU state остаётся dirty для retry, но API не сообщает ложный успех.
- Exact serialized `ColliderUpdatePolicy`: `StaticProxy=0`, `ThrottledMeshCollider=1`, `OnDeformationEnd=2`, `ImmediateReference=3`. Интервал throttle валидируется в диапазоне `0.05–1.0 s`; production assets явно сериализуют `0.15 s`.
- Для dynamic policies `RuntimeColliderSync` создаёт отдельную instance-owned Mesh, поэтому visual `SetVertices` не вызывает неучтённый cook. Sync идёт только после render commit; MeshCollider временно отсоединяется, получает один positions snapshot и назначается обратно под marker `ImpactLab.Deformation.ColliderSync`.
- Dirty impacts coalesce-ятся по geometry generation. Throttled режим использует unscaled-time debounce, OnDeformationEnd поддерживает boundary latch до simulation tick, ImmediateReference делает максимум один recook на coalesced render commit. Reset dynamic fixture обходит debounce и выполняет ровно один post-upload sync.
- Перед initialization и каждым collider sync fail-closed отклоняется non-kinematic `Rigidbody`; исключение при snapshot восстанавливает последнее collider assignment. `MeshUpdateBatcher` не принимает upload без места в fixed target registry и после flush заново ставит зарегистрированное dirty mesh work на следующий frame token, поэтому неудачный/full upload attempt не оставляет reset только в CPU state.
- Development overlay показывает policy (`StaticProxy/INTENTIONAL`, `ImmediateReference/DEBUG`), dirty state, `Never`/last sync, target/aggregate recook counts, collider time и geometry/synced generation. Public diagnostics доступны на `DeformableMesh` и `MeshUpdateBatcher`.
- Все пять production profiles используют `StaticProxy`; пять prefabs содержат 16 `DeformableMesh`, zero `MeshCollider`, zero `Rigidbody` и только authored primitive `CollisionProxy`. Production prefabs/scenes не перестраивались и Stage 7 builder не запускался.
- Создан `COLLIDER_POLICY.md` с рекомендациями T01–T05. T01/T02/T04 — только StaticProxy; T03 допускает лишь отдельную measured debug fixture; T05 dynamic запрещён до будущего одного aggregate collision representation. Pixel-perfect совпадение мелких dents не обещается.

## Изменённые first-party файлы этапа 12

Новые runtime/docs/tests:

- `Assets/ImpactLab/Runtime/Deformation/ColliderUpdatePolicy.cs` и `.meta`;
- `Assets/ImpactLab/Runtime/Deformation/RuntimeColliderSync.cs` и `.meta`;
- `Assets/ImpactLab/Docs/COLLIDER_POLICY.md` и `.meta`;
- `Assets/ImpactLab/Tests/EditMode/Stage12ColliderPolicyTests.cs` и `.meta`;
- `Assets/ImpactLab/Tests/PlayMode/Stage12BoundsColliderPlayModeTests.cs` и `.meta`.

Изменённый runtime/editor contract:

- `Assets/ImpactLab/Runtime/Deformation/DeformationProfile.cs`;
- `Assets/ImpactLab/Runtime/Deformation/ImpactResponseCalculator.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DirtyNormalSolver.cs`;
- `Assets/ImpactLab/Runtime/Deformation/RuntimeMeshData.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationProfiler.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformableMesh.cs`;
- `Assets/ImpactLab/Runtime/Deformation/MeshUpdateBatcher.cs`;
- `Assets/ImpactLab/Runtime/UI/SimulationClockStatusView.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage8ProfileSetup.cs`.

Profile assets:

- `Assets/ImpactLab/Data/DeformationProfiles/DP_Wood_Anisotropic.asset`;
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Basalt_RigidNoisy.asset`;
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Steel_WidePlastic.asset`;
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Concrete_Granular.asset`;
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Soft_Sandbag.asset`.

Обновлённые regression tests и документация:

- `Assets/ImpactLab/Tests/EditMode/Stage8ImpactContractTests.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage10DeformableMeshTests.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage11TangentPolicyTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage10DeformableMeshPlayModeTests.cs`;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md`;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Machine-readable evidence: `work/stage12/final/reports/final_audit.json`, valid schema `ImpactLab.Stage12.FinalAudit.v1`, SHA-256 `E08B4E627604B1B253C51922515CD93BB1AA70308F2C73D500ED64E2C5B511C9`.

Existing full EditMode setup/smoke tests повторно сохраняют пять `FXP_*` assets и открывают/сохраняют три managed scenes, поэтому их timestamps обновились. Stage 12 не менял их intended semantic data и не запускал production target builder. Git repository отсутствует, поэтому filesystem metadata нельзя выдать за byte-diff.

## Проверки этапа 12

Все Unity-процессы запускались из `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe` без `-nographics`; `APPDATA`, `LOCALAPPDATA`, `TEMP/TMP`, GI cache, logs, XML и performance JSON перенаправлялись внутрь `D:\Кеф\work\stage12`. Каждый test command содержал одновременно root-contained `-testResults` и `-perfTestResults`.

Baseline до изменений:

- compile/import: `-batchmode -quit -projectPath D:\Кеф -giCustomCacheLocation D:\Кеф\work\stage12\baseline\gi-cache -logFile D:\Кеф\work\stage12\baseline\logs\compile.log` — OS exit `0`;
- full EditMode — `92/92`, failed/skipped `0`, duration `12.1705543 s`;
- full PlayMode — `9/9`, failed/skipped `0`, duration `1.551108 s`;
- baseline project/compiler/PhysX error-pattern matches: `0`.

Финальная compilation и targeted Stage 12:

- final compile/import после runtime/test/docs hardening: `-batchmode -quit -projectPath D:\Кеф -giCustomCacheLocation D:\Кеф\work\stage12\final\gi-cache -logFile D:\Кеф\work\stage12\final\logs\compile-05.log` — `Tundra build success`, Unity log завершён `return code 0`;
- targeted EditMode: `-runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage12ColliderPolicyTests -testResults D:\Кеф\work\stage12\final\tests\targeted-editmode-05.xml -perfTestResults D:\Кеф\work\stage12\final\tests\targeted-editmode-05-performance.json -logFile D:\Кеф\work\stage12\final\logs\targeted-editmode-05.log -giCustomCacheLocation D:\Кеф\work\stage12\final\gi-cache` — `8/8`, failed/skipped `0`, duration `0.1497912 s`;
- targeted PlayMode: `-runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage12BoundsColliderPlayModeTests -testResults D:\Кеф\work\stage12\final\tests\targeted-playmode-04.xml -perfTestResults D:\Кеф\work\stage12\final\tests\targeted-playmode-04-performance.json -logFile D:\Кеф\work\stage12\final\logs\targeted-playmode-04.log -giCustomCacheLocation D:\Кеф\work\stage12\final\gi-cache` — `6/6`, failed/skipped `0`, duration `4.3651791 s`.

Финальные regression suites:

- full EditMode: `-runTests -testPlatform EditMode -testResults D:\Кеф\work\stage12\final\tests\full-editmode-03.xml -perfTestResults D:\Кеф\work\stage12\final\tests\full-editmode-03-performance.json -logFile D:\Кеф\work\stage12\final\logs\full-editmode-03.log -giCustomCacheLocation D:\Кеф\work\stage12\final\gi-cache` — `100/100`, failed/skipped/inconclusive `0`, duration `11.1287801 s`;
- full PlayMode: `-runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage12\final\tests\full-playmode-03.xml -perfTestResults D:\Кеф\work\stage12\final\tests\full-playmode-03-performance.json -logFile D:\Кеф\work\stage12\final\logs\full-playmode-03.log -giCustomCacheLocation D:\Кеф\work\stage12\final\gi-cache` — `15/15`, failed/skipped/inconclusive `0`, duration `5.9652025 s`;
- наборы не содержат Unity Performance Tests, поэтому framework не создал performance JSON; обязательные explicit `-perfTestResults` paths всё равно были переданы и предотвратили внешний fallback;
- final compiler/exception/PhysX/MeshCollider cooking error-pattern matches: `0`;
- external read-only canary `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не изменился: length `10869`, UTC ticks `639204040253859215`, SHA-256 `3F3968BF7621FB1ECDB7645E2431B83971ADC5A40E4D7920AF9EB6987AB5E3EB`.

Targeted EditMode сначала выявил, что новый `MeshCollider.attachedRigidbody` может быть `null` до интеграции authoring component в physics scene. Runtime validation усилена fallback-поиском `GetComponentInParent<Rigidbody>(true)`; неудачные `5/8` сохранены в `targeted-editmode.xml`/`targeted-editmode-03.xml`, финальный retry прошёл `8/8`. Ошибка не подавлялась.

PlayMode Stage 12 подтверждает:

- все vertices при фактическом достижении `0.2 m` maximum displacement находятся внутри runtime bounds, `GeometryUtility.TestPlanesAABB` принимает renderer;
- 10 pellets с одним tick дают один upload; до истечения `1 s` throttle collider остаётся dirty с `0` recooks, затем выполняется ровно один recook, а не 10;
- после первого throttled sync collision runtime mesh совпадает с committed vertices, а PhysX raycast hit-point/distance смещаются относительно исходной поверхности; повторное попадание приводит ко второму sync;
- StaticProxy сохраняет BoxCollider и `0` recooks; runtime overlay явно показывает `StaticProxy/INTENTIONAL`, `DIRTY True`, `SYNC Never`;
- reset возвращает exact original geometry/normals/bounds, форсирует один dynamic sync до истечения `1 s` throttle, после reset MeshCollider действительно принимает physics raycast, а следующий hit снова переводит bounds в conservative envelope;
- `OnDeformationEnd` оставляет committed dirty collider без recook до явной boundary и после неё объединяет 10 pellets в один recook;
- `Application.logMessageReceived` не перехватил PhysX/MeshCollider cooking warnings/errors; финальный полный Unity log также дал `0` соответствующих error-pattern matches.

## Ручная проверка этапа 12

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`, дождаться compile и запустить оба класса Stage 12 в Test Runner; ожидать `8/8` EditMode и `6/6` PlayMode.
2. В каждом T01–T05 prefab проверить `Collider Policy = StaticProxy (0)`, `Collider Sync Interval = 0.15 s`, отсутствие `Rigidbody`/`MeshCollider` и наличие отдельного primitive `CollisionProxy`. Не запускать Stage 7 builder.
3. На несохраняемой procedural fixture запустить max-profile dents у границы mesh и включить wireframe/collider gizmos. Renderer не должен исчезать; overlay должен показывать policy, dirty, `Never`/last sync, recook и generations.
4. Для dynamic проверки использовать только отдельную fixture с readable mesh, same-object static `MeshCollider` и клоном profile: `ThrottledMeshCollider` `0.1–0.2 s`, затем burst 10 pellets и повторный hit; отдельно проверить `OnDeformationEnd` и reset. Production assets не переключать.
5. В Profiler найти `ImpactLab.Deformation.ColliderSync`; сопоставить каждый marker с одним increment recook counter. Убедиться, что Console не содержит PhysX cooking/non-convex/non-kinematic errors.

Интерактивный Editor и rendered five-target visual review в автоматическом проходе этапа 12 не выполнялись: strict root-only contract не гарантирует, что Editor layout/preferences останутся внутри `D:\Кеф`. Реальная runtime geometry, camera-frustum acceptance, raycasts, collider cooking и reset проверены batchmode PlayMode tests; визуальное качество остаётся ручным gate.

## Ограничения и риски этапа 12

- Production `StaticProxy` сознательно не повторяет каждую мелкую visual dent; hit может зарегистрироваться на исходной proxy surface. Это задокументированный компромисс, а не обещание pixel-perfect collision.
- Dynamic reference path использует отдельную runtime Mesh, но topology source render mesh. Упрощённая deformable collision topology/mapping не реализована; production T03/T05 opt-in без неё и standalone measurement запрещён.
- Initial assignment runtime collider mesh создаёт исходный PhysX shape, но `ColliderRecookCount` считает только deformation/reset updates после initialization; debug `Last Sync` остаётся `Never` до первого такого update.
- Functional tests доказывают batching, policy order и отсутствие cooking errors на малой procedural grid. Они не измеряют стоимость PhysX cook production meshes, 5–10 Hz budget, CPU/GPU p95/p99, full-frame GC, player build или hardware spikes.
- Smooth recovery/restore animation, projectile/weapon/collision/explosion producers, replay tracks, production map/HUD не реализованы и не должны считаться частью reset API этапа 12.
- Git repository отсутствует. Historical/current files сохранялись без rollback; Stage 7 rebuild tool не запускался. Root-contained test/performance paths обязательны и далее из-за внешнего TestResults canary incident.

## Следующий допустимый этап после этапа 12

Этап 12 завершён и проект готов к отдельно предоставленному промпту 13. Следующий этап может опираться на safe bounds, exact reset foundation, stable policy enum, post-upload dirty/generation scheduling и production StaticProxy defaults. Самостоятельно начинать prompt 13, добавлять projectiles/replay/smooth recovery, production dynamic collider mapping, карту/HUD или обновлять packages запрещено.

## Что завершено на этапе 13

- Добавлен source-side `CollisionImpactEmitter` на принадлежащий источнику `Rigidbody`. Hot path обрабатывает только `OnCollisionEnter`, читает `collision.impulse`, `collision.relativeVelocity`, массу source body и contacts через `GetContact`; `collision.contacts`, LINQ и растущие коллекции не используются.
- Minimum impulse и normal closing-speed работают как совместный gate. До их прохождения, до clock/liveness gate и до per-receiver cooldown timestamp не выдаётся, поэтому слабые/подавленные callbacks не расходуют deterministic sequence.
- Один collision manifold детерминированно сводится к одной representative point/normal: выбирается максимальная closing component, tie-break идёт по координатам. Normal фиксируется наружу от target, velocity/incoming — внутрь target; полный manifold impulse локализуется в выбранной точке как документированная аппроксимация.
- Fixed-capacity cooldown `1–32` хранится на emitter per receiver, то есть фактически per source/target pair. `OnCollisionStay` не является producer path; быстрый bounce/re-entry подавляется, oldest-slot eviction считается. После окна повторный impact разрешён.
- Timestamp и seed берутся только из primary live `SimulationClock`; используется ordered overload `ImpactData.TryCreateImpulse(ImpactKind.Collision, ...)`. Material response по-прежнему полностью определяется `DeformationProfile`; emitter/relay не знают concrete material/object names.
- `DeformationCollisionReceiver` — явный target-root relay к сериализованному `IImpactReceiver`. Это связывает sibling `CollisionProxy` и `DeformableShell`, не добавляя и не изменяя collider/Rigidbody цели.
- Отдельно хранятся telemetry последней попытки и последнего принятого impact. Показаны measured impulse, closing speed, source mass/kinetic energy, deformation-equivalent energy, dispatch/threshold/cooldown counters и last rejection. Collision path имеет marker `ImpactLab.Impacts.EmitCollisionImpact`.
- `PerformanceLab` через Unity API получил отдельный `Stage13 Collision Ram Demo`: connected scene-instance T03, scene-only relay override, один owned kinematic-at-idle/dynamic-on-launch ram body, один BoxCollider, visual-only shaft без physics components, key light и development controls `Launch`, `Reset Ram`, `Reset Target`, `Reset + Launch`. `autoLaunch=false`; прямой запуск без Bootstrap честно отказывается без создания локального clock.
- Ram defaults: `80 kg`, `7 m/s`, nominal `1960 J`, threshold `25 N·s` + `2 m/s`, radius `0.36 m`, cooldown `0.35 s`, capacity `8`. Target остаётся без `Rigidbody`/`MeshCollider`, использует пять authored primitive proxy colliders и `StaticProxy`, поэтому collision recook count остаётся `0`.
- Setup tool выполняет save/reopen, strict validation и zero-change второй проход. Финальный повтор не изменил scene bytes; fixture signature `E0D31AD5CE873A9675AC38F838654A507F5FACEABAD41E9BB4BF66CB46AF2A81`, scene SHA-256 до/после финального setup одинаков: `8758C758BC88B8EEB05EBA104326804CF423D4AE826999ABF42B9527CCA4E617`.
- Создан `REQUIREMENTS_TRACEABILITY.md`: collision — реализованный отдельный scenario; bullet и explosion — отдельные обязательные, но ещё `contract-only / future` scenarios поверх того же `IImpactReceiver`. Collision ram не засчитывается за bullet/explosion.

## Изменённые first-party файлы этапа 13

Новые runtime/editor/tests/docs файлы и их `.meta`:

- `Assets/ImpactLab/Runtime/Impacts/CollisionImpactEmitter.cs`;
- `Assets/ImpactLab/Runtime/Impacts/DeformationCollisionReceiver.cs`;
- `Assets/ImpactLab/Runtime/Impacts/CollisionRamDemoController.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage13CollisionSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage13CollisionImpactTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage13CollisionImpactPlayModeTests.cs`;
- `Assets/ImpactLab/Docs/REQUIREMENTS_TRACEABILITY.md`.

Изменены существующие файлы:

- `Assets/ImpactLab/Runtime/AssemblyInfo.cs` — PlayMode friend assembly только для bounded internal test hooks;
- `Assets/ImpactLab/Scenes/PerformanceLab.unity` — только scene-level managed collision fixture/camera framing;
- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-033;
- `Assets/ImpactLab/Docs/TECH_SPEC_RU.md`;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-026;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Ни один production target prefab/material/source mesh не изменён. SHA-256 всех пяти `TGT_*_Candidate.prefab` и `.meta`, `ProjectVersion.txt`, manifest и lock совпали с baseline. Stage 7 builder, Apply/Unpack prefab и ручное редактирование scene/prefab YAML не выполнялись.

## Проверки этапа 13

Все Unity-процессы использовали `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, project path `D:\Кеф`, без `-nographics`. Для каждого test command одновременно переданы root-contained `-testResults` и `-perfTestResults`; `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP/TMP`, GI cache, logs и results перенаправлялись в соответствующую папку `D:\Кеф\work\stage13`.

Baseline до изменений:

- compile/import — Unity exit `0`, compiler/error-pattern matches `0`;
- full EditMode `100/100`, failed/skipped/inconclusive `0`, duration `22.2906399 s`;
- full PlayMode `15/15`, failed/skipped/inconclusive `0`, duration `7.4811016 s`.

Финальные команды и результаты:

- final compile/import: `-batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage13\final-compile\logs\compile.log -giCustomCacheLocation D:\Кеф\work\stage13\final-compile\gi-cache` — Unity exit `0`, `Tundra build success`, compiler/warning/exception/crash matches `0`;
- scene setup: `-batchmode -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage13CollisionSetup.RunBatch -logFile D:\Кеф\work\stage13\final-setup\logs\setup.log -giCustomCacheLocation D:\Кеф\work\stage13\final-setup\gi-cache` — Unity exit `0`, bad matches `0`, signature `E0D31A...AF2A81`, scene hash unchanged by final pass;
- targeted EditMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage13CollisionImpactTests -testResults D:\Кеф\work\stage13\targeted-editmode-3\tests\editmode.xml -perfTestResults D:\Кеф\work\stage13\targeted-editmode-3\perf\editmode.json -logFile D:\Кеф\work\stage13\targeted-editmode-3\logs\editmode.log -giCustomCacheLocation D:\Кеф\work\stage13\targeted-editmode-3\gi-cache` — `8/8`, duration `1.7474643 s`, bad matches `0`;
- targeted PlayMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage13CollisionImpactPlayModeTests -testResults D:\Кеф\work\stage13\targeted-playmode-4\tests\playmode.xml -perfTestResults D:\Кеф\work\stage13\targeted-playmode-4\perf\playmode.json -logFile D:\Кеф\work\stage13\targeted-playmode-4\logs\playmode.log -giCustomCacheLocation D:\Кеф\work\stage13\targeted-playmode-4\gi-cache` — `2/2`, duration `0.7490411 s`, bad matches `0`;
- full EditMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform EditMode -testResults D:\Кеф\work\stage13\full-editmode-2\tests\editmode.xml -perfTestResults D:\Кеф\work\stage13\full-editmode-2\perf\editmode.json -logFile D:\Кеф\work\stage13\full-editmode-2\logs\editmode.log -giCustomCacheLocation D:\Кеф\work\stage13\full-editmode-2\gi-cache` — `108/108`, duration `12.4802694 s`, bad matches `0`;
- full PlayMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform PlayMode -testResults D:\Кеф\work\stage13\full-playmode-3\tests\playmode.xml -perfTestResults D:\Кеф\work\stage13\full-playmode-3\perf\playmode.json -logFile D:\Кеф\work\stage13\full-playmode-3\logs\playmode.log -giCustomCacheLocation D:\Кеф\work\stage13\full-playmode-3\gi-cache` — `17/17`, duration `6.4935548 s`, compiler/test/PhysX/cooking/kinematic error matches `0`;
- visual evidence: `-batchmode -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage13CollisionSetup.CapturePreviewBatch -logFile D:\Кеф\work\stage13\visual-3\logs\capture.log -giCustomCacheLocation D:\Кеф\work\stage13\visual-3\gi-cache` — Unity exit `0`; `work/stage13/visual/performance_lab_stage13.png`, `1600×900`, `189348` bytes, SHA-256 `4629B72CBE47BF2E6C326301AB1F208665621597532267872E96DD46EF40D369`.

Наборы не содержат Unity Performance Tests, поэтому framework не создал performance JSON; explicit paths всё равно были переданы и исключили внешний fallback. Read-only canary `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не изменён: length `10869`, UTC ticks `639204040253859215`, SHA-256 `3F3968BF7621FB1ECDB7645E2431B83971ADC5A40E4D7920AF9EB6987AB5E3EB`.

Неудачные промежуточные проверки сохранены, а причины исправлены: первый runtime compile выявил `SimulationMode` ambiguity; первый full PlayMode `16/17` показал, что cooldown rejection может следовать после accepted compound-proxy callback и затирать display telemetry; второй full PlayMode `16/17` выявил уже загруженную PerformanceLab scene в suite-order. Добавлены explicit alias, отдельная accepted telemetry и order-independent scene/listener lifecycle. Финальные повторы полностью прошли; тесты не отключались и ошибки не подавлялись.

Stage 13 tests подтверждают:

- ниже каждого threshold request отсутствует и clock sequence не меняется;
- выше thresholds создаётся ровно один валидный ordered `Collision/Impulse` request с физически согласованными normal/incoming/velocity, source mass и energy telemetry;
- representative contact не зависит от порядка synthetic contacts, а world point деформирует ожидаемую локальную область production T03 mesh; удалённый vertex остаётся неизменным;
- cooldown разделён per receiver, не расходует rejected sequence и разрешает повтор после simulation-time interval; одинаковый extracted input с fresh same-seed clocks bit-exact воспроизводим;
- реальная isolated PhysicsScene даёт один `OnCollisionEnter` и последующие `OnCollisionStay` не создают spam; target Collider/Rigidbody properties не меняются;
- authored PerformanceLab ram остаётся idle до explicit launch, создаёт один committed dent, показывает положительные measured impulse/energy, сохраняет `0` collider recooks и после reset возвращает exact original vertices;
- target остаётся статичным на primitive StaticProxy, а Console/log capture не получает PhysX/cooking/non-kinematic errors.

## Ручная проверка этапа 13

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`, дождаться compile; в Test Runner ожидать Stage 13 EditMode `8/8` и PlayMode `2/2`.
2. Открыть `Bootstrap.unity`, затем `PerformanceLab.unity` additively и сделать `PerformanceLab` active scene до Play. Это оставляет primary Bootstrap clock и не запускает переход в Polygon17.
3. В Play убедиться, что ram неподвижен до кнопки `Launch`. Overlay должен показывать `80 kg`, `7 m/s`, nominal `1960 J`; после удара — measured impulse/closing speed/source KE/equivalent energy и один dispatch. Кнопки `Reset Ram`, `Reset Target`, `Reset + Launch` должны работать; для повторного немедленного удара учитывать cooldown `0.35 s`.
4. В Inspector/Gizmos проверить, что T03 target instance не содержит `Rigidbody`/`MeshCollider`, сохраняет пять primitive children под `CollisionProxy`, а visual-only `Ram Shaft` не имеет physics components. `Collider Recook Count` должен оставаться `0`.
5. Проверить Console: не должно быть PhysX cooking, non-convex, non-kinematic или collision exceptions. В Profiler найти `ImpactLab.Impacts.EmitCollisionImpact`.
6. Прямой запуск только `PerformanceLab` без Bootstrap является отрицательной проверкой: `TryLaunch` должен отказаться со статусом `BOOTSTRAP LIVE CLOCK REQUIRED`, а не создавать локальный clock.

## Ограничения и риски этапа 13

- Полный manifold impulse локализуется в одной representative contact point. Это контролируемая аппроксимация, а не обещание распределённого pressure solve.
- Actual PhysX contact ordering, impulse и trajectory не обещаны bit-exact между платформами/машинами. Воспроизводима нормализация одинакового уже извлечённого input и clock state; будущий replay не должен повторно симулировать forces как источник истины.
- `OnCollisionEnter`-only и cooldown намеренно подавляют resting contact и быстрый bounce/re-entry. Для длительного crushing/pressure damage нужен отдельный bounded producer, а не включение `OnCollisionStay` в dent path.
- Fixed cooldown capacity может вытеснить старейший receiver; eviction диагностируется. Scene defaults рассчитаны на один service target, не на массовую collision arena.
- T03 использует `StaticProxy`: visual dent и collision surface расходятся, collider recook отсутствует. Pixel-perfect collider matching не обещается.
- Ram fixture — служебная демонстрация, не production map и не standalone performance benchmark. Player build, hardware p95/p99/GC capture и cross-platform PhysX validation не выполнялись.
- Bullet/projectile и explosion producers не реализованы; они остаются отдельными обязательными future scenarios в `REQUIREMENTS_TRACEABILITY.md` и не засчитываются collision demo.
- Git repository отсутствует. Packages, Editor и render pipeline не обновлялись.

## Следующий допустимый этап после этапа 13

Этап 13 завершён, и проект готов к отдельно предоставленному промпту 14. Следующий этап может опираться на общий ordered `IImpactReceiver`, collision producer/relay, source cooldown diagnostics, static production proxy policy и проверенный PerformanceLab fixture. Самостоятельно начинать prompt 14, реализовывать bullet/explosion/replay/recovery, менять production collider mapping, строить карту/HUD или обновлять packages запрещено.

## Что завершено на этапе 14

- Добавлены стабильные value contracts `RestoreMode`, `RestoreTimingMode`, `RestoreOptions`, `RestoreCommandResult`, `RestoreStateSnapshot`, `RestorePatch` и terminal `RestoreEvent`. Immediate является валидным `default`; Smooth задаётся либо duration `0.001–120 s`, либо speed `0.0001–100 m/s`. Невалидные options отклоняются typed result до выдачи clock sequence.
- Единственный Bootstrap-owned `TargetService` содержит fixed-capacity registry активных `DeformableMesh`, отсортированный по уникальному `StableTargetId`, и публичные команды `RestoreCurrentTarget`, `RestoreTarget(targetId)` и `RestoreAllTargets`. Current target можно выбрать через `TrySetCurrentTarget`; all-target command получает один clock-issued timestamp и обходит registry в stable-ID order.
- Immediate и совместимый `ResetDeformation` используют один exact-original core. Он очищает старые pending requests/order boundaries, точно копирует original positions/normals/tangents, сбрасывает dirty-normal и spatial diagnostics, current deformation statistics и dirty flags, возвращает original bounds и затем завершает lifecycle только после coalesced render upload и требуемого collider sync.
- Smooth один раз копирует factual current positions в заранее выделенный instance buffer и считает `original + (capturedStart - original) × (1 - normalizedProgress)` по `SimulationClock`. Progress абсолютный и не зависит от количества render frames/catch-up chunking; pause его не продвигает. Terminal sample всегда выполняет exact copy originals, поэтому asymptotic float tail и накопление drift отсутствуют.
- Несколько smooth samples одного render frame сохраняют прежний one-frame gate: full dirty-normal closure решается один раз перед coalesced `SetVertices`/`SetNormals`. Tangents соблюдают `Off`/`Debounced`/`FullReference`/`OnImpactEnd`; staged original tangent upload отменяется, если до flush приходит новый factual impact.
- Только полностью валидный, совместимый по profile/order и помещающийся в queue impact отменяет active restore. Он продолжает solver от фактической partial geometry без snap. Invalid, out-of-order и queue-full input restore не прерывает. Terminal cancellation/supersede event публикуется после завершения внешней state mutation, поэтому callback видит уже committed queue/new lifecycle.
- Restore участвует в том же строгом per-target timestamp order, что impacts. Старый reentrant `RestoreAll` не может очистить более новый impact/restore на ещё не посещённом target; результат становится наблюдаемым `PartiallyAccepted`.
- `StaticProxy` после exact restore остаётся без recook и считается synchronized с исходным proxy. `ThrottledMeshCollider`, `OnDeformationEnd` и `ImmediateReference` используют существующую отдельную runtime collider Mesh; exact terminal state делает ровно один forced post-upload sync независимо от throttle/end boundary. Targets остаются статичными, сложный concave collider не прикрепляется к non-kinematic `Rigidbody`.
- Session deformation statistics возвращаются к нулю; lifetime upload/recook/profiler counters остаются монотонными. Добавлены markers `ImpactLab.Deformation.RestoreCommand`, `ImpactLab.Deformation.RestoreAdvance` и `ImpactLab.Deformation.RestoreFinalize`.
- `ServiceBootstrap` создаёт/публикует/освобождает `TargetService`, а bootstrap health включает его готовность. `CollisionRamDemoController.ResetTarget` использует public target service при наличии Bootstrap и сохраняет прежний exact fallback только для bounded negative/direct fixture path.
- Документация обновлена D-034/KI-027 и restore/collider/performance guidance. Explicit restore отделён от ещё не реализованных passive `DeformationRecoveryMode`, recorder/GeometryTrack playback и HUD replay controls.

## Изменённые first-party файлы этапа 14

Новые runtime/tests файлы и их `.meta`:

- `Assets/ImpactLab/Runtime/Deformation/RestoreContracts.cs`;
- `Assets/ImpactLab/Runtime/Targets.meta`;
- `Assets/ImpactLab/Runtime/Targets/TargetService.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage14RestoreTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage14RestorePlayModeTests.cs`.

Изменены существующие файлы:

- `Assets/ImpactLab/Runtime/Core/BootstrapHealth.cs`;
- `Assets/ImpactLab/Runtime/Core/ServiceBootstrap.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformableMesh.cs`;
- `Assets/ImpactLab/Runtime/Deformation/RuntimeMeshData.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DirtyNormalSolver.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformationProfiler.cs`;
- `Assets/ImpactLab/Runtime/Impacts/CollisionRamDemoController.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage12BoundsColliderPlayModeTests.cs` — добавлен regression на public restore + dynamic collider lifecycle;
- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-034;
- `Assets/ImpactLab/Docs/TECH_SPEC_RU.md`;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-027;
- `Assets/ImpactLab/Docs/COLLIDER_POLICY.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Production scenes, target prefabs, imported/generated source meshes, BakeData, materials и profiles не изменялись. Current SHA-256 всех пяти target prefabs совпадает с Stage 13 baseline: Wood `6E1EBD9A7C036A34EA412A59823ADE5C6D3C57CFEAE4167D3B3C3708578FEA68`, Basalt `2BF6A016E050895CAFA8DA1A84507994B80DC528A5257D6BB95CC6F00EBC09D8`, Steel `E607EF70B64C74226660939D3F883F63F35100216B90E7A0049C64CBCFF4E1DB`, Concrete `ABA84DF426E7388F0B8F66E1BCAA117F189659592580EC2D3D12AD6D13C69848`, Soft `E209A28558136F969DF6361605B09E1CDDD45E13943E2EB0CEA1C10D6C9FA34D`.

## Проверки этапа 14

Использован Unity `6000.3.17f1`: `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, project path `D:\Кеф`, без `-nographics`. Перед каждым запуском абсолютные output paths проверялись как `D:\Кеф\...`; `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP/TMP`, GI cache, logs и results направлялись в отдельную папку `D:\Кеф\work\stage14`. Каждый test command получил одновременно root-contained `-testResults` и `-perfTestResults`.

Baseline Stage 13 до изменений:

- compile/import — Unity return code `0`, compile/error matches `0`;
- full EditMode `108/108`, failed/skipped `0`, duration `14.4016147 s`;
- full PlayMode `17/17`, failed/skipped `0`, duration `6.5776109 s`.

Финальные команды и результаты:

- final compile/import после документации: `-batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage14\final-compile\logs\compile.log -giCustomCacheLocation D:\Кеф\work\stage14\final-compile\gi-cache` — Unity return code `0`, `Tundra build success`, compiler/error/warning/exception/crash matches `0`;
- targeted EditMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage14RestoreTests -testResults D:\Кеф\work\stage14\targeted-editmode-01\tests\editmode.xml -perfTestResults D:\Кеф\work\stage14\targeted-editmode-01\perf\editmode.json -logFile D:\Кеф\work\stage14\targeted-editmode-01\logs\editmode.log -giCustomCacheLocation D:\Кеф\work\stage14\targeted-editmode-01\gi-cache` — `11/11`, failed/skipped `0`, duration `0.5850738 s`;
- targeted Stage 14 PlayMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage14RestorePlayModeTests -testResults D:\Кеф\work\stage14\targeted-playmode-stage14-03\tests\playmode.xml -perfTestResults D:\Кеф\work\stage14\targeted-playmode-stage14-03\perf\playmode.json -logFile D:\Кеф\work\stage14\targeted-playmode-stage14-03\logs\playmode.log -giCustomCacheLocation D:\Кеф\work\stage14\targeted-playmode-stage14-03\gi-cache` — `3/3`, failed/skipped `0`, duration `0.7972045 s`, PhysX/MeshCollider cooking error matches `0`;
- targeted dynamic-collider reference: `-batchmode -runTests -projectPath D:\Кеф -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage12BoundsColliderPlayModeTests.Stage14TargetServiceRestoreSynchronizesExactMeshBoundsAndDynamicCollider -testResults D:\Кеф\work\stage14\targeted-playmode-01\tests\playmode.xml -perfTestResults D:\Кеф\work\stage14\targeted-playmode-01\perf\playmode.json -logFile D:\Кеф\work\stage14\targeted-playmode-01\logs\playmode.log -giCustomCacheLocation D:\Кеф\work\stage14\targeted-playmode-01\gi-cache` — `1/1`, duration `0.6296358 s`;
- full EditMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform EditMode -testResults D:\Кеф\work\stage14\full-editmode-01\tests\editmode.xml -perfTestResults D:\Кеф\work\stage14\full-editmode-01\perf\editmode.json -logFile D:\Кеф\work\stage14\full-editmode-01\logs\editmode.log -giCustomCacheLocation D:\Кеф\work\stage14\full-editmode-01\gi-cache` — `119/119`, failed/skipped `0`, duration `27.9670843 s`;
- full PlayMode: `-batchmode -runTests -projectPath D:\Кеф -testPlatform PlayMode -testResults D:\Кеф\work\stage14\full-playmode-02\tests\playmode.xml -perfTestResults D:\Кеф\work\stage14\full-playmode-02\perf\playmode.json -logFile D:\Кеф\work\stage14\full-playmode-02\logs\playmode.log -giCustomCacheLocation D:\Кеф\work\stage14\full-playmode-02\gi-cache` — `21/21`, failed/skipped `0`, duration `9.3555024 s`, compiler/PhysX/MeshCollider cooking error matches `0`.

Unity Performance Tests в suites отсутствуют, поэтому framework не создал JSON, хотя explicit `-perfTestResults` передавался каждому test run. Неудачный промежуточный full PlayMode `20/21` и targeted повтор `2/3` сохранены: новый test ожидал только upload counter и мог принять уже запланированный smooth upload за обработку нового impact. Условие дополнено factual `ProcessedRequestCount`; runtime не ослаблялся, тест не отключался, финальные повторы прошли.

Stage 14 tests подтверждают:

- Immediate после нескольких impacts возвращает byte/exact positions/normals/tangents, original bounds, нулевые solver/spatial/statistics/dirty states и terminal event только после render/collider synchronization;
- Smooth использует captured start и одинаковый Clock progress при разных Advance chunking, не движется на pause, поддерживает duration/speed и заканчивается exact originals;
- current/specific/all routing изолирует targets; all делит один timestamp; один target не меняет остальные, all восстанавливает все зарегистрированные targets;
- валидный impact посреди restore публикует cancellation после committed queue mutation, продолжает solve из partial state; invalid ordering не перезаписывает более новое state;
- delayed restore upload не возвращает stale original tangents поверх нового impact для `Debounced` и `OnImpactEnd`;
- 24 последовательных impact/Immediate/Smooth cycles не накапливают drift;
- production Wooden Gate source asset сохраняет file SHA и geometry/sharedMesh, runtime владеет отдельной Mesh;
- dynamic `ThrottledMeshCollider` и `OnDeformationEnd` получают ровно один forced exact terminal sync; StaticProxy сохраняет `0` recooks; target не имеет non-kinematic `Rigidbody`; Console capture не получил PhysX/cooking failures.

Read-only external canary `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не изменён: length `10869`, UTC ticks `639204040253859215`, SHA-256 `3F3968BF7621FB1ECDB7645E2431B83971ADC5A40E4D7920AF9EB6987AB5E3EB`. Config hashes также совпали с baseline: `ProjectVersion.txt` `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`, manifest `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`, lock `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`. Git repository по-прежнему отсутствует; он не создавался.

## Ручная проверка этапа 14

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, дождаться compile. В Test Runner запустить `Stage14RestoreTests` (`11/11`) и `Stage14RestorePlayModeTests` (`3/3`); отдельно можно запустить dynamic-collider test с именем `Stage14TargetServiceRestoreSynchronizesExactMeshBoundsAndDynamicCollider`.
2. Открыть `Bootstrap.unity`, затем `PerformanceLab.unity` additively и сделать `PerformanceLab` active scene. В Play выполнить `Launch`, дождаться dent и нажать `Reset Target`: render shell должен точно вернуться в исходную форму/bounds, StaticProxy recook counter должен остаться `0`, после чего повторный launch снова должен деформировать цель.
3. Smooth визуально проверяется через PlayMode fixture, поскольку HUD-кнопки намеренно отложены: во время `SmoothRestoreKeepsOnEndColliderCoalescedAndForcesOneExactFinalSync` progress должен пройти промежуточное состояние, bounds оставаться conservative, а collider recook произойти один раз на exact terminal sample.
4. В Profiler найти `ImpactLab.Deformation.RestoreCommand`, `RestoreAdvance`, `RestoreFinalize` и существующий `ColliderSync`. Для короткого throttled smooth restore terminal recook counter должен увеличиться ровно на один.
5. Проверить Console: не должно быть compile exceptions, PhysX cooking/non-convex/non-kinematic warnings/errors. В Inspector production targets остаются на authored primitive `StaticProxy`, без target `Rigidbody` и без concave runtime `MeshCollider`.

Batchmode Unity реально запускался и проверил CPU/render Mesh readback, PlayerLoop, bounds и PhysX collider cooking. Отдельная субъективная rendered five-target визуальная оценка в интерактивном Editor на этапе 14 не выполнялась; новый production UI/scene content на этом этапе не создавался.

## Ограничения и риски этапа 14

- Registry адресует 16 независимых deformation tracks напрямую по `StableTargetId`; logical grouping пяти exhibits и current-target gameplay selection UI ещё отсутствуют. Для T05 конкретный `RestoreTarget(5001…5012)` восстанавливает одну bag track, а `RestoreAllTargets` — все зарегистрированные tracks.
- Smooth проходит всю mutable surface каждого активного target и удерживает full dirty-normal closure до coalesced upload. Functional tests не являются standalone p95/p99/GC/hardware budget; worst-case `RestoreAllTargets` для 16 production tracks ещё нужно измерить.
- `RestorePatch` хранит immutable before/after metadata/hash/bounds/statistics, но не vertex payload. Он является будущим timeline boundary, а не готовым recorder/GeometryTrack serialization/replay UI.
- Explicit restore не реализует passive profile-driven recovery. Новый impact отменяет active transition без auto-resume — это выбранное и протестированное правило.
- Production `StaticProxy` сознательно не совпадает с каждой visual dent и не recook-ится. Dynamic policy остаётся opt-in/reference путём для статичной readable mesh fixture; упрощённая production collision topology/mapping и hardware cook measurements отсутствуют.
- Commands разрешены при Clock `LiveRecording`/`Paused`, но Smooth sample продвигается только live fixed ticks. Player build/IL2CPP, cross-platform PhysX и interactive rendered lighting acceptance не выполнялись.
- Bullet/explosion producers, passive recovery, recorder/replay, logical exhibit grouping, HUD restore controls и production map остаются за границей этапа 14. Packages, Unity Editor и render pipeline не обновлялись.

## Следующий допустимый этап после этапа 14

Этап 14 завершён, и проект готов к отдельно предоставленному промпту 15. Следующий этап может опираться на Bootstrap-owned `TargetService`, ordered restore contracts, exact/smooth instance-state lifecycle, coalesced render/collider synchronization и проверенное правило impact cancellation. Самостоятельно начинать prompt 15, строить HUD/replay/passive recovery, логическое grouping exhibits, bullet/explosion producers, production map или обновлять packages запрещено.

## Что завершено на этапе 15

- Создан finished first-person player prefab `Player_FirstPerson` без third-person body. Root использует `CharacterController`, `FirstPersonPlayerController`, `PlayerInputRouter`, `PlayerWeaponViewmodel` и `FirstPersonCameraRig`; `Rigidbody`, body, legs и rigged hands отсутствуют.
- Существующий `Assets/InputSystem_Actions.inputactions` сохранён как единый project-wide asset. Legacy `Player` map заменён на `Gameplay`, а существующий `UI` map, включая его map/action IDs и bindings, сохранён. Проект не смешивает Input System с deprecated `UnityEngine.Input`.
- `Gameplay` содержит ровно 19 actions:
  - `Move` — WASD, arrows, gamepad left stick;
  - `Look` — mouse delta, gamepad right stick;
  - `Jump` — Space / gamepad south;
  - `Sprint` — Left Shift / left-stick press;
  - `Fire` — left mouse / right trigger;
  - `Aim` — right mouse / left trigger;
  - `Reload` — R / gamepad west;
  - `WeaponSlot1…4` — digits `1…4` / D-pad;
  - `WeaponNext` — positive mouse wheel, E / right shoulder;
  - `WeaponPrevious` — negative mouse wheel, Q / left shoulder;
  - `TargetNext/TargetPrevious` — Page Down / Page Up;
  - `RestoreCurrent/RestoreAll` — Home / End;
  - `ToggleReplay` — F9;
  - `TogglePause` — Escape/P / gamepad Start.
- Controller имеет authored walk/sprint `4.5/7 m/s`, gravity `-24 m/s²`, jump height `1.15 m`, grounded stick/probe, mouse sensitivity `0.08°` на delta unit, gamepad look `180°/s`, vertical clamp `-85°…85°` и optional subtle head bob `0.012 m`. Все designer-параметры имеют tooltip/range и `OnValidate`.
- Safe spawn использует preallocated `RaycastHit[16]`, downward non-alloc ground probe, точный capsule-bottom clearance `0.035 m`, ограничение snap `5 m` и fail-closed отказ при отсутствии допустимой поверхности. Fall recovery после `20 m` возвращает controller к последней подтверждённой safe position.
- `PlayerInputGate` является единой pure policy. UI focus, UI slider drag, потеря application focus и `Paused/Playback/Scrubbing` запрещают movement/look/jump/sprint/fire/aim/reload/selection/restore. `UI` map продолжает работать. Timeline controls могут выйти из Paused/Playback/Scrubbing, но не обходят UI focus/drag. Cursor возвращается в `Locked + hidden` только в разрешённом gameplay; UI Cancel сначала снимает selection и не ставит pause тем же нажатием.
- Public Stage 14 restore подключён к player input: `RestoreCurrent` и `RestoreAll` вызывают Bootstrap-owned `TargetService`. Target next/previous использует новые allocation-free `TrySelectNextTarget`/`TrySelectPreviousTarget` в stable-ID order.
- Ровно четыре уже одобренных candidate prefabs подключены как floating viewmodel slots: Pistol, Pump Shotgun, Bolt Action Sniper и first-party/CC0 donor Grenade Launcher. Активен только один slot; aim/recoil/reload presentation работает на unscaled time. Candidate source prefabs/FBX не изменялись; colliders и physics body в viewmodel отсутствуют.
- `Fire` и `Reload` проходят общий typed `PlayerCommand`, обновляют counters/events и presentation. Этап 15 намеренно не реализует projectile, ammo state, ballistic impact или explosion; будущая weapon subsystem должна подключаться к этому command boundary.
- Viewmodel использует URP camera stack: world camera `Base`, weapon camera `Overlay`, только world camera имеет `AudioListener`. Layer `PlayerWeapon` выбран как layer 8, исключён из world camera и всех physics collision pairs; поэтому weapon render geometry не попадает в projectile/Physics queries. Overlay camera рендерит только этот layer и предотвращает клиппинг оружия об world depth.
- `Player_FirstPerson` подключён по одному instance в обе managed scenes:
  - Polygon17 spawn `(0, 0.05, -5)`, solid commissioning deck `24 × 0.5 × 24 m` и directional key light;
  - PerformanceLab spawn `(4, 0.05, -4.5)`, solid commissioning deck `18 × 0.5 × 18 m`, направлен к Stage 13 ram fixture.
- Commissioning decks являются постоянной служебной acceptance surface для spawn/walk/jump в ранее пустых сценах, а не временными кубами, production map или benchmark content.
- Idempotent `ImpactLabStage15PlayerSetup` проверяет абсолютные paths, Input Actions, layer/matrix, prefab/scenes, отказывается удалять неизвестные cameras и валидирует state дважды. Финальная signature: `ADBE9166E84392AEE4A7A713372A0E14099739590C67ED0D5A944721F579DAE0`.

## Изменённые first-party файлы этапа 15

Новые runtime/prefab/material/editor/tests assets и их `.meta`:

- `Assets/ImpactLab/Runtime/Player/PlayerInputGate.cs`;
- `Assets/ImpactLab/Runtime/Player/FirstPersonPlayerController.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerInputRouter.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerWeaponViewmodel.cs`;
- `Assets/ImpactLab/Runtime/Player/FirstPersonCameraRig.cs`;
- `Assets/ImpactLab/Prefabs/Player.meta`;
- `Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab`;
- `Assets/ImpactLab/Art/FirstParty/Materials/Stage15.meta`;
- `Assets/ImpactLab/Art/FirstParty/Materials/Stage15/MAT_PlayerCommissioningDeck.mat`;
- `Assets/ImpactLab/Editor/ImpactLabStage15PlayerSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage15PlayerAuthoringTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage15FirstPersonPlayerPlayModeTests.cs`.

Изменены существующие first-party/project files:

- `Assets/InputSystem_Actions.inputactions`;
- `Assets/ImpactLab/Runtime/ImpactLab.Runtime.asmdef`;
- `Assets/ImpactLab/Editor/ImpactLab.Editor.asmdef`;
- `Assets/ImpactLab/Tests/EditMode/ImpactLab.Tests.EditMode.asmdef`;
- `Assets/ImpactLab/Tests/PlayMode/ImpactLab.Tests.PlayMode.asmdef`;
- `Assets/ImpactLab/Runtime/Targets/TargetService.cs`;
- `Assets/ImpactLab/Editor/ImpactLabProjectSetup.cs` — прежний scaffold validator принимает Stage 15 two-camera/one-listener infrastructure;
- `Assets/ImpactLab/Editor/ImpactLabStage13CollisionSetup.cs` — Stage 13 fixture выбирает Stage 15 world camera, сохраняя legacy branch;
- `Assets/ImpactLab/Scenes/Polygon17.unity`;
- `Assets/ImpactLab/Scenes/PerformanceLab.unity`;
- `ProjectSettings/TagManager.asset`;
- `ProjectSettings/DynamicsManager.asset`;
- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-035;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-028;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Unity-generated `Library`, task logs/results/caches и visual evidence находятся только внутри `D:\Кеф`; package files, Unity version, render pipeline и source third-party FBX/prefabs не обновлялись и не редактировались.

## Проверки этапа 15

Использован реальный Unity Editor `6000.3.17f1`: `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, project path `D:\Кеф`, без `-nographics`. Для каждого batch run проверялся root-contained absolute output path; `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP/TMP`, logs/results и GI cache направлялись в отдельную папку `D:\Кеф\work\stage15`. Каждый TestRunner command получил одновременно `-testResults` и `-perfTestResults` внутри обязательного корня.

Baseline и authoring:

- pre-change compile/import: `-batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage15\baseline_compile\compile.log` — exit code `0`, `Tundra build success`, C# error matches `0`;
- pre-change scaffold smoke: `-batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.ProjectScaffoldSmokeTests -testResults D:\Кеф\work\stage15\baseline_edit\results.xml -perfTestResults D:\Кеф\work\stage15\baseline_edit\performance.json -logFile D:\Кеф\work\stage15\baseline_edit\unity.log -gicache D:\Кеф\work\stage15\baseline_edit\gicache` — `8/8`, failed/skipped `0`, duration `16.1824705 s`;
- final idempotent setup: `-batchmode -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage15PlayerSetup.RunBatch -logFile D:\Кеф\work\stage15\setup_05\unity.log -gicache D:\Кеф\work\stage15\setup_05\gicache` — exit code `0`, validation twice, signature `ADBE9166E84392AEE4A7A713372A0E14099739590C67ED0D5A944721F579DAE0`.
- final compile/import поверх окончательных code/assets/docs: `-batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage15\final_compile\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage15\final_compile\gicache` — Unity exit code `0`, `Tundra build success`, C# warning/error/exception/crash matches `0`.

Targeted tests:

- EditMode: `-batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage15PlayerAuthoringTests -testResults D:\Кеф\work\stage15\edit_target_02\results.xml -perfTestResults D:\Кеф\work\stage15\edit_target_02\performance.json -logFile D:\Кеф\work\stage15\edit_target_02\unity.log -gicache D:\Кеф\work\stage15\edit_target_02\gicache` — `8/8`, failed/skipped `0`, duration `22.7802531 s`;
- PlayMode: `-batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage15FirstPersonPlayerPlayModeTests -testResults D:\Кеф\work\stage15\play_target_03\results.xml -perfTestResults D:\Кеф\work\stage15\play_target_03\performance.json -logFile D:\Кеф\work\stage15\play_target_03\unity.log -gicache D:\Кеф\work\stage15\play_target_03\gicache` — `4/4`, failed/skipped `0`, duration `1.7038898 s`.

Финальная полная regression после последней viewmodel pose/camera preview правки:

- EditMode: `-batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage15\final_edit\results.xml -perfTestResults D:\Кеф\work\stage15\final_edit\performance.json -logFile D:\Кеф\work\stage15\final_edit\unity.log -giCustomCacheLocation D:\Кеф\work\stage15\final_edit\gicache` — Unity exit code `0`, `127/127`, failed/skipped/inconclusive `0`, duration `47.5509636 s`;
- PlayMode: `-batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage15\final_play\results.xml -perfTestResults D:\Кеф\work\stage15\final_play\performance.json -logFile D:\Кеф\work\stage15\final_play\unity.log -giCustomCacheLocation D:\Кеф\work\stage15\final_play\gicache` — Unity exit code `0`, `25/25`, failed/skipped/inconclusive `0`, duration `10.8570625 s`.

Stage 15 coverage подтверждает:

- exact maps/action/binding contract и сохранённый UI map/action identity;
- Player prefab: `CharacterController`, four slots, no body/hands/`Rigidbody`, URP Base→Overlay stack, один `AudioListener`;
- `PlayerWeapon` layer/matrix и отсутствие colliders на viewmodel;
- idempotent authoring и оба scene instances/spawn/decks;
- source scan без `UnityEngine.Input`, `Input.Get*`, `Input.mousePosition` и других deprecated Legacy Input calls в first-party C#;
- safe spawn над solid surface, walk/look/jump, fall recovery и отсутствие падения через commissioning deck;
- UI/slider/application/SimulationMode input lock, Fire rejection во время drag, UI map continuity и cursor unlock/relock;
- stable target next/previous routing и public restore commands;
- финальные logs не содержат C# compiler failures, `CharacterController.Move called on inactive controller`, PhysX/non-convex/MeshCollider cooking failures.

Visual verification реально выполнена Unity `Camera.Render`, а PNG не сгенерирован внешним image tool:

- command: `-batchmode -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage15PlayerSetup.CapturePreviewBatch -logFile D:\Кеф\work\stage15\visual_run_03\unity.log -gicache D:\Кеф\work\stage15\visual_run_03\gicache`;
- output: `D:\Кеф\work\stage15\visual\polygon17_player_stage15.png`, `1280 × 720`, `156130 bytes`, SHA-256 `1EA0213762DA2CA0D3AECBC99E8C929E2F64C65CC86F558D999923B9AB9AD397`;
- фактически просмотрены commissioning deck/horizon и полностью видимый floating pistol в нижней правой части; near-plane/world clipping и второй listener в authoring state не обнаружены.

Read-only external canary `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` после тестов не изменён: length `10869`, UTC ticks `639204040253859215`, SHA-256 `3F3968BF7621FB1ECDB7645E2431B83971ADC5A40E4D7920AF9EB6987AB5E3EB`. Config baseline остаётся: `ProjectVersion.txt` `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`, manifest `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`, lock `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`. Git repository по-прежнему отсутствует и не создавался.

## Ручная проверка этапа 15

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`; дождаться compile. В Test Runner ожидать полный EditMode `127/127` и PlayMode `25/25`, либо отдельно Stage 15 `8/8` и `4/4`.
2. Открыть `Bootstrap.unity` и запустить Play: loader должен открыть Polygon17. Capsule появляется немного над deck и оседает без провала. Проверить WASD, mouse look, Space, Shift и pitch clamp; слабый head bob можно отключить в Inspector.
3. Проверить `1…4`, E/Q и оба направления mouse wheel: виден ровно один floating weapon. RMB плавно переводит viewmodel в aim; LMB даёт только recoil presentation, R — reload presentation. Это ожидаемо: ballistics/ammo не входят в этап 15.
4. Проверить Page Down/Page Up, Home и End при наличии зарегистрированных targets. В Inspector/diagnostics current stable target должен циклически меняться, restore current/all должен идти через `TargetService`.
5. Выбрать UI control или удерживать drag на Slider: cursor должен освободиться, а movement/look/fire не должны проходить. Escape снимает UI selection без одновременного pause; после возврата в чистый `LiveRecording` cursor снова lock/hide. В Paused/Playback/Scrubbing world input заблокирован, UI остаётся доступным.
6. Открыть PerformanceLab через Bootstrap и повторить movement/jump; player стартует на отдельной deck lane и смотрит на ram. В Hierarchy у player должны быть две cameras и ровно один `AudioListener`; weapon children находятся на `PlayerWeapon` и не имеют colliders.
7. Проверить Console и Profiler: не должно быть compile exceptions, deprecated input, duplicate listener, CharacterController inactive, PhysX/cooking warnings/errors. Для production decision отдельно измерить стоимость URP Overlay pass: этап 15 не заявляет FPS/GPU budget.

## Ограничения и риски этапа 15

- Fire/Reload являются validated input/command/presentation boundary, а не готовой weapon system. Projectiles, ammo, hit processing, bullet deformation и explosions не реализованы.
- Target next/previous циклически адресует 16 direct deformation track IDs. Logical grouping ровно пяти exhibits, highlight/outline и HUD selection отсутствуют.
- ToggleReplay/TogglePause actions и mode gate подключены, но recorder, GeometryTrack playback, scrubbing UI и replay HUD отсутствуют; наличие binding не считается готовым replay.
- Polygon17/PerformanceLab commissioning decks обеспечивают только безопасный player acceptance. Production FPS map, navigation layout, collision art, spawn volumes и измерительный standalone benchmark отсутствуют.
- Floating weapon candidates не имеют рук и не клиппуются world depth, но moving parts/art/draw-call polish не завершены. Это осознанный результат отсутствия отдельного одобренного licensed hands asset.
- Automated tests вызывали controller/input gate и загружали реальные scenes, а Unity camera preview реально рендерился. Полный интерактивный physical keyboard/mouse UX session, standalone build/IL2CPP, target hardware p95/p99/GC и Base+Overlay GPU capture не выполнялись.
- Player runtime использует уже установленные Input System/uGUI/URP dependencies; packages, Unity Editor и render pipeline не обновлялись. ProjectSettings изменены только для `PlayerWeapon` layer/collision matrix.
- Git отсутствует, поэтому history/diff/rollback защиты нет; существующие unrelated files не удалялись и не откатывались.

## Следующий допустимый этап после этапа 15

Этап 15 завершён, и проект готов к отдельно предоставленному промпту 16. Следующий этап может опираться на CharacterController player, единый Input System command boundary, UI/SimulationMode gate, current-target/restore bindings и URP floating viewmodel rig. Самостоятельно начинать prompt 16, реализовывать ballistics/HUD/replay/map, импортировать руки или менять packages/render pipeline запрещено.

## Этап 16 — общий ballistic projectile core

Этап 16 продолжает существующий Bootstrap/SimulationClock/ImpactData pipeline и не создаёт конкретную систему оружия. Runtime projectile является существующим во времени pooled объектом; hitscan не используется.

### Реально готово

- `ProjectilePool` является единственным Bootstrap-owned `ISimulationTickable` projectile participant в фазе `ProjectileSimulation=100`. Production authoring прогревает ровно `128` instances: pistol `32`, sniper `16`, shotgun pellet `64`, grenade shell `16`. После warm-up `TrySpawn` только занимает свободный stable slot; runtime expansion отсутствует, exhaustion возвращает наблюдаемый `PoolExhausted`.
- `ProjectileIntegrator` аналитически интегрирует constant gravity и configurable linear drag. При `drag=0` сохраняется точная парабола. Slot хранит previous/current position/velocity, physical age, traveled range, owner root, stable `ProjectileId`, уникальный per-shot `ActivationId`, activation sequence и последний terminal sample.
- `DemonstrationSpeedScale` ограничен диапазоном `0.01…1` и масштабирует projectile simulation `dt`, не изменяя initial velocity и не заменяя траекторию мгновенным raycast.
- Между previous/current physical centers выполняется bounded swept `PhysicsScene.SphereCast` в заранее выделенный `RaycastHit[64]`. Результаты выбираются вручную по ближайшей distance; заполненный buffer завершает projectile с `SweepBufferOverflow`, чтобы не пропустить потенциально ближний collider.
- Collision mask принудительно исключает `PlayerWeapon` layer 8 и `ReplayGhost` layer 9. Shooter исключается по owner root/subtree, уже обработанный collider — по per-slot state. Первый валидный solid hit завершает projectile.
- Для hit с активным `IImpactReceiver` создаётся `ImpactData.TryCreateKinetic`: point/normal, incoming velocity в вычисленное время контакта, mass/energy, ordered timestamp/seed из `SimulationClock` и уникальный `ActivationId` как source ID. Clock не расходует ordered timestamp на отфильтрованный collider или solid без receiver.
- Lifetime и range ограничивают предстоящий sweep до terminal boundary. Нелинейное contact/range time при drag/gravity ищется фиксированным bounded coarse bracket + bisection, без создаваемых каждый tick коллекций.
- Physical root совпадает с центром swept sphere; visual mesh и trail могут быть намеренно крупнее для читаемости. Prefab root не содержит Collider/Rigidbody. Cached `TrailRenderer`/`ParticleSystem` очищаются на return и перед новым rent; `TrailRenderer.autodestruct` и particle stop action, отличный от `None`, отклоняются.
- Созданы четыре first-party visual prefab: pistol bullet, sniper bullet, shotgun pellet и grenade shell. Все используют local forward `+Z`, root trail и отдельные URP body/trail materials. Grenade direct contact на этом этапе создаёт `ImpactKind.Bullet`; отдельный explosion producer не подменён.
- `BallisticProjectile` предоставляет sample-ready state и Development-only trajectory (`UNITY_EDITOR || DEVELOPMENT_BUILD`). Добавлены markers `ImpactLab.Projectiles.PoolWarmUp`, `PoolSpawn`, `Tick`, `Sweep`, `Impact`, `PoolReturn`.
- `ServiceBootstrap` создаёт/инициализирует/останавливает pool вместе с `SimulationClock`; `BootstrapHealth` различает configured/ready/failure state. Общепроектный setup требует ровно один pool на Bootstrap root и проверяет production definitions.
- Runtime hot path не использует LINQ, `List`/`Dictionary` или создаваемые per-tick collections. Единственный `Instantiate` находится в warm-up, а `Destroy` — в tracked cleanup/shutdown. Это структурная проверка кода, не измеренный standalone `0 B/frame` verdict.

### Изменённые first-party файлы этапа 16

Новые runtime assets и соответствующие `.meta`:

- `Assets/ImpactLab/Runtime/Projectiles.meta`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileContracts.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileDefinition.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileIntegrator.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileProfiler.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/BallisticProjectile.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectilePool.cs`.

Новые authoring/tests assets и соответствующие `.meta`:

- `Assets/ImpactLab/Editor/ImpactLabStage16ProjectileSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage16ProjectileCoreTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage16ProjectilePlayModeTests.cs`.

Новые projectile content assets и соответствующие folder/file `.meta`:

- `Assets/ImpactLab/Content/Projectiles.meta`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_PistolBullet.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_PistolBulletTrail.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_SniperBullet.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_SniperBulletTrail.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_ShotgunPellet.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_ShotgunPelletTrail.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_GrenadeShell.mat`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_GrenadeShellTrail.mat`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_PistolBullet.prefab`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab`.

Изменены существующие runtime/project files:

- `Assets/ImpactLab/Runtime/Bootstrap/BootstrapHealth.cs`;
- `Assets/ImpactLab/Runtime/Bootstrap/ServiceBootstrap.cs`;
- `Assets/ImpactLab/Editor/ImpactLabProjectSetup.cs`;
- `Assets/ImpactLab/Scenes/Bootstrap.unity`;
- `ProjectSettings/TagManager.asset` — добавлен только `ReplayGhost` layer 9; существующий `PlayerWeapon` остаётся layer 8.

Обновлены документы:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-036;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-029 и актуализация Stage 16 scope;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/REQUIREMENTS_TRACEABILITY.md`;
- `Assets/ImpactLab/Docs/WEAPON_MATRIX.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Runtime/Editor/Tests продолжают использовать существующие раздельные assembly definitions. Package files, Unity Editor, URP и сторонние source assets не изменялись.

### Проверки этапа 16

Использован реальный Unity Editor `6000.3.17f1`: `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, project path `D:\Кеф`, без `-nographics`. Для каждого запуска `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP`, `TMP`, logs/results и GI cache направлялись внутрь соответствующей `D:\Кеф\work\stage16\...` папки. Каждый TestRunner invocation получил одновременно root-contained `-testResults` и `-perfTestResults`; при отсутствии Performance tests Unity не создал JSON, но аргумент присутствует в сохранённой command line.

Authoring и compile:

- `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage16ProjectileSetup.RunBatch -logFile D:\Кеф\work\stage16\final_authoring_02\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage16\final_authoring_02\gicache` — exit code `0`; authoring/validation выполнены дважды; signature начинается `ReplayGhost@9|warm=128|sweep=64|PistolBullet:32|SniperBullet:16|ShotgunPellet:64|GrenadeShell:16`.
- `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabProjectSetup.RunBatch -logFile D:\Кеф\work\stage16\final_project_setup_01\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage16\final_project_setup_01\gicache` — exit code `0`; scaffold setup прошёл два идемпотентных run и validation.
- `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage16\final_compile_02\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage16\final_compile_02\gicache` — exit code `0`, `Tundra build success`, C# error/exception/crash matches `0`.

Targeted suites:

- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage16ProjectileCoreTests -testResults D:\Кеф\work\stage16\targeted_edit_01\results\editmode.xml -perfTestResults D:\Кеф\work\stage16\targeted_edit_01\results\editmode-performance.json -logFile D:\Кеф\work\stage16\targeted_edit_01\logs\unity.log -giCustomCacheLocation D:\Кеф\work\stage16\targeted_edit_01\gi` — `4/4`, failed/skipped/inconclusive `0`, duration `0.3782084 s`.
- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage16ProjectilePlayModeTests -testResults D:\Кеф\work\stage16\targeted_play_01\results\playmode.xml -perfTestResults D:\Кеф\work\stage16\targeted_play_01\results\playmode-performance.json -logFile D:\Кеф\work\stage16\targeted_play_01\logs\unity.log -giCustomCacheLocation D:\Кеф\work\stage16\targeted_play_01\gi` — `9/9`, failed/skipped/inconclusive `0`, duration `0.104795 s`.

Финальная полная regression:

- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage16\final_edit_02\results.xml -perfTestResults D:\Кеф\work\stage16\final_edit_02\performance.json -logFile D:\Кеф\work\stage16\final_edit_02\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage16\final_edit_02\gicache` — exit code `0`, `131/131`, failed/skipped/inconclusive `0`, duration `24.0070014 s`.
- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage16\final_play_02\results.xml -perfTestResults D:\Кеф\work\stage16\final_play_02\performance.json -logFile D:\Кеф\work\stage16\final_play_02\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage16\final_play_02\gicache` — exit code `0`, `34/34`, failed/skipped/inconclusive `0`, duration `8.5162371 s`.

Stage 16 tests подтверждают:

- один prewarmed component и stable slot ID реально переиспользуются, а новая активация получает новый `ActivationId`;
- projectile проходит наблюдаемые intermediate positions;
- swept sphere не пропускает стену толщиной `0.002 m` при скорости `1000 m/s`;
- одинаковые initial state/tick дают bit-stable trajectory, а gravity arc совпадает с analytic expectation;
- owner hierarchy и `PlayerWeapon`/`ReplayGhost` colliders игнорируются;
- lifetime и drag-enabled range cap возвращают slot без hit за terminal boundary;
- trail не переносится на следующий rent;
- impact содержит contact-time incoming velocity, корректные mass/energy, ordered timestamp/seed и source ID;
- четыре prefab существуют, имеют root `BallisticProjectile`/`TrailRenderer`, local +Z visual и не содержат Collider/Rigidbody;
- Bootstrap production definitions проходят strict authoring validation.

В финальных compile/EditMode/PlayMode/visual logs нет `error CS`, unhandled `Exception`, crash, PhysX/cooking error/failure. Внешний read-only canary `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не изменён: length `10869`, UTC ticks `639204040253859215`, SHA-256 `3F3968BF7621FB1ECDB7645E2431B83971ADC5A40E4D7920AF9EB6987AB5E3EB`. Config baseline также неизменен:

- `ProjectSettings/ProjectVersion.txt`: `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`;
- `Packages/manifest.json`: `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`;
- `Packages/packages-lock.json`: `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`.

Git repository в `D:\Кеф` отсутствует и не создавался.

### Визуальная проверка этапа 16

Unity действительно выполнил `Camera.Render`, внешний image generator не использовался:

- command: `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage16ProjectileSetup.RenderVisualAuditBatch -logFile D:\Кеф\work\stage16\visual_audit_run_03\logs\unity.log -giCustomCacheLocation D:\Кеф\work\stage16\visual_audit_run_03\gi`;
- output: `D:\Кеф\work\stage16\visual_audit\projectile_prefabs.png`, `1600 × 900`, `93118 bytes`, SHA-256 `33C2227358A72010865406E783D8E36CF2DECB28443C3E341C4D1254209C15B3`;
- PNG просмотрен: четыре body visual различимы по масштабу/форме/цвету, URP pink/missing materials не обнаружены. Совпадение trail head с physical root и очистка trail проверены prefab invariant и PlayMode lifecycle tests; одиночный статичный кадр не используется как доказательство всей траектории.

### Ручная проверка этапа 16

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, дождаться compile и убедиться, что Console не содержит ошибок.
2. Открыть `Assets/ImpactLab/Scenes/Bootstrap.unity`. На Bootstrap root проверить единственный `ProjectilePool`: definitions Pistol/Sniper/Pellet/Grenade имеют capacity `32/16/64/16`, sweep buffer `64`, `DemonstrationSpeedScale=1`, collision mask исключает layers 8 и 9.
3. Открыть четыре prefab в `Assets/ImpactLab/Content/Projectiles/Prefabs`: root transform identity, `BallisticProjectile` и `TrailRenderer` находятся на physical root, `Visual_ZForward` направлен по `+Z`, Collider/Rigidbody отсутствуют.
4. В Test Runner отдельно запустить `Stage16ProjectileCoreTests` (`4/4`) и `Stage16ProjectilePlayModeTests` (`9/9`). Для медленного наблюдения временно изменить `DemonstrationSpeedScale` только в scene instance и включить Development trajectory; после проверки вернуть `1`.
5. Открыть `D:\Кеф\work\stage16\visual_audit\projectile_prefabs.png` и сравнить четыре visual. В Profiler Development session искать markers `ImpactLab.Projectiles.*`.
6. Проверить Console после PlayMode: не должно быть compile, missing material, PhysX/cooking, trail autodestruct или particle stop-action ошибок.

### Ограничения и риски этапа 16

- Stage 16 является core, а не готовым оружием: `PlayerCommand.Fire` ещё не вызывает `ProjectilePool.TrySpawn`; отсутствуют ammo, cadence, spread, muzzle ownership/configs и отдельная управляемая firearm lane. Наличие prefabs и isolated PlayMode fixture не закрывает bullet demonstration в `REQUIREMENTS_TRACEABILITY.md`.
- Explosion producer/falloff/dedup ещё отсутствует. Grenade shell visual и его direct collision не считаются explosion demonstration.
- Visual root обновляется на fixed tick; render-frame interpolation между сохранёнными previous/current samples ещё не реализована. `DemonstrationSpeedScale` — демонстрационный параметр, не performance optimization.
- Equal-distance collider tie использует `Collider.GetInstanceID`, поэтому стабилен только в текущей loaded session. Будущий cross-session replay должен записывать observed hit/despawn, а не повторно решать PhysX tie.
- `GetComponent<IImpactReceiver>` использует первый receiver на GameObject; текущий authoring допускает один receiver. Несколько receiver components на одном collider требуют отдельной policy.
- Фиксированный 16-step range bracket теоретически может пропустить крайне узкий within-tick first crossing перед reversal вне проверенных firearm/grenade параметров; validated range/lifetime/thin-wall cases проходят.
- Hot paths спроектированы без managed allocations после warm-up, но standalone Development Build allocation/p95/p99 test с 128 active projectiles и overflow workload не выполнялся. `0 B/frame`, CPU/GPU budget и target-hardware performance не заявлены.
- Полная интерактивная physical-device weapon UX, standalone/IL2CPP build и replay recording не проверялись, потому что конкретная weapon subsystem ещё не входит в scope.

## Следующий допустимый этап после этапа 16

Этап 16 завершён, проект готов к отдельно предоставленному промпту 17. Следующий этап может опираться на fixed-tick pooled projectile API, четыре visual archetype, stable/sample-ready projectile state, unified kinetic `ImpactData`, player command boundary и существующую deformation/collision/restore foundation. Этап 17 самостоятельно не начинался; weapon orchestration, HUD, explosion, replay или другие крупные подсистемы без нового явного промпта не реализуются.

## Этап 17 — data-driven оружейная система

Этап 17 продолжает Stage 15 player/input/viewmodel и Stage 16 pooled ballistics. Новый Unity-проект, Editor, render pipeline и packages не создавались и не обновлялись. Существующий `ProjectileDefinition` Stage 16 переиспользован; дублирующий projectile contract не вводился.

### Реально готово

- Созданы `WeaponDefinition`, `WeaponInventory`, pure `WeaponStateMachine`, `AmmoState`, immutable `FireRequest` и value-события selection/ammo/state/fire result для будущих UI/replay adapters.
- Exact weapon states: `Unequipped`, `Equipping`, `Idle`, `Firing`, `Cooldown`, `Reloading`. Переходы используют абсолютное время `SimulationClock`, не `Update`-delta и не Animation Events. Reload переносит rounds только при terminal clock boundary; switching отменяет незавершённый reload.
- Четыре slots имеют stable IDs и first-party definitions: Pistol `1701`, Shotgun `1702`, Sniper Rifle `1703`, Grenade Launcher `1704`. Каждый asset хранит fire mode/RPM, magazine/reserve, reload/equip durations, Stage 16 projectile family/prefab, muzzle velocity, mass, gravity/drag/lifetime/range, pellets/spread seed policy, deformation energy/radius multipliers, recoil/sway/aim FOV и optional VFX/audio references.
- `WeaponController` является единственным Fire/Reload/switch command sink. Он не подписывается на `PlayerInputRouter.CommandIssued`, поэтому один input edge не создаёт двойной shot/event/ammo debit. Automatic hold поддержан state/cadence gate; текущие четыре assets намеренно настроены semi-auto до отдельных балансировочных этапов.
- Camera ray определяет convergence aim point, но physical spawn position всегда равна factual `Muzzle`. Отдельный заранее выделенный `RaycastHit[32]` проверяет camera→muzzle segment: ближайшая стена перед стволом отклоняет fire fail-closed, поэтому projectile не появляется за препятствием.
- `FireRequest` получает clock-issued ordered timestamp/seed, stable weapon/slot/fire sequence, muzzle/aim и validated SI parameters. Pellet directions вычисляются детерминированно без изменения `UnityEngine.Random.state`.
- `ProjectileLaunchParameters` расширяет Stage 16 spawn request без нарушения старого API. Pool реально использует per-shot mass, gravity, drag, lifetime/range и итоговые deformation radius/energy multiplier при simulation/`ImpactData`; weapon fields не остаются косметическими.
- Перед multi-pellet shot выполняется synchronous family-capacity preflight. Shotgun создаёт 10 pooled projectiles за один round и не начинает normal batch при недостаточной capacity.
- `PlayerWeaponViewmodel` получает definition-driven procedural equip/reload offsets, recoil, sway и aim FOV. Animator/Animation Events, body/legs/rigged hands, viewmodel colliders и `Rigidbody` не добавлены.
- `Assets/InputSystem_Actions.inputactions` сохраняет maps `Gameplay`/`UI` и существующие action IDs. Итоговые bindings: Fire mouse left, Aim mouse right, Reload `R`, slots `1–4`, wheel next/previous, target next/previous `Q/E`, restore current `F`, restore all `Shift+F`; modified restore chord обрабатывается раньше plain `F`.
- `Player_FirstPerson.prefab` содержит по одному `WeaponInventory` и `WeaponController`, связанные с существующими четырьмя nested viewmodel slots. Polygon17 и PerformanceLab наследуют систему через prefab instances; отдельные scene duplicates не создавались.
- Исходные candidate weapon prefabs не изменены и сохраняют ноль `MonoBehaviour`, `Collider`, `Rigidbody` и `Animator`. Gameplay logic находится на player root, definitions — в first-party Data.
- Polygon17 теперь является отдельным bullet scenario: player weapon → muzzle-origin pooled projectile → swept kinetic `ImpactData` → общий `IImpactReceiver`. PerformanceLab ram остаётся отдельным collision scenario. Explosion остаётся отдельным незавершённым требованием; direct grenade-shell contact не считается explosion.
- Добавлены Profiler markers `ImpactLab.WeaponController.Aim` и `ImpactLab.WeaponController.Fire`.

### Изменённые first-party файлы этапа 17

Новые runtime assets и соответствующие `.meta`:

- `Assets/ImpactLab/Runtime/Weapons/WeaponContracts.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponDefinition.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponStateMachine.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponInventory.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponController.cs`.

Новые data assets и соответствующие folder/file `.meta`:

- `Assets/ImpactLab/Data/Weapons/WD_Pistol.asset`;
- `Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset`;
- `Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset`;
- `Assets/ImpactLab/Data/Weapons/WD_GrenadeLauncher.asset`.

Новые authoring/tests assets и соответствующие `.meta`:

- `Assets/ImpactLab/Editor/ImpactLabStage17WeaponSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage17WeaponSystemTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage17WeaponPlayModeTests.cs`.

Изменены существующие runtime/content/tests:

- `Assets/ImpactLab/Runtime/Projectiles/ProjectileContracts.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectilePool.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerInputRouter.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerWeaponViewmodel.cs`;
- `Assets/InputSystem_Actions.inputactions`;
- `Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab`;
- `Assets/ImpactLab/Tests/PlayMode/Stage15FirstPersonPlayerPlayModeTests.cs` — прежний presentation-only Fire assertion приведён к новой Bootstrap/pool ownership boundary.

Обновлены документы:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-037;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-030 и актуализация Stage 17 scope;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/REQUIREMENTS_TRACEABILITY.md`;
- `Assets/ImpactLab/Docs/WEAPON_MATRIX.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Runtime/Editor/Tests продолжают использовать существующие раздельные assembly definitions. Package files, Unity Editor, URP, сторонние source assets и четыре source candidate weapon prefab не изменялись.

### Проверки этапа 17

Использован реальный Unity Editor `6000.3.17f1`: `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, project path `D:\Кеф`, без `-nographics`. Для каждого запуска `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP`, `TMP`, logs/results и GI cache направлялись внутрь соответствующей `D:\Кеф\work\stage17\...` папки. Каждый TestRunner invocation получил одновременно root-contained `-testResults` и `-perfTestResults`; suite не содержит Performance tests, поэтому Unity не создал performance JSON, но обязательный аргумент присутствует в command line.

Baseline до Stage 17:

- `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage17\baseline_compile\compile.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\baseline_compile\gicache` — exit code `0`, compile/import без C# errors.
- Полный baseline: EditMode `131/131`, PlayMode `34/34`, failed/skipped/inconclusive `0`; XML сохранены в `D:\Кеф\work\stage17\baseline_edit\results\editmode.xml` и `D:\Кеф\work\stage17\baseline_play\results\playmode.xml`.

Authoring:

- `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage17WeaponSetup.RunBatch -logFile D:\Кеф\work\stage17\authoring_01\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\authoring_01\gicache` — exit code `0`; definitions/Input Actions/player prefab/scenes валидированы двумя последовательными passes; signature `6CA7460CFA4511D48B9A57997954C0652967F93EC4C1B6D351E629A72222EE31`.
- `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage17\final_compile_01\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\final_compile_01\gicache` — exit code `0`, `Tundra build success`, `Batchmode quit successfully`, `error CS`/unhandled exception/crash matches `0`.

Targeted suites:

- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage17WeaponSystemTests -testResults D:\Кеф\work\stage17\targeted_edit_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage17\targeted_edit_02\results\editmode-performance.json -logFile D:\Кеф\work\stage17\targeted_edit_02\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\targeted_edit_02\gicache` — exit code `0`, `8/8`, failed/skipped/inconclusive `0`, duration `4.1701708 s`.
- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage17WeaponPlayModeTests -testResults D:\Кеф\work\stage17\targeted_play_02\results\playmode.xml -perfTestResults D:\Кеф\work\stage17\targeted_play_02\results\playmode-performance.json -logFile D:\Кеф\work\stage17\targeted_play_02\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\targeted_play_02\gicache` — exit code `0`, `6/6`, failed/skipped/inconclusive `0`, duration `1.4867436 s`.

Финальная полная regression:

- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage17\full_edit_01\results\editmode.xml -perfTestResults D:\Кеф\work\stage17\full_edit_01\results\editmode-performance.json -logFile D:\Кеф\work\stage17\full_edit_01\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\full_edit_01\gicache` — exit code `0`, `139/139`, failed/skipped/inconclusive `0`, duration `29.4797289 s`.
- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage17\full_play_01\results\playmode.xml -perfTestResults D:\Кеф\work\stage17\full_play_01\results\playmode-performance.json -logFile D:\Кеф\work\stage17\full_play_01\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\full_play_01\gicache` — exit code `0`, `40/40`, failed/skipped/inconclusive `0`, duration `10.0821994 s`.

Stage 17 tests подтверждают:

- exact state transitions/cooldown boundaries, ammo debit, reload completion/cancellation и inventory switching;
- одинаковый validated FireRequest/seed даёт те же pellet directions и не изменяет global Unity random state;
- player router после disable/re-enable создаёт один fire event и один ammo debit, без двойной подписки;
- fire в Playback отклонён до projectile spawn/ammo debit;
- actual projectile рождается в `Muzzle`, направлен к camera convergence point и переносит definition mass/velocity/energy/radius до receiver impact;
- wall camera→muzzle блокирует fire, а weapon не создаёт projectile за ближайшей стеной;
- четыре assets/viewmodel/projectile families соответствуют друг другу, Input Actions имеют точные bindings, source prefabs не получили Animator/physics/runtime scripts;
- повторный Stage 17 authoring сохраняет ту же signature.

В targeted/full/visual/final compile main logs нет `error CS`, unhandled exception, crash, PhysX/cooking error/failure. Внешний read-only canary `C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не изменён: length `10869`, UTC ticks `639204040253859215`, SHA-256 `3F3968BF7621FB1ECDB7645E2431B83971ADC5A40E4D7920AF9EB6987AB5E3EB`. Config baseline также неизменен:

- `ProjectSettings/ProjectVersion.txt`: `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`;
- `Packages/manifest.json`: `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`;
- `Packages/packages-lock.json`: `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`.

Финальный static audit нашёл `0` вызовов deprecated `UnityEngine.Input`, `AnimationEvent`, `GetComponent<Animator>`, TODO или `NotImplementedException` в Stage 17 runtime scope. Четыре candidate prefab имеют timestamps до этапа 17 и остались byte-stable в рамках текущего recorded audit; automated authoring tests дополнительно подтверждают ноль runtime scripts/physics/Animator. Git repository в `D:\Кеф` отсутствует и не создавался.

### Визуальная проверка этапа 17

Unity действительно выполнил `Camera.Render` actual player viewmodels; внешний image generator не использовался:

- command: `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage17WeaponSetup.CaptureVisualAuditBatch -logFile D:\Кеф\work\stage17\visual_audit_01\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage17\visual_audit_01\gicache`;
- `slot_1_WD_Pistol.png`: `1280 × 720`, `156130 bytes`, SHA-256 `1EA0213762DA2CA0D3AECBC99E8C929E2F64C65CC86F558D999923B9AB9AD397`;
- `slot_2_WD_Shotgun.png`: `1280 × 720`, `158571 bytes`, SHA-256 `A70964B26D24134B78F950C13154966A29B886890890E8A521D04010489D5A2D`;
- `slot_3_WD_SniperRifle.png`: `1280 × 720`, `161688 bytes`, SHA-256 `581A57546655458DCD466400CD8958C6225282842775E8B2A0FABEE5C946437D`;
- `slot_4_WD_GrenadeLauncher.png`: `1280 × 720`, `215045 bytes`, SHA-256 `A7A4D086980468A8A9DAB9A5BE63E40C444B1F915C0ECFE551A351C7B580312D`.

Все четыре PNG просмотрены. Pistol/Shotgun/Sniper различимы и не имеют URP pink/missing materials. Grenade Launcher отрендерен, но сохраняет известный rough orange tube/breech kitbash silhouette; это честно остаётся content limitation KI-019/KI-030, а не исправляется изменением source prefab в системном этапе.

### Ручная проверка этапа 17

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, дождаться import/compile и проверить отсутствие ошибок Console.
2. Открыть `Assets/ImpactLab/Scenes/Bootstrap.unity`, нажать Play и дождаться загрузки Polygon17. Проверить движение/look и что отображается только Pistol floating viewmodel.
3. Переключить slots клавишами `1–4` и wheel. После короткого equip delay стрелять LMB; проверить разные projectile visuals/trajectory, ammo/cooldown и отсутствие второго выстрела от одного нажатия. `R` завершает reload только после настроенной duration.
4. Проверить `Q/E` target selection, `F` restore current и `Shift+F` restore all. Во время UI focus/slider drag и Playback/Scrubbing Fire должен быть заблокирован.
5. Подойти к стене так, чтобы `Muzzle` оказался у препятствия, а camera смотрела за него: LMB должен быть отклонён, projectile за стеной появляться не должен. Отойти и повторить — projectile стартует из видимого Muzzle и летит к camera aim point.
6. В Inspector открыть четыре assets `Assets/ImpactLab/Data/Weapons`, сверить stable IDs, projectile/viewmodel references, ammo/RPM/physics/spread/recoil/FOV. Эти значения разрешено настраивать, но они пока не считаются финальным балансом.
7. В Test Runner запустить `Stage17WeaponSystemTests` (`8/8`) и `Stage17WeaponPlayModeTests` (`6/6`). В Development Profiler искать `ImpactLab.WeaponController.Aim/Fire` и `ImpactLab.Projectiles.*`.
8. Просмотреть четыре PNG в `D:\Кеф\work\stage17\visual` и после PlayMode проверить Console на compile, missing material, PhysX/cooking и runtime exceptions.

### Ограничения и риски этапа 17

- Числа four definitions — только безопасные рабочие defaults. Детальный баланс каждого оружия, auto-fire tuning, отдача/разброс, VFX/audio и moving-part presentation отложены по условию этапа.
- Полноценный HUD отсутствует; события готовы для будущего adapter, но ammo/state widgets не создавались. Replay recorder/playback также отсутствует; value events не являются сохранённой timeline.
- Grenade shell при прямом hit остаётся `ImpactKind.Bullet`. Explosion overlap/falloff/dedup и отдельный blast scenario не реализованы.
- Candidate viewmodels остаются floating без рук. Launcher silhouette rough, moving parts монолитны; source prefabs намеренно не изменялись.
- Camera aim и obstruction используют bounded buffer `32`; saturation отклоняет fire и считает failure. Это безопасно, но в чрезмерно плотной сцене может потребовать большего authoring limit.
- Shotgun capacity preflight целостен для текущего synchronous fixed pool. Неожиданный invariant failure после preflight может оставить уже активированные pellets, потому что batch reservation/rollback API не существует.
- Projectile render interpolation, standalone Development Build p95/p99/GC/GPU capture, physical keyboard/mouse UX, player build/IL2CPP и target-hardware performance не выполнялись. Functional tests не доказывают 60 FPS или `0 B/frame`.
- Git repository в `D:\Кеф` отсутствует и не создавался; история/working-tree diff недоступны.

## Следующий допустимый этап после этапа 17

Этап 17 завершён, проект готов к отдельно предоставленному промпту 18. Следующий этап может опираться на четыре validated `WeaponDefinition`, clock-driven inventory/state/ammo, safe muzzle/camera fire orchestration, projectile launch overrides, UI/replay-facing events и существующий unified impact/deformation pipeline. Этап 18 самостоятельно не начинался; детальный weapon passes, HUD, explosion, replay, map или иные крупные подсистемы без нового явного промпта не реализуются.

## Этап 18 — Pistol reference weapon

Unity `6000.3.17f1`; Editor, URP и packages не обновлялись. Новый проект не создавался. Git repository в `D:\Кеф` отсутствует и не создавался.

### Реально готово

- `WD_Pistol` доведён до reference balance: SemiAutomatic, `1` projectile на accepted trigger edge, `300 RPM`, `12/60`, reload `1.35 s`, `260 m/s`, `0.009 kg`, deterministic spread `0.08°`, deformation energy multiplier `2.4`, radius `0.095 m`, recoil `0.021 m / 3.2°`.
- Полный production path реально проходит `PlayerInputRouter → WeaponController/StateMachine → ProjectilePool → swept hit → ImpactData → DeformationProfile → ordered batch → incremental normals/conservative bounds → StaticProxy dirty policy → ImpactEffectEvent`.
- Добавлен fixed `WeaponFeedbackPool`: `4` first-party muzzle flashes и `12` render-only shells прогреваются в Awake; fire/tick не вызывают `Instantiate/Destroy` и не создают временных коллекций. Markers: `ImpactLab.WeaponFeedbackPool.Emit/Tick`.
- Pistol имеет фактические `Muzzle`, `AimReference`, новый `MuzzleFlashAnchor`, существующий `ShellEject`, bullet/tracer, material и модель в nested player viewmodel.
- Fire/reload audio не null: использованы уже импортированные и документированные Kenney CC0 `impactTin_medium_000.ogg` и `switch_001.ogg`; новых сторонних загрузок не было.
- `ImpactEffectEvent` — immutable typed value event. Он создаётся из preallocated batch buffer только когда solver затронул vertices; miss/no-vertex request не создаёт ложный effect.
- В `Polygon17` создан `Stage18 Pistol Calibration Range`: фиксированная fire point и пять production target prefab instances. Их primitive sibling proxies получают scene-only explicit relay к ближайшему `DeformableMesh`; исходные target prefabs не изменены.
- Одинаковый `730.08 J / 0.095 m / seed 180018` impact даёт пять математически разных shapes; exact response table записана в `WEAPON_BALANCE.md`.

### Изменённые first-party файлы/ассеты

- Runtime: `WeaponDefinition.cs`, `WeaponInventory.cs`, новый `WeaponFeedbackPool.cs`, `DeformableMesh.cs`, новый `ImpactEffectEvent.cs`.
- Editor: `ImpactLabStage17WeaponSetup.cs` (Pistol baseline и сохранение detailed feedback), новый `ImpactLabStage18PistolSetup.cs`.
- Tests: новые `Stage18PistolSystemTests.cs`, `Stage18PistolPipelineTests.cs`; Stage17 projectile-impact assertion обновлён для explicit deformation-energy multiplier без изменения production behavior.
- Content: `WD_Pistol.asset`, `Player_FirstPerson.prefab`, `Polygon17.unity`; новые `MAT_PistolMuzzleFlash.mat`, `MAT_PistolShell.mat`, `VFX_PistolMuzzleFlash.prefab`, `VFX_PistolShell.prefab` и их Unity `.meta`.
- Docs: `WEAPON_BALANCE.md`, `PERFORMANCE_BUDGET.md`, `REQUIREMENTS_TRACEABILITY.md`, `DECISIONS.md` (D-038), `KNOWN_ISSUES.md` (KI-031), `PROJECT_STATE.md`.

### Проверки

- Baseline перед изменениями: `Stage17WeaponSystemTests` — `8/8`, `Stage17WeaponPlayModeTests` — `6/6`, exit `0`.
- Authoring: `Unity.exe -batchmode -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage18PistolSetup.RunBatch -logFile D:\Кеф\work\stage18\authoring5.log` — exit `0`; повторный relay pass `authoring6.log` — exit `0`.
- Targeted EditMode: `-testFilter ImpactLab.Tests.EditMode.Stage18PistolSystemTests` — `5/5`, exit `0`.
- Targeted PlayMode: `-testFilter ImpactLab.Tests.PlayMode.Stage18PistolPipelineTests` — `1/1`, exit `0`; actual Bootstrap→Polygon17 runtime, intermediate projectile sample/trail, one swept hit/effect, affected vertices, collider dirty state, reload, Playback rejection и `0` managed bytes для повторного synchronous accepted fire после прогрева проверены.
- Полный regression после Stage 18: EditMode `144/144`, exit `0`; PlayMode `41/41`, exit `0`. Stage17 authoring повторно выполнялся внутри suite и не откатил detailed Pistol.
- Visual evidence: PlayMode выполнил реальный `Camera.Render` после applied impact; `D:\Кеф\work\stage18\visual\pistol_impact_polygon17.png`, `1280 × 720`, `234914 bytes`, SHA-256 `33D4D17CC4632C1C7A3124B95893A0C54E45508E8360BE47B08E11C35A3DAD95`. Кадр просмотрен: production steel target, остальные четыре цели, Pistol model/material, muzzle flash и ejected shell отображаются без URP pink/missing material; локальность геометрии дополнительно подтверждена affected-vertex/response-radius assertions.
- Ранние красные запуски сохранены в `work/stage18`: они выявили и помогли исправить compile-by-ref, empty batch scene restore, отсутствующий sibling proxy relay и clock-fixture assumptions; ошибки не подавлялись.
- Root-contained `-testResults`, `-perfTestResults`, profiles/temp/GI/logs использовались во всех test runs; `-nographics` не использовался.

### Ограничения и риски

- `StaticProxy` намеренно не повторяет каждую локальную вмятину. Это выбранный performance/stability compromise, а не обещание perfect collider match.
- Повторный synchronous accepted fire после прогрева дал `0` managed bytes в PlayMode main-thread probe, но это не заменяет standalone Development Build ProfilerRecorder capture полного кадра. Full-frame `0 B/frame`, p95/p99, GPU/audio cost, IL2CPP и target hardware пока не заявлены.
- Pistol остаётся floating viewmodel без рук/тела по исходному ограничению. First-party flash/shell процедурные и могут потребовать art/audio audition, но не являются placeholder/null.
- HUD и replay recorder/playback UI не входят в Stage 18. Explosion scenario остаётся contract-only.

### Ручная проверка этапа 18

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`, открыть `Bootstrap.unity`, нажать Play и дождаться `Polygon17`.
2. Встать у `Fixed Fire Point`, выбрать slot `1`, по одному выстрелить в пять targets. Проверить один projectile/tracer на click, pooled flash/shell, локальную освещённую вмятину и различие профилей по таблице `WEAPON_BALANCE.md`.
3. Проверить ammo `12→11`, cooldown/recoil, `R` reload; удержание LMB не должно превращать Pistol в automatic.
4. Открыть UI/перейти в Playback или drag UI slider: fire не должен менять ammo или pool counters. Вернуться в Live — стрельба восстанавливается.
5. В Profiler Development session проверить `ImpactLab.WeaponController.*`, `ImpactLab.Projectiles.*`, `ImpactLab.WeaponFeedbackPool.*`, deformation/collider markers; Console не должна содержать compile/runtime/PhysX cooking errors.

## Следующий допустимый этап после этапа 18

Этап 18 функционально завершён и проект готов к отдельно предоставленному промпту 19. Следующий этап может опираться на reference Pistol balance, pooled weapon feedback, typed applied-impact effect event и реальную five-target bullet lane. Следующий этап самостоятельно не начинается.

## Этап 19 — finished Sniper Rifle / high-speed swept projectile

Дата финальной проверки: 2026-07-25. Использован существующий Unity
`6000.3.17f1` (`cf0352b38e81`) из
`D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`. Unity Editor, URP и
packages не обновлялись; новый проект не создавался. `Assets`, `Packages` и
`ProjectSettings` находятся непосредственно в `D:\Кеф`; второго
`ProjectVersion.txt` в проекте нет. Git repository отсутствует и не создавался.

### Реально готово

- `WD_SniperRifle` завершён как bolt-action presentation поверх testable
  semi-auto state transaction: `40 RPM` / exact `1.5 s` cycle, `5/25`,
  reload/equip `2.35/0.34 s`, один projectile на accepted trigger.
- Physical projectile остаётся prewarmed Stage 16 slot: `900 m/s`,
  `0.0113 kg`, `4576.5 J`, gravity `1`, drag `0.001 s⁻¹`, lifetime/range
  `4 s / 1500 m`. Physical sweep radius `0.0025 m`, visual head/tracer и
  deformation radius `0.11 m` независимы. Projectile не заменяется hitscan.
- Previous/current fixed-tick segment проходит bounded
  `PhysicsScene.SphereCast`; high-speed PlayMode fixture подтверждает один hit
  на static wall толщиной `0.002 m`, отсутствие rear hit и ровно один
  `ImpactData`. Source audit подтверждает, что weapon/player код не вызывает
  `ReceiveImpact` напрямую: raycasts используются только для aim convergence,
  player grounding и near-muzzle obstruction.
- Projectile sample содержит stable slot/projectile ID, новую activation,
  previous/current/terminal state, hit fraction/collider и despawn reason.
  Реальный `1×` и demonstration `0.1×` проходят один simulation/sweep route;
  head visual совпадает с sample physical position. На factual `120 m`
  nominal flight time остаётся измеримым (`≈0.133 s` до учёта drag/gravity),
  а не мгновенным raycast.
- Aim использует data-driven `24°` FOV и exact `0.22 s` transition с
  корректным возвратом world/weapon camera FOV. Look sensitivity масштабируется
  отношением half-angle FOV. UI focus и `Paused/Playback/Scrubbing` отменяют
  effective aim/fire и скрывают scope; возврат в Live восстанавливает штатный
  input/cursor path.
- `WeaponScopeOverlay` — pre-authored non-interactive
  `ScreenSpaceOverlay`/`CanvasGroup` без второй simulation, второй camera,
  `AudioListener`, physics object, raycast target или per-frame subscription.
  Во всём player prefab остаются две прежние URP Base/Overlay cameras и один
  listener.
- Strong viewmodel recoil настроен как `0.072 m / 11°`, camera kick —
  `5.2°` с recovery `8°/s`. First-party `ProceduralBoltHandle` вычисляет
  абсолютную normalized pose для cooldown и reload; одинаковая половинная
  reload pose получена при frame delta `0.001` и `0.25 s`, а terminal boundary
  присваивает exact cached rest pose. Animation Events/Animator не добавлены.
- Approved imported Sniper source prefab не изменён и остаётся render-only,
  без runtime scripts/physics/Animator. Muzzle/AimReference фактически
  подключены через nested player slot; добавлены scene-owned
  `MuzzleFlashAnchor`, first-party procedural mechanism и scope.
- Для ненулевого finished feedback Sniper использует уже одобренные Kenney CC0
  fire/reload clips и уже прогретые Pistol flash/casing visual families.
  Runtime pool growth, per-shot `Instantiate/Destroy` и новые сторонние
  загрузки не введены.
- Один `4576.5 J / 0.11 m` fixed-seed input даёт profile-driven distinct
  response math: Basalt — compact rigid crater (`0.085473 m /
  0.016546 m`), Steel — smooth wide dent (`0.178968 m / 0.055414 m`),
  Soft — deepest response (`0.169668 m / 0.089322 m`); Concrete и Wood также
  имеют отдельные exact signatures. Radius не раздувался для компенсации
  density.
- `Polygon17 / Stage19 Sniper Long Range` содержит cyan `Firing Mark 120m`,
  `Aim Origin`, distance markers и отдельный production steel target на
  factual `120 m`. `PerformanceLab / Stage19 Sniper Thin Surface Lane`
  содержит firing mark, production steel receiver и identity-scale static
  `Thin 2mm Swept Proxy` с `BoxCollider`/explicit
  `DeformationCollisionReceiver`; на target нет нового Rigidbody, concave
  MeshCollider или collider recook path.
- Stage 13 validation скорректирован только по ownership boundary: единственный
  ram emitter сохраняется, а receiver count проверяется внутри managed ram
  subtree. Независимый Stage 19 receiver больше не нарушает ошибочную
  глобальную уникальность collision demo.
- Архитектура/баланс/requirements/performance/risks обновлены; D-039 фиксирует,
  что scope не создаёт второй gameplay path.

### Изменённые first-party файлы/ассеты этапа 19

Runtime:

- `Assets/ImpactLab/Runtime/Weapons/WeaponContracts.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponDefinition.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponController.cs`;
- новый `Assets/ImpactLab/Runtime/Weapons/WeaponScopeOverlay.cs` и `.meta`;
- `Assets/ImpactLab/Runtime/Player/FirstPersonPlayerController.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerInputRouter.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerWeaponViewmodel.cs`.

Authoring и regression compatibility:

- `Assets/ImpactLab/Editor/ImpactLabStage16ProjectileSetup.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage17WeaponSetup.cs`;
- новый `Assets/ImpactLab/Editor/ImpactLabStage19SniperSetup.cs` и `.meta`;
- `Assets/ImpactLab/Editor/ImpactLabStage13CollisionSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage13CollisionImpactTests.cs`.

Новые tests:

- `Assets/ImpactLab/Tests/EditMode/Stage19SniperSystemTests.cs` и `.meta`;
- `Assets/ImpactLab/Tests/PlayMode/Stage19SniperPlayModeTests.cs` и `.meta`.

Content/data/scenes:

- `Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab`;
- `Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab`;
- `Assets/ImpactLab/Scenes/Bootstrap.unity`;
- `Assets/ImpactLab/Scenes/Polygon17.unity`;
- `Assets/ImpactLab/Scenes/PerformanceLab.unity`;
- новый `Assets/ImpactLab/Content/Weapons/SniperRifle` с folder `.meta`,
  `Materials/MAT_SniperLane.mat`,
  `Materials/MAT_SniperThinSteel.mat`,
  `UI/T_SniperScopeOverlay.png` и соответствующими `.meta`.

Docs:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-039;
- `Assets/ImpactLab/Docs/WEAPON_BALANCE.md`;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/REQUIREMENTS_TRACEABILITY.md`;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-014/KI-032;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Runtime/Editor/Tests остаются в раздельных assembly definitions. Package files,
render pipeline, Unity Editor и сторонние source prefabs не менялись.

### Проверки этапа 19

Baseline до изменений:

- EditMode `144/144`, PlayMode `41/41`, failed/skipped/inconclusive `0`;
  результаты: `D:\Кеф\work\stage19\baseline_edit.xml` и
  `D:\Кеф\work\stage19\baseline_play.xml`.

Финальный compile после visual-authoring изменения:

- `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage19\visual_improvement\compile_final\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage19\visual_improvement\compile_final\gicache`
  — OS/Unity exit `0`, Tundra success, C# errors `0`.

Финальные targeted suites с exact package-supported `-perfTestResults`:

- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage19SniperSystemTests -testResults D:\Кеф\work\stage19\final_targeted_edit_v2\results.xml -perfTestResults D:\Кеф\work\stage19\final_targeted_edit_v2\performance.json -logFile D:\Кеф\work\stage19\final_targeted_edit_v2\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage19\final_targeted_edit_v2\gicache`
  — `9/9`, duration `5.3382517 s`, failed/skipped/inconclusive `0`;
- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage19SniperPlayModeTests -testResults D:\Кеф\work\stage19\targeted_play_extension\results.xml -perfTestResults D:\Кеф\work\stage19\targeted_play_extension\performance.json -logFile D:\Кеф\work\stage19\targeted_play_extension\unity.log -giCustomCacheLocation D:\Кеф\work\stage19\targeted_play_extension\gicache -cacheServerEnableDownload false -cacheServerEnableUpload false`
  — `5/5`, duration `0.1591184 s`, failed/skipped/inconclusive `0`.

Финальная полная regression после всех code/test/authoring правок:

- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage19\final_full_edit_v3\results.xml -perfTestResults D:\Кеф\work\stage19\final_full_edit_v3\performance.json -logFile D:\Кеф\work\stage19\final_full_edit_v3\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage19\final_full_edit_v3\gicache`
  — `153/153`, duration `39.0166633 s`, failed/skipped/inconclusive `0`;
- `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage19\final_full_play_v3\results.xml -perfTestResults D:\Кеф\work\stage19\final_full_play_v3\performance.json -logFile D:\Кеф\work\stage19\final_full_play_v3\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage19\final_full_play_v3\gicache`
  — `46/46`, duration `13.4332325 s`, failed/skipped/inconclusive `0`.

Stage 19 tests подтверждают exact definition/asset/socket/scene contracts,
idempotent authoring и неизменность source prefab; five-profile response
signatures; один shot/ammo debit/projectile/impact; cooldown/bolt/reload
boundaries; exact zoom/input-lock/FOV return и camera/listener counts; `900 m/s`
sweep через `0.002 m`; monotonic reusable replay samples; exact tracer-head
position в `1×/0.1×`; production recoil/recovery и FPS-independent bolt pose.
Full Stage 13 regression после independent Stage 19 receiver также проходит.

В шести финальных compile/targeted/full/capture logs найдено `0` совпадений
`error CS`, failed test, unhandled/null exception, crash и PhysX/cooking
error/failure. Полностью «чистыми» логи не называются: Unity выдаёт
нефатальные licensing handshake/access-token diagnostics и
`d3d12: failed to query info queue interface`; после них Editor получает
entitlement, тесты/capture завершаются exit `0`.

Static audit Stage 19 runtime scope: deprecated `UnityEngine.Input`,
`AnimationEvent`, `GetComponent<Animator>`, TODO и
`NotImplementedException` — `0`; прямые `ReceiveImpact` calls из
weapon/player code — `0`.

Config hashes совпали с baseline:

- `ProjectSettings/ProjectVersion.txt`:
  `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`;
- `Packages/manifest.json`:
  `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`;
- `Packages/packages-lock.json`:
  `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`.

### Визуальная проверка этапа 19

Unity действительно выполнил `Camera.Render`; внешний image generator не
использовался:

- `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage19SniperSetup.CaptureVisualAuditBatch -logFile D:\Кеф\work\stage19\visual_improvement\capture_final\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage19\visual_improvement\capture_final\gicache`
  — exit `0`;
- `D:\Кеф\work\stage19\visual\sniper_hip_polygon17.png`,
  `1280×720`, `168814 bytes`, SHA-256
  `27B33FD34C2EE26B35CA4A7CDED11A50B96BE5EAB0DB3E17AA63874BF460A6BD`;
- `D:\Кеф\work\stage19\visual\sniper_scope_polygon17.png`,
  `1280×720`, `86397 bytes`, SHA-256
  `F14CC6B3916C4AA5F1D321D531B2703193700E11721DD44698A9AB941AF27BC9`;
- `D:\Кеф\work\stage19\visual\sniper_thin_surface_performance_lab.png`,
  `1280×720`, `121607 bytes`, SHA-256
  `8FF154730FBCDAAE2D4BDE8BA0ACE15E33255815EF137D682992619BA104E315`.

Все три PNG просмотрены. Polygon hip показывает фактическую Sniper
model/material и long-range target без URP pink; scope показывает circular
vignette/cyan reticle поверх той же world camera, без видимого viewmodel и
без второй simulation. PerformanceLab overview показывает cyan firing mark,
тонкий proxy и production corrugated steel target; missing/pink materials
не обнаружены. Статичный кадр не используется как доказательство движения
projectile/tracer — это подтверждают PlayMode samples, а authored scene
end-to-end shot остаётся ручным gate.

### Зафиксированный path-isolation incident

В десяти промежуточных Stage 19 test runs был ошибочно передан
`-performanceTestResults`. Установленный
`com.unity.test-framework.performance@3.5.0` распознаёт только
`-perfTestResults`; его fallback вопреки обязательному root-only контракту
записал дополнительный `TestResults.xml` в
`C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф`. Часть ранних команд
также не передала `-giCustomCacheLocation` и коснулась metadata внешней
папки GI cache. Внешний XML после `full_play_01` byte-identical root result:
`46/46`, length `44657`, UTC mtime `2026-07-25 14:32:01`, SHA-256
`25576EB205DC42964512D1CAC8A6C80A3C5FAD1A8ED8A96AE07E087FFD7F4118`.

Внешний файл/кэш не удалялись, не откатывались и больше не изменялись.
Финальные targeted/full runs выше использовали точный `-perfTestResults`,
root-contained profile/temp/GI/log/result paths и сохранили canary
неизменным. Причина и обязательный fail-fast порядок записаны в KI-014.
Это реальный процедурный incident, а не функциональный дефект Sniper.

### Ручная проверка этапа 19

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, затем
   `Assets/ImpactLab/Scenes/Bootstrap.unity`, нажать Play и дождаться
   `Polygon17`.
2. Выбрать slot `3`, встать на `Stage19 Sniper Long Range / Firing Mark
   120m`, навести камеру вдоль lane. Удержать RMB: FOV должен плавно прийти
   к `24°`, появиться scope, weapon occlude-иться; при отпускании FOV и
   floating Sniper точно возвращаются.
3. Один раз нажать LMB. Проверить один muzzle-origin projectile/tracer,
   ammo `5→4`, сильную плавно возвращающуюся отдачу и движение bolt. Немедленный
   второй click не должен стрелять; следующий разрешён только после `1.5 s`.
   `R` запускает `2.35 s` reload/bolt motion и переносит патроны только в конце.
4. Открыть UI/drag slider либо включить Pause/Playback/Scrubbing:
   fire/aim должны блокироваться, scope скрываться. Вернуться в Live —
   cursor/gameplay и hip FOV должны восстановиться.
5. По одному стрелять в Basalt/Steel/Soft production targets и восстановить
   их между сравнениями. Проверить compact rigid mark, smooth steel dent и
   существенно более глубокую soft deformation; `StaticProxy` не обязан
   повторять каждую вмятину.
6. Открыть `PerformanceLab`, встать на `Stage19 Sniper Thin Surface Lane /
   Thin Lane Firing Mark`, выстрелить в `Thin 2mm Swept Proxy`: projectile
   должен дать один impact на corrugated target и не пройти дальше. Повторить
   при `ProjectilePool.DemonstrationSpeedScale=0.1`, затем вернуть `1`;
   tracer head не должен отрываться от physical state.
7. В Test Runner запустить `Stage19SniperSystemTests` (`9/9`) и
   `Stage19SniperPlayModeTests` (`5/5`). После Play проверить Console на
   compile/runtime/PhysX cooking errors и убедиться, что во player hierarchy
   две cameras, один `AudioListener`, без второго scope simulation.

### Ограничения и риски этапа 19

- `960×540` scope raster визуально проверен в `16:9`; ultrawide, `4:3`,
  DPI/dynamic-resolution не приняты.
- Source Sniper монолитен: first-party bolt overlay может визуально
  накладываться на baked silhouette. Отдельная source bolt geometry не
  создавалась.
- Переиспользованные Pistol flash/casing visuals и Kenney clips не являются
  Sniper-specific art. Casing испускается на accepted shot, а не в
  bolt-extraction phase; это честный presentation compromise без runtime
  allocation.
- Production `120 m` и `0.002 m` scene contracts проверены EditMode/visual,
  а high-speed/real-slow ballistics — isolated PlayMode fixtures.
  Интерактивный end-to-end shot через обе authored lanes остаётся ручной
  проверкой, чтобы не вводить order-dependent persistent Bootstrap test.
- Stage 19 response test доказывает exact five-profile math, но не выполняет
  live deformation всех пяти production meshes в одном automated test.
  Five-target visual/pipeline matrix остаётся ручным acceptance guard.
- Projectile render interpolation отсутствует; visual root обновляется fixed
  tick. `0.1×` — observation mode, не performance optimization.
- Replay recorder/storage/playback не реализованы; готовы stable samples и
  value boundaries, но это не сохранённая timeline.
- Standalone Development Build, physical keyboard/mouse/audio audition,
  full-frame GC, p95/p99, GPU/canvas/trail cost, IL2CPP и target hardware не
  проверены. Functional suites не объявляют 60 FPS или `0 B/frame`.
- `StaticProxy` collider намеренно не совпадает с каждой локальной вмятиной.
- Path-isolation incident выше необратимо изменил существовавший внешний
  canary; без разрешения пользователя он не восстанавливался.

## Следующий допустимый этап после этапа 19

Этап 19 функционально завершён. Проект готов к отдельно предоставленному
промпту 20 с учётом перечисленных manual/performance/art/path-isolation
рисков. Следующий этап, Shotgun/Grenade Launcher detail pass, HUD, replay,
explosion или другие крупные подсистемы самостоятельно не начинаются.

## Этап 20 — finished Pump Shotgun / physical-pellet batching

Дата финальной фиксации: 2026-07-25. Раздел описывает фактически проверенный
working tree после authoring, compile/import, targeted/full Test Runner и
rendered visual audit. Unity Editor реально запускался в batchmode без
`-nographics`; функциональные результаты и ограничения разделены ниже.

### Реализация, подтверждённая финальной проверкой

- `WD_Shotgun` authored как `StableId=1702`, SemiAutomatic `70 RPM`, tube/reserve
  `6/30`, per-shell reload `0.62 s`, equip `0.28 s` и ровно один shell на
  accepted trigger edge.
- Один shell запрашивает `10` отдельных prewarmed `ShotgunPellet` slots после
  synchronous family-capacity preflight. Каждый pellet физически существует,
  интегрируется fixed ticks и выполняет previous→current swept sphere query;
  cone raycast не является impact authority.
- Exact ballistic values: `320 m/s`, `0.0032 kg`, gravity scale `1`, drag
  `0.035 s⁻¹`, lifetime/range `0.55 s / 45 m`, physical radius `0.003 m`.
  Physical energy одного pellet равна `163.84 J`; deformation multiplier
  `0.72` даёт `117.9648 J`. Definition radius `0.045 m` с multiplier `0.9`
  даёт final requested radius `0.0405 m`.
- Shot spread — deterministic cone `2.75°`. Один clock-issued SimulationEvent
  seed порождает отдельный non-zero derived seed каждого pellet. Immutable
  `ProjectileReplayIdentity` хранит
  `(WeaponId, ShotSequence, PelletIndex, PelletSeed)` в spawn/sample/impact
  boundary; stable pool-slot `ProjectileId` и unique activation identity
  остаются отдельными lifecycle IDs.
- Accepted target requests сохраняют strict `(TickIndex, SequenceId)` order,
  но geometry transaction partition-ится по exact
  `SimulationTimestamp.TickIndex`. Spatial queries могут быть per pellet;
  accumulated group deltas получают cumulative displacement clamp и triangle
  safety после полной tick-группы, а не после промежуточного Mesh upload.
- Несколько due tick transactions сохраняют отдельные mesh-batch counts, но
  dirty-normal closure финализируется один раз для containing due flush.
  Existing render gate выполняет не более одного positions и одного normals
  upload на target; per-pellet `RecalculateNormals`/Mesh commit не вводится.
- Applied material effects coalesce-ятся per target/tick/signature
  `(ImpactKind, StableEffectId)` в stable order. Близкие events объединяются,
  hard cap — `4` emitted clusters; raw и emitted counts диагностируются
  отдельно от geometry.
- Collider sync остаётся post-upload policy. Stage 20 production lanes
  используют `StaticProxy`, поэтому pellets не вызывают collider recook.
  Dynamic reference policy может выполнить только разрешённый coalesced sync,
  а не cook для каждой дробины.
- `DeformationBatchDiagnostics` предоставляет last tick, hits per target,
  lifetime mesh batch/positions upload/normal solve/normal upload/collider
  recook counters и last-tick raw/emitted effect counts. Shot diagnostics
  содержат requested/spawned pellets, sequence и seed; pool events сохраняют
  replay identity/target ID.
- Presentation authored как weapon recoil `0.09 m / 13°`, return `0.48 m/s`,
  camera kick/recovery `3.8° / 13°/s`, aim `56° / 0.13 s` и procedural pump
  travel `0.105 m`. Reload переносит по одному shell на clock boundary.
  Pellet visual имеет короткий `0.025 s` tracer; flash/shell pools и уже
  одобренные Kenney clips переиспользуются без новой сторонней загрузки.
- Отдельные authored fixtures: `Polygon17 / Stage20 Shotgun Pattern Range`
  с factual `15 m` firing mark и `PerformanceLab / Stage20 Shotgun Batch Lane`
  со static steel receiver на factual `12 m`. Они дополняют bullet
  demonstration и не подменяют отдельные collision/explosion scenarios.

### Текущий Stage 20 working set

Новые first-party runtime/editor/tests/content assets:

- `Assets/ImpactLab/Runtime/Deformation/DeformationBatchDiagnostics.cs` и
  `.meta`;
- `Assets/ImpactLab/Editor/ImpactLabStage20ShotgunSetup.cs` и `.meta`;
- `Assets/ImpactLab/Tests/EditMode/Stage20ShotgunSystemTests.cs` и `.meta`;
- `Assets/ImpactLab/Tests/PlayMode/Stage20ShotgunBatchingPlayModeTests.cs` и
  `.meta`;
- `Assets/ImpactLab/Content/Weapons/PumpShotgun` folder tree,
  `Materials/MAT_ShotgunLane.mat` и соответствующие `.meta`.

Существующие substantive Stage 20 runtime contracts:

- `Assets/ImpactLab/Runtime/Impacts/IImpactReceiver.cs`;
- `Assets/ImpactLab/Runtime/Impacts/ImpactEffectEvent.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileContracts.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectilePool.cs`;
- `Assets/ImpactLab/Runtime/Deformation/RuntimeMeshData.cs`;
- `Assets/ImpactLab/Runtime/Deformation/DeformableMesh.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponDefinition.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponContracts.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponStateMachine.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponInventory.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponController.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerWeaponViewmodel.cs`.

Authoring/content/scenes/tests compatibility working set:

- `Assets/ImpactLab/Editor/ImpactLabStage16ProjectileSetup.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage17WeaponSetup.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage13CollisionSetup.cs`;
- `Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab`;
- `Assets/ImpactLab/Content/Projectiles/Materials/MAT_ShotgunPelletTrail.mat`;
- `Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab`;
- `Assets/ImpactLab/Scenes/Polygon17.unity`;
- `Assets/ImpactLab/Scenes/PerformanceLab.unity`.

Обновлённые документы:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-040;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-030/KI-033;
- `Assets/ImpactLab/Docs/WEAPON_BALANCE.md`;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/REQUIREMENTS_TRACEABILITY.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Git repository отсутствует, поэтому этот working-set список основан на
фактических Stage 20 files/contracts, а не на `git diff`; финальный authoring
audit обязан уточнить любой incidental Unity reserialization. Package files,
Unity Editor/render pipeline и сторонние source models не входят в Stage 20
изменения.

### Проверки этапа 20 — завершено

Все Unity-запуски использовали Editor
`D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, direct project root
`D:\Кеф`, отключённые cache-server upload/download, отдельный
`-giCustomCacheLocation` и root-contained `USERPROFILE`, `APPDATA`,
`LOCALAPPDATA`, `TEMP` и `TMP`. `-nographics` не применялся.

- Authoring:
  `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage20ShotgunSetup.RunBatch -logFile D:\Кеф\work\stage20\final_authoring_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage20\final_authoring_01\gicache`.
  Результат: Tundra compile success, затем
  `[ImpactLab] Stage 20 detailed Pump Shotgun authoring passed.`; строгий
  двухпроходный semantic/idempotence audit принял weapon/projectile/pool,
  player prefab и обе сцены.
- Финальный compile/import:
  `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage20\final_compile_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage20\final_compile_01\gicache`.
  Результат: OS/Unity return code `0`, Tundra success `1.41 s`, batchmode
  завершён успешно.
- Targeted EditMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage20ShotgunSystemTests -testResults D:\Кеф\work\stage20\targeted_edit_01\results\editmode.xml -perfTestResults D:\Кеф\work\stage20\targeted_edit_01\results\editmode-performance.json -logFile D:\Кеф\work\stage20\targeted_edit_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage20\targeted_edit_01\gicache`.
  XML: `3/3 passed`, `0 failed`, duration `13.3752908 s`.
- Targeted PlayMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage20ShotgunBatchingPlayModeTests -testResults D:\Кеф\work\stage20\targeted_play_02\results\playmode.xml -perfTestResults D:\Кеф\work\stage20\targeted_play_02\results\playmode-performance.json -logFile D:\Кеф\work\stage20\targeted_play_02\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage20\targeted_play_02\gicache`.
  XML: `5/5 passed`, `0 failed`, duration `1.6511354 s`.
- Финальный полный EditMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage20\final_full_edit_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage20\final_full_edit_02\results\editmode-performance.json -logFile D:\Кеф\work\stage20\final_full_edit_02\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage20\final_full_edit_02\gicache`.
  XML/Unity: `156/156 passed`, `0 failed`, duration `80.6414396 s`,
  exit code `0`.
- Финальный полный PlayMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage20\final_full_play_02\results\playmode.xml -perfTestResults D:\Кеф\work\stage20\final_full_play_02\results\playmode-performance.json -logFile D:\Кеф\work\stage20\final_full_play_02\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage20\final_full_play_02\gicache`.
  XML/OS/Unity: `51/51 passed`, `0 failed`, duration `20.175513 s`,
  exit code `0`.

Во всех test commands передан package-supported `-perfTestResults`. JSON-файлы
не созданы, потому что suites не содержат Unity Performance Test methods;
поэтому functional NUnit XML не выдаётся за standalone performance capture.

Fixed-seed physical-pellet fixture фактически подтвердил `10` requested,
spawned, hit и returned projectiles с различными replay identities,
intermediate samples и terminal state; target delta равен `1` mesh batch,
`1` positions upload, `1` dirty-normal solve, `1` normal upload, `0`
`StaticProxy` recooks и `1…4` coalesced effects. Второй прогретый trigger
сохранил число pool objects и дал `0 B` current-thread allocation внутри
trigger transaction. Отдельный test подтвердил две due tick-группы как два
mesh batches при одном normal/upload flush.

Visual audit:
`Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage20ShotgunSetup.CaptureVisualAuditBatch -logFile D:\Кеф\work\stage20\visual_audit_01\logs\unity.log ...`.
Реально отрендерены и просмотрены три `1280×720` PNG:
`work\stage20\visual\shotgun_physical_pellets.png`,
`shotgun_pump_polygon17.png` и
`shotgun_batch_lane_performance_lab.png`. Первый показывает десять отдельных
physical heads/коротких orange tracers в Polygon17, второй — подключённый
floating Pump Shotgun и `15 m` mark, третий — factual `12 m` PerformanceLab
batch lane/static steel receiver.

Финальный опасный-pattern audit семи authoring/compile/targeted/full/visual
логов дал `0` совпадений `error CS`, unhandled/null exception, crash и
PhysX/cooking error/failure. Внешний read-only canary
`C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не
изменён: length `44657`, UTC
`2026-07-25T14:32:01.0937161Z`, SHA-256
`25576EB205DC42964512D1CAC8A6C80A3C5FAD1A8ED8A96AE07E087FFD7F4118`.
ProjectVersion/manifest/packages-lock также остались byte-stable:
`E2800D2B...F810`, `B0CF9832...9C5E`, `8699F1CF...27D`.

Промежуточные ошибки не скрыты: ранний compile нашёл неоднозначный
`SimulationMode`; первый full EditMode выявил три совместимости Stage11/13/16,
а первый full PlayMode — clockless Polygon17 equip regression Stage17.
Исправлены фактический debounce origin tick, PerformanceLab scene ID contract,
Bootstrap pellet SI sync и clockless `Time.unscaledTimeAsDouble` state
progression; приведённые выше финальные suites выполнены уже после правок.

### Ручная проверка этапа 20 после успешных automated gates

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, дождаться import/compile,
   открыть `Bootstrap.unity`, нажать Play и дождаться `Polygon17`.
2. Выбрать slot `2`, встать на `Stage20 Shotgun Pattern Range / Shotgun Firing
   Mark 15m` и один раз нажать LMB. Проверить один shell/ammo debit `6→5`,
   десять отдельных physical pellet heads/коротких tracers и отсутствие
   чрезмерной световой стены или cone hitscan.
3. Повторить с тем же controlled seed после restore: spread pattern и
   per-pellet identity/order должны совпасть. Убедиться, что следующий shot не
   проходит до `70 RPM` cooldown, recoil заметно сильнее Pistol, а pump
   возвращается в exact rest pose.
4. Разрядить tube и нажать `R`: каждый `0.62 s` boundary должен переносить
   ровно один shell, а не мгновенно заполнить все шесть. Переключение/Playback
   не должно скрыто переносить патроны.
5. Открыть `PerformanceLab / Stage20 Shotgun Batch Lane`, стрелять с `Shotgun
   Batch Firing Mark` в static steel receiver. В diagnostics сверить pellet
   count, hits target, mesh batch, positions/normal solve/normal upload,
   raw/emitted effects и collider recook. Для одной same-tick target batch
   ожидается один mesh batch/normal/upload и `0` recooks при `StaticProxy`.
6. В Development Profiler проверить
   `ImpactLab.WeaponController.Fire`, `ImpactLab.Projectiles.*`,
   `ImpactLab.Deformation.ApplyBatch/DirtyNormalSolve/UploadPositions/
   UploadNormals/ColliderSync` и `ImpactLab.WeaponFeedbackPool.*`. После
   warm-up не должно быть shot-time `Instantiate/Destroy`; standalone
   allocation verdict требует отдельного capture по `PERFORMANCE_BUDGET.md`.
7. Проверить Console после fire/reload/restore на compile/runtime/PhysX cooking
   errors; отдельно просмотреть actual Polygon17/PerformanceLab camera renders
   и close-up procedural pump поверх неизменного source candidate.

### Ограничения и риски этапа 20

- Automated authoring/compile/targeted/full gates и реальный rendered visual
  audit завершены. Интерактивная проверка физическим mouse/keyboard и device
  audition аудио не выполнялись; краткая ручная процедура сохранена выше и
  остаётся UX-проверкой, а не скрытым заявлением.
- `64` prewarmed Shotgun slots — намеренный fixed capacity. Ten-slot preflight
  делает normal shell целостным; runtime expansion запрещён. Unexpected
  invariant failure после успешного preflight не имеет reservation rollback
  уже активированных slots и остаётся диагностируемым partial-spawn risk.
- Production `StaticProxy` даёт `0` pellet recooks ценой намеренного
  visual/collision расхождения локальных вмятин. Pixel-perfect collider match
  не обещается.
- Effect cap `4` сокращает presentation emitters, но не число physical pellets,
  impact identities или geometry requests. Visual readability проверена
  реальными captures; overdraw/GPU cost требует standalone Profiler capture.
- Analytical energy/profile rows в `WEAPON_BALANCE.md` не являются измерением
  фактического spread-hit count, vertex density, triangle backoff или final
  overlapping deformation production mesh.
- Replay recorder/storage/playback ещё отсутствуют: stable pellet identity и
  samples являются boundary, а не сохранённой timeline.
- Procedural pump является first-party overlay над render-only approved
  candidate; возможное наложение с baked silhouette, reuse Pistol feedback и
  фактическая громкость Kenney clips требуют close-up/device audition.
- Standalone Development Build, full-frame GC, p95/p99, trail/effect GPU,
  exhaustion stress, IL2CPP и target hardware не проверены. Functional
  counters не означают 60 FPS или `0 B/frame`.
- Grenade Launcher остаётся на Stage 17 starting balance; explosion producer и
  отдельный scenario не реализованы.
- Git отсутствует, поэтому history/diff/rollback защиты нет.

## Следующий допустимый этап после текущей фиксации

Этап 20 **завершён**. Следующий допустимый номер — **21**; проект готов принять
prompt 21, но HUD, replay, explosion, Grenade Launcher detail pass и другие
крупные подсистемы самостоятельно не начинаются.

## Этап 21 — finished Grenade Launcher / ExplosionService

Дата финальной фиксации: 2026-07-25. Раздел описывает фактически проверенный
working tree после idempotent authoring, compile/import, targeted/full Test
Runner и rendered visual audit. Unity Editor `6000.3.17f1` реально запускался
в batchmode без `-nographics`; функциональная приёмка и ещё открытые
standalone/device gates разделены ниже.

### Реализация, подтверждённая финальной проверкой

- `WD_GrenadeLauncher` authored как `StableId=1704`, SemiAutomatic `24 RPM`,
  magazine/reserve `1/10`, reload/equip `2.35/0.38 s` и ровно один shell на
  accepted trigger edge.
- Shell является существующим во времени prewarmed projectile: `32 m/s`,
  `0.23 kg`, gravity scale `1`, drag `0.04 s⁻¹`, lifetime/range
  `2.4 s / 80 m`, independent physical sweep radius `0.024 m`. Presentation
  отделён от physical root: child `SpinRoot` вращается `720°/s`, tracer head
  следует фактическому projectile state и очищается при возврате в pool.
- Flight использует `SimulationClock`, previous/current state и общий
  `SphereCastNonAlloc` segment helper projectile core. Grenade не заменена
  hitscan и не имеет live `Rigidbody`; stable pool-slot/activation/fire IDs,
  samples, spin/bounce/detonation state готовы к будущему replay recorder.
- Authored detonation policy — `ContactOrFuse`: первый qualifying swept contact
  со speed не ниже `2 m/s` либо exact fuse endpoint `2.25 s` ставит one-shot
  latch до synchronous dispatch. Поэтому совпавшие contact/fuse не создают
  двойной blast. Production definition имеет `MaximumBounceCount=0`;
  reusable `FuseOnly` поддерживает только `0…2` deterministic analytic
  bounces с restitution `0.42` и friction `0.2`.
- Bootstrap-owned `ExplosionService` выполняет один reusable
  `Physics.OverlapSphereNonAlloc`, stable receiver dedup/sort и reusable
  occlusion raycast. Несколько child colliders одного logical
  `IImpactReceiver` создают максимум один request, а несколько разных targets
  получают отдельные radial `ImpactData` с `ImpactKind.Explosion`.
- Canonical blast: radius `4.25 m`, peak explicit energy `2400 J`, linear
  falloff, propagation velocity `40 m/s`, requested local footprint `0.24 m`.
  Target `DeformationProfile` остаётся окончательной authority для формы,
  material caps и triangle safety; fracture/topology change не добавлены.
- Occlusion rule строгий: полностью скрытый receiver получает `0` deformation
  и `0` force. Overlap/LOS/receiver/Rigidbody capacity saturation observable и
  fail-closed, чтобы unordered partial query не создавал order-dependent мир.
  Runtime defaults — `96/32/32/32`, canonical scene setup сериализует
  `128/32/32/32`.
- Rigidbody force — opt-in. Один unique non-kinematic body может получить
  максимум один bounded `AddForceAtPosition` impulse только через explicit
  allow-mask; canonical Polygon17 mask равна `0`, поэтому blast zone не
  выбрасывает player/targets. Интеграция не добавляет и не перенастраивает
  чужие Collider/Rigidbody.
- Explosion VFX/audio и spent-case presentation создаются заранее. Fixed
  effect pool capacity равна `8`; repeated blast переиспользует instances и
  query buffers, без per-detonation массивов, `HashSet`, LINQ, `Instantiate`
  или `Destroy`.
- Добавлены `ExplosionEvent`, per-target event, request/result/diagnostics и
  terminal grenade reason. Они сохраняют clock timestamp/seed и observed
  bounded fan-out; replay storage/playback пока намеренно не строились.
- Добавлены ProfilerMarkers:
  `ImpactLab.Explosions.WarmUp/Explode/OverlapSphereNonAlloc/LineOfSight/
  Dispatch/RigidbodyImpulse/Effect` и
  `ImpactLab.Projectiles.Grenade`.
- `ImpactLabStage21GrenadeSetup` создаёт отдельную
  `Polygon17 / Stage21 Grenade Blast Zone`: firing mark `13.5 m`, reference
  point/footprint `4.25 m`, arc guide, backstop, side berms и warning panels.
  Это служебная безопасная демонстрация explosion producer, отдельная от
  bullet ranges и Stage 13 collision ram.
- Floating viewmodel фактически подключён к slot 4. Approved donor/source
  сохранены неизменными; first-party `ReceiverSleeve`, safety ring и
  `ProceduralGrenadeBreechHandle` улучшают читаемость без редактирования
  source prefab/FBX. Muzzle, AimReference, pooled flash/case/audio и
  procedural recoil/breech references прошли semantic validation.
- Input System startup regression исправлена без Legacy Input: mouse-wheel
  next/previous используют отдельные `1DAxis` composites с directional clamp.
  Stage 15/17 authoring/tests обновлены, а финальный log audit не содержит
  `No InputProcessor`.

### Текущий Stage 21 working set

Новые first-party runtime/editor/tests assets, включая соответствующие
`.meta`:

- `Assets/ImpactLab/Runtime/Explosions/ExplosionContracts.cs`;
- `Assets/ImpactLab/Runtime/Explosions/ExplosionEffectInstance.cs`;
- `Assets/ImpactLab/Runtime/Explosions/ExplosionProfiler.cs`;
- `Assets/ImpactLab/Runtime/Explosions/ExplosionService.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage21GrenadeSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage21GrenadeExplosionTests.cs`;
- `Assets/ImpactLab/Tests/PlayMode/Stage21GrenadeExplosionPlayModeTests.cs`;
- `Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/
  MAT_GrenadeBlastZone.mat`;
- `Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/
  MAT_GrenadeExplosionCore.mat`;
- `Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/
  MAT_GrenadeExplosionShockwave.mat`;
- `Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Materials/
  MAT_GrenadeSpentCase.mat`;
- `Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Prefabs/
  VFX_GrenadeExplosion.prefab`;
- `Assets/ImpactLab/Content/Weapons/GrenadeLauncher/Prefabs/
  VFX_GrenadeSpentCase.prefab`.

Изменённые substantive runtime/authoring/content files:

- `Assets/ImpactLab/Runtime/Projectiles/ProjectileContracts.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectilePool.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/BallisticProjectile.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileDefinition.cs`;
- `Assets/ImpactLab/Runtime/Projectiles/ProjectileProfiler.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponDefinition.cs`;
- `Assets/ImpactLab/Runtime/Weapons/WeaponController.cs`;
- `Assets/ImpactLab/Runtime/Player/PlayerWeaponViewmodel.cs`;
- `Assets/ImpactLab/Runtime/Core/ServiceBootstrap.cs`;
- `Assets/ImpactLab/Runtime/Core/BootstrapHealth.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage15PlayerSetup.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage16ProjectileSetup.cs`;
- `Assets/ImpactLab/Editor/ImpactLabStage17WeaponSetup.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage15PlayerAuthoringTests.cs`;
- `Assets/ImpactLab/Tests/EditMode/Stage17WeaponSystemTests.cs`;
- `Assets/ImpactLab/Content/Projectiles/Materials/
  MAT_GrenadeShellTrail.mat`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab`;
- `Assets/ImpactLab/Data/Weapons/WD_GrenadeLauncher.asset`;
- `Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab`;
- `Assets/ImpactLab/Scenes/Bootstrap.unity`;
- `Assets/ImpactLab/Scenes/Polygon17.unity`;
- `Assets/InputSystem_Actions.inputactions`.

Обновлённые документы:

- `Assets/ImpactLab/Docs/ARCHITECTURE.md`;
- `Assets/ImpactLab/Docs/DECISIONS.md` — D-041;
- `Assets/ImpactLab/Docs/KNOWN_ISSUES.md` — KI-001/KI-030/KI-034;
- `Assets/ImpactLab/Docs/PERFORMANCE_BUDGET.md`;
- `Assets/ImpactLab/Docs/REQUIREMENTS_TRACEABILITY.md`;
- `Assets/ImpactLab/Docs/WEAPON_BALANCE.md`;
- `Assets/ImpactLab/Docs/PROJECT_STATE.md`.

Git repository в `D:\Кеф` отсутствует, поэтому exact historical byte diff
недоступен. Запуски полных regression authoring fixtures также коснулись
следующих ранее созданных compatibility assets без нового Stage 21 gameplay
contract:

- `Assets/ImpactLab/Art/FirstParty/Materials/Stage15/
  MAT_PlayerCommissioningDeck.mat`;
- `Assets/ImpactLab/Content/Weapons/Pistol/Prefabs/
  VFX_PistolMuzzleFlash.prefab` и `VFX_PistolShell.prefab`;
- `Assets/ImpactLab/Content/Weapons/Pistol/Materials/
  MAT_PistolMuzzleFlash.mat` и `MAT_PistolShell.mat`;
- `Assets/ImpactLab/Data/Weapons/WD_Pistol.asset`;
- `Assets/ImpactLab/Content/Weapons/SniperRifle/UI/
  T_SniperScopeOverlay.png`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab`;
- `Assets/ImpactLab/Content/Weapons/SniperRifle/Materials/
  MAT_SniperLane.mat` и `MAT_SniperThinSteel.mat`;
- `Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset`;
- `Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab`;
- `Assets/ImpactLab/Content/Projectiles/Materials/
  MAT_ShotgunPelletTrail.mat`;
- `Assets/ImpactLab/Content/Weapons/PumpShotgun/Materials/
  MAT_ShotgunLane.mat`;
- `Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset`;
- `Assets/ImpactLab/Scenes/PerformanceLab.unity`;
- `Assets/ImpactLab/Data/DeformationProfiles/DP_Soft_Sandbag.asset`,
  `DP_Concrete_Granular.asset`, `DP_Wood_Anisotropic.asset`,
  `DP_Basalt_RigidNoisy.asset` и `DP_Steel_WidePlastic.asset`;
- `Assets/ImpactLab/Data/ImpactEffects/FXP_Basalt.asset`, `FXP_Wood.asset`,
  `FXP_Soft_Sandbag.asset`, `FXP_Concrete.asset` и `FXP_Steel.asset`;
- `ProjectSettings/DynamicsManager.asset` и
  `ProjectSettings/ProjectSettings.asset`.

`Packages/manifest.json`, `Packages/packages-lock.json`, Unity Editor/render
pipeline и сторонние source/donor assets не обновлялись.

### Проверки этапа 21 — завершено

Все финальные Unity-запуски использовали
`D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`, direct project root
`D:\Кеф`, отключённые cache-server upload/download, отдельный
`-giCustomCacheLocation` и root-contained `USERPROFILE`, `APPDATA`,
`LOCALAPPDATA`, `TEMP`, `TMP` и UPM cache. `-nographics` не применялся.

- Финальный authoring:
  `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage21GrenadeSetup.RunBatch -logFile D:\Кеф\work\stage21\authoring_final_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\authoring_final_01\gi`.
  Результат: exit code `0`, строка
  `[ImpactLab] Stage 21 detailed Grenade Launcher authoring passed.`; два
  semantic/idempotence passes приняли balance, pool/service wiring, player
  prefab и Polygon17 safe zone.
- Финальный compile/import:
  `Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage21\compile_final_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\compile_final_01\gi`.
  Результат: exit code `0`, `Exiting batchmode successfully now!`.
- Targeted EditMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage21GrenadeExplosionTests -testResults D:\Кеф\work\stage21\targeted_edit_05\results\editmode.xml -perfTestResults D:\Кеф\work\stage21\targeted_edit_05\results\editmode-performance.json -logFile D:\Кеф\work\stage21\targeted_edit_05\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\targeted_edit_05\gi`.
  XML: `4/4 passed`, `0 failed`, `0 skipped`, duration `5.1231843 s`.
- Targeted PlayMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage21GrenadeExplosionPlayModeTests -testResults D:\Кеф\work\stage21\tests_agent\play_01\results\playmode.xml -perfTestResults D:\Кеф\work\stage21\tests_agent\play_01\results\playmode-performance.json -logFile D:\Кеф\work\stage21\tests_agent\play_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\tests_agent\play_01\gicache`.
  XML: `8/8 passed`, `0 failed`, `0 skipped`, duration `0.2281364 s`.
- Targeted Stage 15/17 Input regression:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter "ImpactLab.Tests.EditMode.Stage15PlayerAuthoringTests;ImpactLab.Tests.EditMode.Stage17WeaponSystemTests" -testResults D:\Кеф\work\stage21\targeted_input_regression_01\results\editmode.xml -perfTestResults D:\Кеф\work\stage21\targeted_input_regression_01\results\editmode-performance.json -logFile D:\Кеф\work\stage21\targeted_input_regression_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\targeted_input_regression_01\gi`.
  XML: `16/16 passed`, `0 failed`, `0 skipped`, duration `30.5127523 s`.
- Финальный полный EditMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage21\full_edit_04\results\editmode.xml -perfTestResults D:\Кеф\work\stage21\full_edit_04\results\editmode-performance.json -logFile D:\Кеф\work\stage21\full_edit_04\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\full_edit_04\gi`.
  XML/Unity: `160/160 passed`, `0 failed`, `0 skipped`, duration
  `98.0524692 s`, exit code `0`.
- Финальный полный PlayMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage21\full_play_02\results\playmode.xml -perfTestResults D:\Кеф\work\stage21\full_play_02\results\playmode-performance.json -logFile D:\Кеф\work\stage21\full_play_02\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\full_play_02\gi`.
  XML/Unity: `59/59 passed`, `0 failed`, `0 skipped`, duration
  `21.4318912 s`, exit code `0`.

Stage 21 fixtures фактически подтверждают analytic arc/intermediate samples,
spin/replay identity, one-shot contact/fuse/tie, swept thin-contact authority,
strict occlusion, child-collider dedup, multiple targets, profile-capped
deformation трёх реальных `DeformableMesh`, unchanged target вне радиуса,
query/effect reuse, saturation diagnostics, stable order/seed, one allowed
Rigidbody impulse, zero-mask safety и отсутствие изменений чужих
Collider/Rigidbody. Ни один test не сообщил PhysX cooking error.

Visual audit:
`Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage21GrenadeSetup.CaptureVisualAuditBatch -impactLabStage21VisualOutput work/stage21/visual -logFile D:\Кеф\work\stage21\visual_final_01\logs\unity.log -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage21\visual_final_01\gi`.
Результат: exit code `0`; реально отрендерены и просмотрены:

- `work/stage21/visual/grenade_launcher_viewmodel.png`,
  `204888 bytes`, SHA-256
  `A6E99ADB0119719C87314DEB6AEA9E24F294E7916D297A05717A3A0D507C3D7F`;
- `work/stage21/visual/grenade_safe_blast_zone.png`,
  `88606 bytes`, SHA-256
  `46DB0712116DF2007B8F07A9752E6265CB23F0FC8A9F1E91E68661C7852B2ED2`.

Первый кадр показывает фактический readable tube launcher viewmodel без
pink/missing material и без перекрытия muzzle/aim area. Второй показывает
Polygon17 blast zone, containment geometry, пять целей, firing/reference
marks и отсутствие pink/missing materials.

Финальный pattern audit authoring/compile/full Edit/full Play/visual логов дал
`0` совпадений `error CS`, compilation failure, unhandled/null/missing
reference, PhysX/cooking error/failure, `No InputProcessor`, assertion failure
и crash. Промежуточные failures не скрыты: первый full Edit нашёл Stage 19
global handle-count и duplicated swept-sphere-source regressions; их исправили
distinct grenade handle/fallback и единый segment helper. Следующий regression
нашёл несовместимые validators после перехода wheel bindings на composites;
validators/tests исправлены, после чего targeted `16/16` и финальные full
suites прошли.

Project/package/source integrity:

- `ProjectSettings/ProjectVersion.txt`:
  `E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`;
- `Packages/manifest.json`:
  `B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`;
- `Packages/packages-lock.json`:
  `8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`;
- grenade donor prefab:
  `B53DC7EEBDB0006C15F63684E85560E5785AAF81726EAE149B2CE674D5B07F83`;
- Quaternius `Shotgun_ShortStock.fbx`:
  `F306D09637A3BC4EDC9114265BC765BEDF4780E5115C69342392F0AEDB6E1B4A`.

Внешний read-only canary
`C:\Users\GAGIK\AppData\LocalLow\DefaultCompany\Кеф\TestResults.xml` не
изменён: length `44657`, UTC
`2026-07-25T14:32:01.0937161Z`, SHA-256
`25576EB205DC42964512D1CAC8A6C80A3C5FAD1A8ED8A96AE07E087FFD7F4118`.
Новых записей вне обязательного корня не обнаружено.

### Ручная проверка этапа 21 после успешных automated gates

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, дождаться import/compile,
   открыть `Bootstrap.unity`, нажать Play и дождаться `Polygon17`.
2. Выбрать slot `4`, встать на `Stage21 Grenade Blast Zone / Grenade Firing
   Mark 13.5m`. Проверить readable floating launcher, один AudioListener,
   корректные `Muzzle`/`AimReference` и отсутствие коллизии viewmodel с миром.
3. Один раз нажать LMB. Должен появиться один видимый physical shell: его head,
   tracer и spin идут по gravity arc от Muzzle. На первом валидном contact либо
   по fuse происходит ровно один blast и один return в pool; ammo меняется
   `1→0`, recoil/breech motion не разрешают мгновенный повторный fire.
4. Нажать `R`, дождаться `2.35 s`, повторить несколько раз. Проверить reuse
   shell/effect/case, отсутствие двойного VFX/audio и отсутствие
   shot-time-created GameObjects после warm-up.
5. Стрелять по reference point между несколькими целями и затем за backstop.
   Несколько видимых unique targets должны получить radial profile-specific
   dents в своих caps; несколько colliders одного target не должны давать
   duplicate dent, полностью occluded target не должен измениться. Fracture
   не ожидается.
6. Убедиться, что blast не выбрасывает player/статичные targets: authored
   Rigidbody allow-mask равна `0`. Для opt-in force reference использовать
   только отдельный test fixture/разрешённый слой, не перенастраивать main map.
7. В Development Profiler сверить
   `ImpactLab.Projectiles.Grenade/Sweep/PoolReturn`,
   `ImpactLab.Explosions.Explode/OverlapSphereNonAlloc/LineOfSight/Dispatch/
   RigidbodyImpulse/Effect` и downstream deformation/upload/collider markers.
   Hardware verdict делать только по standalone capture из
   `PERFORMANCE_BUDGET.md`.
8. Проверить Console после repeated contact/fuse/restore: не должно быть
   compile/runtime/PhysX cooking errors. Отдельно выполнить физический
   mouse/keyboard и audio-level audition, которые batch render/tests не
   заменяют.

### Ограничения и риски этапа 21

- Functional authoring/compile/targeted/full gates и rendered visual audit
  завершены. Standalone Development Build, IL2CPP, target-hardware p95/p99,
  full-frame managed/native GC, query/VFX/audio GPU/voice cost и saturation
  stress capture не выполнялись; Test Runner counts не означают 60 FPS или
  `0 B/frame`.
- Интерактивный physical keyboard/mouse session и device audio audition не
  выполнялись. Existing approved audio reference подключён через pool, но
  громкость/mix/voices требуют ручной проверки.
- Replay-ready identity/samples/events готовы, но recorder storage, timeline,
  reverse playback и UI отсутствуют. Actual PhysX overlap/raycast/force
  outcome не считается cross-session bit-exact; будущий replay должен хранить
  observed outcomes.
- Fixed capacities и strict occlusion являются осознанным компромиссом.
  Saturation fail-closed может отбросить целый blast/candidate вместо
  частичной order-dependent обработки; capacities расширяются только после
  измерения.
- Canonical Rigidbody force mask равна `0`. Это обеспечивает безопасную main
  blast zone; физическое воздействие на специально разрешённые dynamic bodies
  проверено fixture-ом, но не включено глобально.
- Explosion деформирует в пределах profile caps и не реализует fracture.
  `StaticProxy` colliders намеренно не совпадают с каждой вмятиной; collider
  recook на каждый blast не вводился.
- Grenade Launcher остаётся first-party tube/breech kitbash над неизменным
  approved donor. Silhouette, close-up moving-part overlap и final hands/art
  polish остаются content limitation, а не основанием менять source FBX.
- `D:\Кеф` не является Git repository; history/diff/rollback защиты нет.

## Этап 22 — production layout основной сцены Polygon17

### Фактически завершённые возможности

- `Assets/ImpactLab/Scenes/Polygon17.unity` расширена собственным компактным
  layout в одном явно принадлежащем этапу корне
  `Stage 22 Polygon17 Production`. Никакая готовая сторонняя карта или новый
  pack не скачивались: использованы только уже одобренные selective subsets
  Kenney Factory Kit/City Kit Industrial, Poly Haven Quarry 01 HDRI и шрифт
  Rajdhani с сохранёнными локальными notices/licenses.
- Корень содержит ровно `12` обязательных production-зон:
  `Environment`, `Player Route`, `Protected Firing Position`,
  `Material Test Bay`, `Target Gallery`, `Grenade Arc & Blast Cell`,
  `Collision Service Bay`, `Replay Control Console`,
  `Quarry Edge & Industrial Backdrop`, `Closed Boundaries`,
  `Lighting & Atmosphere` и `Signage`.
- Безопасный spawn находится в коротком закрытом вводном коридоре. Авторский
  маршрут ведёт через защищённую огневую позицию к material bay, blast cell и
  отдельной служебной collision bay. Пол собран метрическими модулями без
  намеренных дыр; west/east/south/rear boundaries закрывают пешеходный
  периметр. Узкая `0.5 m` sniper aperture пропускает физический projectile, но
  уже диаметра `CharacterController` (`0.64 m`) и поэтому не является выходом
  игрока.
- Огневые отметки измерены от соответствующих target references:
  shotgun `12 m`, pistol `28 m`, sniper `120 m`. Muzzle sight lines проходят
  без блокировки. Blast cell имеет отдельную firing pad, arc guide, reference
  point, боковые стены, rear backstop и capture roof; grenade остаётся внутри
  демонстрационной зоны.
- Центральная gallery хранит пять уже существующих target roots постоянно
  активными. `Polygon17TargetGalleryController` перемещает выбранный root
  между deployed/storage anchors без `Instantiate`, `Destroy` и
  `SetActive(false)`, синхронизирует representative stable target ID с
  `TargetService` и сохраняет runtime mesh, накопленную деформацию,
  статистику и collider-policy state при переключении Q/E. Деформация одной
  цели и полный цикл по пяти slots покрыты PlayMode walkthrough.
- Collision service bay содержит фактический `80 kg` управляемый ram с
  `CollisionRamDemoController`, скоростью демонстрации `7 m/s`, отдельной
  статичной steel target и защитным compound/primitive ограждением. Зона не
  пересекает основной маршрут.
- Окружение использует primitive/compound colliders и static flags только для
  статичной геометрии. Все `DeformableMesh` non-static, используют
  `BlendProbes`; сложные target colliders остаются их уже выбранными policy
  proxies, а окружению не добавлены concave dynamic `MeshCollider`.
- Освещение использует mixed warm key, два боковых realtime rake/fill lights,
  `32` Light Probe positions, две box Reflection Probe, first-party global
  URP Volume с умеренными tonemapping/color/bloom/vignette и fog
  `58–138 m`. Steel читается через reflection probes, вмятины — через
  боковой свет. Создан и назначен отдельный bake-ready
  `LS_Polygon17.lighting`; baked lightmaps намеренно не заявлены без
  фактического bake.
- Quarry 01 подключён как panorama через отдельный first-party sky material.
  Производственные силуэты собраны из производных prefab wrappers над
  неизменными Kenney FBX; один prop не растянут на роль карты.
- Авторская навигация использует cyan/yellow/orange first-party URP materials.
  Signage `POLYGON 17`, `FIRE LINE`, названия зон и `T01–T05` использует
  first-party static TMP atlas, предварительно заполненный Latin glyphs из
  неизменного лицензированного `Rajdhani-SemiBold.ttf` (SIL OFL 1.1).
  Timeline console пока является честным визуальным landmark без ложной
  активной кнопки.
- `Polygon17Validator` является read-only: при необходимости он открывает
  сцену additively, проверяет обязательные references/slots/IDs, маршрут,
  boundaries, firing distances/sight lines, blast containment, collision
  service, layers, approved asset provenance, material/lighting/probe/Volume
  configuration и signage, после чего закрывает только добавленную им сцену.
  Он не вызывает save, не помечает сцену dirty и не перестраивает вручную
  собранный layout.
- `ImpactLabStage22PolygonSetup` остаётся отдельным явно вызываемым
  preservation-safe authoring инструментом. Он пересобирает только свой
  owned root и first-party derivatives, сохраняет существующие player,
  weapon, projectile, target и scene roots и выполняет два прохода с
  одинаковой semantic signature.
- `PlayerInputRouter` использует gallery для Target next/previous, но сохраняет
  прежний fallback на `TargetService` для сцен без Stage 22 layout.
- Архитектура, решение `D-042`, known issue `KI-035`, performance budget,
  requirements traceability и asset provenance обновлены. Новый Stage 22
  runtime не вводит package dependency и не использует Editor API.

### Рабочий набор файлов этапа 22

Намеренный scope этапа — `85` новых project-файлов и `10` изменённых:

- новые `Assets/ImpactLab/Editor/Setup/ImpactLabStage22PolygonSetup.cs`,
  `Assets/ImpactLab/Editor/Validation/Polygon17Validator.cs`,
  `Assets/ImpactLab/Runtime/Targets/Polygon17TargetGalleryController.cs`,
  три Stage 22 test fixture и соответствующие `.meta`/folder `.meta`;
- новые first-party derivatives в
  `Assets/ImpactLab/Art/FirstParty/Environment/Stage22`: `13` materials,
  `15` licensed-source wrapper prefabs, static Rajdhani TMP font asset,
  `VP_Polygon17.asset`, `LS_Polygon17.lighting`,
  `CUBE_Polygon17Quarry.asset` и все `.meta`;
- изменены `Assets/ImpactLab/Runtime/Player/PlayerInputRouter.cs`,
  `Assets/ImpactLab/Editor/ImpactLab.Editor.asmdef` и
  `Assets/ImpactLab/Scenes/Polygon17.unity`;
- изменены документы `ARCHITECTURE.md`, `DECISIONS.md`, `KNOWN_ISSUES.md`,
  `PERFORMANCE_BUDGET.md`, `REQUIREMENTS_TRACEABILITY.md`,
  `THIRD_PARTY_ASSETS.md` и этот `PROJECT_STATE.md`.

Исторические authoring fixtures полного EditMode-набора детерминированно
re-serialize некоторые существующие Stage 15–21 first-party assets и сцены.
Их более поздний `mtime` не выдаётся за функциональный scope Stage 22.
Финальный Stage 22 authoring после regression восстановил именно
`Polygon17`; из-за отсутствия Git нельзя доказать byte-level diff/rollback
для затронутых legacy fixtures.

### Проверка Unity и результаты

Все команды использовали Unity `6000.3.17f1`; `HOME`, `USERPROFILE`,
`LOCALAPPDATA`, `APPDATA`, `TEMP`, `TMP`, UPM/GI cache, logs, XML и perf JSON
были направлены в соответствующую подпапку `D:\Кеф\work\stage22`.

- Baseline compile до изменений:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -quit -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\baseline_compile_01\gi -logFile D:\Кеф\work\stage22\baseline_compile_01\logs\unity.log`.
  Exit code `0`, compiler errors `0`.
- Финальный idempotent authoring:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage22PolygonSetup.RunBatch -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\scene_authoring_final_13\gi -logFile D:\Кеф\work\stage22\scene_authoring_final_13\logs\unity.log`.
  Exit code `0`; два прохода вернули одну semantic signature:
  `zones=12`, `targets=5/5`, `colliders=64/7`, `camera=2/1`, `sight=3`,
  `env=30/5/5`, `materials=14`, `light=3/2/1/32`, `volume=1`,
  `signs=12`.
- Независимый read-only validator:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.Validation.Polygon17Validator.RunBatch -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\validator_final_01\gi -logFile D:\Кеф\work\stage22\validator_final_01\logs\unity.log`.
  Exit code `0`, `Polygon17 read-only validation PASSED`, та же aggregate
  signature.
- Targeted Stage 22 EditMode:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter "ImpactLab.Tests.EditMode.Stage22TargetGalleryTests;ImpactLab.Tests.EditMode.Stage22Polygon17ValidatorTests" -testResults D:\Кеф\work\stage22\targeted_edit_final_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage22\targeted_edit_final_02\perf\editmode.json -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\targeted_edit_final_02\gi -logFile D:\Кеф\work\stage22\targeted_edit_final_02\logs\unity.log`.
  XML: `7/7 passed`, `0 failed`, `0 skipped`, duration `2.562604 s`.
- Финальный полный EditMode:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage22\full_edit_final_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage22\full_edit_final_02\perf\editmode.json -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\full_edit_final_02\gi -logFile D:\Кеф\work\stage22\full_edit_final_02\logs\unity.log`.
  XML/Unity: `167/167 passed`, `0 failed`, `0 skipped`, duration
  `65.1602968 s`, exit code `0`.
- Финальный фактический PlayMode walkthrough:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage22PolygonWalkthroughPlayModeTests -testResults D:\Кеф\work\stage22\walkthrough_play_final_04\results\playmode.xml -perfTestResults D:\Кеф\work\stage22\walkthrough_play_final_04\perf\playmode.json -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\walkthrough_play_final_04\gi -logFile D:\Кеф\work\stage22\walkthrough_play_final_04\logs\unity.log`.
  XML: `1/1 passed`, duration `1.3262716 s`. Test загрузил
  `Bootstrap→Polygon17`, подтвердил безопасный player/cameras/listener,
  переместил реальный `CharacterController` по пяти route waypoints, проверил
  floor/boundaries/blast containment, применил реальную deformation request,
  переключил все пять slots и подтвердил неизменные object/mesh references и
  сохранённую статистику.
- Финальный полный PlayMode:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage22\full_play_final_01\results\playmode.xml -perfTestResults D:\Кеф\work\stage22\full_play_final_01\perf\playmode.json -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\full_play_final_01\gi -logFile D:\Кеф\work\stage22\full_play_final_01\logs\unity.log`.
  XML/Unity: `60/60 passed`, `0 failed`, `0 skipped`, duration
  `17.6913476 s`, exit code `0`.

Финальный log audit указанных authoring/validator/test прогонов дал `0`
совпадений compiler failure, `NullReferenceException`, unhandled exception,
assertion/unexpected log, PhysX cooking error и shader error. Licensing
handshake/cache, `GetVirtualKey`, D3D12 info-queue, Curl shutdown и
temp-stack shutdown diagnostics принадлежат batch Editor environment и не
скрыты как project failures.

Visual audit выполнен реальным URP render:
`D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage22PolygonSetup.CaptureVisualAuditBatch -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage22\visual_capture_03\gi -logFile D:\Кеф\work\stage22\visual_capture_03\logs\unity.log`.
Exit code `0`; реально отрендерены и просмотрены пять `1280×720` кадров:

- `work/stage22/visual/polygon17_overview.png`, `1173674 bytes`,
  SHA-256 `85ABB32C3E7C3AFE6FF1F2988188D90D7DF394D8D105E92D77AED81177FCFF78`;
- `work/stage22/visual/polygon17_fireline.png`, `854159 bytes`,
  SHA-256 `0BA9B75D4C072F24E36984EC1688A9682D738132571548FDC7B8E5427BE3B397`;
- `work/stage22/visual/polygon17_material_bay.png`, `807692 bytes`,
  SHA-256 `E3FF1E8EC490D3C70AA358C973E7A7CE2CFD9538B880D8E8A90254D50472F06F`;
- `work/stage22/visual/polygon17_blast_cell.png`, `886053 bytes`,
  SHA-256 `4A8A9232AF0B357439DBAB018566946C44AD26371ACC771C500D63F2AE26FDD0`;
- `work/stage22/visual/polygon17_collision_service.png`, `1000384 bytes`,
  SHA-256 `81C80C05D41C4407B0DB568434D85FBF136D00DF3077BE87CA2429FD40681C18`.

Кадры подтверждают отсутствие pink/missing materials, читаемую
cyan/yellow/orange навигацию, signage, центральный target stand, три blast
targets, ram/service target/fence, quarry edge и industrial background.
Композиционное ограничение одного фиксированного material-bay кадра:
центральная plate частично перекрывает label `T03`, `T04` частично закрыт, а
`T05` близок к правому краю; сами labels присутствуют и читаются при
walkthrough.

Промежуточные failures зафиксированы, а не подавлены: были исправлены
компиляционные имена authoring assets, missing Volume/LightingSettings,
неполный TMP atlas, одна опечатка material field, слишком ранний gallery
`Awake` log при async load, реальная щель south boundary и два validator
failures после side effects исторических authoring fixtures. Повторные
targeted/full/visual gates после исправлений прошли. Один ошибочный
операторский запуск `scene_authoring_final_12` использовал неверный namespace
execute method и завершился code `1`; корректный неизменяющий код запуск
`scene_authoring_final_13` прошёл code `0`.

### Ручная проверка этапа 22 после успешных automated gates

1. Открыть именно `D:\Кеф` в Unity `6000.3.17f1`, дождаться import/compile,
   открыть `Bootstrap.unity`, нажать Play и дождаться `Polygon17`.
2. Проверить spawn в вводном коридоре, пройти по cyan route через shelter,
   material bay, blast cell и collision service. Попытаться выйти через
   south/west/east/rear boundaries; падения за карту быть не должно.
3. На firing marks проверить slot `3`/shotgun с `12 m`, slot `1`/pistol с
   `28 m` и slot `2`/sniper через жёлтую aperture с `120 m`. Projectile
   должен стартовать из Muzzle; окружение не должно блокировать sight line.
4. Несколько раз деформировать T01, переключить Q/E через T02–T05 и вернуться
   к T01. Все пять roots должны оставаться активными, тот же target instance
   и его вмятина/статистика должны сохраниться.
5. Выстрелить grenade с orange firing pad по blast reference. Shell должен
   остаться в containment cell. Затем отдельно запустить service ram и
   проверить сильное collision воздействие без выхода ram в основной маршрут.
6. Осмотреть steel с material-bay reflection/rake light, остальные четыре
   material profiles, fog/quarry silhouette, `POLYGON 17`, zone signs и
   `T01–T05`; проверить отсутствие pink materials, пересвета и второго
   AudioListener.
7. Выполнить `Impact Lab/Stage 22/Validate Polygon17 (Read Only)` и убедиться,
   что отчёт `PASSED`; вручную передвинутые элементы он должен только
   диагностировать, а не возвращать на authored positions.
8. После repeated shots, grenade, target switching и ram проверить Console:
   не должно быть compile/runtime/PhysX cooking errors. Физический
   keyboard/mouse feel, audio mix и standalone hardware performance оценить
   отдельно.

### Ограничения и риски этапа 22

- Mixed/realtime lighting, probes, fog и post effects реально настроены и
  отрендерены, но baked lightmaps не запекались. Поэтому bake time/size,
  lightmap seams и player-build baked result ещё требуют production bake.
- Standalone Development Build, IL2CPP, target-hardware p95/p99, GPU cost,
  full-frame GC и memory capture не выполнялись. Обновлённый
  `PERFORMANCE_BUDGET.md` задаёт budgets и measurement protocol, но
  Test Runner/Editor render не объявляются доказательством 60 FPS.
- Физическая keyboard/mouse walkthrough и audio audition человеком не
  выполнялись. Automated walkthrough двигает настоящий CharacterController и
  проверяет topology/collisions, но не заменяет субъективный input/audio QA.
- Все пять gallery targets намеренно остаются активными для сохранения
  runtime state. Это стабильный компромисс в пользу отсутствия
  Instantiate/Destroy, но renderer/mesh memory всех slots остаётся resident;
  inactive storage render policy может быть добавлен только после профилирования
  без отключения target roots.
- Target `StaticProxy`/throttled collider policies сохраняют ранее принятый
  компромисс: visual dent не обязана идеально совпадать с collider каждой
  мелкой деформации. Этап 22 не вводит новый per-impact recook.
- Replay console является только подготовленным landmark. Timeline/replay UI,
  recorder и playback остаются будущими подсистемами.
- Два подготовленных licensed-source wrapper prefabs (`FactoryCatwalk`,
  `FactoryWindow`) не инстанцированы в текущем компактном layout; это
  first-party derivative library, а не скрытый сторонний pack или runtime
  placeholder.
- `D:\Кеф` не является Git repository. Полный EditMode suite содержит
  исторические authoring fixtures и может re-serialize существующие
  first-party scenes/assets; финальный Stage 22 authoring и validator
  подтверждают Polygon17, но общего VCS diff/rollback нет.

## Этап 23 — production Target Gallery и gameplay HUD

### Фактически завершённые возможности

- Существующий `Polygon17TargetGalleryController` остаётся единственным владельцем
  пяти logical slots. Сохранены representative stable IDs
  `1001/2001/3001/4001/5001`, пять roots, deployed/storage anchors, runtime Mesh
  instances и накопленное deformation state. Доступны `Q/E`, Previous/Next и пять
  прямых кнопок `T01–T05` с полным wrap-around.
- Selection остаётся одной атомарной pose transaction. Перед применением controller
  пересчитывает collider bounds и отклоняет позицию, пересекающую capsule реального
  `CharacterController`. Player/camera не телепортируются; HUD плавно ведёт
  screen-space pointer к выбранному root.
- Выбранный exhibit подсвечивается cached `MaterialPropertyBlock`; `sharedMaterial`
  не изменяется. HUD показывает display name, material profile, collider policy и
  exact `changed / total / percent` по сравнению current/original vertices с
  generation cache.
- `TargetService.RestoreTargetGroup` добавляет bounded group command: exact
  зарегистрированные instances проверяются на duplicate/missing stable IDs,
  получают один timestamp и обходятся в registry stable-ID order без LINQ и
  transient collections. `F`/Restore Target восстанавливает весь выбранный exhibit,
  включая `5001…5012` у T05; `Shift+F`/Restore All восстанавливает ровно 16 gallery
  tracks, не затрагивая long-range, blast-cell и collision-service receivers.
- Keyboard и UI используют один `PlayerInputRouter` path и одну настройку
  `Immediate/Smooth`. Pending terminal result и cooldown блокируют spam commands;
  presenter показывает accepted/completed/cancelled/rejected feedback.
- Scene-owned `GameplayHudPresenter` не владеет game state. Он читает authoritative
  gallery, `WeaponInventory`, `WeaponController`, `SimulationClock` и
  `ProjectilePool`, подписывается на их события/snapshots и маршрутизирует 16 runtime
  button listeners через controllers. Persistent UnityEvents отсутствуют.
- Weapon HUD содержит Pistol/Shotgun/Sniper/Grenade Launcher, работает вместе с
  `1–4` и wheel, подсвечивает текущий slot, показывает magazine/reserve, reload,
  aim/scope/FOV и active projectile count. Crosshair уменьшается при ADS и скрывается
  при scope. Simulation mode, input focus и скрываемая control legend присутствуют.
- Используется единственный Bootstrap-owned
  `EventSystem + InputSystemUIInputModule`. `Tab` переводит cursor в HUD focus,
  `Escape` освобождает focus; physical world input при UI focus блокируется, но
  deliberate button callbacks проходят через ограниченный whitelist только в
  `LiveRecording`. `Fire` в whitelist не входит.
- HUD целиком англоязычный и использует расширенный static Rajdhani atlas из уже
  принятого SIL OFL 1.1 source. Runtime glyph population и missing Cyrillic glyphs не
  требуются. Canvas — один `ScreenSpaceCamera`, sorting order `250`, reference
  `1920×1080`, `MatchWidthOrHeight=0.5`; Sniper scope остаётся выше на order `400`.

### Принятые решения этапа 23

- UI является presenter-слоем, а не вторым gameplay state machine; полный контракт
  записан как D-043 в `DECISIONS.md`.
- Восстановление воспринимаемой игроком цели является logical group command, тогда
  как прежние `RestoreTarget` и global `RestoreAllTargets` сохраняют semantics.
- Для безопасной презентации выбран pointer-вариант требования: существующие roots
  по-прежнему переключаются между anchors, но камера/player не перемещаются к цели.
- Публичные enum values расширены append-only: `TargetGroup=3`,
  `InvalidTargetGroup=9`, прямые target commands `14…18`; прежние значения не
  перенумерованы.

### Рабочий набор файлов этапа 23

Новые first-party файлы: `Runtime/UI/GameplayHudPresenter.cs`,
`Editor/Setup/ImpactLabStage23HudSetup.cs`,
`Tests/EditMode/Stage23GameplayHudAuthoringTests.cs`,
`Tests/EditMode/Stage23GroupRestoreTests.cs` и
`Tests/PlayMode/Stage23GameplayHudPlayModeTests.cs`, вместе с Unity `.meta`.

Изменены `RestoreContracts.cs`, `TargetService.cs`,
`Polygon17TargetGalleryController.cs`, `PlayerInputRouter.cs`,
`ImpactLabStage22PolygonSetup.cs`, `ImpactLab.Tests.EditMode.asmdef`,
`Scenes/Polygon17.unity`, first-party static
`FA_RajdhaniSemiBold_P17.asset`/`.meta` и документация проекта. Package manifest,
package lock, исходные third-party assets и source fonts не изменялись.

`D:\Кеф` не является Git repository, поэтому VCS diff/status недоступен. Полный
EditMode suite повторно сериализовал 70 исторических first-party authoring assets;
без Git/pre-run byte hashes нельзя доказать, какие из них были byte-identical. Это
зафиксировано как test-fixture side effect, а не функциональный scope Stage 23.

### Проверка Unity и результаты

- Baseline compile: Unity `6000.3.17f1`, exit `0`. До изменений targeted Stage 22:
  EditMode `7/7` (`4.1027785 s`) и PlayMode walkthrough `1/1` (`1.7887275 s`).
- Targeted EditMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage23GameplayHudAuthoringTests;ImpactLab.Tests.EditMode.Stage23GroupRestoreTests;ImpactLab.Tests.EditMode.Stage22TargetGalleryTests;ImpactLab.Tests.EditMode.Stage22Polygon17ValidatorTests -testResults D:\Кеф\work\stage23\targeted_edit_01\results\editmode.xml -logFile D:\Кеф\work\stage23\targeted_edit_01\logs\unity.log`.
  XML: `12/12 passed`, `0 failed/skipped`, duration `3.3432425 s`.
- Targeted PlayMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage23GameplayHudPlayModeTests;ImpactLab.Tests.PlayMode.Stage22PolygonWalkthroughPlayModeTests -testResults D:\Кеф\work\stage23\targeted_play_01\results\playmode.xml -logFile D:\Кеф\work\stage23\targeted_play_01\logs\unity.log`.
  XML: `4/4 passed`, `0 failed/skipped`, duration `4.6942613 s`.
- Полный EditMode:
  `Unity.exe -batchmode -nographics -projectPath D:\Кеф -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage23\full_edit_final_01\results\editmode.xml -logFile D:\Кеф\work\stage23\full_edit_final_01\logs\unity.log`.
  XML: `172/172 passed`, `0 failed/skipped/inconclusive`, duration
  `64.1503726 s`.
- Первый полный PlayMode `full_play_final_01` ошибочно включал `-nographics`.
  Исторический Stage 20 evidence test вызвал `Camera.Render()`, URP не смог создать
  RenderTexture, Unity завершился native crash, XML отсутствовал. Failure не скрыт;
  два orphan `Assets/InitTestScene*.unity/.meta` удалены точечно, других таких файлов
  нет.
- Авторитетный полный PlayMode:
  `Unity.exe -batchmode -projectPath D:\Кеф -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage23\full_play_final_02\results\playmode.xml -logFile D:\Кеф\work\stage23\full_play_final_02\logs\unity.log`.
  XML: `63/63 passed`, `0 failed/skipped/inconclusive`, duration `21.414045 s`;
  critical log markers `0`.
- Финальная compilation/import после cleanup:
  `Unity.exe -batchmode -nographics -quit -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -logFile D:\Кеф\work\stage23\compile_final_04\logs\unity.log`.
  Process exit `0`; C# errors `0`, C# warnings `0`.
- Final authoring:
  `Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage23HudSetup.RunBatch -logFile D:\Кеф\work\stage23\authoring_04\logs\unity.log`.
  Два semantic passes дали одинаковую signature; scene содержит один HUD root и
  один gallery controller.

Промежуточные failures сохранены в `work/stage23`: `compile_01`/`compile_02`
выявили и исправили ambiguity/asmdef imports, `authoring_01` — неверно строгую
проверку root Canvas `overrideSorting`, первый visual pass — тесную легенду, а
`full_play_final_01` — несовместимость legacy render evidence с `-nographics`.

### Визуальная проверка

Команда:
`Unity.exe -batchmode -quit -projectPath D:\Кеф -executeMethod ImpactLab.Editor.ImpactLabStage23HudSetup.CaptureVisualAuditBatch -impactLabStage23VisualOutput D:\Кеф\work\stage23\visual -logFile D:\Кеф\work\stage23\visual_capture_03\logs\unity.log`.
Exit `0`; фактическая world camera + HUD отрендерена и просмотрена:

- `polygon17_hud_1280x720.png`: `544898` bytes, SHA-256
  `2F58154007B7CFC0E8924C121B9F99DE66AFD01F67D51B9D9D3EAEC8E5928D1C`;
- `polygon17_hud_1600x900.png`: `871056` bytes, SHA-256
  `A05FDE678C68D9F1A8EEFA87744BF23AE10016BBB49AFB41850AA8639C045DB7`;
- `polygon17_hud_1920x1080.png`: `1068782` bytes, SHA-256
  `0BB2E1C2B7162BB44E3F3FCCF0C10CD967ECEE1A1A574CA9FD68A42610AC751C`.

Во всех трёх 16:9 разрешениях читаются target/weapon panels, status/header,
crosshair, selected pointer, restore controls и полная скрываемая легенда; missing
glyph/pink HUD materials не обнаружены.

### Ручная проверка этапа 23

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`, открыть `Bootstrap.unity`, нажать
   Play и дождаться `Polygon17`.
2. Нажать `Tab`, проверить unlocked cursor и заблокированные movement/look/fire;
   нажать все `T01–T05`, Previous/Next и убедиться в wrap-around, pointer и cyan
   highlight. `Escape` должен вернуть game focus.
3. Деформировать T01 и T05, переключиться на другие slots и вернуться: вмятины,
   runtime instances и changed/total/% должны сохраниться. Камера/player не должны
   перемещаться внутрь target collider.
4. Сравнить `Immediate` и `Smooth`; проверить `F`/Restore Target на T05 и
   `Shift+F`/Restore All. Во время pending/cooldown повторные clicks не должны
   создавать новые команды, а status должен показать terminal outcome.
5. Проверить четыре weapon buttons, `1–4` и wheel; сверить selected tint,
   ammo/reserve, reload и aim. На Sniper удержать RMB: scope должен перекрыть HUD
   crosshair; после выхода crosshair возвращается.
6. Проверить simulation label, active projectile count, Toggle Controls и Console
   после repeated shots/restores: compile/runtime/PhysX cooking errors быть не
   должно.

### Ограничения и риски этапа 23

- Проверены три распространённых, но только 16:9 разрешения. Ultrawide, `4:3`, DPI,
  dynamic resolution и physical-device keyboard/mouse feel остаются ручными gates.
- Editor render/tests не доказывают standalone Canvas rebuild/overdraw, TMP/string
  allocations, input latency, GPU cost, full-frame GC или 60 FPS. Player build и
  IL2CPP не выполнялись.
- Selection pointer сглажен, а перемещение roots между anchors остаётся намеренно
  атомарным, как в Stage 22. Player-overlap reject защищает текущий capsule, но это
  не является общей swept-volume системой для будущих движущихся препятствий.
- Renderer-wide MPB tint подходит текущим first-party single-color targets. Будущий
  multi-material renderer может потребовать per-material-index policy без изменения
  `sharedMaterial`.
- Патологический reentrant restore subscriber теоретически может завершить новую
  команду внутри synchronous callback до сохранения всех terminal counters; polling
  освободит busy state и покажет generic terminal status, но detailed counts могут
  быть неполными. Обычные Immediate/Smooth пути и tests проходят.
- Baked lightmaps, replay recorder/playback и passive recovery остаются вне этапа 23.

## Следующий допустимый этап после текущей фиксации

Этап 23 **функционально завершён**. Проект готов к отдельно предоставленному
prompt **24** с учётом перечисленных standalone/device/aspect/performance/replay/VCS
рисков. Следующий крупный этап самостоятельно не начинается.

## Этап 24 — pooled material/weapon feedback

### Фактически завершённые возможности

- Версии сохранены без обновления: Unity `6000.3.17f1`, URP `17.3.0`, Input
  System `1.19.0`. Package manifest/lock и проверенная физическая логика
  projectile/deformation/explosion не менялись.
- Пять существующих `MaterialImpactEffectProfile` расширены отдельным
  presentation contract. Stable effect IDs `801…805` теперь однозначно связаны с
  `Wood/Basalt/Steel/Concrete/SoftTarget`, собственными pooled prefab/audio,
  lifetime, scale, volume и pitch jitter. Geometry по-прежнему определяет только
  `DeformationProfile`: вмятина остаётся реальным изменением per-instance runtime
  Mesh, а VFX не может создать или заменить impact.
- `ImpactEffectPresenter` подписан на все `16` gallery `DeformableMesh` tracks
  (`1001`, `2001`, `3001`, `4001`, `5001…5012`). Он принимает только уже
  применённый `ImpactEffectEvent`, сохраняет его timestamp/source/target и добавляет
  компактную material signature `(StableEffectId, ImpactMaterialKind)`.
- Пять effect families заранее прогревают `42` instances (`8/8/10/8/8`). Возврат
  очищает `ParticleSystem`, `TrailRenderer`, `AudioSource`, transform и
  `MaterialPropertyBlock`. После прогрева shot/impact path не вызывает
  `Instantiate`, `Destroy`, LINQ или создаваемые на кадр collections; исчерпание
  fixed pool приводит к детерминированному reuse, а не runtime growth.
- Replay-facing policy имеет режимы `Full`, `VisualOnly`, `Suppressed`. Во время
  scrubbing тяжёлые one-shot VFX/audio подавляются; fixed ring dedupe не позволяет
  одному записанному событию повторно сработать от частых slider callbacks.
- Decals не добавлены. Restore-safe policy — только короткоживущие частицы, поэтому
  после Immediate/Smooth restore в воздухе не остаются marks, а геометрическая
  деформация остаётся единственным persistent следом.
- Material look различается содержательно: Wood — тёплая щепа/пыль; Basalt —
  тёмная пыль/chips; Steel — короткие искры и слабый smoke; Concrete — светлая
  пыль/крошка; Soft Target — мягкая тканевая/полимерная пыль. Каждый route получает
  отдельный Kenney CC0 impact clip. Полная таблица находится в
  `IMPACT_EFFECT_MAPPING.md`.
- `WeaponFeedbackPool` прогревает четыре независимых muzzle families по `4`
  instances, две shell families по `12` instances и `8` resettable audio voices.
  Pistol/Shotgun/Sniper используют существующий pooled casing family, Grenade
  Launcher — собственный spent case. Существующие отдельные
  `PV_PistolBullet/PV_ShotgunPellet/PV_SniperBullet/PV_GrenadeShell` сохраняют
  различимые tracer/projectile silhouettes; grenade shell получил world-space
  pooled smoke child, а существующий pooled explosion — лицензированный clip.
- Fire/reload presentation использует четыре отдельные muzzle flashes и четыре
  лицензированные fire derivatives. Малый camera shake является только render-only
  offset поверх уже различных weapon recoil tunings; он очищается до следующего
  gameplay aim/replay sample и полностью блокируется вне `LiveRecording` либо при
  UI input lock. Explosion shake умерен и затухает по расстоянию.

### Принятые решения этапа 24

- Presentation наблюдает только accepted/applied события и никогда не является
  вторым физическим producer; контракт записан как D-044 в `DECISIONS.md`.
- Material signature хранится рядом с исходным event, а не выводится повторно из
  renderer/shared material. Это сохраняет replay filtering и не меняет
  `sharedMaterial` либо `sharedMesh`.
- Restore compatibility решена коротким lifetime без decals. Surface-following
  mark/projection system намеренно не вводился без отдельного измеримого этапа.
- Fixed pools предпочтены скрытому росту: saturation/reuse наблюдаемы diagnostics,
  но не создают новые объекты на shot/impact.

### Рабочий набор файлов этапа 24

Новые first-party runtime-файлы:
`Runtime/Impacts/ImpactEffectPresentationContracts.cs`,
`Runtime/Impacts/ImpactEffectInstance.cs`,
`Runtime/Impacts/ImpactEffectPresenter.cs`; изменены
`Runtime/Impacts/MaterialImpactEffectProfile.cs`,
`Runtime/Weapons/WeaponFeedbackPool.cs` и
`Runtime/Player/FirstPersonPlayerController.cs`, вместе с Unity `.meta` у новых
файлов.

Новые authoring/tests:
`Editor/Setup/ImpactLabStage24FeedbackSetup.cs`,
`Tests/EditMode/Stage24ImpactFeedbackTests.cs`,
`Tests/EditMode/Stage24WeaponPresentationTests.cs`,
`Tests/PlayMode/Stage24ImpactFeedbackPlayModeTests.cs`,
`Tests/PlayMode/Stage24WeaponPresentationPlayModeTests.cs` и
`Tests/PlayMode/Stage24FiveMaterialImpactPlayModeTests.cs`, вместе с `.meta`.
Historical Stage 8 и Stage 18–22 setup paths обновлены так, чтобы повторный fixture
не стирал Stage 24 presentation references. Stage 18 теперь перепривязывает пять
новых target roots к существующей gallery, а Stage 18/22 вызывают preservation-safe
повторную привязку всех `16` sources уже созданного Stage 24 presenter.

Authoring создал first-party `Content/Feedback/Stage24` materials/prefabs, назначил
пять `Data/ImpactEffects/FXP_*.asset`, четыре `Data/Weapons/WD_*.asset`,
`PV_GrenadeShell.prefab`, `Player_FirstPerson.prefab`, `Bootstrap.unity` и
`Polygon17.unity`. Добавлены неизменённые vendor source bytes под
`Art/ThirdParty/OpenGameArt`, четыре first-party fire derivatives под
`Art/FirstParty/Audio/Stage24`, три notices и документация проекта. Исходные
third-party FBX/textures/audio, render pipeline и packages напрямую не
редактировались.

### Лицензии и импорт audio

- **The Free Firearm Sound Library**, Ben Jaszczak, Brian Nelson, Kevin Heras,
  Matthew Nanney; OGA submitter bart, CC0 1.0, получено `2026-07-26` с
  `https://opengameart.org/content/the-free-firearm-sound-library`. Архив
  `Prepared SFX Library.7z`, SHA-256
  `CC1AB5A99A0A365105C7C5DD783F4B0B1FE90938114D3CEEC53856BFE005F7D6`;
  selectively imported только CSV и четыре WAV. First-party fire one-shots
  созданы trim + DC removal + `82%` peak + `4/180 ms` fades; exact source/output
  hashes находятся в `THIRD_PARTY_ASSETS.md` и `IMPACT_EFFECT_MAPPING.md`.
- **Gun reload sounds**, SpringySpringo, CC0 1.0, получено `2026-07-26` с
  `https://opengameart.org/content/gun-reload-sounds`: exact
  `gunreload1.wav`, `assaultriflereload1.wav`, `shotguncock.wav` импортированы
  без изменения. В source присутствует clipping; runtime volume консервативен,
  ограничение не скрывается.
- **Mechanical Explosion**, Spring Spring, CC0 1.0, получено `2026-07-26` с
  `https://opengameart.org/content/mechanical-explosion`:
  `mechanical_explosion.wav`, SHA-256
  `13E9F713BD0D5921B223B01D29D68BB7625A1A1FBF1894AF35EBFD5EF72C8632`,
  импортирован без изменения; один clipped sample остаётся source limitation.
- Реестр теперь содержит `96` vendor payload-файлов и `16` local notices.
  Preferred firearm archive успешно получен; audited fallback не импортирован.

### Проверка Unity и результаты

- Финальная compilation/import после compatibility fix, документации и удаления
  двух crash-generated `InitTestScene` pairs:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -nographics -quit -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage24\compile_cleanup_final_01\gi -logFile D:\Кеф\work\stage24\compile_cleanup_final_01\logs\unity.log`.
  Exit `0`; C# errors `0`, C# warnings `0`.
- Два structural-idempotency authoring pass и итоговая post-fix привязка:
  `Unity.exe -batchmode -quit -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -executeMethod ImpactLab.Editor.ImpactLabStage24FeedbackSetup.RunBatch -logFile <authoring_final_01|authoring_final_02>\logs\unity.log`.
  Оба завершились exit `0` с Stage 24 validation marker. Authoring структурно
  идемпотентен; asset bytes не обязаны совпадать, потому что recreated
  `ParticleSystem` children получают новые local fileIDs. После compatibility
  изменения `authoring_regression_01` также завершился exit `0` с validation marker
  и сохранил `16` ненулевых presenter sources.
- Targeted EditMode:
  `Unity.exe -batchmode -nographics -projectPath D:\Кеф -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage24ImpactFeedbackTests;ImpactLab.Tests.EditMode.Stage24WeaponPresentationTests -testResults D:\Кеф\work\stage24\targeted_edit_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage24\targeted_edit_02\results\performance.json -logFile D:\Кеф\work\stage24\targeted_edit_02\logs\unity.log`.
  XML: `5/5 passed`, `0 failed/skipped`.
- Targeted PlayMode:
  `Unity.exe -batchmode -nographics -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage24ImpactFeedbackPlayModeTests;ImpactLab.Tests.PlayMode.Stage24WeaponPresentationPlayModeTests;ImpactLab.Tests.PlayMode.Stage24FiveMaterialImpactPlayModeTests -testResults D:\Кеф\work\stage24\targeted_play_04\results\playmode.xml -perfTestResults D:\Кеф\work\stage24\targeted_play_04\results\performance.json -logFile D:\Кеф\work\stage24\targeted_play_04\logs\unity.log`.
  XML: `7/7 passed`, `0 failed/skipped`.
- Targeted legacy-authoring regression:
  `Unity.exe -batchmode -nographics -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage24\targeted_edit_regression_01\gi -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage24ImpactFeedbackTests.LegacyStage18AndStage22AuthoringRebindEveryStage24Source -testResults D:\Кеф\work\stage24\targeted_edit_regression_01\results\editmode.xml -perfTestResults D:\Кеф\work\stage24\targeted_edit_regression_01\results\performance.json -logFile D:\Кеф\work\stage24\targeted_edit_regression_01\logs\unity.log`.
  XML: `1/1 passed`, duration `6.47065 s`; после Stage 18 и двух Stage 22 passes
  проверены все `16` уникальных non-null source IDs.
- Авторитетный полный EditMode после compatibility fix:
  `Unity.exe -batchmode -nographics -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage24\full_edit_final_02\gi -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage24\full_edit_final_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage24\full_edit_final_02\results\performance.json -logFile D:\Кеф\work\stage24\full_edit_final_02\logs\unity.log`.
  XML: `178/178 passed`, failed/skipped/inconclusive `0`, duration
  `108.6548011 s`; production presenter после suite содержит `0` null source refs.
- Авторитетный полный PlayMode запускался с реальным graphics device:
  `Unity.exe -batchmode -force-d3d11 -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage24\full_play_final_02\gi -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage24\full_play_final_02\results\playmode.xml -perfTestResults D:\Кеф\work\stage24\full_play_final_02\results\performance.json -logFile D:\Кеф\work\stage24\full_play_final_02\logs\unity.log`.
  XML: `70/70 passed`, failed/skipped/inconclusive `0`, duration
  `18.337542 s`; presenter initialization failures `0`.

Промежуточные failures не подавлены: `compile_01` выявил obsolete
`AudioImporter` preload API; первая targeted PlayMode серия дала `6/7` из-за порядка
MPB/test setup; `full_edit_01` дал `176/177` из-за устаревшего allowlist `87→96`;
`full_play_01` и `targeted_play_05` crashed только потому, что legacy render evidence
был ошибочно запущен с `-nographics`; `full_play_02` дал `69/70` из-за stale
`ApplicationUnfocused` на disabled router. Первый post-doc `full_play_final_01` дал
`55/70`: предшествующий полный EditMode прогон Stage 18 пересоздал gallery targets,
но старые Stage 18/22 setup paths не перепривязали Stage 24 presenter, поэтому его
`16` serialized source refs стали null. Исправлены оба legacy paths, усилена
authoring validation и добавлен прямой regression test; `full_edit_final_02` и
`full_play_final_02` выше проходят. Во всех авторитетных test commands использован
точный root-contained `-perfTestResults`; внешний KI-037 canary после них неизменен:
`3895` bytes, UTC mtime `2026-07-26T05:56:41.7924819Z`, SHA-256
`E562090FBD600E5A9EABFA0FD539256ABE455F47FA1579DE349EAE428FF3C285`.
Два пустых `Assets/InitTestScene*.unity(.meta)` pairs, созданные именно двумя
crashed `-nographics` runs в `09:09` и `09:13`, после path/timestamp/content audit
удалены; финальный import подтверждает, что таких artifacts в `Assets` осталось `0`.

### Контролируемая визуальная A/B проверка

Команда без `-nographics`:
`Unity.exe -batchmode -force-d3d11 -projectPath D:\Кеф -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage24FiveMaterialImpactPlayModeTests.FiveMaterialSamePistolImpactChangesRealGeometryAndRoutesDistinctEffects -testResults D:\Кеф\work\stage24\visual_capture_01\results\playmode.xml -perfTestResults D:\Кеф\work\stage24\visual_capture_01\results\performance.json -logFile D:\Кеф\work\stage24\visual_capture_01\logs\unity.log`.
Результат `1/1 passed`; одинаковый Pistol request применён к пяти material fixtures,
тест подтвердил реальное различное изменение geometry и пять разных presentation
signatures. Сохранены и просмотрены:

- `work/stage24/visual/five_materials_before_1280x720.png`, `19073 bytes`, SHA-256
  `BC77E14DBA67419A13C1B4886A95AE9F2901250FB5B691D9C4E449C971FB0CF2`;
- `work/stage24/visual/five_materials_after_1280x720.png`, `38052 bytes`, SHA-256
  `63D1AD4C8923118F000C82FEFA3966DD17168B101A59A013947D23943FEDAA26`;
- `work/stage24/visual/five_materials_ab_contact_1280x720.png`, `32089 bytes`, SHA-256
  `FDB152CE90273B83318E45E0F858E5AF9D3D3C90C848BFCF87D99A85ADD631DF`.

Это controlled rendered evidence, а не human audio mix или полный интерактивный
Polygon17 art sign-off.

### Ручная проверка этапа 24

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`, открыть `Bootstrap.unity`, нажать Play
   и дождаться `Polygon17`.
2. Выбрать Pistol и одинаково попасть по T01–T05. Убедиться, что у каждой цели
   изменяется реальная mesh geometry, а щепа/тёмный chip/искра/светлая крошка/мягкая
   пыль и пять impact timbres визуально и на слух различаются.
3. Переключить все четыре оружия: проверить разные muzzle flashes, существующие
   tracer/pellet looks, pooled casing/spent case, weapon-specific recoil и умеренный
   camera shake. Для grenade проверить smoke trail, один explosion VFX/clip и
   отсутствие повторной детонации.
4. Выполнить repeated shots после прогрева и проверить Console/Profiler: shot/impact
   не должны создавать/уничтожать objects. После pool reuse частицы, trails и audio
   не должны переносить состояние предыдущего эффекта.
5. Включить HUD focus, Playback/Scrubbing и повторно посылать UI/slider events:
   fire/presentation должны быть заблокированы, recorded duplicate не должен
   повторять тяжёлый one-shot. Вернуться в `LiveRecording` и проверить нормальную
   подачу feedback.
6. Выполнить Immediate и Smooth restore current/all. Геометрия должна
   восстановиться, а короткоживущие particles должны исчезнуть без зависших marks.

### Ограничения и риски этапа 24

- Human listening/mix, physical mouse/keyboard feel и subjective full-scene A/B не
  выполнялись. Reload и explosion sources имеют задокументированный clipping;
  автоматический waveform audit и conservative volumes не заменяют прослушивание.
- Fixed pools не растут: при saturation они переиспользуют активный slot/voice, что
  может визуально или звуково обрезать предыдущий one-shot. Capacity нужно менять
  только после target-hardware capture.
- Standalone Development Build/IL2CPP, GPU/overdraw, audio mixer/voice limits,
  full-frame GC, p95/p99 и 60 FPS не измерялись. Functional counters и Editor render
  не являются performance sign-off.
- Decals отсутствуют намеренно. Будущие persistent marks потребуют surface-following
  или restore-aware projection policy и отдельного бюджета.
- Authoring идемпотентен структурно, но не byte-stable для recreated particle child
  local fileIDs. В отсутствие Git повторный запуск следует считать изменяющей
  first-party generated assets операцией.

## Следующий допустимый этап после текущей фиксации

Этап 24 **функционально завершён**. Проект готов только к отдельно предоставленному
prompt **25** с учётом перечисленных audio/device/standalone/performance/VCS рисков.
Следующий крупный этап самостоятельно не начинается.

## Этап 25 — bounded timeline backend без slider UI

### Фактически завершённые возможности

- Версии и зависимости сохранены: Unity `6000.3.17f1` revision
  `cf0352b38e81`, URP `17.3.0`, Input System `1.19.0`, Test Framework `1.6.0`.
  `Packages/manifest.json`, `Packages/packages-lock.json`, render pipeline и
  проверенная projectile/deformation/weapon/explosion physics не обновлялись.
- `ServiceBootstrap` теперь создаёт ровно один `TimelineRecorder` после
  `ProjectilePool`, `ExplosionService` и `TargetService`; health report включает
  recorder readiness, а shutdown освобождает recorder/его subscriptions до
  producer services и clock.
- `ReplaySession` владеет одним bounded `ReplayEventStore`, стабильным
  `RuntimeIdRegistry`, reusable `ProjectileTrack` и `DeformationTrack` pools.
  Production defaults: rolling history `20 s`, configurable максимум `30 s`,
  conservative memory budget `64 MiB`, до `256` projectile tracks, `128`
  deformation tracks и `256` patches на target track.
- Recorder работает в canonical `SimulationTickPhase.Recorder = 400` и коммитит
  единый порядок `WeaponFired` → `ProjectileSpawn`/fixed `ProjectileSample` →
  `ProjectileImpact` → `DeformationPatch` → `Explosion` → `Restore` →
  `ProjectileDespawn`. Session lifecycle представлен `SessionStarted`,
  `SessionCleared` и `SessionChanged`.
- Spawn с валидной fire identity сохраняет точные time/tick принятого
  `FireRequest`, сопоставленного по weapon/shot; floating-point reconstruction
  `current-fixedDelta` не используется, поэтому fire остаётся раньше spawn на
  одной точной simulation boundary.
- Каждая принятая запись содержит clock-shaped `SimulationTimestamp`, назначенный
  store session sequence, сохранённый producer/source sequence, non-zero
  deterministic seed и применимые stable target/projectile/source IDs.
  Synthetic spawn/sample/despawn/session timestamps используют отдельный high-bit
  source-sequence domain и не вызывают `SimulationClock.CreateEventTimestamp()`.
- `RuntimeIdRegistry` не сохраняет `GetInstanceID` или collider instance ID.
  Projectile ID назначается по полному
  `ProjectileHandle + ProjectileReplayIdentity`, authored target/weapon/source IDs
  регистрируются в раздельных domains. ID повторно используется только вместе с
  новым `SessionId`/registry generation.
- Deformation provenance разрешается по kind: `Bullet/Pellet/Explosion` обязаны
  найти зарегистрированный projectile, `Collision/Debug` всегда остаются
  authored Source с `StableProjectileId=0`; совпавшее numeric ID не смешивает
  domains, а неизвестный projectile source отклоняется fail-closed.
- `ProjectileTrack` хранит reusable fixed-tick position/rotation/velocity/active
  samples, явный visibility interval `[spawn, despawn)`, controlled growth,
  history/capacity eviction и memory counters. Между factual samples работают
  `Vector3.Lerp`, `Quaternion.Slerp` и velocity lerp; extrapolation вне retained
  range запрещена.
- `DeformationTrack` сохраняет только metadata реально применённого coalesced
  patch: timestamp/sequence, stable target/source, seed, impact/effect route,
  point/direction, radius/depth, affected/contributing counts и geometry
  generation. Late/same-time records стабильно сортируются. У aggregate patch с
  несколькими contributors identity представляет первого contributor в stable
  encounter order. Restore records добавляют factual before/after state hashes,
  scope/mode/outcome. Полные Mesh, vertex arrays и per-frame snapshots отсутствуют.
- `ReplayEventStore` стабильно сортирует `(TimeSeconds, assigned SequenceId)`,
  имеет controlled-growing reusable ring, deterministic numeric FNV-1a hash и
  debug JSON export с metadata/events и
  `"containsVertexSnapshots": false`.
- Повторная регистрация weapon source идемпотентна. В `Playback` и `Scrubbing`
  callbacks/samples/store writes заблокированы; `ReplayGenerated` record также
  отклоняется в live store. Это не позволяет будущему slider/scrubbing path
  повторно записывать либо размножать one-shot события.
- Явный `ClearAndBeginNewSession` сначала закрывает outgoing session и сохраняет
  summary/hash/counts, затем логически очищает events/registry/tracks без
  освобождения прогретой capacity и начинает новую session с `SessionChanged`.
  Пока Smooth Restore активен, clear отклоняется до любой мутации и считается:
  terminal event сначала записывается в прежнюю session. `RestoreAllTargets`
  остаётся restore-командой текущей session и не очищает timeline.
- После clear retained inactive terminal pool samples становятся наблюдавшимся
  baseline без ghost spawn/sample/despawn; фактически active activation открывает
  свежий track на новой boundary. Публичный lifecycle command принадлежит
  `TimelineRecorder`; session/store/registry/track mutators закрыты как internal.
- Точная schema, numeric event kinds, limits, identity rules, retention, lifecycle,
  debug JSON и non-goals записаны в `Docs/TIMELINE_FORMAT.md`.

### Принятые решения этапа 25

- D-045 фиксирует observed bounded timeline вместо full Mesh/PhysX snapshots.
  Replay backend наблюдает существующую физику и никогда не становится вторым
  producer либо источником mesh truth.
- Session replay sequence и producer source sequence имеют разные domains.
  Сортировка одинакового времени использует назначенный store sequence; clock
  sequence recorder samples не расходуют.
- Stable source/projectile provenance определяется producer kind, а не одним
  числовым ID; unresolved projectile identity не переводится в authored fallback.
- Exact geometry rewind намеренно не имитируется повторным применением impact
  events. Будущий apply слой потребует отдельного bounded keyframe/delta либо
  compact changed-range design и существующего instance-owned upload gate.
- Stage 25 не добавляет slider UI, camera track, rewind NPC/player/free
  rigidbodies или full Unity Physics scene.

### Рабочий набор файлов этапа 25

Новые Runtime-файлы вместе с Unity `.meta`:

- `Runtime/Replay/ReplayContracts.cs`;
- `Runtime/Replay/ReplayEventStore.cs`;
- `Runtime/Replay/ReplaySession.cs`;
- `Runtime/Replay/TimelineRecorder.cs`;
- `Runtime/Replay/RuntimeIdRegistry.cs`;
- `Runtime/Replay/ProjectileTrack.cs`;
- `Runtime/Replay/DeformationTrack.cs`.

Изменены существующие runtime-файлы:

- `Runtime/Core/BootstrapHealth.cs`;
- `Runtime/Core/ServiceBootstrap.cs`;
- `Runtime/Targets/TargetService.cs`;
- `Runtime/Weapons/WeaponController.cs`.

Новые tests вместе с Unity `.meta`:

- `Tests/EditMode/Stage25TimelineBackendTests.cs`;
- `Tests/EditMode/Stage25IdentityAndDeformationTests.cs`;
- `Tests/PlayMode/Stage25TimelineRecorderPlayModeTests.cs`.

Новый формат вместе с `.meta` и обновлённая документация:

- `Docs/TIMELINE_FORMAT.md`;
- `Docs/ARCHITECTURE.md`;
- `Docs/DECISIONS.md`;
- `Docs/KNOWN_ISSUES.md`;
- `Docs/REQUIREMENTS_TRACEABILITY.md`;
- `Docs/PROJECT_STATE.md`.

Полный EditMode regression по историческому контракту повторно запустил Stage
15–24 authoring tests и продвинул write timestamps у `70` существующих
first-party generated assets: `Assets/InputSystem_Actions.inputactions`, три
ImpactLab scenes, player prefab, Stage 15/22 environment assets, weapon/projectile
prefabs/materials и data profiles. Third-party source, packages и исходные
FBX/textures/audio не менялись. Это известная structural-idempotency особенность
существующих authoring tests, а не Stage 25 content authoring. Exact 70-path audit:
`work/stage25/full_edit_final_01/authoring_reserialize_manifest.txt`. Авторитетный
`full_edit_final_04` снова продвинул timestamps всех `70/70` путей этого manifest
в собственном run window `2026-07-26T10:48:23Z…10:49:33Z`.

### Проверка Unity и результаты

До реализации подтверждён baseline:

- compilation/import:
  `D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -batchmode -quit -projectPath D:\Кеф -logFile D:\Кеф\work\stage25\baseline_compile_01\logs\Editor.log`;
  exit `0`, C# errors `0`;
- полный EditMode:
  `Unity.exe -batchmode -nographics -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\baseline_edit_all_02\gi -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage25\baseline_edit_all_02\results\editmode.xml -perfTestResults D:\Кеф\work\stage25\baseline_edit_all_02\results\performance.json -logFile D:\Кеф\work\stage25\baseline_edit_all_02\logs\unity.log`;
  XML `178/178 passed`, failed/skipped `0`, duration `62.8342022 s`;
- полный PlayMode с graphics device:
  `Unity.exe -batchmode -force-d3d11 -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\baseline_play_all_01\gi -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage25\baseline_play_all_01\results\playmode.xml -perfTestResults D:\Кеф\work\stage25\baseline_play_all_01\results\performance.json -logFile D:\Кеф\work\stage25\baseline_play_all_01\logs\unity.log`;
  XML `70/70 passed`, failed/skipped `0`, duration `19.4394332 s`.

Финальная source/tests compilation после provenance и API hardening:

`D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe -projectPath D:\Кеф -batchmode -nographics -quit -giCustomCacheLocation D:\Кеф\work\stage25\compile_final_04\GiCache -logFile D:\Кеф\work\stage25\compile_final_04\compile.log`.

Unity завершил batchmode return code `0`; Tundra build success, C# compiler errors
`0`, compilation failures `0`.

Targeted EditMode backend:

`Unity.exe -batchmode -nographics -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\targeted_edit_backend_final_03\gi -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage25TimelineBackendTests -testResults D:\Кеф\work\stage25\targeted_edit_backend_final_03\results\editmode.xml -perfTestResults D:\Кеф\work\stage25\targeted_edit_backend_final_03\results\performance.json -logFile D:\Кеф\work\stage25\targeted_edit_backend_final_03\logs\unity.log`.

XML: `16/16 passed`, failed/skipped `0`, duration `0.0872684 s`.
Проверены same-time order, interpolation, `[spawn,despawn)`, history/capacity
eviction, replay-mode/origin rejection без sequence consumption, deterministic
hash, repeated clear/capacity stability, public-mutation reflection gate и JSON
без vertex snapshots.

Targeted EditMode identity/deformation:

`Unity.exe -batchmode -nographics -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\targeted_edit_identity_final_01\gi -runTests -testPlatform EditMode -testFilter ImpactLab.Tests.EditMode.Stage25IdentityAndDeformationTests -testResults D:\Кеф\work\stage25\targeted_edit_identity_final_01\results\editmode.xml -perfTestResults D:\Кеф\work\stage25\targeted_edit_identity_final_01\results\performance.json -logFile D:\Кеф\work\stage25\targeted_edit_identity_final_01\logs\unity.log`.

XML: `5/5 passed`, failed/skipped `0`, duration `0.064161 s`. Проверены
`1025` sequential projectile IDs без расходования authored Source domain,
per-kind identity validation без sequence consumption, numeric domain collision,
late/same-time stable patch sorting и точная memory-accounting константа record.

Targeted PlayMode интеграция окончательного recorder:

`Unity.exe -batchmode -force-d3d11 -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\targeted_play_final_04\gi -runTests -testPlatform PlayMode -testFilter ImpactLab.Tests.PlayMode.Stage25TimelineRecorderPlayModeTests -testResults D:\Кеф\work\stage25\targeted_play_final_04\results\playmode.xml -perfTestResults D:\Кеф\work\stage25\targeted_play_final_04\results\performance.json -logFile D:\Кеф\work\stage25\targeted_play_final_04\logs\unity.log`.

XML: `8/8 passed`, failed/skipped `0`, duration `0.1398637 s`. Дополнительно
проверены exact floating boundary `WeaponFired→Spawn`, retained terminal sample
baseline после clear и настоящий
`DeformableMesh→TargetService→TimelineRecorder` provenance path: все пять
`ImpactKind`, совпавший numeric ID authored/projectile domains и fail-closed
unresolved projectile source.

Авторитетный полный EditMode:

`Unity.exe -batchmode -nographics -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\full_edit_final_04\gi -runTests -testPlatform EditMode -testResults D:\Кеф\work\stage25\full_edit_final_04\results\editmode.xml -perfTestResults D:\Кеф\work\stage25\full_edit_final_04\results\performance.json -logFile D:\Кеф\work\stage25\full_edit_final_04\logs\unity.log`.

Process exit `0`; XML `199/199 passed`, failed/skipped `0`, duration
`59.1038364 s`. Ровно `70/70` известных first-party generated paths получили
write timestamp внутри run window; package и third-party source отсутствуют в
manifest.

Авторитетный полный PlayMode с реальным D3D11 graphics device:

`Unity.exe -batchmode -force-d3d11 -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\full_play_final_04\gi -runTests -testPlatform PlayMode -testResults D:\Кеф\work\stage25\full_play_final_04\results\playmode.xml -perfTestResults D:\Кеф\work\stage25\full_play_final_04\results\performance.json -logFile D:\Кеф\work\stage25\full_play_final_04\logs\unity.log`.

Process exit `0`; XML `78/78 passed`, failed/skipped `0`, duration
`18.5734398 s`; C# errors/test failures `0`. Временная
`Assets/InitTestScene*.unity` импортировалась Test Runner во время запуска и
после shutdown в проекте не сохраняется.

Промежуточные failures не подавлены. `compile_final_02` выявил отсутствующий
`yield` в новых `IEnumerator` tests и был исправлен. `targeted_play_final_02`
дал `6/7`: regression fixture опубликовал не тот delegate contract; тест переведён
на factual `WeaponFireResult`, после чего последующие targeted/full suites прошли.
Тот же run по ошибке передал unsupported `-performanceTestResults` вместо
`-perfTestResults`, поэтому performance framework изменил внешний KI-037 canary.
До инцидента: length `3895`, UTC mtime
`2026-07-26T05:56:41.7924819Z`, SHA-256
`E562090FBD600E5A9EABFA0FD539256ABE455F47FA1579DE349EAE428FF3C285`;
точные прежние bytes сохранены внутри разрешённого корня в
`work/stage24/targeted_play_03/results/playmode.xml`. После инцидента и сейчас:
length `10533`, UTC mtime `2026-07-26T10:26:24.7214532Z`, SHA-256
`A403584936A0B5DE95AB39EB3B5C0C9182799B49F5BBC67DECDCF2F10A79C4C8`.
Внешний файл не восстанавливался, потому что проектная задача запрещает записи
вне `D:\Кеф`. Все последующие runs использовали точный `-perfTestResults` и
оставили новый canary неизменным.

У авторитетных корректных runs `-testResults`, `-perfTestResults`, logs,
environment/profile, UPM/GI caches и temp находились внутри `D:\Кеф`.
Package/ProjectVersion SHA-256 остались:
`B0CF98327893811E57C7840E929B0AE7FE51DA8C8E67C8797F6CFF95B8819C5E`,
`8699F1CF380888436E1DE6718FBC96135B82C4AB0AF9ADB23F0DBC1804C8D27D`,
`E2800D2BEF343AF729F23B62F11A40811D38B46AE04A437780923C335A76F810`.

Post-doc import/compile:

`Unity.exe -batchmode -nographics -quit -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\post_docs_compile_final_01\gi -logFile D:\Кеф\work\stage25\post_docs_compile_final_01\logs\unity.log`.

Process exit `0`; Tundra build success, импортированы все шесть обновлённых Stage
25 docs, C# error/compilation-failure/exception/assertion matches `0`, внешний
KI-037 canary неизменен.

Повторный import уже после записи этого evidence:

`Unity.exe -batchmode -nographics -quit -projectPath D:\Кеф -cacheServerEnableDownload false -cacheServerEnableUpload false -giCustomCacheLocation D:\Кеф\work\stage25\post_docs_compile_final_02\gi -logFile D:\Кеф\work\stage25\post_docs_compile_final_02\logs\unity.log`.

Process exit `0`; Tundra build success, `PROJECT_STATE.md` импортирован, C# error/
compilation-failure/exception/assertion matches `0`. Финальный static audit:
Unity processes `0`, `InitTestScene*` artifacts `0`, `.meta` GUIDs `689/689`,
duplicate groups `0`, replay TODO/FIXME/LINQ/Instantiate/Destroy/shared-mutation
pattern hits `0`; внешний canary неизменен. `git -C D:\Кеф status --short`
по-прежнему возвращает exit `128`, потому что repository отсутствует.

### Ручная проверка этапа 25

1. Открыть `D:\Кеф` в Unity `6000.3.17f1`, открыть `Bootstrap.unity`, нажать Play
   и дождаться `Polygon17`.
2. Поочерёдно выстрелить Pistol/Shotgun/Sniper/Grenade Launcher, попасть по target,
   выполнить Immediate/Smooth restore current/all. Физическое и визуальное
   поведение должно остаться таким же, как на этапах 18–24; Stage 25 не добавляет
   timeline slider.
3. В отладчике остановиться после нескольких fixed ticks и проверить
   `ServiceBootstrap.Instance.TimelineRecorder.Session`: producer/sample records
   растут в `LiveRecording`; terminal Smooth Restore допустим в `Paused`, а
   explicit session clear там разрешён только после завершения active restore;
   projectile track имеет samples и `[spawn, despawn)`, deformation track содержит
   metadata, `MemoryCounters.IsWithinBudget == true`.
4. Выполнить
   `ServiceBootstrap.Instance.TimelineRecorder.Session.ExportDebugJson()` в Watch/
   Immediate: JSON должен содержать session metadata/events и
   `"containsVertexSnapshots":false`, но не vertex arrays.
5. Перевести clock в Playback/Scrubbing существующим debug path и убедиться, что
   event count/sequence не меняются. Вернуться в Live только после окончания
   проверки; slider/apply presentation на этом этапе отсутствует намеренно.
6. В Unity Test Runner повторно запустить
   `Stage25TimelineBackendTests`, `Stage25IdentityAndDeformationTests` и
   `Stage25TimelineRecorderPlayModeTests`; Console не должна содержать compile
   errors/exceptions.

### Ограничения и риски этапа 25

- Это recorder/storage backend, не законченный replay player. Нет slider UI,
  timeline rendering, apply adapter, branching history или camera track.
- Deformation track metadata и restore hashes подтверждают factual transition, но
  не позволяют exact rewind произвольного vertex state. Полный Mesh на tick
  намеренно не сохраняется.
- Unity Physics, NPC, свободное движение player и произвольные Rigidbody не
  записываются и назад не симулируются. Observed projectile tracks не доказывают
  cross-platform bit-exact PhysX.
- History является rolling window. Event/sample/patch capacity pressure
  наблюдаемо вытесняет старые данные. При исчерпании `256` projectile track objects
  перерабатывается только самый старый completed track уже вне retention; пока все
  completed tracks ещё retained, новый track отклоняется и считается. Это bounded
  replay, не бесконечный архив.
- Registry ограничен `4096` projectile identities на session. Очень длинная
  session без явного clear начнёт наблюдаемо отклонять новые регистрации, даже
  если старые tracks уже неактивны; memory при этом не растёт без границ.
- Deformation patch с `ContributingImpactCount > 1` является aggregate: его
  source/projectile identity представляет первого contributor, а не полный список
  всех sources.
- Debug JSON выделяет строку по явному вызову и является диагностическим subset, а
  не lossless production save format.
- Editor functional tests не заменяют standalone Development Build/IL2CPP,
  long-session p95/p99/full-frame GC и target-hardware memory capture.
- Git всё ещё отсутствует. Полный EditMode regression повторно сериализует
  first-party generated authoring assets; structural validation проходит, но
  byte-stability без VCS не доказана.
- KI-037 остаётся реальным hygiene incident: один ошибочный Stage 25 test flag
  позволил Unity package перезаписать внешний LocalLow canary. Прежние bytes
  сохранены внутри корня, но внешний файл намеренно не восстанавливался из этой
  задачи.

## Stages 32–35 — final preparation

- Delta license audit found no vendor content added after Stage 24; the manifest remains `96` approved content files and `16` local license/notice files. Publishable project-content scan found no secrets, archives, `.exe` or `.dll`, and no asset with an unknown license. GitHub publication is permitted with `THIRD_PARTY_ASSETS.md` and `Docs/Licenses` retained; no first-party open-source license is asserted.
- Warmed authored-scene profile is recorded in `PERFORMANCE_REPORT.md`: Polygon17 `1.0003 ms`/`999.65` derived FPS, `774 B` peak sampled GC; dent normal/upload `0.3411/0.0124 ms`; shotgun `1` normal solve + `1` upload; StaticProxy MeshCollider recooks `0`; grenade call `1.4860 ms`; replay seek `4.2014 ms`; PerformanceLab `0.6813 ms`/`1467.85` derived FPS and `722 B` peak sampled GC. These are uncapped Editor Test Runner samples, not standalone FPS claims.
- GPU visual capture passed for Polygon17 overview, side/rake-lit material bay and HUD at `1280×720`, `1600×900`, `1920×1080`. Replay capture `before/after impact` passed `1/1`; ghost is visible before impact and hidden after the dent. The Impact Lab Editor Window was opened and captured. No pink/missing material or enabled debug trajectory was observed; the Slider transport is mouse-operable and collider work remains coalesced.
- Product settings are `Impact Lab // Polygon 17`, `Gagik Davtyan`, `1.0.0`; concise root `README.md` was added. No packages, assets, synthetic benchmark meshes or practice documents were changed.

### Final verification

- compile: exit `0`, `0` C# errors and `0` compilation failures;
- Project Validator: `PASSED`, `0` errors, `0` warnings;
- targeted production profile: `1/1` passed;
- final EditMode: `207/207` passed, `0` failed/skipped/inconclusive, `137.2165566 s`;
- final PlayMode: `83/83` passed, `0` failed/skipped/inconclusive, `30.5935824 s`.

## Готовность следующего шага

Этапы 32–35 **завершены**. Проект готов к публикации в GitHub и к следующему
fast-track только в части, не требующей отдельного hardware release gate.
До standalone production sign-off остаются Development Build/IL2CPP,
long-session memory/GC и target-hardware CPU/GPU p95/p99 captures.

## Final acceptance and Windows release — 2026-07-26

Final acceptance used only Unity `6000.3.17f1` from
`D:\Кеф\work\UnityEditors\6000.3.17f1\Editor\Unity.exe`. Every task log,
test/performance result, profile, temporary directory and UPM/GI cache was
contained under `D:\Кеф\work\final`; cache-server upload/download was disabled.
Only one Unity Editor process ran at a time.

- Batchmode import/compile: exit `0`; Tundra build success; C# errors,
  compilation failures, unhandled exceptions, assertions and crashes `0`.
- Read-only Project Validator: `PASSED`, `0` errors, `0` warnings; critical log
  matches `0`.
- Full EditMode: `207/207` passed, failed/skipped/inconclusive `0`, duration
  `66.1223978 s`; Unity Test Runner exit `0`.
- Full PlayMode with D3D11: `83/83` passed,
  failed/skipped/inconclusive `0`, duration `22.6609177 s`; Unity Test Runner
  exit `0`, unhandled runtime exception lines `0`.
- Windows x64 non-development Mono Release:
  `D:\Кеф\Builds\Windows\Kefir\Kefir.exe`. Build Report records `207.1 MiB`
  complete size; output contains `189` files / `217,387,417` bytes and all four
  enabled scene levels. Player boot configuration has no native or managed
  debugger wait.
- Standalone smoke: the real Release EXE launched with D3D11, created the
  responsive `Impact Lab // Polygon 17` window, initialized PhysX, rendered the
  Polygon17 gameplay/HUD view without a pink or missing-material frame, produced
  `0` runtime exception/assertion/crash matches and closed through its normal
  window close path without forced termination. Window-only evidence:
  `work/final/06_smoke/release_window.png`.

The full suites and Validator retain the factual acceptance coverage for
Bootstrap→Polygon17, safe player spawn, five stable material targets, four
weapon/input routes, unified bullet/collision/explosion reception, deformation
state preservation, restore, shotgun batching, coalesced collider work,
replay seek/mesh-hash stability, Return to Live, scene references and singleton
infrastructure. Existing rendered evidence covers the production HUD at
`1280×720`, `1600×900` and `1920×1080`.

Publication gate is **PASSED** for the source project with
`Assets`, `Packages`, `ProjectSettings`, `README.md` and `.gitignore` only.
`THIRD_PARTY_ASSETS.md` and local third-party license files must remain in the
repository; no first-party open-source license is asserted. Generated caches,
work data, test results and `Builds` are excluded from Git.

Honest remaining boundaries: replay stays bounded and does not branch or rewind
camera/NPC/full PhysX state; the accepted Windows player uses Mono; IL2CPP,
long-session target-hardware memory/GC and CPU/GPU p95/p99 captures, ultrawide,
4:3 and physical-device input feel remain separate gates. The local Burst
debug-information directory generated beside the non-development player is a
build artifact and is not publication source.
