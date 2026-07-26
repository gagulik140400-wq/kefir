# IMPACT LAB // POLYGON 17 — аудит vendor staging

Дата acquisition/audit: **2026-07-20** (`Europe/Volgograd`)  
Этап: **5 — контролируемая загрузка, безопасная распаковка и выборочный import plan**  
Корень проекта: `D:\Кеф`  
Staging: `D:\Кеф\work\vendor_staging`  
Import в `Assets`: **не выполнялся**

## 1. Итог

Этап 5 завершён для всех `19` Recommended ID из shortlist:

- `13` ID сохранены как проверенные direct files;
- `6` ID сохранены как проверенные и безопасно распакованные ZIP;
- `0` ID требуют ручной загрузки и `0` ID имеют block reason;
- `50` payload-файлов занимают `134 092 000` bytes;
- `0` payload импортировано в `Assets`;
- `0` vendor scripts, DLL, shaders, Unity packages, package manifests, nested archives, executables или symlinks извлечено;
- `10` текстовых Internet Shortcut файлов `.url` обнаружены внутри Kenney ZIP, внесены в inventory и **не извлечены**.

Директива пользователя «сделай так, чтобы проект был готов к следующему промпту» трактована как разрешение закрыть два официальных download-blocker и staged-only получить оба Recommended OFL font ID. Это не разрешение импортировать их в `Assets`: там по-прежнему нет сторонних файлов.

## 2. Граница автоматического разрешения

В `ASSET_SHORTLIST.md` было `19` строк с пометкой Recommended/Recommended complement/Recommended donor. Завершены все `19`:

`t01-ph-large-castle-door`, `t02-ph-boulder-01`, `t03-ph-rollershutter-door`, `t04-ph-concrete-road-barrier`, `t05-pp-sack-trench`, `wpn-qtr-ultimate-guns-2019`, `font-gf-rajdhani`, `font-gf-inter`, `env-kenney-factory-kit-v3`, `env-kenney-city-kit-industrial-v1`, `mat-ph-wooden-planks`, `mat-ph-dark-rock`, `mat-ph-box-profile-metal-sheet`, `mat-ph-concrete`, `mat-acg-plastic010`, `mat-ph-clean-asphalt`, `hdri-ph-quarry-01`, `aud-kenney-impact-sounds-1`, `aud-kenney-interface-sounds-1`.

Два прежних интерактивных blocker разрешены без обхода защиты:

- точный `Sack Trench` подтверждён внутри официального CC0 author bundle `Toon Shooter Game Kit` на Poly Pizza; анонимный bundle API штатно выдал static ZIP без login/reCAPTCHA;
- официальный Quaternius pack page ведёт в публичную папку Google Drive самого автора. Это не случайное зеркало: получены только четыре выбранных оригинальных FBX и embedded `License.txt` по guest direct endpoints без session token;
- itch ZIP и individual Poly Pizza reCAPTCHA flow не обходились и не нужны для зафиксированного selective subset.

Все `Conditional`, fallback, non-Recommended, Unity Asset Store, CC BY и неизвестные варианты остались за границей этапа.

## 3. Схема staging и machine-readable evidence

Для каждого ID используется изолированный каталог:

```text
D:\Кеф\work\vendor_staging\<id>\
  Original\                 исходный архив либо выбранные direct payloads
  Evidence\                 HTML официальной страницы, license pages, API metadata
  Inspection\Extracted\    безопасно извлечённые файлы; отсутствует у direct payloads
  Reports\                  asset_audit.json, inventory, extension counts, file hashes
```

Общие артефакты:

- `work/vendor_staging/_reports/stage5_audit.json` — полный источник истины по `121` retrieval records, URL, final URL, локальному пути, размеру, SHA-256, MD5 и времени acquisition/audit;
- `work/vendor_staging/_reports/stage5_audit_summary.csv` — компактная сводка по ID;
- `work/vendor_staging/stage5_completion_run.log` — финальный idempotent run log;
- `work/vendor_staging/stage5_run.log` — исторический незавершённый прогон `15/17`, не источник текущего статуса;
- `work/vendor_staging/tools/stage5_manifest.json` — allowlist и официальные endpoints;
- `work/vendor_staging/tools/Invoke-Stage5VendorAudit.ps1` — first-party idempotent download/safe-extract tool.

SHA-256 финального общего отчёта: `f4623cac1e5ee3ea4981693ec1c18bb4349207bc6b5332bd24348681d576b1b8`.

`121/121` retrieval records финального idempotent прогона повторно использовали уже проверенные локальные bytes и поэтому имеют `HttpStatus = REUSED_LOCAL_NO_REQUEST`: у них сохранены requested/final URL, `RetrievedUtc`, размер, SHA-256 и MD5, но отсутствуют повторные HTTP headers/response date/content type. Это прозрачно отмечено в JSON; исходное acquisition и финальный audit выполнены 2026-07-20.

## 4. Результат по ID

