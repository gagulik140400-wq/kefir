# IMPACT LAB // POLYGON 17 — политика collider update

Статус: **runtime-контракт этапа 12 с интеграцией explicit restore этапа 14**  
Область: пять физически статичных деформируемых целей T01–T05  
Production default: **`StaticProxy`**

## 1. Цель и граница ответственности

Визуальная деформация и физическое представление цели намеренно разделены. Render mesh может получать мелкие и частые вмятины, тогда как collider обязан оставаться устойчивым, предсказуемым и дешёвым для PhysX. Точное совпадение collider с каждой дробиной не является требованием проекта.

Базовый production-компромисс: попадание определяется стабильным `CollisionProxy`, а вмятина отображается отдельной runtime-копией render mesh. Расхождение допустимо в пределах максимального displacement profile и должно быть явно видно в development diagnostics.

Цели остаются статичными:

- на target root не добавляется non-kinematic `Rigidbody`;
- сложный concave `MeshCollider` запрещено сочетать с non-kinematic `Rigidbody`;
- для сложных форм предпочтительны primitive/compound colliders либо отдельный low-poly convex proxy;
- source/shared mesh неизменяем; runtime render mesh и, если политика требует recook, runtime collider mesh принадлежат конкретному экземпляру цели.

## 2. Exact enum contract

Числовые значения являются сериализационным контрактом и не должны переупорядочиваться:

```csharp
public enum ColliderUpdatePolicy
{
    StaticProxy = 0,
    ThrottledMeshCollider = 1,
    OnDeformationEnd = 2,
    ImmediateReference = 3
}
```

`StaticProxy = 0` обязан оставаться Inspector/default значением для всех production prefabs.

## 3. Семантика политик

### `StaticProxy`

- Collider создаётся/назначается при authoring или initialization и не recook-ится после impact.
- Визуальная оболочка деформируется независимо; расхождение collider/render ожидаемо и диагностируется как намеренное, а не как ошибка.
- После initialization `ColliderRecookCount` остаётся `0`, включая shotgun burst, replay samples и обычный reset.
- Reset возвращает render mesh и exact original bounds; исходный proxy уже соответствует восстановленной форме, поэтому recook не нужен.
- Это единственная production-default политика и reference-gallery режим.

### `ThrottledMeshCollider`

- Только явный opt-in для измеренного сценария, где gameplay query действительно должен приблизительно следовать за крупной деформацией.
- Несколько impacts помечают collider dirty, но не запускают cooking из impact callback.
- Sync выполняется после успешного render-mesh upload не чаще одного раза за настраиваемый интервал `0.1–0.2 s`, то есть максимум `5–10 Hz`.
- Все impacts внутри одного окна объединяются. Разрешён ровно один recook на окно, даже если в одном simulation tick пришло 10 pellets или больше.
- Новый impact после завершённого throttled sync должен корректно пометить следующую geometry generation dirty и попасть в следующий разрешённый sync.
- Значение меньше `0.1 s` требует отдельного performance обоснования и не допускается как prefab default.

### `OnDeformationEnd`

- Dirty состояние накапливается в течение impact batch, smooth deformation или recovery animation.
- Collider синхронизируется один раз после явной границы `NotifyDeformationEnd`/завершения анимации, уже после финального render-mesh upload.
- Все дробины одного shotgun batch и все промежуточные animation samples дают один итоговый recook.
- Если deformation end не наступил, collider остаётся dirty; diagnostics обязана сделать это состояние видимым.

### `ImmediateReference`

- Только debug/reference режим для сравнения поведения и измерения худшего случая; запрещён как production default.
- Sync выполняется после каждого coalesced render upload, но не из каждого pellet callback. Поэтому 10 pellets одного tick по-прежнему дают максимум один recook.
- Режим должен быть явно помечен как дорогой в Inspector/development diagnostics.

## 4. Runtime mesh ownership и recook

При динамической политике `MeshCollider` не получает render mesh напрямую. Экземпляр владеет отдельной runtime collider mesh:

