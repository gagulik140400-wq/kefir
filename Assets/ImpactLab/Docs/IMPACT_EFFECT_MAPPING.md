# IMPACT LAB // POLYGON 17 — Stage 24 effect mapping

Дата фиксации: 2026-07-26  
Unity: `6000.3.17f1`; URP: `17.3.0`  
Статус: **first-party mapping active; third-party source bytes unchanged**

## 1. Ownership и event contract

- Persistent вмятина создаётся только существующим
  `projectile/collision/explosion → IImpactReceiver → DeformableMesh` path на
  собственной runtime Mesh instance. VFX/audio не являются impact producer и не
  изменяют `DeformationProfile`, `sharedMesh`, `sharedMaterial` или collider policy.
- `ImpactEffectPresenter` принимает только применённый `ImpactEffectEvent` от всех
  `16` gallery tracks (`1001`, `2001`, `3001`, `4001`, `5001…5012`). Presentation
  record сохраняет ordered timestamp, source ID, target ID, surface data и geometry
  result исходного события и добавляет только immutable material signature
  `(StableEffectId, ImpactMaterialKind)`.
- Replay policy: `Full` = visual + audio, `VisualOnly` = visual без audio,
  `Suppressed` = без one-shot presentation. `Scrubbing` является hard gate; fixed
  dedupe ring не разрешает одному recorded event повторно сработать от частых slider
  callbacks.
- Decals отсутствуют: `decalMaterial = null` у всех пяти profiles. Restore-safe
  policy использует только короткоживущие world-space particles (`0.70…1.25 s`);
  persistent mark после restore не заявлен.

## 2. Пять material routes

| Target/material | Geometry profile | Effect profile / signature | Visual family | Kenney CC0 impact clip | Pool / lifetime / scale | Audio volume / pitch jitter |
|---|---|---|---|---|---|---|
| T01 Wood | `DP_Wood_Anisotropic` | `FXP_Wood`, `801/Wood` | `VFX_Impact_Wood`: тёплая `Dust` + `Splinters` | `impactPlank_medium_000.ogg`, SHA-256 `8403cd7a043f0391574c88c55dd205743725b5363d2407f6de145f201690b68f` | `8 / 1.05 s / 1.00×` | `0.78 / ±0.045` |
| T02 Basalt | `DP_Basalt_RigidNoisy` | `FXP_Basalt`, `802/Basalt` | `VFX_Impact_Basalt`: тёмная `Dust` + `Chips` | `impactMining_000.ogg`, SHA-256 `36b4ea107222d073c67ca64dde26944975609202d5090b2f2021213c1a7e35cd` | `8 / 1.15 s / 0.95×` | `0.82 / ±0.025` |
| T03 Steel | `DP_Steel_WidePlastic` | `FXP_Steel`, `803/Steel` | `VFX_Impact_Steel`: короткие `Sparks` + слабая smoke/dust cloud | `impactTin_medium_001.ogg`, SHA-256 `84253095543c094d83cd749f42ecfbc96e356b60385f18a192c18eafb25b3cc6` | `10 / 0.70 s / 0.82×` | `0.88 / ±0.030` |
| T04 Concrete | `DP_Concrete_Granular` | `FXP_Concrete`, `804/Concrete` | `VFX_Impact_Concrete`: светлая `Dust` + `Chips` | `impactGeneric_light_002.ogg`, SHA-256 `d0bf60905b59ff630ffe01eb0edeeacd2504eaa8fb6523aeef7d2458b78264d3` | `8 / 1.25 s / 1.08×` | `0.80 / ±0.035` |
| T05 Soft Target | `DP_Soft_Sandbag` | `FXP_Soft_Sandbag`, `805/SoftTarget` | `VFX_Impact_SoftTarget`: мягкая `Dust` + `Fibres` | `impactSoft_heavy_000.ogg`, SHA-256 `49e7ca88743fca974bb8676ea138b751cfd8f9033b5e7af8736c2a215d6edbc1` | `8 / 1.05 s / 1.12×` | `0.72 / ±0.055` |

Суммарный impact warm pool: `42` instances. При saturation pool не растёт, а
детерминированно переиспользует bounded slot.

## 3. Weapon presentation mapping