| ID | Статус | Payloads | Payload bytes | Извлечено файлов |
|---|---|---:|---:|---:|
| `t01-ph-large-castle-door` | `StagedSafeDirectFiles` | 4 | 11 515 646 | 0 |
| `t02-ph-boulder-01` | `StagedSafeDirectFiles` | 4 | 17 077 618 | 0 |
| `t03-ph-rollershutter-door` | `StagedSafeDirectFiles` | 4 | 6 137 881 | 0 |
| `t04-ph-concrete-road-barrier` | `StagedSafeDirectFiles` | 4 | 12 481 070 | 0 |
| `t05-pp-sack-trench` | `StagedSafeExtracted` | 1 | 6 591 040 | 74 |
| `wpn-qtr-ultimate-guns-2019` | `StagedSafeDirectFiles` | 5 | 153 756 | 0 |
| `font-gf-rajdhani` | `StagedSafeDirectFiles` | 4 | 774 141 | 0 |
| `font-gf-inter` | `StagedSafeDirectFiles` | 3 | 882 295 | 0 |
| `env-kenney-factory-kit-v3` | `StagedSafeExtracted` | 1 | 4 511 890 | 724 |
| `env-kenney-city-kit-industrial-v1` | `StagedSafeExtracted` | 1 | 3 805 564 | 138 |
| `mat-ph-wooden-planks` | `StagedSafeDirectFiles` | 3 | 7 054 918 | 0 |
| `mat-ph-dark-rock` | `StagedSafeDirectFiles` | 3 | 8 721 855 | 0 |
| `mat-ph-box-profile-metal-sheet` | `StagedSafeDirectFiles` | 3 | 6 835 630 | 0 |
| `mat-ph-concrete` | `StagedSafeDirectFiles` | 3 | 3 414 661 | 0 |
| `mat-acg-plastic010` | `StagedSafeExtracted` | 1 | 12 649 692 | 10 |
| `mat-ph-clean-asphalt` | `StagedSafeDirectFiles` | 3 | 10 699 839 | 0 |
| `hdri-ph-quarry-01` | `StagedSafeDirectFiles` | 1 | 19 149 118 | 0 |
| `aud-kenney-impact-sounds-1` | `StagedSafeExtracted` | 1 | 800 850 | 131 |
| `aud-kenney-interface-sounds-1` | `StagedSafeExtracted` | 1 | 834 536 | 101 |

Всего: `50` payloads, `134 092 000` bytes; `1 178` безопасно извлечённых файлов.

## 5. Официальное происхождение и license evidence

| Provider | Origin URLs | License evidence | Локальная копия |
|---|---|---|---|
| Poly Haven | `https://polyhaven.com/a/<slug>` и `https://api.polyhaven.com/files/<slug>` | `https://polyhaven.com/license`, `https://creativecommons.org/publicdomain/zero/1.0/` | `<id>/Evidence/source_page.html`, `polyhaven_files_api.json`, `license_01.html`, `license_02.html` |
| ambientCG | `https://ambientcg.com/view?id=Plastic010` | `https://docs.ambientcg.com/license/`, canonical CC0 deed | `mat-acg-plastic010/Evidence/*` |
| Kenney | соответствующая `https://kenney.nl/assets/...` | `https://kenney.nl/support`, canonical CC0 deed, embedded `License.txt` | `<id>/Evidence/*` и извлечённый `License.txt` |
| Poly Pizza / Quaternius | exact model `https://poly.pizza/m/LW3jwpPfiN`, author bundle `https://poly.pizza/bundle/Toon-Shooter-Game-Kit-qraiSXoAru`, bundle API и official Quaternius pack page | Quaternius FAQ, bundle-declared CC0 и canonical CC0 deed | `t05-pp-sack-trench/Evidence/*`, неизменный bundle ZIP и полный inventory |
| Quaternius | `https://quaternius.com/packs/ultimategun.html` → публичная author-controlled Drive folder | embedded `License.txt`, `https://quaternius.com/faq.html`, canonical CC0 deed | `wpn-qtr-ultimate-guns-2019/Evidence/*` и пять exact direct payloads |
| Google Fonts | официальный repository `https://github.com/google/fonts/tree/main/ofl/<family>` и raw endpoints | embedded family `OFL.txt`, SIL Open Font License 1.1 | `font-gf-rajdhani/*`, `font-gf-inter/*`; TTF + metadata + local OFL |

Все source/license/API страницы сохранены как исходные HTML/JSON bytes и включены в `stage5_audit.json` со своим SHA-256. Для Kenney embedded licenses дополнительно подтверждают CC0:

- Factory Kit `License.txt`: SHA-256 `61e86565dd297e143ad631594980eda0a17fc81a4cd7c6d71acf2f5e0cad30b6`;
- City Kit Industrial `License.txt`: `bf1195a387c996ab4bb6d05bb7ead8c5b233c0532634fec916ef9e090936c3e5`;
- Impact Sounds `License.txt`: `b49aa9c56b04528b95913de13e506a0f7c5e807b9925db9bfef86af1f91120db`;
- Interface Sounds `License.txt`: `f7966c773bbed0eca6a9c75081c44a178b38eae112724dbb5fdfbd4192d118a9`.
- Ultimate Gun Pack `License.txt`: `83d8959f9fc56353ed571fbe2dc52e4bcd64508e2399501cd45ac2ce3df0bf8c`.
- Rajdhani `OFL.txt`: `f62ef357d3a1c3d27edd35a6e1ba350e8a8d13499797964eeadefbf0b3b15d1f`.
- Inter `OFL.txt`: `5b9321a4298cfeb6b34354164a1c3afc3db114569984c502b9b35d988fd58c57`.

## 6. Безопасность архивов

Перед распаковкой каждый ZIP был полностью перечислен и разрешённый destination вычислен через `GetFullPath`. Извлечение выполнялось entry-by-entry только после завершённого pre-scan.

