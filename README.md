<div align="center">

# PeakYar: PEAK Cheat Menu

**Free cheat menu for [PEAK](https://store.steampowered.com/app/3527290/PEAK/): infinite stamina, god mode, fly, 4x speed and an item spawner. For solo mode or a room you host.**

[**Download**](https://github.com/arashbellux/PeakYar/releases/latest/download/PeakYar.zip) · [فارسی](README.fa.md) · [Report a problem](https://github.com/arashbellux/PeakYar/issues)

> PeakYar is proprietary. You're free to download and use it, but copying, editing, reverse-engineering or re-uploading it is not allowed.

<img src="docs/window-en.png" width="720" alt="PeakYar window with switches for stamina, god mode, fly, third person, item panel, outfits and host mode, and a speed slider">

</div>

I kept falling off the mountain and starting over, and I just wanted to see the ending once. So this exists.

<p align="center">
<img src="docs/fly.gif" width="49%" alt="Flying from the beach to the top of the first mountain">
<img src="docs/items.gif" width="49%" alt="The Insert panel with every item, spawning a balloon and a lollipop">
</p>

<p align="center"><a href="https://youtu.be/IQCxSBiP0TQ"><img src="docs/video.jpg" width="70%" alt="PeakYar trailer on YouTube: fly, 4x speed, god mode, free"></a><br><a href="https://youtu.be/IQCxSBiP0TQ">Watch the trailer on YouTube</a></p>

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

## How to use it

1. Download [`PeakYar.zip`](https://github.com/arashbellux/PeakYar/releases/latest/download/PeakYar.zip) and unzip it.
2. Close PEAK and open `PeakYar.exe`. It looks for the game in your Steam libraries and in nearby folders. If it cannot find it, it asks you once.
3. Choose your options and press **START GAME**.

To remove it, press **RESTORE GAME**. The original game file comes back exactly as it was.

After a game update, open PeakYar once more. Tested on PEAK 1.54.b and 3.0.0.

## Is it safe?

- It makes no network connections. It has no account, ads or tracking.
- It changes one game file, `Assembly-CSharp.dll`, keeps a backup beside it, and adds one file, `PeakYar.Mod.dll`.
- The program is closed-source; copying or editing it is not allowed.
- The exe is not signed, so Windows may show a SmartScreen warning. Some antivirus programs also dislike tools that change game files. You can compare the SHA-256 of `PeakYar.exe` with the one below before you run it.
- **This page is the only official place to download it.**

SHA-256 of `PeakYar.exe` 2.6:

```
549b2d8606aac07d8abf1d0d7b21f56f80c8939ec192ab5c3841696e954eae11
```

## Support

PeakYar is free. If it helped you reach the top, you can support me. Click the card, choose the network and copy the address. I will never message you first to ask for money.

<a href="https://arashbellux.github.io/ArashBellux/"><img src="docs/donate.svg" width="100%" alt="Support me with USDT on TRC20, TON or ERC20. Open the page to copy an address."></a>

## Credits

Made by [arashbellux](https://github.com/arashbellux) (Telegram: [@TheAr4sh](https://t.me/TheAr4sh)).
Uses [Mono.Cecil](https://github.com/jbevain/cecil) (MIT) and the [Handjet](https://github.com/rosettatype/Handjet) font (SIL OFL). Their licences are in [`licenses`](licenses).

PeakYar is an unofficial fan project. It is not made or endorsed by the developers or publishers of PEAK, and it contains none of the game's files. Use it at your own risk.

© 2026 arashbellux — All rights reserved. See [LICENSE](LICENSE). Copying, editing or re-uploading PeakYar (by any person or any automated/AI tool) is not permitted.
