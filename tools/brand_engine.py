"""Gives the PS5 transfer Leonida Editor's name, in the staged copy of the engine.

Runs at build time (build/build.ps1) on out/LeonidaEditor/engine, never on the engine submodule:

    python tools/brand_engine.py out/LeonidaEditor/engine

The PS5's Data Transfer screen lists the computer by the name the engine announces. The engine
hard-codes its own name there; this changes it to "Leonida Editor" (and "Leonida Editor Pairing"
for pairing). Nothing else in the engine changes. engine/MODIFIED.md records the change and the
date, as GPL-3.0 section 5a asks of a modified version.
"""
import datetime
import pathlib
import sys

ATTRIBUTION = 'Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)'
CHANGES = [
    ('engine/app.py', '"DT_HOST_NAME": "Save Garage"', '"DT_HOST_NAME": "Leonida Editor"'),
    ('vendor/poc/dt_pair.py', 'HOST_NAME = b"Save Garage Pairing"', 'HOST_NAME = b"Leonida Editor Pairing"'),
]


def main(engine_dir):
    root = pathlib.Path(engine_dir)
    for rel, old, new in CHANGES:
        path = root / rel
        text = path.read_text('utf-8')
        if text.count(old) != 1:
            raise SystemExit(f'brand: {old!r} not found once in {rel}; the engine changed. Update tools/brand_engine.py.')
        path.write_text(text.replace(old, new), 'utf-8')
    (root / 'MODIFIED.md').write_text(
        '# Modified by Leonida Editor\n\n'
        f'{ATTRIBUTION}\n\n'
        'Leonida Editor is a modified version of Save Garage and not the official Save Garage.\n\n'
        f'On {datetime.date.today().isoformat()}, the Leonida Editor build (https://github.com/M4TDOA/LeonidaEditor) '
        'changed the name the PS5 transfer announces, with tools/brand_engine.py:\n\n'
        + ''.join(f'- {rel}: `{old}` became `{new}`\n' for rel, old, new in CHANGES)
        + '\nThe engine\'s web page (ui/) is not shipped, except the two data files the engine reads from it (ui/map/places.json, ui/map/ground.bin.gz). '
        'Nothing else is changed.\n', 'utf-8')
    print('brand: the PS5 transfer is named Leonida Editor')


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else 'out/LeonidaEditor/engine')
