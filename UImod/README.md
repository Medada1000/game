# HUD Mover — мод для My Summer Car

Мод добавляет режим редактирования HUD: по кнопке **Home** появляется курсор мыши,
камера фиксируется, и любой элемент интерфейса (полоски голода/жажды/усталости,
деньги, часы и т.д.) можно перетаскивать левой кнопкой мыши. Работает в том числе
**на паузе**. Повторное нажатие **Home** или **Esc** — выход из режима.

## Требования

- My Summer Car (Steam)
- [MSCLoader](https://www.nexusmods.com/mysummercar/mods/147) **1.2+** (новый формат модов)

## Установка

1. Скопируйте `dist\HudMover.dll` в папку `Mods` игры
   (по умолчанию: `D:\SteamLibrary\steamapps\common\My Summer Car\Mods`).
2. Запустите игру.

Сборка из исходников:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Install
```

## Использование

| Клавиша | Действие |
|---|---|
| **Home** | Вкл/выкл режим перетаскивания |
| **ЛКМ** | Схватить и тащить элемент HUD (двигается вся группа: полоска + подпись + фон) |
| **Esc** | Выйти из режима |

Бинд можно переназначить: главное меню игры → **Mods** → **Mod Settings** → **HUD Mover**.

## Что можно двигать

Все прямые «группы» контейнера `GUI/HUD`: `Mortal` (здоровье), `Day` (день недели),
`Hunger`, `Thrist` (жажда), `Stress`, `Urine`, `Fatigue`, `Dirty` (грязь),
`Money` (деньги), `FPS`, `Jailtime`, `Clutch`.

## Как это работает (технические детали)

HUD в MSC — это **не** GUITexture, а обычные 3D-объекты (`MeshRenderer` с мешем
`puke02` + `TextMesh`) перед отдельной ортографической камерой `GUI/CAM`
(слоя 14, orthographic size 10). Поэтому перетаскивание реализовано через
`Transform` (луч из курсора через камеру HUD в плоскость HUD).

- Курсор: игра держит курсор запертым через FSM `Update Cursor` на объекте `PLAYER`
  и глобальную переменную PlayMaker `PlayerInMenu`. Мод выставляет
  `PlayerInMenu = true` и отключает `PlayMakerGUI.controlMouseCursor` — курсор
  становится обычным системным указателем.
- Камера: вращение камеры игрока осуществляется PlayMaker-FSM на
  `PLAYER/.../FPSCamera` — в режиме редактирования они отключаются, при выходе
  включаются обратно (с сохранением исходного состояния).
- Пауза: `Update()` мода вызывается компонентом MSCLoader `A_ModUpdate`
  (MonoBehaviour), который не зависит от паузы игры — поэтому перетаскивание
  работает и в меню паузы.
- Позиции **сохраняются** между запусками (layout.cfg).

## Ограничения

- Отдельные элементы (например, тень текста) двигаются вместе с группой —
  разъединить их нельзя.
- В режиме редактирования игра «замирает»: FSM игрока отключены. Это нормально.

## Структура проекта

```
UImod/
  build.ps1           скрипт сборки (Roslyn csc.exe, ссылки из папки игры)
  src/HudMoverMod.cs  весь код мода
  dist/HudMover.dll   собранный мод
  tools/              скрипты анализа сцены (UnityPy), использовались при разработке
```

## Примечание

Код мода сгенерирован ИИ — это указано в атрибутах сборки
(`AssemblyDescription`/`AssemblyTrademark`) и в описании мода, как требует
документация MSCLoader.

---

## Актуальный набор модов

Проект используется для **My Winter Car** (Steam AppID `4164420`, Unity 5.0,
MSCLoader 1.4.2). Сборка MWC-версии: `powershell -File build_mwc.ps1 -Install`.

| Мод | Файл | Статус |
|---|---|---|
| HUD Mover | `src\HudMoverMod.cs` | v1.3 — Home: курсор+перетаскивание, **позиции сохраняются** в `Mods\Config\Mod Settings\HudMover\layout.cfg`, есть кнопка сброса |
| Radio Replacer | `RadioReplacer\src\RadioMod.cs` | собран, нужны `.ogg` в `Mods\Assets\RadioReplace` |
| Second Hand | `SecondHandMod\src\SecondHandMod.cs` | **v1.4** — переназначаемая клавиша (Tab), поддержка MSC+MWC, корректный сброс через `PROCEED Drop`, чёрный список (масса/техника/трупы/двери), настройки в Mod Settings |

**Русский перевод: отменён** — `TranslateMod` удалён из игры
(`Mods\TranslateMod.dll`, `Mods\Config\Mod Settings\TranslateMod`,
`Mods\Assets\Translate`). Исходники оставлены в `TranslateMod\` как архив,
мод не устанавливается и не загружается.

---

## Порт на My Summer Car

Проект `UImod\MSC\` — те же три мода, адаптированные под MSC
(Steam AppID `516750`, MSCLoader 1.4.2, Unity 5.0).

```
UImod\MSC\
  build_msc.ps1                    сборка + установка всех трёх модов
  src\HudMoverMod.cs               HUD Mover
  SecondHandMod\src\...cs          вторая рука (Tab)
  RadioReplacer\src\...cs          замена радио
  dist\                            собранные DLL
```

Сборка и установка одной командой:

```powershell
powershell -ExecutionPolicy Bypass -File build_msc.ps1 -Install
```

Все три мода объявляют `SupportedGames => Game.MySummerCar_And_MyWinterCar`,
поэтому один и тот же исходник годится для обеих игр (пути к объектам сцены
проверены и совпадают: `PLAYER/Pivot/AnimPivot/Camera/FPSCamera/1Hand_Assemble/ItemPivot`,
`GUI/HUD`, `GUI/CAM`).

Музыка для радио: `.ogg` файлы в `Mods\Assets\RadioReplace\`.