| Weapon / ID | Muzzle / recoil feel | Projectile/tracer и shell | Fire / reload |
|---|---|---|---|
| Pistol / `1701` | `VFX_Muzzle_Pistol`; weapon `0.021 m / 3.2°`, camera `1.2° @ 12°/s` | `PV_PistolBullet`; `VFX_PistolShell`, `0.90 s`, `1.8 + 1.2 m/s` | `SFX_PistolFire.wav`; `gunreload1.wav` |
| Pump Shotgun / `1702` | `VFX_Muzzle_Shotgun`; weapon `0.090 m / 13°`, camera `3.8° @ 13°/s`, procedural pump `0.105 m` | ten distinct `PV_ShotgunPellet` trajectories; `VFX_PistolShell`, `1.00 s`, `1.55 + 0.95 m/s` | `SFX_ShotgunFire.wav`; `shotguncock.wav` |
| Sniper Rifle / `1703` | `VFX_Muzzle_Sniper`; weapon `0.072 m / 11°`, camera `5.2° @ 8°/s`, procedural bolt | `PV_SniperBullet` with short high-speed trail; `VFX_PistolShell`, `0.90 s`, `2.4 + 1.1 m/s` | `SFX_SniperFire.wav`; `assaultriflereload1.wav` |
| Grenade Launcher / `1704` | `VFX_Muzzle_GrenadeLauncher`; weapon `0.105 m / 14°`, camera `4.5° @ 11°/s`, break-action bolt motion | `PV_GrenadeShell` + resettable world-space `Stage24_GrenadeSmokeTrail`; `VFX_GrenadeSpentCase`, `1.25 s`, `1.2 + 1.1 m/s` | `SFX_GrenadeLauncherFire.wav`; `gunreload1.wav`; explosion `mechanical_explosion.wav` |

Единицы shell speed в таблице: lateral + up component, `m/s`. Четыре muzzle
families прогреваются по `4` instances; две unique shell families — по `12`;
fire/reload используют `8` resettable audio voices. Малый fire/explosion camera
shake добавляется только как render-only offset, очищается до authoritative
aim/replay sample и блокируется вне `LiveRecording` либо при UI input lock.

## 4. Firearm source и first-party derivatives

Источник: **The Free Firearm Sound Library**, recordists Ben Jaszczak, Brian
Nelson, Kevin Heras, Matthew Nanney; OpenGameArt submitter bart; official page
`https://opengameart.org/content/the-free-firearm-sound-library`; CC0 1.0,
`https://creativecommons.org/publicdomain/zero/1.0/`; получено `2026-07-26`.

Архив `Prepared SFX Library.7z`: `193,954,738` bytes; SHA-256
`cc1ab5a99a0a365105c7c5dd783f4b0b1fe90938114d3ceec53856bfe005f7d6`.
Inventory содержит `57 WAV`, master CSV и Finder metadata; executable, library,
script, nested archive и path-traversal entries отсутствуют. Реально импортированы
неизменёнными:

| Imported source | Bytes | SHA-256 |
|---|---:|---|
| `Prepared Master Sheet.csv` | `8,802` | `98e3ce7ff594722b364d238c6c65f9c69638a0a0d9dd92d0ef55c8b137c0e9aa` |
| `Walther PPQ/X_39P.wav` | `9,069,762` | `d679a3cd87eae2898d984159f83544392932e6b77526045b672e3aaa9c2dda9f` |
| `Nova/O_21P.wav` | `3,931,936` | `5661d0625e4634f19e6e316c13693b80c8e28cd9f716cf9c75c465153ae40815` |
| `Tikka/W_29P.wav` | `5,593,406` | `b1ffe3c104391bf8ceb8337aa4d5a2ca47938fb88ccbd051cdd2b2e205d9e72b` |
| `Mossberg/N_30P.wav` | `4,940,968` | `b5a28243e16f8cb10adfc5225d96e90f108d24393fcfffcca6dcf203af03634a` |

First-party processing сохраняет stereo PCM, вычитает DC, нормализует peak до
`82%` full scale и применяет `4/180 ms` fade-in/out:

| Output | Exact source trim | SHA-256 |
|---|---|---|
| `SFX_PistolFire.wav` | `X_39P.wav`, `1.30–2.90 s` | `a3f251178ea13cb5fbed688a72ebf0d6a60181d254cde8ea475d2e224a0b0714` |
| `SFX_ShotgunFire.wav` | `O_21P.wav`, `0.33–2.20 s` | `9c81b0680ac01073b45ee5169dc13b4c263e8077656a06741e4ab3dbe1c2060c` |
| `SFX_SniperFire.wav` | `W_29P.wav`, `0.45–2.80 s` | `8bebbdc5b2a1f16a903dd92c87b1feeaea62812f52478b80a6c703c307620a31` |
| `SFX_GrenadeLauncherFire.wav` | `N_30P.wav`, `1.58–3.45 s` | `34ba1814fd205afc1386a60a0e860a6dba3d4ad8e171969ea9285481eda54fc8` |

