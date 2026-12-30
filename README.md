<p align="center">
  <img src="docs/images/icon-256.png" alt="Leonida Editor icon: a save disk in sunset colours" width="128">
</p>

<h1 align="center">Leonida Editor</h1>

<p align="center"><b>GTA VI (GTA 6) save editor for PS5 and Xbox Series X|S</b><br>
Change your money, ammo, cars and more in your GTA VI story save, from your Windows PC.</p>

<p align="center">
  <a href="https://github.com/M4TDOA/LeonidaEditor/releases/latest"><b>Download for Windows</b></a> ·
  <a href="https://m4tdoa.github.io/LeonidaEditor/">Website</a> ·
  <a href="docs/guide/ps5.md">PS5 guide</a> ·
  <a href="docs/guide/xbox.md">Xbox guide</a> ·
  <a href="docs/guide/troubleshooting.md">Help</a>
</p>

<p align="center"><img src="docs/images/screen-saves.png" alt="The Saves screen. A list of saves on the left. On the right, money and ammo boxes for the chosen save, each with a Max button, and a Save edits button at the bottom." width="88%"></p>

## What you can do

- **Money and ammo**, with the game's limits shown so you can't go too far.
- **Weapons:** add guns for Lucia and Jason, every ammo type and full pocket items.
- **Garage:** add cars, bikes and police vehicles; change plates, fit upgrades, remove trackers or remove vehicles. With experimental edits on: a mod shop (parts and paint finish), aircraft and boats, repairs, and removing garages.
- **Teleport:** choose where you start when the save loads.
- **Player:** max health, armour, skills and fitness; set the time; reveal the map; unlock radio stations; add every phone contact; mark the news read.
- **Cheats:** unlock any of the game's 62 cheat codes.
- **Progress:** see your 100% checklist, and complete what can be done from here in one click.
- **Keep your save safe.** Your original is copied to your PC before anything changes, and you can put it back.
- **PS5:** no jailbreak and nothing to install on the console.
- **Xbox Series X|S** (experimental): works through the Xbox app on your PC.

It's open source.

## Quick start

**1. Install**

1. Download **`LeonidaEditor-…-setup.exe`** from the [latest release](https://github.com/M4TDOA/LeonidaEditor/releases/latest).
2. Open it and select **Install**. You don't need administrator rights.
3. If Windows says *Windows protected your PC*, select **More info**, then **Run anyway**.

**2. Get your save**

<img src="docs/images/screen-home.png" alt="The Home screen, with a Set up PS5 button and a Set up Xbox button." width="560">

On the Home screen, select **Set up PS5** or **Set up Xbox**, then follow the four steps on screen:
**Connect → Download → Edit → Send back.** Step-by-step help: [PS5 guide](docs/guide/ps5.md) · [Xbox guide](docs/guide/xbox.md).

**3. Edit**

Go to **Saves**, pick a save, change a number (or select **Max**), then select **Save edits**.
The **Weapons**, **Garage**, **Teleport**, **Player** and **Cheats** pages work the same way: pick, select the button, done. See [Edit your save](docs/guide/editing.md).

**4. Send it back**

Go back to the **PS5** or **Xbox** page and select **Send back**. Then load your save in the game to check it.

> **Tip:** change one thing first, send it back and check it works. Then change more.

## Screens

| Weapons | Garage |
|---|---|
| <img src="docs/images/screen-weapons.png" alt="The Weapons screen: Lucia's guns as check boxes, an Add selected guns button and an Add every ammo type button." width="420"> | <img src="docs/images/screen-garage.png" alt="The Garage screen: free garage spots, a search box, a type list, and cars with Add buttons." width="420"> |

| Cheats | PS5 |
|---|---|
| <img src="docs/images/screen-cheats.png" alt="The Cheats screen: an Unlock all cheats button and cheats with their effect and button code." width="420"> | <img src="docs/images/screen-ps5.png" alt="The PS5 screen: the four steps, GarlicSaves sign-in, the PS5 found on the network, and buttons to download, edit and send back." width="420"> |

*Screens shown with sample data.*

## What you need

- Windows 10 (version 1809 or later) or Windows 11, 64-bit.
- **PS5:** your PC and PS5 on the same home network, and a free [GarlicSaves](https://garlicsaves.com) account.
- **Xbox:** the Xbox app on your PC, signed in with the account that plays GTA VI.

## Accessibility

- Works fully with the **keyboard**: Tab moves between controls, Enter or Space selects.
- Works with **Narrator** and other screen readers. Every button and field has a name, and progress and messages are read out.
- Follows your Windows settings: **light or dark mode**, **accent colour**, **contrast themes** and **display scaling** (Settings → System → Display → Scale), so everything stays sharp at 125%, 150% or more.
- Colour is never the only signal: every status also has words.
- Guides use short steps and plain language. Something unclear? [Tell us](https://github.com/M4TDOA/LeonidaEditor/issues/new/choose).

## Privacy and security

Leonida Editor has no account, no ads and no tracking. It sends nothing about you anywhere. The only request it makes
for itself is an optional check for a newer version on GitHub (Settings → Updates).

- **PS5:** your save and your PSN account ID go to GarlicSaves, which unlocks the save for editing and locks it again.
- **Xbox:** your save goes to and from Microsoft's Xbox cloud storage, using the Xbox app's sign-in. Leonida Editor never sees your password.

Your backups stay on your PC in `%LOCALAPPDATA%\LeonidaEditor\engine-data`.

**How saves are pulled and sent back on each platform, what leaves your PC and what protects it:**
[docs/HOW-IT-WORKS.md](docs/HOW-IT-WORKS.md). The full list of security measures is in
[docs/SECURITY-MODEL.md](docs/SECURITY-MODEL.md).

Need help? Settings → Report a problem → **Copy diagnostics** copies the logs with IP addresses, account numbers,
tokens and your Windows name taken out.

## Coming next

macOS and Linux versions are planned (PS5 saves; Xbox needs Windows). See the [roadmap](docs/ROADMAP.md).

## For developers

```powershell
git clone --recurse-submodules https://github.com/M4TDOA/LeonidaEditor.git
cd LeonidaEditor
pwsh build/build.ps1
```

See [BUILDING.md](docs/BUILDING.md), [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).

## Credits and licence

Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)

Leonida Editor is a modified version and **not the official one**. NotHGM doesn't make, check or support it, so
please report problems here.

Developed by [M4TDOA](https://github.com/M4TDOA) with [Claude](https://github.com/claude), an AI assistant by Anthropic.

Licensed under the [GNU General Public License v3.0](LICENSE), with no warranty. The engine's licence notices
and additional terms ship unchanged in `engine/NOTICE`; see [NOTICE.md](NOTICE.md) and [docs/LEGAL.md](docs/LEGAL.md).

Not made, approved or endorsed by Rockstar Games, Take-Two Interactive, Sony Interactive Entertainment, Microsoft or
GarlicSaves. Game, console and service names are only used to say what the app works with.