| ID | ZIP entries | Files extracted | Excluded `.url` | Blocking findings |
|---|---:|---:|---|---:|
| `t05-pp-sack-trench` | 136 | 74 | — | 0 |
| `env-kenney-factory-kit-v3` | 736 | 724 | `View Documentation.url`, `Visit Kenney.url`, `Visit Patreon.url` | 0 |
| `env-kenney-city-kit-industrial-v1` | 150 | 138 | те же 3 | 0 |
| `mat-acg-plastic010` | 10 | 10 | — | 0 |
| `aud-kenney-impact-sounds-1` | 134 | 131 | `Kenney.url`, `Patreon.url` | 0 |
| `aud-kenney-interface-sounds-1` | 104 | 101 | `Kenney.url`, `Patreon.url` | 0 |

Итог повторного scan: `1 270` entries = `1 178` files + `10` excluded `.url` + `82` directories; `0` path traversal/rooted/drive/colon/escape path, `0` symlink/reparse entry, `0` case-insensitive destination collision, `0` executable/script/DLL, `0` Unity code/package, `0` shader, `0` package manifest, `0` nested archive.

Soft-target archive содержит только `73` FBX и `1` PNG; exact `SackTrench.fbx` присутствует. Direct-file signature gate дополнительно подтвердил четыре weapon FBX как `Kaydara FBX Binary`, три TTF как валидный TrueType sfnt и все expected length/hash checks; mismatch `0`.

Содержимое `.url` прочитано только как текст. Оно ведёт на официальные страницы Kenney, Patreon Kenney и Kenney documentation. Эти ярлыки не запускались, не извлекались и не входят в будущий import subset. Исходные ZIP сохранены неизменёнными в `Original` как provenance payload.

ambientCG ZIP содержит data-only `Plastic010_2K-JPG.blend`, `.mtlx`, `.tres` и `.usdc`. Они не являются выполняемым кодом и не открывались, но намеренно исключены из будущего Unity import; выбираются только JPG maps.

## 7. Payload hashes и final URLs

Все строки ниже получены 2026-07-20. Для Poly Haven дополнительно совпали официальный API size и MD5 (`0` mismatches). SHA-256 рассчитан локально.

