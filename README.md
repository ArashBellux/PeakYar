<div align="center">

# PeakYar

**A small helper for playing [PEAK](https://store.steampowered.com/app/3527290/PEAK/) your own way, in solo mode or in a room you host.**

[**Download**](https://github.com/arashbellux/PeakYar/raw/main/download/PeakYar.zip) · [فارسی](README.fa.md) · [Report a problem](https://github.com/arashbellux/PeakYar/issues)

<img src="docs/window-en.png" width="720" alt="PeakYar window with switches for stamina, god mode, fly, third person, item panel, outfits and host mode, and a speed slider">

</div>

I kept falling off the mountain and starting over, and I just wanted to see the ending once. So this exists.

## What it does

| Option | Key in game | |
|---|---|---|
| Infinite stamina | `F8` | You never get tired |
| God mode | `F9` | No damage, hunger, cold or death |
| Fly mode | `F7` | `W` goes where you look, `Space` up, `Ctrl` down |
| Speed 1x to 4x | `F10` | Climbing leaps get longer to match |
| Third person | `F11` | See yourself from behind |
| Item panel | `Insert` | Spawn any item, and change every option without leaving the game |
| All outfits and hats | | Unlocked in the passport |
| When I am the host | | Also works online, but only in a room **you** created |

English and Persian, switchable at any time.

## Fair play

PeakYar does nothing in other people's rooms. It works in offline solo mode. If you switch on **When I am the host**, it also works in a room that you created and still host. There is no way to turn it on as a guest, and changes that add one will not be accepted here. Tell your friends before you use it in your room.

## How to use it

1. Download [`PeakYar.zip`](https://github.com/arashbellux/PeakYar/raw/main/download/PeakYar.zip) and unzip it.
2. Close PEAK and open `PeakYar.exe`. It looks for the game in your Steam libraries and in nearby folders. If it cannot find it, it asks you once.
3. Choose your options and press **START GAME**.

To remove it, press **RESTORE GAME**. The original game file comes back exactly as it was.

After a game update, open PeakYar once more. Tested on PEAK 1.54.b and 3.0.0.

## Is it safe?

- It makes no network connections. It has no account, ads or tracking.
- It changes one game file, `Assembly-CSharp.dll`, keeps a backup beside it, and adds one file, `PeakYar.Mod.dll`.
- All the source code is here, and you can [build it yourself](#build-it-yourself).
- The exe is not signed, so Windows may show a SmartScreen warning. Some antivirus programs also dislike tools that change game files. You can compare the SHA-256 of `PeakYar.exe` with the one below before you run it.
- **This page is the only official place to download it.**

SHA-256 of `PeakYar.exe` 2.5:

```
fda0f88e78ecd2fc3478242146ee52af9e673311415d7f0575d6810da6d8a34a
```

## Build it yourself

You need your own copy of PEAK. Its files are only read while building, and none of them are in this repository.

On Linux, or on Windows with WSL:

```bash
sudo apt install mono-mcs mono-runtime curl unzip python3-pip
pip install fonttools uharfbuzz shapely pillow
bash build.sh "/path/to/PEAK/PEAK_Data/Managed"
```

The result is `build/PeakYar.exe`.

| File | What is in it |
|---|---|
| `src/App.cs` | The window |
| `src/Patcher.cs` | Adds PeakYar to the game, and restores it |
| `src/Mod.cs` | The part that runs inside the game |
| `src/Panel.cs` | The `Insert` panel |

<details>
<summary>The Insert panel (preview with placeholder icons, the game shows the real ones)</summary>

<img src="docs/panel.png" width="720" alt="Panel with options on the left and a searchable grid of items on the right">

</details>

## Support

PeakYar is free. If it helped you reach the top, the **DONATE** button in the app shows my USDT (TON) address. I will never message you first to ask for money.

## Credits

Made by [arashbellux](https://github.com/arashbellux) (Telegram: [@TheAr4sh](https://t.me/TheAr4sh)), with help from Claude.
Uses [Mono.Cecil](https://github.com/jbevain/cecil) (MIT) and the [Handjet](https://github.com/rosettatype/Handjet) font (SIL OFL). Their licences are in [`licenses`](licenses).

PeakYar is an unofficial fan project. It is not made or endorsed by the developers or publishers of PEAK, and it contains none of the game's files. Use it at your own risk.

Code: [MIT](LICENSE)