1. source render mesh, source collision proxy и их asset buffers остаются неизменными;
2. render mesh instance обслуживает визуальные positions/normals/tangents;
3. collider mesh instance хранит collision vertices и неизменяемую topology отдельно от render instance;
4. в реализации этапа 12 этот instance клонирует readable source render topology, а при sync получает только последнее committed состояние positions;
5. только после этого `MeshCollider` получает обновлённую runtime collider mesh и выполняет один cook;
6. повторное назначение в той же geometry generation запрещено.

Production prefabs этапа 12 эту ветку не используют: все пять остаются на primitive `StaticProxy`. Текущий dynamic path предназначен для procedural/reference fixtures и требует topology, совпадающую с render source; mapping деформации на отдельную упрощённую collision topology ещё не реализован. Поэтому полный высокополигональный render mesh нельзя автоматически включать как production collider. Будущий production opt-in обязан сначала получить отдельное доказанное collision representation и mapping либо сохранить static proxy. Создание временной `Mesh`, массивов или коллекций на каждый impact запрещено.

## 5. Lifecycle, dirty state и порядок sync

Единицей актуальности является monotonically increasing **geometry generation**.

1. `Initialize`: сохранить original bounds; назначить стабильный proxy; для динамической политики единожды создать собственную runtime collider mesh и запомнить synced generation.
2. `QueueImpact`: только накопить deformation request. Collider здесь не меняется.
3. `Solve/Finalize`: объединить все impacts текущего batch/tick, увеличить geometry generation и выставить collider dirty, не выполняя cook.
4. `Upload`: один раз committed positions/normals и безопасные bounds передаются render mesh.
5. `PostUpload`: только после завершённого render commit разрешить scheduler выбранной политики рассмотреть уже dirty generation.
6. `ColliderSync`: при разрешённой границе скопировать последнее committed collision state, выполнить один recook, обновить synced generation, время последнего sync и counter, затем снять dirty.

Collider никогда не должен опережать render upload. Повторный `PostUpload` той же generation не создаёт дополнительный recook. Dirty сбрасывается только после успешного sync; при validation/cooking failure состояние и ошибка остаются наблюдаемыми.

Для `StaticProxy` geometry generation может расти, но mesh-collider generation не отслеживает визуальные dents. Diagnostics показывает `STATIC PROXY / INTENTIONAL DIVERGENCE`; это не бесконечная очередь recook.

## 6. Bounds и frustum safety

Bounds обновляются независимо от collider policy.

- Original local bounds сохраняются до первой деформации.
- Для inward-only профиля допускается один заранее вычисленный conservative bounds, расширенный на безопасную величину из максимального displacement profile. Он назначается один раз и не пересчитывается на каждую pellet.
- Для профиля с outward displacement, explicit smooth restore или будущим passive recovery используется один batched bounds commit после geometry batch либо безопасный dirty contribution. Безусловный полный `RecalculateBounds` после каждого impact/sample запрещён.
- Сужение накопленного safe bounds допускается только на доказанной границе batch/restore/recovery, когда известны актуальные extrema; преждевременное сужение не должно вызывать frustum disappearance.
- Immediate и terminal smooth restore обязаны назначить **exact original bounds**, а не приблизительный conservative envelope.
- Max-profile PlayMode проверка должна подтверждать, что renderer остаётся видимым при допустимой максимальной деформации на границах исходного bounds.

## 7. Reset и restore contract

`ResetDeformation` и `RestoreMode.Immediate` используют один exact-original core; параллельного reset path нет. Immediate restore является атомарной logical boundary:

1. очистить более старые pending impacts и active restore state;
2. восстановить exact original render vertices, normals и tangents;
3. сбросить mutable normal/displacement/current-epoch statistics и stale dirty/boundary state;
4. выполнить один coalesced render upload и восстановить exact original bounds;
5. для `ThrottledMeshCollider`, `OnDeformationEnd` и `ImmediateReference` принудительно синхронизировать runtime collider mesh с original state одним post-upload recook, не ожидая debounce interval;
6. для `StaticProxy` подтвердить исходный proxy без recook;
7. публиковать completed terminal `RestoreEvent` только после render commit и, для dynamic policy, exact collider sync; dirty обязан быть `false`, а synced generation — соответствовать restore generation. Cancelled/superseded events описывают factual interrupt boundary и не заявляют exact-original completion.

Smooth restore сохраняет те же границы ownership/scheduling:

