<p align="center"><img src="kartinki/glavnaya-ru.png" width="720" alt="Сборка Айзека / Isaac Launcher"></p>

<p align="center">
  <a href="https://github.com/yuuta4ka/isaac-sborka/raw/main/Isaac-launcher.exe"><b>⬇ Скачать / Download Isaac-launcher.exe</b></a><br>
  <a href="#русский">Русский</a> · <a href="#english">English</a>
</p>

## Русский

Лаунчер, который ставит моды на The Binding of Isaac: Repentance+ и даёт играть с ними вдвоём в обычном онлайне игры.

Обычно моды в онлайне запрещены или дают рассинхрон. Я собрал 39 модов, которые в нём работают, исправил то, что ломало связь, и сделал к ним лаунчер. Можно играть с моей сборкой или добавить свои моды, но со своими всё может и не заработать.

### Как поставить

1. [Скачайте лаунчер](https://github.com/yuuta4ka/isaac-sborka/raw/main/Isaac-launcher.exe) и запустите.
2. Нажмите «Установить», потом «Играть». Моды скачаются сами.
3. Пусть друг сделает то же самое. Одинаковый номер сборки у двоих значит одинаковые моды.

Нужны игра в Steam со всеми DLC и Windows 10 или 11. Windows может предупредить о неизвестном издателе, потому что у файла нет платной подписи: нажмите «Подробнее», «Выполнить в любом случае». Исходники лежат здесь же, в папке `ishodniki`.

### Что умеет

| | |
|---|---|
| ![Моды](kartinki/mody-ru.png) | **Моды.** Любой можно выключить, свой добавить ссылкой на мод или коллекцию Steam. Лаунчер скажет, подходит ли он для онлайна. |
| ![Друзья](kartinki/druzya-ru.png) | **Друзья.** Видно, кто в сети и одинаковые ли у вас моды. Сборку друга можно взять одной кнопкой или строкой из чата. |
| ![Цели](kartinki/celi-ru.png) | **Цели на день.** Лаунчер читает сохранение игры, предлагает цели и показывает, что делать, сколько осталось и что откроется в игре. За каждую цель подарок в лаунчере. |
| ![Старые оформления](kartinki/starye.png) | **Оформление.** Спокойное, как меню самой игры, сайт 2000-х, Windows 95 и космос 90-х. |

- Вся игра на русском, если выбрать в лаунчере русский язык.
- Каждому по предмету: в комнате с выбором каждый берёт по одному.
- Общая пауза: игра стоит, пока меню паузы открыто у всех.
- Обновления приходят сами.

### Что он меняет

- Качает моды из Мастерской через ваш Steam и кладёт в папку `mods`. Ваши прежние моды выключает, но не удаляет.
- Меняет файл игры `isaac-ng.exe`, чтобы она пускала с модами в онлайн, и файл языка. Это неофициальное изменение. Оригиналы сохраняются, вернуть всё можно кнопкой «Вернуть игру как была».
- Сохранение игры только читает, чтобы посчитать цели, и никуда не отправляет.
- Обновление ставит, только если на нём верная подпись автора.
- Сервер друзей хранит код, имя, список модов и друзей, день последнего входа. Пока вы не включили «Друзей», лаунчер ему ничего не отправляет.

Играйте с друзьями в закрытых лобби, а не в публичных.

Когда выходит новая версия игры, сборке нужно время, чтобы под неё подстроиться. До этого лаунчер в игре ничего не трогает.

## English

A launcher that installs mods for The Binding of Isaac: Repentance+ and lets two people play with them in the game's own online mode.

Mods are normally blocked online or cause a desync. I picked 39 mods that work there, fixed the parts that broke the connection and made a launcher for them. Play with my build or add your own mods, but there is no promise that yours will work.

### How to install

1. [Download the launcher](https://github.com/yuuta4ka/isaac-sborka/raw/main/Isaac-launcher.exe) and run it.
2. Press Install, then Play. The mods download themselves.
3. Your friend does the same. The same build number means the same mods.

You need the game on Steam with all DLC, and Windows 10 or 11. Windows may warn about an unknown publisher because the file has no paid signature: press More info, Run anyway. The source code is here too, in the `ishodniki` folder.

### What it can do

| | |
|---|---|
| ![Mods](kartinki/mody-en.png) | **Mods.** Turn any of them off, add your own by a link to a Steam mod or collection. The launcher tells you whether it suits online play. |
| ![Friends](kartinki/druzya-en.png) | **Friends.** See who is online and whether your mods match. Take a friend's build with one button or with a line from a chat. |
| ![Goals](kartinki/celi-en.png) | **Daily goals.** The launcher reads the save file, suggests goals and shows what to do, how much is left and what it unlocks in the game. Every goal brings a gift in the launcher. |

- Fully in English: the interface, the mod descriptions and the manual. With English selected, the language of the game is left alone.
- One item each: in a room with a choice each player takes one.
- Shared pause: the game stops while everyone has the pause menu open.
- Four looks: a calm one that looks like the game menu, a 2000s web page, Windows 95 and 90s space.
- Updates arrive by themselves.

### What it changes

- It downloads mods from the Workshop through your Steam and puts them into the `mods` folder. Your own mods are turned off, not deleted.
- It changes the game file `isaac-ng.exe` so that the game allows mods online. This is unofficial. The original is kept, and Undo everything puts it back.
- It only reads the save file, to count the goals, and sends it nowhere.
- It installs an update only if the author's signature on it is right.
- The friends server keeps a code, a name, the lists of mods and friends, and the day of the last visit. Until you turn Friends on, the launcher sends it nothing.

Play with friends in private lobbies, not in public ones.

When a new version of the game comes out, the build needs some time to catch up. Until then the launcher changes nothing in the game.

---

Правки exe взяты из открытого проекта / The exe changes come from the open project [xADDBx/Isaac-Online-Modded](https://github.com/xADDBx/Isaac-Online-Modded), кроме общей паузы и процентов / apart from the shared pause and the chances. Моды принадлежат их авторам, здесь лежат только скрипты / The mods belong to their authors, only scripts are stored here.