| ID | Файл | Bytes | SHA-256 | Final URL |
|---|---|---:|---|---|
| `t01-ph-large-castle-door` | `large_castle_door_2k.fbx` | 404780 | `427686baf056d489120000b150c7fe6bbe59ed3b0e299d4f9a8ab2eb8c31c7d6` | `https://dl.polyhaven.org/file/ph-assets/Models/fbx/2k/large_castle_door/large_castle_door_2k.fbx` |
| `t01-ph-large-castle-door` | `large_castle_door_diff_2k.jpg` | 3105682 | `ca2d7cc8071fd7c57ddbd4b71892bbfa775e0d6cc9b65e70f7eda0398f707302` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/large_castle_door/large_castle_door_diff_2k.jpg` |
| `t01-ph-large-castle-door` | `large_castle_door_nor_gl_2k.jpg` | 4281351 | `333e55f9fccdf8778c8aa94d1d8d296ce8bce50c8055e6f385545dac1e622fbd` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/large_castle_door/large_castle_door_nor_gl_2k.jpg` |
| `t01-ph-large-castle-door` | `large_castle_door_arm_2k.jpg` | 3723833 | `038a66752c095bf4bf5f4b24849cf4bd1ae58ac4718edda37b7ee1fbfd1a33bc` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/large_castle_door/large_castle_door_arm_2k.jpg` |
| `t02-ph-boulder-01` | `boulder_01_2k.fbx` | 6482860 | `b1125cd1e08a425fa89bc62b96279b40e9a921618e12bfbbe0d575cb78f53c95` | `https://dl.polyhaven.org/file/ph-assets/Models/fbx/2k/boulder_01/boulder_01_2k.fbx` |
| `t02-ph-boulder-01` | `boulder_01_diff_2k.jpg` | 3672483 | `90bbaa17c1fe0254d2b0b6e5148264fa834953a72724d566f14af029eebe3ca3` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/boulder_01/boulder_01_diff_2k.jpg` |
| `t02-ph-boulder-01` | `boulder_01_nor_gl_2k.jpg` | 4649207 | `5174b318712ac7725cbcb55d422607f9c66d7f8d035c5412ab897b5939e2db6b` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/boulder_01/boulder_01_nor_gl_2k.jpg` |
| `t02-ph-boulder-01` | `boulder_01_arm_2k.jpg` | 2273068 | `ab52859dde519b4822111aa60916b6d21f8a6966c67b6cec44d1cd0775b8a86a` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/boulder_01/boulder_01_arm_2k.jpg` |
| `t03-ph-rollershutter-door` | `rollershutter_door_2k.fbx` | 60412 | `b47380af9bb0fdf287cb95e7963deb3de28791a07d193da88a25532be26ca30e` | `https://dl.polyhaven.org/file/ph-assets/Models/fbx/2k/rollershutter_door/rollershutter_door_2k.fbx` |
| `t03-ph-rollershutter-door` | `rollershutter_door_diff_2k.jpg` | 2321049 | `1e7c6f6caf3d3cdcdcb3c7ae589ee536cf015c2fc6acfa34a2a08d3f9902dda4` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/rollershutter_door/rollershutter_door_diff_2k.jpg` |
| `t03-ph-rollershutter-door` | `rollershutter_door_nor_gl_2k.jpg` | 1471465 | `77ad1ba5b657f0d76422dd820eb32301059f00c27087d172d451338d3b6791bc` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/rollershutter_door/rollershutter_door_nor_gl_2k.jpg` |
| `t03-ph-rollershutter-door` | `rollershutter_door_arm_2k.jpg` | 2284955 | `10bdbc409d48981b3acb6616303c0479d10243cedb1890ef8dbe8e1d36afde18` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/rollershutter_door/rollershutter_door_arm_2k.jpg` |
| `t04-ph-concrete-road-barrier` | `concrete_road_barrier_2k.fbx` | 2887532 | `f6a9c2a0a7bc9cc22468f1eda214490b981a12ddc5cbcc2dc8af6c29a3db366e` | `https://dl.polyhaven.org/file/ph-assets/Models/fbx/2k/concrete_road_barrier/concrete_road_barrier_2k.fbx` |
| `t04-ph-concrete-road-barrier` | `concrete_road_barrier_diff_2k.jpg` | 3189621 | `51832691e0769a04246b61222e5df1ce7dc22e9c7162f786a314409ac76d643c` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/concrete_road_barrier/concrete_road_barrier_diff_2k.jpg` |
| `t04-ph-concrete-road-barrier` | `concrete_road_barrier_nor_gl_2k.jpg` | 3888469 | `8e48a287ae58a53030635c585d57a2da72660531a907a8e6cd04836bc60bf3a3` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/concrete_road_barrier/concrete_road_barrier_nor_gl_2k.jpg` |
| `t04-ph-concrete-road-barrier` | `concrete_road_barrier_arm_2k.jpg` | 2515448 | `8c17f77897138a5ee0f80d0b5d194fd00554371e33b9f62f6d7b6a4e640094d6` | `https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/concrete_road_barrier/concrete_road_barrier_arm_2k.jpg` |
| `t05-pp-sack-trench` | `Toon Shooter Game Kit-zip.zip` | 6591040 | `faeab795d4146836f6bd6add7fa3523edd7b2909c742b23fd1af07a40c597483` | `https://static.poly.pizza/list/qraiSXoAru-zip-1710153225.zip` |
| `wpn-qtr-ultimate-guns-2019` | `Pistol_1.fbx` | 36428 | `4a1f77b488f23e1758a4e9a5289cf076c876e3455a176dc8e0f4abea613aae1d` | `https://drive.usercontent.google.com/download?id=1p_BUZNSwSpZPkDORqMowXqpImA_l2uce&export=download` |
| `wpn-qtr-ultimate-guns-2019` | `Shotgun_1.fbx` | 36876 | `af7d88bb19ab533cb763516ff06b6c355336dcf4b2987f9c378d291ea12ab501` | `https://drive.usercontent.google.com/download?id=1VNVqPzeE7tRpVE7Yy9SOmrZ4WHi5Dgs5&export=download` |
| `wpn-qtr-ultimate-guns-2019` | `SniperRifle_1.fbx` | 40332 | `d2191ecfe672362d20faaaed90639f34ea6c4ac6332c96d3b90e13518515d4a5` | `https://drive.usercontent.google.com/download?id=15iOCbvwHwFu7KDrbHurlzpMp9FBpUlsu&export=download` |
| `wpn-qtr-ultimate-guns-2019` | `Shotgun_ShortStock.fbx` | 39756 | `f306d09637a3bc4edc9114265bc765bedf4780e5115c69342392f0aedb6e1b4a` | `https://drive.usercontent.google.com/download?id=1K0xbWxFQpKs_KFfuxSNcTz9mPXyg1J88&export=download` |
| `wpn-qtr-ultimate-guns-2019` | `License.txt` | 364 | `83d8959f9fc56353ed571fbe2dc52e4bcd64508e2399501cd45ac2ce3df0bf8c` | `https://drive.usercontent.google.com/download?id=13L56XcV3IlLxMUqoDyqvcYVEfe0y_sie&export=download` |
| `font-gf-rajdhani` | `Rajdhani-SemiBold.ttf` | 390340 | `94bbd25a18ca665999feb05a537de9fd2b860dcfb78bbe9ca00270825bf235da` | `https://raw.githubusercontent.com/google/fonts/main/ofl/rajdhani/Rajdhani-SemiBold.ttf` |
| `font-gf-rajdhani` | `Rajdhani-Regular.ttf` | 377860 | `6e1fc228a8318251a6e569502ec57bac1e4656c582f92f59ccecc4688e039b98` | `https://raw.githubusercontent.com/google/fonts/main/ofl/rajdhani/Rajdhani-Regular.ttf` |
| `font-gf-rajdhani` | `OFL.txt` | 4373 | `f62ef357d3a1c3d27edd35a6e1ba350e8a8d13499797964eeadefbf0b3b15d1f` | `https://raw.githubusercontent.com/google/fonts/main/ofl/rajdhani/OFL.txt` |
| `font-gf-rajdhani` | `METADATA.pb` | 1568 | `1b8e7333c6bd3449be6d576f7a2a4c06087c94591860cc470e95f0812ba847ed` | `https://raw.githubusercontent.com/google/fonts/main/ofl/rajdhani/METADATA.pb` |
| `font-gf-inter` | `Inter[opsz,wght].ttf` | 876576 | `29160a80ff49ddcab2c97711247e08b1fab27a484a329ce8b813d820dc559031` | `https://raw.githubusercontent.com/google/fonts/main/ofl/inter/Inter%5Bopsz%2Cwght%5D.ttf` |
| `font-gf-inter` | `OFL.txt` | 4377 | `5b9321a4298cfeb6b34354164a1c3afc3db114569984c502b9b35d988fd58c57` | `https://raw.githubusercontent.com/google/fonts/main/ofl/inter/OFL.txt` |
| `font-gf-inter` | `METADATA.pb` | 1342 | `79e4721ef4f72251c6080a40dfd9efb6728b4df1fc690f0c70eb4b1b5303a5b0` | `https://raw.githubusercontent.com/google/fonts/main/ofl/inter/METADATA.pb` |
| `env-kenney-factory-kit-v3` | `kenney_factory-kit_3.0.zip` | 4511890 | `7e31fb2308e90304672bd15cd18fa9d9f02c03731a8cbc57a8e3e1c181dfb0a7` | `https://kenney.nl/media/pages/assets/factory-kit/edaac9d4f6-1777639602/kenney_factory-kit_3.0.zip` |
| `env-kenney-city-kit-industrial-v1` | `kenney_city-kit-industrial_1.0.zip` | 3805564 | `99a09ff148056678c0c3b7977ad9dbce55d2f243e06fbfc7c28642accef4dd9e` | `https://kenney.nl/media/pages/assets/city-kit-industrial/5fcb837741-1750838303/kenney_city-kit-industrial_1.0.zip` |
| `mat-ph-wooden-planks` | `wooden_planks_diff_2k.jpg` | 1940468 | `02a124390e368fe7ae4bb98235fd02113cd4159fd5a7ea580ccba3e319b3577b` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/wooden_planks/wooden_planks_diff_2k.jpg` |
| `mat-ph-wooden-planks` | `wooden_planks_nor_gl_2k.jpg` | 3135183 | `a7ff9954729e7d4dd678b1e35a2edacef9246e45d25a714c000ce95e3cc4e436` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/wooden_planks/wooden_planks_nor_gl_2k.jpg` |
| `mat-ph-wooden-planks` | `wooden_planks_arm_2k.jpg` | 1979267 | `1a7f957ef671fbf891deabc61dd454f1d8b2ae49d5b4fe0476dd0f2698d98e13` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/wooden_planks/wooden_planks_arm_2k.jpg` |
| `mat-ph-dark-rock` | `dark_rock_diff_2k.jpg` | 2159653 | `0f01bfec36ec4546e23576a10c52ef073f9eb815826c5fce2a1cdb08cd8188b8` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/dark_rock/dark_rock_diff_2k.jpg` |
| `mat-ph-dark-rock` | `dark_rock_nor_gl_2k.jpg` | 3811444 | `abb3c5f1f932693537333a6d467c3e79bb810afa84416d0deaa10ead9fb4f628` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/dark_rock/dark_rock_nor_gl_2k.jpg` |
| `mat-ph-dark-rock` | `dark_rock_arm_2k.jpg` | 2750758 | `d3a26098ea5329f78a42e223e57c10f00af2a72854982197cc37cc151aa2fd5f` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/dark_rock/dark_rock_arm_2k.jpg` |
| `mat-ph-box-profile-metal-sheet` | `box_profile_metal_sheet_diff_2k.jpg` | 1473974 | `ac6136f370a9ec7370e2bac2e5467cabd92857693033e1a49fa67a5cafa1303b` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/box_profile_metal_sheet/box_profile_metal_sheet_diff_2k.jpg` |
| `mat-ph-box-profile-metal-sheet` | `box_profile_metal_sheet_nor_gl_2k.jpg` | 2481787 | `8f4f34e06aae460b0f0de2b1dd6f76ac2e1e251e5cc929907ff258bd04793e1e` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/box_profile_metal_sheet/box_profile_metal_sheet_nor_gl_2k.jpg` |
| `mat-ph-box-profile-metal-sheet` | `box_profile_metal_sheet_arm_2k.jpg` | 2879869 | `ce9c722a34df21ce469a9ffa08d9d357340866885647ba5dff48d054fa724313` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/box_profile_metal_sheet/box_profile_metal_sheet_arm_2k.jpg` |
| `mat-ph-concrete` | `concrete_diff_2k.jpg` | 2265804 | `92a0b37c2f64630ba776b514f3276ecbb98cd59a23dea2c7b83b3c63bc3e4f7a` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/concrete/concrete_diff_2k.jpg` |
| `mat-ph-concrete` | `concrete_nor_gl_2k.jpg` | 589619 | `74bd74e02c00565c84d89f6a73fe672ba4fe254c5b43d83eaca0eb7be5159265` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/concrete/concrete_nor_gl_2k.jpg` |
| `mat-ph-concrete` | `concrete_arm_2k.jpg` | 559238 | `642131193dffaf8bb1f505ba91d1342f375b8657920912ab29150d3241dca6c3` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/concrete/concrete_arm_2k.jpg` |
| `mat-acg-plastic010` | `Plastic010_2K-JPG.zip` | 12649692 | `81aebd803039a36f0c7b9c25d15f1a39a50758214d540df281eac0e13e3cd1a7` | `https://acg-download.struffelproductions.com/file/ambientCG-Web/download/Plastic010_QfC5MzA7/Plastic010_2K-JPG.zip` |
| `mat-ph-clean-asphalt` | `clean_asphalt_diff_2k.jpg` | 3314999 | `9d58f263b695c268e391aa39ea2f6b30ab9f36d279715cc78593a4d43368039c` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/clean_asphalt/clean_asphalt_diff_2k.jpg` |
| `mat-ph-clean-asphalt` | `clean_asphalt_nor_gl_2k.jpg` | 3923727 | `ee6e217a75851a73ab0ce54501e787b63707e0cf8dfd7293989adf7d3e325162` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/clean_asphalt/clean_asphalt_nor_gl_2k.jpg` |
| `mat-ph-clean-asphalt` | `clean_asphalt_arm_2k.jpg` | 3461113 | `88e7f69b2b749559841c46c5f7732c1dc59f15acca7bb8f27c6a8b3a6f22cfac` | `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/clean_asphalt/clean_asphalt_arm_2k.jpg` |
| `hdri-ph-quarry-01` | `quarry_01_4k.exr` | 19149118 | `4e1ad299ad7fb0a4f660472cb881854172729b3df92b7c95f175902721d7c60e` | `https://dl.polyhaven.org/file/ph-assets/HDRIs/exr/4k/quarry_01_4k.exr` |
| `aud-kenney-impact-sounds-1` | `kenney_impact-sounds.zip` | 800850 | `029d734af1582474edf3a694d1b0cebc97c1c152f2f39fa34d4c2bafc5de77f8` | `https://kenney.nl/media/pages/assets/impact-sounds/87b4ddecda-1677589768/kenney_impact-sounds.zip` |
| `aud-kenney-interface-sounds-1` | `kenney_interface-sounds.zip` | 834536 | `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232` | `https://kenney.nl/media/pages/assets/interface-sounds/fa43c1dd4d-1677589452/kenney_interface-sounds.zip` |