- factual start positions копируются один раз; промежуточные samples вычисляются по normalized `SimulationClock` progress, а не из предыдущего render Mesh;
- во время перехода render Mesh сохраняет conservative bounds; exact original bounds назначаются только вместе с terminal original geometry commit;
- `StaticProxy` остаётся immutable и не recook-ится;
- `ThrottledMeshCollider` может синхронизировать уже committed intermediate generations не чаще configured interval;
- `ImmediateReference` может синхронизировать каждый coalesced intermediate render commit и остаётся debug-only;
- `OnDeformationEnd` не recook-ит промежуточные samples; terminal exact state форсирует один sync;
- независимо от dynamic policy exact terminal generation форсирует финальный post-upload sync, поэтому completion не публикуется при stale collider;
- валидный новый impact отменяет smooth restore без snap. Collider/dirty generations остаются factual и продолжают общий scheduler; отмена не создаёт отдельный recook сама по себе.

## 8. Diagnostics и profiling

Public diagnostics каждой `DeformableMesh` предоставляет:

- `Collider Policy`: точное enum значение;
- `Collider Dirty`: `true/false`, либо отдельную явную метку intentional divergence для `StaticProxy`;
- `Last Collider Sync`: время последнего успешного sync, `Never` до первого динамического sync;
- `Collider Recooks`: монотонный counter фактически выполненных runtime recooks;
- geometry generation и последнюю collider-synced generation.

Development overlay показывает snapshot последней диагностируемой цели и aggregate recook count: enum name, `StaticProxy/INTENTIONAL` при dirty divergence, `ImmediateReference/DEBUG`, dirty, `Never`/last-sync, target/aggregate recooks, collider time и generations. Это не одновременный per-target список и не вывод numeric enum value; подробные per-target значения читаются через public API/Inspector.

Вокруг копирования collision vertices, назначения mesh и PhysX cooking boundary используется именованный `ProfilerMarker` **`ImpactLab.Deformation.ColliderSync`**. Counter увеличивается только при реальном recook, а не при dirty mark, отложенном запросе или пропущенном debounce window.

Console не должна получать `PhysX` cooking errors, сообщения о недопустимом concave collider или повторном использовании уничтоженной/runtime-shared mesh.

## 9. Рекомендации для пяти целей

| ID | Production policy | Collision representation | Допустимый opt-in | Обоснование |
|---|---|---|---|---|
| T01 Wooden Gate | `StaticProxy` | Отдельные thin `BoxCollider` на семь досок и boxes на раму; реальные промежутки сохраняются | Нет | Мелкие dents не оправдывают recook, а общий mesh collider ухудшит shot acceptance, закрыв промежутки |
| T02 Basalt Boulder | `StaticProxy` | Immutable convex low-poly proxy примерно `80–160` triangles либо измеренно близкий compound | Нет | Сложная каменная оболочка и мелкие кратеры дают плохое соотношение точности к цене cooking |
| T03 Corrugated Steel Door | `StaticProxy` | Thin panel box плюс четыре frame boxes; projectile path использует swept query | Осторожный `OnDeformationEnd`; `ThrottledMeshCollider` `0.1–0.2 s` только для отдельного измеренного demo | Широкая steel dent — единственная текущая форма, где приближение collider к крупной остаточной вмятине может быть заметно; production всё равно использует stable proxy |
| T04 Concrete Jersey Barrier | `StaticProxy` | Immutable convex Jersey proxy `12–48` triangles либо проверенный box stack | Нет | Massive static silhouette и локальные crushing dents не требуют collision recook |
| T05 Soft Target, current 12 bags | `StaticProxy` | Rounded box/capsule per bag либо проверенный compound по courses | Только будущий **один aggregate collider** может рассматривать `OnDeformationEnd`/throttled opt-in после profiling | Recook 12 независимых bag colliders умножает стоимость. До появления и проверки aggregate representation динамический режим запрещён |

Opt-in для T03 и будущего aggregate T05 не меняет production default, не обещает pixel-perfect collision и обязан иметь отдельные performance evidence. Ни одна другая цель не должна переключаться на runtime mesh cooking ради косметической dent.

## 10. Performance gates

Функциональная корректность не заменяет standalone profiling. Обязательные gates этапа:

