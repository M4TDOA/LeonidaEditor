# Notices

Leonida Editor: GTA VI save editor for Xbox and PS5
Copyright (C) 2026 M4TDOA and contributors

This program is free software: you can redistribute it and/or modify it under
the terms of the GNU General Public License version 3. It is distributed
WITHOUT ANY WARRANTY. See LICENSE.

## Save Garage

Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)

Leonida Editor is a modified version of Save Garage and not the official Save
Garage. NotHGM doesn't make, check or support it.

Save Garage is Copyright (C) 2026 NotHGM, under the GNU GPL version 3 with
additional terms under section 7. Its NOTICE file, with those terms, is kept
unchanged in `engine/NOTICE` and ships with every build. Anyone who conveys
Leonida Editor must keep it. See docs/LEGAL.md, section 2.

Leonida Editor ships the engine without its web page (only the data files the
engine reads). At build time, tools/brand_engine.py changes the name the PS5
transfer announces to "Leonida Editor"; engine/MODIFIED.md in every build lists
the change and the date.

Support Save Garage's author: https://savegarage.dev/support

## Bundled software

| Component | Licence | Where |
|---|---|---|
| Save Garage engine, by NotHGM and contributors | GPL-3.0 | `engine/` (git submodule of https://github.com/NotHGM/save-garage). Its own NOTICE and CREDITS.md list the work it builds on. |
| CPython embeddable distribution | PSF License | `python/` in release builds |
| cryptography | Apache-2.0 or BSD-3-Clause | `python/Lib/site-packages` |
| cffi | MIT | `python/Lib/site-packages` |
| pycparser | BSD-3-Clause | `python/Lib/site-packages` |
| psutil | BSD-3-Clause | `python/Lib/site-packages` |
| .NET runtime | MIT | the app (self-contained) |

Release builds put the exact versions in `versions.json` next to `LeonidaEditor.exe`.

## Trademarks

GTA VI and Grand Theft Auto are trademarks of Take-Two Interactive. PlayStation
and PS5 are trademarks of Sony Interactive Entertainment. Xbox is a trademark
of Microsoft. Leonida is the fictional state where GTA VI is set. These names are used only to say what
Leonida Editor works with.
Leonida Editor is not endorsed by any of them, or by NotHGM or GarlicSaves.