Requested URL ambientCG был `https://ambientcg.com/get?file=Plastic010_2K-JPG.zip`; официальный endpoint вернул `302` на final URL, приведённый в таблице. Остальные payload URLs не потребовали смены домена. Для `t05` отдельно сохранён JSON официального bundle API, который вернул ровно указанный static archive URL.

Выбранный extracted payload `Sack Trench/SackTrench.fbx`: `161356` bytes, SHA-256 `c38129f5f2805c9ee759faf3a2576deee71c6466e5f396a90234be9aec98f9b7`.

## 8. Точный будущий import subset

Это план, а не выполненный import. Копирование должно быть отдельным этапом с first-party destination, Unity ModelImporter проверкой и неизменными vendor originals.

### 8.1 Target donors

Для каждого ID выбираются все четыре файла из его `Original`:

- `t01-ph-large-castle-door`: `large_castle_door_2k.fbx`, `large_castle_door_diff_2k.jpg`, `large_castle_door_nor_gl_2k.jpg`, `large_castle_door_arm_2k.jpg`;
- `t02-ph-boulder-01`: `boulder_01_2k.fbx`, `boulder_01_diff_2k.jpg`, `boulder_01_nor_gl_2k.jpg`, `boulder_01_arm_2k.jpg`;
- `t03-ph-rollershutter-door`: `rollershutter_door_2k.fbx`, `rollershutter_door_diff_2k.jpg`, `rollershutter_door_nor_gl_2k.jpg`, `rollershutter_door_arm_2k.jpg`;
- `t04-ph-concrete-road-barrier`: `concrete_road_barrier_2k.fbx`, `concrete_road_barrier_diff_2k.jpg`, `concrete_road_barrier_nor_gl_2k.jpg`, `concrete_road_barrier_arm_2k.jpg`.