- reference gallery: все пять целей в `StaticProxy`, `0` runtime recooks после initialization;
- shotgun coalescing: 10 pellets в одном tick дают `0` recooks для `StaticProxy` и не более `1` для любой динамической политики;
- throttling: не более одного recook за configured `0.1–0.2 s` window и не более `5–10` recooks/s соответственно;
- deformation-end: один recook на завершённый batch/animation, не на sample;
- max displacement: цель не исчезает из frustum на всей допустимой деформации;
- reset: exact original bounds, collider dirty `false`, runtime collider снова соответствует original state;
- smooth restore: conservative bounds на intermediate samples, exact original bounds на terminal commit, `StaticProxy` даёт `0` recooks, а dynamic completion ждёт exact final sync;
- restore cancellation: новый валидный impact продолжает из factual partial state без snap и без отдельного cancellation recook;
- repeated hit: попадание после throttled sync обрабатывается и приводит к следующей разрешённой generation/sync;
- physics safety: `0` PhysX cooking errors и `0` invalid concave/non-kinematic Rigidbody configurations;
- steady-state project hot path не создаёт managed allocations; runtime collider mesh создаётся только при initialization;
- marker/counter evidence согласованы: каждый increment `ColliderRecookCount` имеет один `ImpactLab.Deformation.ColliderSync`, а dirty-only события counter не меняют.

Общие budgets `60 FPS`, p95/p99 и запрет repeatable collider spike `> 50 ms` оцениваются только в standalone Development Build по методике `PERFORMANCE_BUDGET.md`. Dynamic opt-in policy считается непрошедшей, пока для неё нет отдельного raw capture.

## 11. Ручная проверка в Unity

1. Открыть каждую T01–T05 цель и подтвердить `Collider Policy = StaticProxy (0)`, статичный target root и отдельный `CollisionProxy`.
2. Включить collider gizmos и development diagnostics; нанести max-profile dents по краям видимого mesh. Renderer не должен исчезать, policy должна оставаться видимой, recook counter — `0`.
3. Выполнить shotgun batch из 10 pellets в один tick. Убедиться, что geometry upload coalesced, а `StaticProxy` по-прежнему показывает `0` recooks.
4. Не менять production prefab/profile. На отдельной несохраняемой procedural/reference fixture с readable mesh, same-object static `MeshCollider` и клоном profile выбрать `ThrottledMeshCollider`, установить `0.1–0.2 s`, выполнить burst и проверить один sync на окно. После sync нанести повторное попадание и дождаться следующего sync.
5. На такой же отдельной fixture проверить `OnDeformationEnd`: во время batch/animation dirty остаётся `true`, при завершении происходит ровно один recook.
6. Выполнить Immediate restore/reset для static и dynamic экземпляров. Render mesh и exact original bounds должны восстановиться; dynamic collider делает один forced sync, static proxy не recook-ится.
7. На отдельной dynamic fixture запустить Smooth restore. Проверить conservative bounds и policy-controlled intermediate sync, затем exact original bounds и обязательный final sync. Отменить второй smooth restore валидным impact: geometry не должна snap-нуться, а impact должен продолжить с factual partial state.
8. Проверить Console и Profiler: нет PhysX cooking errors; `ImpactLab.Deformation.ColliderSync`, timestamps и counters соответствуют фактическим sync.

## 12. Осознанное ограничение

Stable proxy может зарегистрировать попадание в области, где visual shell уже продавлена, либо не повторить мелкий локальный рельеф вмятины. Это принятый production-компромисс ради стабильной физики, отсутствия cooking spikes и устойчивого shotgun batching. Dynamic reference path этапа 12 использует отдельный runtime mesh instance, но topology source render mesh; он не является готовым production low-poly mapping. Если конкретный gameplay сценарий требует более точного совпадения, сначала проектируются упрощённое collision representation и mapping, затем измеряется один из ограниченных opt-in режимов; прямой recook render mesh на каждую pellet не допускается.

Smooth restore не устраняет этот компромисс и не является основанием переключать production prefab на dynamic MeshCollider. Intermediate full-surface geometry может увеличить стоимость reference recooks; даже при функционально корректном final sync dynamic restore остаётся standalone profiling gate.