Vendor recordings остаются неизменёнными под `Art/ThirdParty`; derivatives
хранятся отдельно в `Art/FirstParty/Audio/Stage24`. Local provenance copy:
`Docs/Licenses/OpenGameArt/FreeFirearmLibrary_NOTICE.txt`.

## 5. Reload и explosion provenance

**Gun reload sounds**, SpringySpringo; official page
`https://opengameart.org/content/gun-reload-sounds`; CC0 1.0; получено
`2026-07-26`. Реально импортированы неизменённые official direct files:

- `gunreload1.wav`, `278,572` bytes, SHA-256
  `685cac6a184e3cc3ec09a25b6ddb1d6feffd86d469778f339aa423d384035c50`;
- `assaultriflereload1.wav`, `274,476` bytes, SHA-256
  `efb2d724d634eabe6ba8d3065686abca848bb7497d4d43a5e4aed5e5ea23016f`;
- `shotguncock.wav`, `83,628` bytes, SHA-256
  `33e007321ba83301c861aef573f2c40b70bc62f8f24c0164877e6dd123e24371`.

**Mechanical Explosion**, Spring Spring; official page
`https://opengameart.org/content/mechanical-explosion`; CC0 1.0; получено
`2026-07-26`. Импортирован неизменённый `mechanical_explosion.wav`,
`522,402` bytes, SHA-256
`13e9f713bd0d5921b223b01d29d68bb7625a1a1fbf1894af35ebfd5ef72c8632`.

Для обоих источников license URL:
`https://creativecommons.org/publicdomain/zero/1.0/`. Notices:
`Docs/Licenses/OpenGameArt/SpringySpringoReload_NOTICE.txt` и
`SpringSpringMechanicalExplosion_NOTICE.txt`. Reload originals имеют source
clipping; explosion содержит один clipped sample. Runtime volume выбран
консервативно, но human listening/mix не выполнялись.

## 6. Kenney impact provenance

Пять impact clips происходят из selective subset **Impact Sounds 1.0**, Kenney,
official page `https://kenney.nl/assets/impact-sounds`, CC0 1.0, license evidence
`https://kenney.nl/support`, получено `2026-07-20`. Исходный archive SHA-256:
`029d734af1582474edf3a694d1b0cebc97c1c152f2f39fa34d4c2bafc5de77f8`.
Vendor OGG bytes не менялись; local license:
`Docs/Licenses/Kenney/ImpactSounds_License.txt`.

## 7. Pool return checklist

При возврате impact/weapon slot:

1. остановить и очистить каждый `ParticleSystem`;
2. очистить и выключить каждый `TrailRenderer`;
3. остановить `AudioSource`, сбросить clip/time/loop/playOnAwake/pitch/volume и
   spatial state;
4. вернуть local/world transform в authored state;
5. очистить cached `MaterialPropertyBlock`;
6. снять active presentation flags до следующего reuse.

После warmup shot/impact path не должен вызывать `Instantiate`, `Destroy`,
`PlayOneShot`, LINQ, component lookup или создаваемые на кадр collections.

## 8. Контролируемая A/B evidence и границы

Один и тот же fixed Pistol request применён к пяти controlled material fixtures.
PlayMode проверяет changed vertices и пять различных geometry/effect signatures.
Сохранены и просмотрены:

- `work/stage24/visual/five_materials_before_1280x720.png`, SHA-256
  `bc77e14dba67419a13c1b4886a95ae9f2901250fb5b691d9c4e449c971fb0cf2`;
- `work/stage24/visual/five_materials_after_1280x720.png`, SHA-256
  `63d1ad4c8923118f000c82fefa3966dd17168b101a59a013947d23943fedaa26`;
- `work/stage24/visual/five_materials_ab_contact_1280x720.png`, SHA-256
  `fdb152ce90273b83318e45e0f858e5af9d3d3c90c848bfcf87d99a85add631df`.

Это controlled rendered fixture, а не subjective full-scene art/audio sign-off,
standalone GPU/GC/voice measurement или physical-device camera-feel acceptance.
Authoring идемпотентен по структуре/mapping, но не обязан быть byte-stable:
recreated ParticleSystem children могут получать новые local fileIDs.