Для `t05-pp-sack-trench` выбирается только:

- `Inspection/Extracted/Toon Shooter Game Kit-zip/Sack Trench/SackTrench.fbx`;
- локальные license/evidence copies из `Evidence/`; отдельная texture не требуется.

`SackTrench.fbx` имеет валидный FBX 7400 header, `3 612` control points, `3 584` quad / `7 168` triangulated faces и один material slot. В нём нет UV layer или внешней texture reference. Это visual silhouette donor: равномерный first-party `DeformableShell`, отдельные мешки/rigid base и collider proxy всё равно обязательны. `SackTrench_Small.fbx` и остальные `71` FBX bundle не выбраны.

Все target FBX служат только visual/bake donor. Ни один исходный mesh не признан готовым `DeformableMesh`; uniform first-party remesh/`DeformableShell` обязателен.

### 8.2 PBR и HDRI

- `mat-ph-wooden-planks`: `wooden_planks_diff_2k.jpg`, `wooden_planks_nor_gl_2k.jpg`, `wooden_planks_arm_2k.jpg`;
- `mat-ph-dark-rock`: `dark_rock_diff_2k.jpg`, `dark_rock_nor_gl_2k.jpg`, `dark_rock_arm_2k.jpg`;
- `mat-ph-box-profile-metal-sheet`: `box_profile_metal_sheet_diff_2k.jpg`, `box_profile_metal_sheet_nor_gl_2k.jpg`, `box_profile_metal_sheet_arm_2k.jpg`;
- `mat-ph-concrete`: `concrete_diff_2k.jpg`, `concrete_nor_gl_2k.jpg`, `concrete_arm_2k.jpg`;
- `mat-ph-clean-asphalt`: `clean_asphalt_diff_2k.jpg`, `clean_asphalt_nor_gl_2k.jpg`, `clean_asphalt_arm_2k.jpg`;
- `mat-acg-plastic010`: только `Plastic010_2K-JPG_Color.jpg`, `Plastic010_2K-JPG_NormalGL.jpg`, `Plastic010_2K-JPG_Roughness.jpg`;
- `hdri-ph-quarry-01`: `quarry_01_4k.exr`.

Poly Haven ARM нельзя подключать в URP/Lit как готовую metallic map: нужна first-party channel repack с инверсией roughness в smoothness. Для Plastic010 roughness также инвертируется/repack в first-party derivative; metallic = 0. Vendor maps не изменяются.

### 8.3 Factory Kit

База: `env-kenney-factory-kit-v3/Inspection/Extracted/kenney_factory-kit_3.0/`.

Выбрать:

- `Models/FBX format/floor-large.fbx`;
- `Models/FBX format/top-large.fbx`;
- `Models/FBX format/structure-wall.fbx`;
- `Models/FBX format/structure-corner-inner.fbx`;
- `Models/FBX format/structure-corner-outer.fbx`;
- `Models/FBX format/structure-doorway-wide.fbx`;
- `Models/FBX format/structure-window-wide.fbx`;
- `Models/FBX format/structure-yellow-medium.fbx`;
- `Models/FBX format/catwalk-straight.fbx`;
- `Models/FBX format/catwalk-corner.fbx`;
- `Models/FBX format/catwalk-stairs.fbx`;
- `Models/FBX format/conveyor-long-stripe-sides.fbx`;
- `Models/FBX format/machine-fortified.fbx`;
- `Models/FBX format/screen-panel-wide.fbx`;
- `Models/FBX format/lever-single.fbx`;
- `Models/FBX format/cone.fbx`;
- `Models/FBX format/Textures/colormap.png`;
- `License.txt`.

Суммарный выбранный subset: `18` файлов, `563 873` bytes. Не выбирать GLB/OBJ/MTL, previews, sample, `Overview.html` или `.url`.

### 8.4 City Kit Industrial

База: `env-kenney-city-kit-industrial-v1/Inspection/Extracted/kenney_city-kit-industrial_1.0/`.

Выбрать:

- `Models/FBX format/building-e.fbx`;
- `Models/FBX format/building-k.fbx`;
- `Models/FBX format/building-r.fbx`;
- `Models/FBX format/chimney-basic.fbx`;
- `Models/FBX format/detail-tank.fbx`;
- `Models/FBX format/Textures/colormap.png`;
- `License.txt`.

Суммарный выбранный subset: `7` файлов, `259 751` bytes. Это только 2–3 недоступных фоновых силуэта/landmarks; gameplay route и готовая карта из kit не создаются, colliders не назначаются.

### 8.5 Impact audio

База: `aud-kenney-impact-sounds-1/Inspection/Extracted/kenney_impact-sounds/`.

Выбрать `License.txt` и следующие 15 OGG:

- Wooden Gate: `Audio/impactPlank_medium_000.ogg`, `Audio/impactPlank_medium_001.ogg`, `Audio/impactPlank_medium_002.ogg`;
- Basalt Boulder: `Audio/impactMining_000.ogg`, `Audio/impactMining_001.ogg`, `Audio/impactMining_002.ogg`;
- Corrugated Steel: `Audio/impactTin_medium_000.ogg`, `Audio/impactTin_medium_001.ogg`, `Audio/impactTin_medium_002.ogg`;
- Concrete: `Audio/impactGeneric_light_000.ogg`, `Audio/impactGeneric_light_001.ogg`, `Audio/impactGeneric_light_002.ogg`;
- Soft Target: `Audio/impactSoft_heavy_000.ogg`, `Audio/impactSoft_heavy_001.ogg`, `Audio/impactSoft_heavy_002.ogg`.

Имена файлов не заменяют прослушивание. Все 15 должны пройти audition; concrete family — самый слабый filename-based match, допустимый fallback для audition: `impactPunch_heavy_000..002`. Explosion/weapon sounds этот pack не предоставляет.

### 8.6 Replay/UI audio

База: `aud-kenney-interface-sounds-1/Inspection/Extracted/kenney_interface-sounds/`.

Выбрать `License.txt` и:

- `Audio/toggle_001.ogg`;
- `Audio/toggle_002.ogg`;
- `Audio/switch_001.ogg`;
- `Audio/tick_001.ogg`;
- `Audio/confirmation_001.ogg`;
- `Audio/error_001.ogg`.

Финальные UI roles определяются только после audition в контексте replay console.

### 8.7 Weapon donors

База: `wpn-qtr-ultimate-guns-2019/Original/`.

- Pistol: `Pistol_1.fbx` — `580` control points, `1 040` triangulated faces, `6` material slots;
- Pump Shotgun: `Shotgun_1.fbx` — `670` control points, `1 270` triangulated faces, `4` material slots;
- Bolt-Action Sniper: `SniperRifle_1.fbx` — `746` control points, `1 382` triangulated faces, `6` material slots;
- Single-Shot Grenade Launcher: `Shotgun_ShortStock.fbx` — только CC0 silhouette/component donor для явно first-party kitbash, `839` control points, `1 612` triangulated faces, `5` material slots;
- notice: `License.txt`.

Все четыре FBX — валидные binary FBX 7400, не содержат UV, `Texture`/`Video` node или внешней file dependency; внешний вид основан на material slots/цветах. `/foobar.fbx` встречается только как exporter metadata placeholder. В pack действительно нет модели с `Grenade`/`Launcher` в полном 40-file FBX inventory; готовый grenade launcher из этого pack не заявляется.

На следующем import/authoring gate обязательны реальные Unity-проверки scale, +Z, pivot, bounds, normals/material mapping и visual fit. `ViewModelRoot`, `Muzzle`, `AimReference`, `ShellEject`, moving pump/bolt parts и projectile visuals создаются first-party; source FBX не редактируются.

### 8.8 UI fonts

- `font-gf-rajdhani`: `Rajdhani-SemiBold.ttf`, `Rajdhani-Regular.ttf`, `OFL.txt`, `METADATA.pb`. Оба static TTF валидны и покрывают `95/95` printable ASCII, но `0/66` русских букв и `0` glyphs U+0400–U+04FF. Использовать только для латинских technical headings/маркировок; русский текст запрещён.
- `font-gf-inter`: `Inter[opsz,wght].ttf`, `OFL.txt`, `METADATA.pb`. Валидный variable TTF с axes `opsz 14..32` и `wght 100..900`; покрывает `95/95` printable ASCII, `66/66` русских букв и `248/256` U+0400–U+04FF. Это обязательный источник для русского HUD/body/debug text.

