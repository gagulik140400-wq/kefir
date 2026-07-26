# IMPACT LAB // POLYGON 17 — asset shortlist

Статус: **исторический shortlist этапа 4 + зафиксированные selective-import решения до этапа 24**  
Дата последней проверки/получения Stage 24 audio: **2026-07-26**  
Проект: Unity `6000.3.17f1`, URP `17.3.0`

## 1. Область и метод

Shortlist составлен по `ART_BIBLE_RU.md`, `ASSET_REQUIREMENTS.md`, `TARGET_MATRIX.md` и `WEAPON_MATRIX.md`. Открывались только страницы автора либо официальной площадки и реально доступные страницы лицензий. Поисковые сниппеты сами по себе доказательством не считались.

Разделы 1–18 ниже сохраняют историческое состояние web-исследования этапа 4:
тогда download, login, покупка, принятие условий, просмотр архивов, вычисление
SHA-256 и импорт не выполнялись, поэтому позиции имели статус `Candidate`, а не
`Approved`. Фактические selective imports последующих этапов перечислены в
`THIRD_PARTY_ASSETS.md`; решение Stage 24 отдельно зафиксировано в разделе 19
этого документа. Если размер не опубликован на открытой карточке, он не выводится
по косвенным данным.

Оценка плотности основана только на опубликованных triangle/vertex counts и превью. UV, normals, tangents, submeshes, manifold-состояние, единицы, pivots и реальное распределение вершин подтверждаются только будущим archive gate и Unity import.

### Статусы

- **Recommended** — лучший кандидат категории для будущего контролируемого получения, но ещё не разрешён к импорту.
- **Conditional** — юридически приемлем, но имеет существенный технический или художественный риск.
- **Fallback** — запасной донор либо материал для полностью first-party геометрии.
- **Rejected** — противоречит лицензии, provenance или производственному контракту.

## 2. Проверенные лицензионные основания

