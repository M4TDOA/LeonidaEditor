# Changelog

All notable changes. Versions follow [semantic versioning](https://semver.org).

## Unreleased

### Fixed

- **The app no longer freezes for a moment on clicks, typing or when you come back to the window.** It used to re-read
  every save from the engine's state on each button check and refresh every screen once a second. Now a state is read
  once, nothing on screen is touched when the engine has nothing new, and the app checks every 3 s when idle (10 s
  in the background, 1 s while something runs), plus at once when you come back to the window.

### Added

- **Settings → Experimental edits** (off by default) shows edits that aren't confirmed on a console yet.
- **Garage → Add vehicles:** police and emergency vehicles with their police look; with experimental edits, unmarked
  police builds, aircraft, boats, military and other special vehicles.
- **Garage → Mod shop** (experimental): every part slot of a car and its paint finish.
- **Garage → Your garages** (experimental): remove a garage the engine can take out of the save.

## 1.1.0

### Changed

- **No more Full editor.** Every screen is Leonida Editor's own; the engine's web page and its game artwork aren't
  shipped any more, and the app no longer needs WebView2.
- The PS5's Data Transfer screen now lists the PC as **Leonida Editor**.

### Added

- **PS5 → Send back to PS5** as native steps: the save is packed and its backup checked before you delete anything on
  the PS5, then one button sends it. Options for when sending doesn't work: IPv4, main IPv6 address, and replacing
  without deleting (experimental). **Undo all edits** puts every save back.
- **PS5 account picker** for a PS5 where several accounts (or copies of GTA VI) have a save.
- **Progress → Complete everything**, and **Complete** on each part. The engine's preview is checked first, so only
  parts an edit really moves are offered.

## 1.0.1

### Added

- **Garage → Your vehicles:** change a parked car's plate, fit turbo, transmission and nitrous, repair, refuel and clean
  (experimental), remove a tracker, or remove a vehicle (asks first). Only the changes the engine allows for each
  vehicle are offered.
- **Player:** add every phone contact, and mark the news app read.

### Changed

- The Full editor page now shows Leonida Editor's name and logo, with Save Garage's credit in its footer and Credits.

## 1.0.0

First release, for Windows 10 and 11.

### Consoles

- **PS5:** sign in to GarlicSaves, find or enter the console, pair, download saves, send them back through the guided step.
- **Xbox Series X|S** (experimental): check the Xbox app's account, connect, download cloud saves, send them back, undo the last send.

### Editing

- **Saves:** money and ammo for each save, with the game's limits. Shows every change waiting to be sent.
- **Weapons:** add guns for Lucia and Jason, every ammo type at a full load, and full pocket items.
- **Garage:** add road cars and bikes to free garage spots, with search and type filter.
- **Teleport** (experimental): choose where the save loads in, from over 100 places.
- **Player:** health, body armour, skills and special meter, strength/cardio/focus, time of day, map reveal, radio stations.
- **Cheats:** unlock any or all of the game's 62 cheat codes, with their button codes.
- **Progress:** the game's 100% checklist for the save.
- **Full editor** for everything else, in a locked-down built-in browser.

Every edit page works on the same save, and edits from all pages are kept together until you send it back.

### App

- Light, dark and system themes; follows the Windows accent colour, contrast themes and display scaling.
- Keyboard and screen reader support throughout.
- Per-user installer (no administrator rights) and portable zip, with SHA-256 sums.

### Engine

- Save Garage engine 1.60.1.