В Unity импортируются только выбранные TTF; `OFL.txt` копируются в third-party notices, а `METADATA.pb` остаются staging provenance и в player content не входят. На следующем этапе проверить Unity/TMP import variable TTF и создать first-party static TMP atlas с фиксированным набором glyphs; runtime atlas population не включать без отдельного обоснования.

## 9. Не выбранные данные

- все GLB/OBJ/MTL-дубликаты Kenney, previews, samples и `Overview.html`;
- все `.url`;
- ambientCG `.blend`, `.mtlx`, `.tres`, `.usdc`, preview PNG, NormalDX и Displacement;
- лишние Kenney audio clips;
- `72` не относящихся к Soft Target FBX из Toon Shooter Game Kit и его единственный `Fence.png`;
- остальные `36` gun FBX и accessory folders из полной author Drive distribution: в staging получены только четыре exact donor FBX;
- Rajdhani Light/Medium/Bold, Inter Italic и любые иные font variants;
- Poly Haven resolutions/formats сверх указанного 2K JPG/FBX и 4K EXR;
- любые scripts, DLL, shaders, packages и executables — таких безопасно извлечённых файлов нет.

## 10. Проверки

Финальный audit tool запускался командой:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\Кеф\work\vendor_staging\tools\Invoke-Stage5VendorAudit.ps1" -ManifestPath "D:\Кеф\work\vendor_staging\tools\stage5_manifest.json"
```

Результат: exit code `0`; `13 StagedSafeDirectFiles`, `6 StagedSafeExtracted`, `0 ManualDownloadRequired`.

Независимая read-only перепроверка:

- `121/121` retrieval local files существуют; SHA-256, MD5 и length совпадают;
- `50` payloads, `134 092 000` bytes; `0` integrity mismatch;
- `1 178/1 178` extracted file hashes/lengths совпадают, missing/unreported = `0`;
- финальный rerun побайтно (SHA-256) сверил каждый уже извлечённый файл с соответствующим ZIP entry; unexpected files в extract roots = `0`;
- `1 270` ZIP entries повторно открыты; unsafe paths/symlinks/collisions/blocking categories = `0`;
- `12/12` new DirectFiles прошли expected length/hash, extension-category и signature checks;
- extracted `.url` = `0`; extracted reparse points = `0`; leftover `.part` = `0`;
- все записанные local paths находятся под `D:\Кеф\`;
- `Assets/ImpactLab/Art/ThirdParty` содержит `0` файлов.

Финальный read-only closeout: `PASS`; documented global-report hash совпадает с фактическим, `0` missing retrievals, expected-SHA mismatch, extracted code/nested archives/shortcuts, `.part` и manual-inbox files.

Unity Editor не запускался: на этапе 5 нет import в `Assets`, сцен или C# изменений, а KI-014 запрещает известный Unity path, создающий Unity-owned записи вне обязательного корня. Поэтому этот документ не заявляет чистую Console, успешный новый compile/test pass, корректный ModelImporter, визуальное качество или audio audition. Последний подтверждённый code baseline остаётся этапом 2: EditMode `6/6`, PlayMode `2/2`.

## 11. Разрешение прежних блокеров

Ручные файлы больше не требуются; `manual_inbox` пуст и не является источником результата.

- `t05-pp-sack-trench`: вместо individual reCAPTCHA flow использован штатный анонимный download официального author bundle самой Poly Pizza. Exact model identity (`LW3jwpPfiN`, resource UUID `96654c1e-dbc8-4bbc-a1c0-0dfacd8e9d93`) и CC0 подтверждены bundle/model/author pages; token не создавался и защита не обходилась.
- `wpn-qtr-ultimate-guns-2019`: официальный сайт автора сам ведёт в публичную Drive-папку `Ultimate Gun Pack - July 2019`. Из полного списка `40` FBX получены только четыре exact donor-файла и author `License.txt`; login, cookie, CSRF, платёж или случайное зеркало не использовались.
- `font-gf-rajdhani` и `font-gf-inter`: staged-only получены из официального `google/fonts` repository под OFL 1.1 по текущей директиве завершить readiness. Это не production approval и не разрешение изменять/переименовывать font software.

До отдельного следующего промпта ничего из staging не копировать в `Assets` и не запускать vendor data в сторонних authoring tools.

## 12. Реальные ограничения и следующий gate

- Model units, pivots, orientations, normals, tangents, submeshes, bounds и importer warnings ещё не проверены в Unity. Вне Unity подтверждены только binary structure, грубые geometry counts и отсутствие внешних texture dependencies у выбранных Quaternius FBX.
- Runtime-deformation suitability не подтверждена ни для одного vendor mesh; target shells/remesh остаются first-party.
- Audio не прослушано; loudness, clipping, spectral fit и вариативность неизвестны.
- Rajdhani не содержит кириллицу; Inter покрывает русский алфавит, но variable-TTF import и TMP rasterization ещё не проверены.
- Kenney environment визуально low-poly и использует color atlas; semi-realistic stylized URP look потребует first-party material treatment, lighting, layout, signage и grime.
- HDRI sun alignment и texture memory фактически не измерены.
- CC0 due-diligence не является юридической консультацией и не отменяет trademark/patent/privacy review.
- Этап 5 закрыт. Проект **готов к следующему номеру промпта**: контролируемому selective import, Unity importer/TMP/audio inspection и созданию first-party derivatives. Gameplay, deformation runtime, weapon logic, target prefabs и production map самостоятельно не начинаются.