| Код | Реально открытая страница | Практическое решение для проекта |
|---|---|---|
| `CC0-PH` | [Poly Haven Asset License](https://polyhaven.com/license), с переходом на [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Downloadable asset-файлы разрешены для изменения, коммерческого использования, передачи компании и публичного source repository. Превью, текст сайта, логотипы и metadata страницы не копировать. |
| `CC0-ACG` | [ambientCG License](https://docs.ambientcg.com/license/), [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Downloadable asset-файлы, включая raw maps, разрешено включать в проект и публичный repository. |
| `CC0-Q` | [Quaternius FAQ](https://quaternius.com/faq.html), [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Бесплатные asset-файлы можно изменять, передавать и публиковать. Не использовать чужие логотипы и реальные weapon trademarks как branding. |
| `CC0-K` | [Kenney Support](https://kenney.nl/support), [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Assets на страницах Kenney разрешены для коммерческого проекта и source repository; логотип Kenney не является частью CC0 game assets. |
| `CC-BY-3` | [Creative Commons Attribution 3.0](https://creativecommons.org/licenses/by/3.0/) | Передача и публичный repository допустимы только вместе с author/title/source URL/license URL и явным описанием изменений. |
| `CC-BY-4` | [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/) | То же: credit, license link и change notice обязательны; дополнительные ограничения добавлять нельзя. |
| `OFL-1.1` | OFL-файлы конкретных семейств Google Fonts: [Rajdhani](https://github.com/google/fonts/blob/main/ofl/rajdhani/OFL.txt), [Inter](https://github.com/google/fonts/blob/main/ofl/inter/OFL.txt) | Font files можно embed/distribute с copyright и OFL. Их нельзя продавать отдельно; modified font остаётся под OFL и соблюдает Reserved Font Name, если он указан. |

CC0 снимает ограничения авторского права в максимально допустимой степени, но не гарантирует очистку trademarks, patents, privacy/publicity и иных прав. Для оружия используются только generic silhouettes и first-party fictitious markings.

## 3. Общий технический вердикт по целям

Ни одна найденная модель не считается готовой деформируемой production-сеткой. Для всех пяти целей нужен отдельный first-party `DeformableShell` либо контролируемый remesh с равномерной плотностью примерно 4–6 колец вершин в минимальном рабочем радиусе. Source mesh остаётся неизменяемым third-party asset; жёсткие рамы, крепёж и декор становятся `RigidVisual`. Для Unity предпочтителен FBX; glTF не является причиной добавлять новый importer package.

В графе `Код / передача` фраза «код не заявлен» означает только отсутствие scripts/DLL/shaders/package dependency на открытой карточке, а не доказанное отсутствие в архиве. Любой будущий архив всё равно проходит полный inventory и scan.

## 4. T01 — Wooden Gate

| Stable ID | Название, автор, source / license, формат, размер | Художественная и деформационная оценка | Код / передача, риск и fallback |
|---|---|---|---|
| **Recommended** `t01-ph-large-castle-door` | **Large Castle Door**, Tina — [official Poly Haven page](https://polyhaven.com/a/large_castle_door), `CC0-PH`; Blend/glTF/USD/FBX/ZIP, на карточке показано `65.43 MB`, `3 m`, `13K tris`; проверено 2026-07-20. | Качественные потёртые доски, железные полосы и фурнитура. Средневековую арку нельзя переносить буквально: отдельные доски remesh/shell, металл и рама — `RigidVisual`. 13K tris не доказывают равномерные 4–6 колец. | Код не заявлен; брать FBX и нужные карты. Company transfer/public repo: **да, CC0**. Риск — fantasy silhouette. Fallback: материал `t01-ph-wooden-gate-material` на полностью first-party прямоугольной раме. |
| `t01-pp-wooden-fortress-gate` | **Wooden Fortress Gate**, Quaternius — [official platform page](https://poly.pizza/m/SiSjNL8GtO), `CC0-Q`; FBX/glTF, размер не опубликован; проверено 2026-07-20. | Читаемый low-poly gate и цельный Quaternius-язык, но слишком fantasy и почти наверняка слишком редкая сетка. Нужен полный shell отдельных досок; source допустим как пропорциональный референс/rigid frame donor. | Код не заявлен; FBX не требует package. Repo/передача: **да, CC0**. Риск — недостаточная плотность и стилистика. Fallback: Large Castle Door либо полностью first-party gate. |
| `t01-ph-wooden-gate-material` | **Wooden Gate**, Amal Kumar — [official Poly Haven page](https://polyhaven.com/a/wooden_gate), `CC0-PH`; Blend/glTF/MaterialX/ZIP + EXR/JPG/PNG PBR maps, показано `61.04 MB`; проверено 2026-07-20. | Это материал, не готовая модель. Тёмные вертикальные доски и выраженное grain хорошо поддерживают вытянутую по волокнам вмятину. Геометрия, щели, UV и shell полностью first-party. | Scripts/DLL/package отсутствуют по типу payload; собирать URP Lit из 2K maps. Repo/передача: **да, CC0**. Риск — baked детали не должны подменять реальные раздельные доски. Fallback: `wooden_planks`. |

## 5. T02 — Basalt Boulder

| Stable ID | Название, автор, source / license, формат, размер | Художественная и деформационная оценка | Код / передача, риск и fallback |
|---|---|---|---|
| **Recommended** `t02-ph-boulder-01` | **Boulder 01**, Rico Cilliers — [official Poly Haven page](https://polyhaven.com/a/boulder_01), `CC0-PH`; Blend/glTF/USD/FBX/ZIP, `63.26 MB`, `1.8 m`, `124K tris`; проверено 2026-07-20. | Сильный неправильный силуэт близкого масштаба. 124K tris слишком много для прямого runtime displacement: обязателен равномерный 5–9k-vertex remesh/shell с bake. Карточка не подтверждает геологический basalt — только basalt-style после материала/цветокоррекции. | Код не заявлен; брать FBX. Repo/передача: **да, CC0**. Риск — scan density, lichen/mineral look. Fallback: `t02-ph-rock-07` либо first-party shell. |
| `t02-ph-rock-07` | **Rock 07**, Jenelle van Heerden — [official Poly Haven page](https://polyhaven.com/a/rock_07), `CC0-PH`; Blend/glTF/USD/FBX/ZIP, `34.23 MB`, `0.3 m`, `28K tris`; проверено 2026-07-20. | Эродированная форма подходит как donor, но исходный камень заметно меньше цели. Нельзя добиваться размера non-uniform scale; сделать метрический uniform remesh. Порода basalt не подтверждена. | Код не заявлен; FBX. Repo/передача: **да**. Риск — после увеличения формы мелкого камня масштаб деталей может выглядеть неверно. Fallback: Boulder 01. |
| `t02-q-stylized-nature-megakit` | **Stylized Nature MegaKit**, Quaternius — [official author page](https://quaternius.com/packs/stylizednaturemegakit.html), `CC0-Q`; 116 моделей, включая 27 rocks; FBX/OBJ/Blend/glTF, размер бесплатной версии не опубликован; проверено 2026-07-20. | Pack-level pool, конкретный rock ещё не выбран. Более stylized/Ghibli, чем целевой semi-realistic язык; любая модель потребует shell. | Бесплатные raw model files допускаются в repo. На странице упомянуты отдельные shaders/projects расширенной source-версии — **их не брать**. Риск — нужный rock может отсутствовать в бесплатной части. Fallback: Poly Haven Boulder 01. |

## 6. T03 — Corrugated Steel Door

| Stable ID | Название, автор, source / license, формат, размер | Художественная и деформационная оценка | Код / передача, риск и fallback |
|---|---|---|---|
| **Recommended** `t03-ph-rollershutter-door` | **Rollershutter Door**, MP — [official Poly Haven page](https://polyhaven.com/a/rollershutter_door), `CC0-PH`; Blend/glTF/USD/FBX/ZIP, `47.44 MB`, `3.1 m wide`, `1K tris`; проверено 2026-07-20. | Очень сильный industrial frame/weathering donor. 1K tris и roller slats не обеспечивают нужную сетку широкой вмятины: корпус/рама rigid, отдельная first-party corrugated panel shell. | Код не заявлен; FBX. Repo/передача: **да, CC0**. Риск — горизонтальные shutter slats могут не совпасть с утверждённым профилем. Fallback: собственная панель с `box_profile_metal_sheet`. |
| `t03-ph-box-profile-metal-sheet` | **Box Profile Metal Sheet**, Amal Kumar — [official Poly Haven page](https://polyhaven.com/a/box_profile_metal_sheet), `CC0-PH`; Blend/glTF/MaterialX/ZIP + PBR maps, `60.69 MB`; проверено 2026-07-20. | Painted corrugated steel с винтами и износом. Это материал: waveform и silhouette corrugation должны быть реальной first-party геометрией, не height-map иллюзией. Красный цвет перекрашивается в palette P17. | Код/package не требуются; 2K maps → URP Lit. Repo/передача: **да**. Риск — baked screws/box profile не совпадут с геометрией. Fallback: Worn Shutter. |
| `t03-ph-worn-shutter` | **Worn Shutter**, Dimitrios Savva — [official Poly Haven page](https://polyhaven.com/a/worn_shutter), `CC0-PH`; Blend/glTF/MaterialX/ZIP + maps, `56.24 MB`; проверено 2026-07-20. | Тёмный weathered shutter визуально ближе к промышленной двери; геометрии цели нет, shell полностью first-party. | Код/package не требуются. Repo/передача: **да**. Риск — направление и шаг борозд обязаны совпасть с UV/mesh. Fallback: Box Profile Metal Sheet. |

## 7. T04 — Concrete Jersey Barrier

| Stable ID | Название, автор, source / license, формат, размер | Художественная и деформационная оценка | Код / передача, риск и fallback |
|---|---|---|---|
| **Recommended** `t04-ph-concrete-road-barrier` | **Concrete Road Barrier**, Amal Kumar — [official Poly Haven page](https://polyhaven.com/a/concrete_road_barrier), `CC0-PH`; Blend/glTF/USD/FBX/ZIP, `75.83 MB`, `1.5 m wide`, `81K tris`; проверено 2026-07-20. | Точная предметная категория, хорошие сколы/weathering и lifting loops. Исходные 81K tris не идут в runtime; длина не равна требуемым 3.05 m. Создать first-party Jersey shell правильного профиля, петли оставить rigid. | Код не заявлен; FBX. Repo/передача: **да**. Риск — форма может быть не строгим Jersey-профилем; paint проверить. Fallback: собственный профиль с `t04-acg-concrete-003`. |
| `t04-pp-city-props-concrete-barrier` | **City Props / Concrete Barrier**, J-Toastie — [official platform bundle](https://poly.pizza/bundle/City-Props-oiCnu8AuUP), `CC-BY-3`; FBX/glTF, размер не опубликован; проверено 2026-07-20. | Категория подходит, язык low-poly/stylized. Triangle count, размер и плотность не опубликованы; считать rigid donor и делать полный shell. | Код не заявлен; FBX. Repo/передача: **да только с полным CC BY 3.0 credit/change notice**. Риск — bundle не даёт отдельного стабильного asset-файла на открытой карточке. Fallback: Poly Haven CC0. |
| `t04-acg-concrete-003` | **Concrete 003**, ambientCG — [official asset page](https://ambientcg.com/view?id=Concrete003), `CC0-ACG`; JPG ZIP `8/24/83/356 MB` для `1K/2K/4K/8K`, PNG `17/59/223/359 MB`; проверено 2026-07-20. | Material-only fallback: clean rough white concrete. Jersey geometry, UV и shell полностью first-party; grime/chipping — first-party decals/VFX. | Maps only, runtime dependency нет; рекомендован 2K JPG `24 MB`. Repo/передача: **да, CC0**. Риск — слишком чистый вид. Fallback: Poly Haven concrete material. |

## 8. T05 — Soft Target

Рекомендован путь **sandbag wall**, потому что CC0 `Sack Trench` даёт наиболее читаемый licensed silhouette. Окончательный выбор всё равно остаётся открытым до archive/mesh inspection; polymer-вариант сохраняется как резерв.

| Stable ID | Название, автор, source / license, формат, размер | Художественная и деформационная оценка | Код / передача, риск и fallback |
|---|---|---|---|
| **Recommended** `t05-pp-sack-trench` | **Sack Trench**, Quaternius — [official platform page](https://poly.pizza/m/LW3jwpPfiN), `CC0-Q`; FBX/glTF, размер не опубликован; проверено 2026-07-20. | Явно классифицирован как sand bags и даёт отличимый мягкий silhouette. Распределение мешей неизвестно: после inspection выбрать отдельные видимые shells либо единый контролируемый внешний shell; collider — compound proxy без runtime recook. | Код не заявлен; FBX. Repo/передача: **да, CC0**. Риск — low-poly сетка слишком редкая. Fallback: first-party мешки по silhouette и `Fabric062`. |
| `t05-pp-plastic-barrier` | **Plastic Barrier**, Quaternius — [official platform page](https://poly.pizza/m/QAiXMsbWRc), `CC0-Q`; FBX/glTF, размер не опубликован; проверено 2026-07-20. | Точный title соответствует polymer alternative, но full remesh/shell ожидаем. Source low-poly mesh не принимается для глубокой деформации и восстановления. | Код не заявлен; FBX. Repo/передача: **да**. Риск — категории карточки показывают Sofa/Couch/Seating, поэтому содержимое обязательно сверить в будущем архиве. Fallback: Sack Trench. |
| `t05-pp-traffic-barrier` | **Traffic Barrier**, Quaternius — [official platform page](https://poly.pizza/m/nugx3heueH), `CC0-Q`; FBX/glTF, размер не опубликован; проверено 2026-07-20. | Construction barricade; polymer material и полая форма карточкой не подтверждены. Low-poly geometry требует first-party shell. | Код не заявлен; FBX. Repo/передача: **да**. Риск — может быть рамной barricade, не мягкой дорожной ёмкостью. Fallback: Plastic Barrier либо sandbags. |

## 9. Четыре оружия — два цельных pack-кандидата

| Stable ID | Название, автор, source / license, формат, размер | Подтверждённый состав и art fit | Технический статус, передача и fallback |
|---|---|---|---|
| **Recommended visual donor** `wpn-qtr-ultimate-guns-2019` | **Ultimate Guns Pack / 50+ LowPoly Guns**, Quaternius — [author site](https://quaternius.com/packs/ultimategun.html) и [official author itch page](https://quaternius.itch.io/50-lowpoly-guns), `CC0-Q`; FBX/OBJ/Blend; itch archive `Ultimate Gun Pack by Quaternius.zip`, `7 MB`; проверено 2026-07-20. | Страница автора говорит 40 models, itch — more than 50: это одна lineage с расхождением, а не два независимых кандидата. Официально подтверждены общие pistol/rifle/shotgun/sniper categories. **Grenade launcher, pump action и bolt action не подтверждены.** Стиль — лучший единый low-poly donor. | Models only, код/dependencies не заявлены; archive scan обязателен. Нужны first-party `ViewModelRoot`, `Muzzle`, `AimReference`, `ShellEject`, +Z, scale, moving pivots, URP materials и четыре projectile visuals. Repo/передача: **да, CC0**. Genericize реальную маркировку. Single-Shot GL — только авторский kitbash из отдельно Approved CC0-компонентов. |
| **Conditional category fallback** `wpn-oga-oldschool-afps-2021` | **Oldschool AFPS Weapons**, Drummyfish — [creator-uploaded OpenGameArt page](https://opengameart.org/node/130622), [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/); static OBJ, no animations, 1024² textures, `afps_weapons.zip` `27.7 MB`; проверено 2026-07-20. | Официальный inventory перечисляет pistol, shotgun, grenade launcher и sniper среди 9 models. Но **pump, bolt-action и single-shot mechanics не подтверждены**, projectile inventory не указан. Old-school arena style заметно слабее совпадает с арт-библией. | Страница заявляет OBJ+textures без animation; scripts/DLL/shaders/packages не заявлены, inventory всё равно обязателен. Потребуются remesh/part separation/pivots/sockets/materials. Repo/передача: **да, CC0**. Риск — IP resemblance к заявленным inspirations и грубый FPS style. Fallback: first-party kitbash на базе Approved Quaternius donors. |

### Обязательное решение по grenade launcher

Нельзя утверждать, что Quaternius pack содержит grenade launcher. Даже Drummyfish подтверждает лишь общий класс, но не требуемую single-shot конструкцию. Безопасный production-путь: first-party `PF_WPN_GrenadeLauncher` с оригинальным break-action silhouette, собранный только из CC0-компонентов, каждый из которых отдельно прошёл archive/provenance gate. Это прямо маркируется как **авторский kitbash**, а не как модель из pack.

## 10. Малые environment kits

| Stable ID | Название, автор, source / license, формат, размер | Совместимость и границы | Код / передача, риск и fallback |
|---|---|---|---|
| **Recommended** `env-kenney-factory-kit-v3` | **Factory Kit**, Kenney — [official page](https://kenney.nl/assets/factory-kit), `CC0-K`; version 3.0, 140 files, Variations + Animation; точные pack formats и download size не опубликованы; проверено 2026-07-20. | Основной donor conveyors, machinery, warehouse props и читаемой промышленной модульности. Требуются meter audit, pivots, colliders, URP material adapter и first-party grime. Не является готовой картой и не покрывает карьер. | Archive manifest/код не опубликованы. [Kenney 3D guide](https://kenney.nl/knowledge-base/game-assets-3d/importing-3d-models-into-game-engines) рекомендует FBX для Unity; GLB не оправдывает dependency. Repo/передача: **да, CC0**, без логотипа Kenney. Риск — неизвестны LOD/UV/tangents/animation semantics. |
| **Recommended complement** `env-kenney-city-kit-industrial-v1` | **City Kit (Industrial)**, Kenney — [official page](https://kenney.nl/assets/city-kit-industrial), `CC0-K`; version 1.0, 25 files, Variations; format/size не опубликованы; проверено 2026-07-20. | Дополнительные factory/warehouse building shells. Слишком мал и недостаточно описан для самостоятельного окружения; layout, firing shelter, stand, replay console, quarry и signage остаются first-party. | Archive/code content не опубликованы; предпочесть FBX, если есть. Repo/передача: **да**. Риск — не подтверждены interiors, equipment и quarry assets. Fallback: first-party modular shell с Factory Kit props. |

Ни один environment kit не должен импортироваться целиком «для заполнения». Polygon 17 собирается из отобранных модулей по авторскому layout; чужие demo scenes, scripts, shaders и package settings не переносятся.

## 11. PBR material shortlist

Для Poly Haven/ambientCG брать только необходимые 2K JPG/PNG maps, создавать first-party URP Lit materials и хранить неизменяемые source maps отдельно. Blend/glTF/MaterialX/Substance payload не импортировать без отдельной необходимости. Все позиции ниже: code/DLL/shader/package dependency **нет по типу выбранного maps-only payload**, company transfer/public repo **да по CC0**.

| Stable ID | Точное название, автор, source / license | Формат и размер на странице | Применение, риск и fallback |
|---|---|---|---|
| **Recommended wood** `mat-ph-wooden-planks` | **Wooden Planks**, Charlotte Baglioni, Dario Barresi — [Poly Haven](https://polyhaven.com/a/wooden_planks), `CC0-PH` | ZIP/Blend/glTF/MaterialX + maps; текущий 4K ZIP `59.56 MB` | T01 grain/roughness. Риск: нарисованные щели не заменяют раздельные boards. Fallback: `Wood025`. |
| **Recommended basalt-style** `mat-ph-dark-rock` | **Dark Rock**, Amal Kumar — [Poly Haven](https://polyhaven.com/a/dark_rock), `CC0-PH` | maps/ZIP, 4K `66.72 MB` | T02 dark fractured look. Не называть геологически подтверждённым basalt. Fallback: [Rock 003](https://ambientcg.com/view?id=Rock003), 2K JPG `25 MB`. |
| **Recommended steel** `mat-ph-box-profile-metal-sheet` | **Box Profile Metal Sheet**, Amal Kumar — [Poly Haven](https://polyhaven.com/a/box_profile_metal_sheet), `CC0-PH` | current 4K ZIP `60.69 MB` | T03 painted corrugated steel. Mesh waveform обязателен; baked screws проверить. Fallback: Worn Shutter. |
| **Recommended concrete** `mat-ph-concrete` | **Concrete**, Rob Tuytel — [Poly Haven](https://polyhaven.com/a/concrete), `CC0-PH` | current 4K ZIP `69 MB` | T04. Риск: вертикальные канавки/потёки могут читатьcя как wall panel. Fallback: [Concrete 047 A](https://ambientcg.com/view?id=Concrete047A), 2K JPG `31 MB`. |
| **Recommended polymer** `mat-acg-plastic010` | **Plastic 010**, ambientCG / operator Lennart Demes — [ambientCG](https://ambientcg.com/view?id=Plastic010), `CC0-ACG` | JPG/PNG ZIP; 2K JPG `12 MB`, 2K PNG `44 MB` | T05 polymer fallback; tint в safety yellow first-party. Риск — слишком чисто. Fallback: [Plastic 001](https://ambientcg.com/view?id=Plastic001), 2K JPG `19 MB`. |
| `mat-ph-sand-01` | **Sand 01**, Rob Tuytel — [Poly Haven](https://polyhaven.com/a/sand_01), `CC0-PH` | current 4K ZIP `58.47 MB` | Открытый fill, dust и ground blend у T05; не является тканью мешка. |
| `mat-acg-fabric062` | **Fabric 062**, ambientCG / operator Lennart Demes — [ambientCG](https://ambientcg.com/view?id=Fabric062), `CC0-ACG` | 2K JPG `30 MB`, 2K PNG `64 MB` | Optional sandbag shell. Weave scale проверить; не называть burlap без визуального подтверждения. |
| **Recommended ground** `mat-ph-clean-asphalt` | **Clean Asphalt**, Dimitrios Savva — [Poly Haven](https://polyhaven.com/a/clean_asphalt), `CC0-PH` | current 4K ZIP `78.82 MB` | Нейтральный range/shelter floor. Риск — слишком clean/pit-lane; first-party dust, tire и marking decals. Fallback: Sandy Gravel. |

## 12. Optional HDRI

| Stable ID | Точное название, автор, source / license | Формат, размер, fit и риск |
|---|---|---|
| **Recommended** `hdri-ph-quarry-01` | **Quarry 01**, Sergej Majboroda — [official Poly Haven page](https://polyhaven.com/a/quarry_01), `CC0-PH`; проверено 2026-07-20 | 16K unclipped source, EXR/HDR; при текущем 4K выборе `19.15 MB`. Warm low sun, long shadows и cool sky точно совпадают с арт-библией. Directional Light обязан быть согласован с sun direction либо HDRI используется только для ambient/reflections. Code/package dependency нет; repo/передача — да. |
| `hdri-ph-quarry-04` | **Quarry 04**, Sergej Majboroda — [official Poly Haven page](https://polyhaven.com/a/quarry_04), `CC0-PH`; проверено 2026-07-20 | Cool low-contrast fallback. Формат EXR/HDR; текущий размер зависит от выбранного payload и в исследовании не фиксировался. Слабее задаёт key light, но удобен для холодного fill. |

## 13. UI fonts

| Stable ID | Название, автор, source / license, формат/размер | Применение, dependencies, передача и риск |
|---|---|---|
| **Recommended headings** `font-gf-rajdhani` | **Rajdhani**, Indian Type Foundry; designers Satya Rajpurohit, Jyotish Sonowal, Shiva Nalleperumal — [official Google Fonts repository](https://github.com/google/fonts/tree/main/ofl/rajdhani), [OFL.txt](https://github.com/google/fonts/blob/main/ofl/rajdhani/OFL.txt); static TTF Light/Regular/Medium/SemiBold/Bold, размер не опубликован; проверено 2026-07-20. | Отличен для technical headings/signage. Runtime code/package нет; создать first-party TMP Font Asset/atlas. Company transfer/public repo: **да с copyright+OFL**. Риск: проверить фактическое Cyrillic coverage до выбора русского signage. Fallback: Inter. |
| **Recommended body/HUD** `font-gf-inter` | **Inter**, The Inter Project Authors — [official Google Fonts repository](https://github.com/google/fonts/tree/main/ofl/inter), [OFL.txt](https://github.com/google/fonts/blob/main/ofl/inter/OFL.txt); variable Roman/Italic TTF, размер не опубликован; проверено 2026-07-20. | Читаемый HUD/body/debug. Dependency нет; для TMP предпочтителен проверенный static/regular atlas, без runtime glyph generation. Repo/передача: **да с copyright+OFL**. Риск: проверить Cyrillic и variable-TTF import; при необходимости взять статический approved экземпляр. |

## 14. Audio shortlist

Все клипы требуют будущего audition, peak/loudness check, waveform inspection, loop/trim review и selective import. Отсутствие scripts/DLL/shaders/package dependency следует из audio-only карточек, но archive inventory остаётся обязательным.

| Stable ID | Точное название, автор, source / license, формат/размер | Назначение, передача, риск и fallback |
|---|---|---|
| **Recommended impacts** `aud-kenney-impact-sounds-1` | **Impact Sounds**, Kenney — [official page](https://www.kenney.nl/assets/impact-sounds), `CC0-K`; 130 files, format/download size не опубликованы; проверено 2026-07-20. | Primary material-impact donor. Repo/передача: **да**. Реальную coverage wood/metal/stone/concrete подтвердить audition; не импортировать все 130 автоматически. Fallback: selective first-party layering. |
| **Conditional firearms** `aud-oga-free-firearm-library` | **The Free Firearm Sound Library**, Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney; submitted by bart — [official platform page](https://opengameart.org/node/21826), [CC0](https://creativecommons.org/publicdomain/zero/1.0/); `Prepared SFX Library.7z`, `194 MB`, внутренний format не опубликован; проверено 2026-07-20. | Rifle/automatic/shotgun/pistol coverage; repo/передача допустимы по CC0. Риск: original site закрыт, OGA — hosted copy. Не использовать MediaFire links; после будущего получения проверить embedded notice/metadata/full inventory. Fallback: Gunshot Sounds by Tabasco, CC0, ZIP `5.5 MB`, но автор предупреждает о recorder quality. |
| `aud-kenney-digital-audio-1` | **Digital Audio**, Kenney — [official page](https://kenney.nl/assets/digital-audio), `CC0-K`; 60 files, format/size не опубликованы; проверено 2026-07-20. | Rail-lance/replay scrub/reverse candidates. Repo/передача: **да**. Риск — слишком sci-fi; импортировать только прошедшие audition клипы и документировать first-party reverse derivatives. |
| `aud-oga-mechanical-explosion` | **Mechanical Explosion**, Spring Spring — [official platform page](https://opengameart.org/content/mechanical-explosion), [CC0](https://creativecommons.org/publicdomain/zero/1.0/); WAV `522.4 KB`; проверено 2026-07-20. | Industrial metal/clatter layer для explosion. Repo/передача: **да**. Один файл не даёт вариативности; смешивать с Impact Sounds и first-party processing. |
| **Recommended UI** `aud-kenney-interface-sounds-1` | **Interface Sounds**, Kenney — [official page](https://kenney.nl/assets/interface-sounds), `CC0-K`; 100 files, format/size не опубликованы; проверено 2026-07-20. | Select/confirm/cancel/status для replay console/HUD. Repo/передача: **да**. Отобрать компактный технический subset; не импортировать весь pack без необходимости. |

## 15. Unity Asset Store — только reserve

Проверены [Asset Store Terms of Service and EULA](https://unity.com/legal/as-terms) и [официальный EULA FAQ](https://assetstore.unity.com/browse/eula-faq). Стандартный Asset Store asset лицензируется, а не продаётся; его разрешено распространять как встроенный компонент substantial Licensed Product, но не как extractable raw/source asset. Лицензия non-transferable, а public repository с доступными raw files обоснованно несовместим со стандартным EULA. Для передачи отдельной компании личная покупка исполнителя недостаточна: компания должна приобрести правильную entity/seat license либо получить письменное разрешение. Multi-Entity не превращает raw asset в публично перераспространяемый.

Поэтому в текущем shortlist **нет Asset Store-кандидатов**. Исключение возможно только для конкретной карточки с отдельной Provider EULA/CC0 или письменным разрешением, проверенными отдельно. Это производственный risk analysis, не юридическая консультация.

## 16. Явно исключённые источники и варианты

- Любые ripped assets, fan-extractions и модели из коммерческих игр.
- `NC`, `ND`, editorial-only, unknown/custom license без юридической проверки.
- Google Drive/MEGA/forum mirrors, random reuploads, EXE/MSI downloaders.
- Sketchfab/другие platform assets, если карточка не показывает разрешённую лицензию или download требует обхода условий.
- Готовые карты: нарушают first-party layout и не решают уникальные material reactions.
- Платные source projects/shaders из Quaternius MegaKit: не нужны этапу и не должны смешиваться с бесплатными CC0 model files.
- Asset Store raw files в публичном repository.
- Любое утверждение «Quaternius pack содержит grenade launcher» до будущего безопасного manifest inspection.

## 17. Recommended shortlist по категориям

| Категория | Recommended | Причина и обязательный fallback |
|---|---|---|
| T01 Wooden Gate | `t01-ph-large-castle-door` | Лучшее дерево/фурнитура; арку заменить first-party рамой и board shells. |
| T02 Basalt Boulder | `t02-ph-boulder-01` | Сильный силуэт; обязательный retopo/remesh и basalt-style material, без геологического заявления. |
| T03 Corrugated Steel Door | `t03-ph-rollershutter-door` | Лучший rigid frame donor; панель всегда first-party corrugated shell. |
| T04 Concrete Jersey Barrier | `t04-ph-concrete-road-barrier` | Точная категория; first-party 3.05 m Jersey shell, source для bake/material/rigid loops. |
| T05 Soft Target | `t05-pp-sack-trench` | Наиболее ясный CC0 sandbag silhouette; shells/collider создаются first-party. Polymer route остаётся fallback. |
| Weapons | `wpn-qtr-ultimate-guns-2019` + first-party GL kitbash | Самый цельный art donor; состав GL не подтверждён. Drummyfish — category fallback, не готовая production-система. |
| Environment | `env-kenney-factory-kit-v3` + `env-kenney-city-kit-industrial-v1` | Machinery + building shells; весь layout, quarry, signage, stand/replay console first-party. |
| PBR | `wooden_planks`, `dark_rock`, `box_profile_metal_sheet`, `concrete`, `Plastic010`, `clean_asphalt` | CC0 maps-only, selective 2K import и собственные URP materials. |
| HDRI | `hdri-ph-quarry-01` | Тёплый боковой свет + холодное небо; sun alignment обязателен. |
| Fonts | Rajdhani + Inter | OFL, technical heading + readable body; до импорта проверить Cyrillic/TMP atlas. |
| Audio | Kenney Impact + Interface, conditional Free Firearm Library + Mechanical Explosion | CC0 и покрытие ролей; каждый clip проходит audition и selective import. |

## 18. Следующий допустимый gate — только по отдельному промпту

1. Получить ровно утверждённые архивы только в `D:\Кеф\work\AssetStaging`.
2. Зафиксировать source URL, author, exact license URL, retrieval date, original archive filename и SHA-256.
3. Сохранить локальную копию notice/license и полный archive inventory до распаковки/import.
4. Отклонить executable, scripts, DLL, shaders, packages и неизвестные вложенные лицензии, если они не были отдельно согласованы.
5. Проверить модель/clip/maps вне Unity, затем selectively импортировать неизменяемые source files в `Art/ThirdParty`.
6. Создавать pivots, shells, materials, atlases, prefabs и kitbash только в first-party directories; source third-party files не менять.
7. После Unity import измерить фактические vertices, UV/seams, bounds, scale, tangents, warnings, material coverage и performance; web-оценки не считать достигнутыми цифрами.

На этапе 4 этот gate **не запускался**. Никакие архивы, модели, textures, fonts, audio, scenes, prefabs, C# или packages не создавались и не изменялись.

## 19. Решение Stage 24 — selective audio import

Stage 24 выполнил gate только для трёх официальных OpenGameArt CC0 страниц.
Логин, покупка, executable downloader, случайный mirror и MediaFire не
использовались. Получение датировано `2026-07-26`; source bytes под
`Art/ThirdParty` не менялись, notices сохранены локально. Полный реестр и
конечные пути находятся в `THIRD_PARTY_ASSETS.md`, а gameplay/effect assignment —
в `IMPACT_EFFECT_MAPPING.md`.

| Stable ID | Итоговое решение | Полученный payload и integrity | Ограничение |
|---|---|---|---|
| `aud-oga-free-firearm-library` | **Approved/selectively imported.** The Free Firearm Sound Library; Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney; submitter bart; [official OpenGameArt page](https://opengameart.org/content/the-free-firearm-sound-library); [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | `Prepared SFX Library.7z`, `193,954,738` bytes, SHA-256 `cc1ab5a99a0a365105c7c5dd783f4b0b1fe90938114d3ceec53856bfe005f7d6`. Inventory: `57 WAV` + CSV + Finder metadata, без executable/scripts/libraries/nested archives/path traversal. Импортированы только master CSV и `X_39P.wav`, `O_21P.wav`, `W_29P.wav`, `N_30P.wav`; four fire one-shots созданы отдельно как first-party derivatives. | Human audition/mix не выполнялись. Technical selection использовал CSV, PCM header, peak/clipping/RMS и 10 ms envelope. Preferred archive получен; shortlist fallback не импортирован. |
| `aud-oga-gun-reload-sounds` | **Approved/selectively imported.** Gun reload sounds; SpringySpringo; [official OpenGameArt page](https://opengameart.org/content/gun-reload-sounds); [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Неизменённые official direct files: `gunreload1.wav` SHA-256 `685cac6a184e3cc3ec09a25b6ddb1d6feffd86d469778f339aa423d384035c50`; `assaultriflereload1.wav` `efb2d724d634eabe6ba8d3065686abca848bb7497d4d43a5e4aed5e5ea23016f`; `shotguncock.wav` `33e007321ba83301c861aef573f2c40b70bc62f8f24c0164877e6dd123e24371`. | Source clipping присутствует и не скрывается; runtime volumes консервативны. Нужен human mix/audition. |
| `aud-oga-mechanical-explosion` | **Approved/selectively imported.** Mechanical Explosion; Spring Spring; [official OpenGameArt page](https://opengameart.org/content/mechanical-explosion); [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Неизменённый `mechanical_explosion.wav`, `522,402` bytes, SHA-256 `13e9f713bd0d5921b223b01d29d68bb7625a1a1fbf1894af35ebfd5ef72c8632`. | Один clipped sample и один source variant; human mix/voice balance остаются открытыми. |

Существующий `aud-kenney-impact-sounds-1` остаётся approved selective CC0
источником material impacts: Wood `impactPlank_medium_000.ogg`, Basalt
`impactMining_000.ogg`, Steel `impactTin_medium_001.ogg`, Concrete
`impactGeneric_light_002.ogg`, Soft Target `impactSoft_heavy_000.ogg`. Никакой
clip неизвестной лицензии в обязательных Stage 24 references не используется.
