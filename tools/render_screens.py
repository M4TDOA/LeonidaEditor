"""Renders the README and guide images of Leonida Editor's screens.

The images recreate the app's real layout, wording and Windows 11 dark theme
with sample data (no real account, gamertag or save), so they stay clean and
can be remade whenever a screen changes:

    pip install playwright && python -m playwright install chromium
    python tools/render_screens.py docs/images
"""
import pathlib
import sys

from playwright.sync_api import sync_playwright

ICONS = {  # simple line icons in the style of Segoe Fluent Icons
    'home': '<path d="M3 11.5 12 4l9 7.5"/><path d="M5.5 9.5V20h13V9.5"/>',
    'ps5': '<rect x="2.5" y="7" width="19" height="10" rx="5"/><path d="M7.5 10.5v3M6 12h3"/><circle cx="16" cy="11" r=".6"/><circle cx="17.6" cy="13" r=".6"/>',
    'xbox': '<rect x="3" y="7" width="18" height="10" rx="1.5"/><path d="M6 12h8"/>',
    'saves': '<path d="M5 4h11l3 3v13H5z"/><path d="M8 4v5h7V4M8 20v-6h8v6"/>',
    'edit': '<path d="M4 20l1-4L16 5l3 3L8 19z"/><path d="M14 7l3 3"/>',
    'settings': '<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.2 5.2l2.1 2.1M16.7 16.7l2.1 2.1M5.2 18.8l2.1-2.1M16.7 7.3l2.1-2.1"/>',
    'person': '<circle cx="12" cy="8.5" r="3.5"/><path d="M5 20c.8-3.6 3.6-5.5 7-5.5s6.2 1.9 7 5.5"/>',
    'link': '<path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/>',
    'download': '<path d="M12 4v11M7 10.5l5 5 5-5M5 20h14"/>',
    'upload': '<path d="M12 20V9M7 13.5l5-5 5 5M5 4h14"/>',
    'warning': '<path d="M12 4 2.8 20h18.4z"/><path d="M12 10v4.5M12 17.2v.1"/>',
    'check': '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
    'lock': '<rect x="5" y="10.5" width="14" height="9.5" rx="1.5"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>',
    'info': '<circle cx="12" cy="12" r="9"/><path d="M12 11v5.5M12 7.8v.1"/>',
    'globe': '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.8 3 2.8 15 0 18M12 3c-2.8 3-2.8 15 0 18"/>',
    'bolt': '<path d="M13 3 5 13.5h6L10 21l8-10.5h-6z"/>',
    'car': '<path d="M4 15.5V12l2-5h12l2 5v3.5"/><path d="M3 12h18v4H3z"/><circle cx="7" cy="17.5" r="1.6"/><circle cx="17" cy="17.5" r="1.6"/>',
    'pin': '<path d="M12 21s-6.5-6-6.5-11a6.5 6.5 0 0 1 13 0c0 5-6.5 11-6.5 11z"/><circle cx="12" cy="10" r="2.3"/>',
    'unlock': '<rect x="5" y="10.5" width="14" height="9.5" rx="1.5"/><path d="M8 10.5V8a4 4 0 0 1 7.6-1.7"/>',
    'flag': '<path d="M5 21V4M5 4.5h11l-2 3.5 2 3.5H5"/>',
}


def icon(name, size=20):
    return (f'<svg width="{size}" height="{size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" '
            f'stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">{ICONS[name]}</svg>')


CSS = """
* { box-sizing: border-box; margin: 0; }
body { width: 1280px; height: 800px; background: #202020; color: #fff; overflow: hidden;
       font: 14px/20px 'Segoe UI Variable Text', 'Segoe UI', Inter, 'Open Sans', sans-serif; }
.win { display: grid; grid-template-rows: 32px 1fr; height: 100%; background: linear-gradient(135deg,#232030,#1d1d22 60%,#1c1c1c); }
.titlebar { display: flex; align-items: center; gap: 10px; padding: 0 0 0 12px; font-size: 12px; color: #ddd; }
.titlebar .ctl { margin-left: auto; display: flex; }
.titlebar .ctl span { width: 46px; text-align: center; color: #ccc; }
.main { display: grid; grid-template-columns: 240px 1fr; min-height: 0; }
.nav { padding: 12px 8px; display: flex; flex-direction: column; }
.brand { display: flex; gap: 10px; align-items: center; padding: 4px 12px 16px; }
.brand b { font-weight: 600; display: block; }
.brand small { font-size: 12px; line-height: 16px; color: #c5c5c5; }
.item { position: relative; display: flex; gap: 12px; align-items: center; height: 34px; padding: 0 16px; border-radius: 4px; margin: 2px 0; color: #fff; }
.item.sel { background: rgba(255,255,255,.06); }
.item.sel::before { content: ''; position: absolute; left: 0; top: 10px; width: 3px; height: 16px; border-radius: 2px; background: #60cdff; }
.status { margin-top: auto; padding: 8px 12px; font-size: 12px; line-height: 16px; color: #c5c5c5; }
.status i { display: inline-block; width: 8px; height: 8px; border-radius: 50%; background: #6ccb5f; margin-right: 8px; }
.layer { margin-top: 0; border-radius: 8px 0 0 0; border: 1px solid rgba(255,255,255,.07); border-width: 1px 0 0 1px;
         background: rgba(58,58,58,.30); padding: 28px 40px; overflow: hidden; }
h1 { font: 600 28px/36px 'Segoe UI Variable Display', 'Segoe UI', Inter, sans-serif; }
.sub { color: #c5c5c5; margin: 8px 0 22px; max-width: 640px; }
h2 { font-size: 14px; font-weight: 600; margin: 22px 0 8px; }
.row { display: flex; align-items: center; gap: 16px; min-height: 64px; padding: 12px 16px; margin-bottom: 4px;
       background: rgba(255,255,255,.05); border: 1px solid rgba(0,0,0,.25); border-radius: 4px; }
.row .ic { width: 28px; color: #fff; display: flex; justify-content: center; }
.row .tx { flex: 1; }
.row .tx small { display: block; font-size: 12px; line-height: 16px; color: #c5c5c5; }
.btn { padding: 5px 12px; min-width: 120px; text-align: center; border-radius: 4px; background: rgba(255,255,255,.06);
       border: 1px solid rgba(255,255,255,.09); white-space: nowrap; }
.btn.accent { background: #60cdff; color: #000; border-color: #60cdff; }
.btn.dim { color: rgba(255,255,255,.4); }
.steps { display: grid; grid-template-columns: repeat(4,1fr); margin: 4px 0 6px; }
.step { display: flex; align-items: center; color: #c5c5c5; }
.disc { width: 28px; height: 28px; border-radius: 50%; border: 1.5px solid #9a9a9a; display: grid; place-items: center;
        font-size: 13px; font-weight: 600; flex: none; }
.step.done .disc, .step.cur .disc { background: #60cdff; border-color: #60cdff; color: #000; }
.step.cur { color: #fff; font-weight: 600; }
.step span { margin: 0 12px 0 8px; }
.line { flex: 1; height: 1.5px; background: #9a9a9a; opacity: .5; margin-right: 12px; }
.step.done .line { background: #60cdff; opacity: 1; }
.note { display: flex; gap: 12px; padding: 12px 16px; border-radius: 4px; margin-bottom: 18px;
        background: #433519; border: 1px solid rgba(0,0,0,.2); }
.note.ok { background: #393d1b; }
.note svg { color: #fce100; flex: none; margin-top: 1px; }
.note.ok svg { color: #6ccb5f; }
.split { display: grid; grid-template-columns: 280px 1fr; gap: 32px; }
.list .li { padding: 8px 12px; border-radius: 4px; margin-bottom: 2px; }
.list .li.sel { background: rgba(255,255,255,.06); }
.list small, .cap { display: block; font-size: 12px; line-height: 16px; color: #c5c5c5; }
.val { display: grid; grid-template-columns: 1fr 200px auto; gap: 8px 16px; align-items: center;
       padding: 10px 0; border-bottom: 1px solid rgba(255,255,255,.08); }
.box { background: rgba(255,255,255,.06); border: 1px solid rgba(255,255,255,.08); border-bottom-color: #9a9a9a;
       border-radius: 4px; padding: 5px 10px; text-align: right; }
.box.edit { border-bottom: 2px solid #60cdff; }
.bar { display: flex; justify-content: space-between; border-top: 1px solid rgba(255,255,255,.08); padding-top: 16px; margin-top: 12px; }
.bar div { display: flex; gap: 8px; }
table { border-collapse: collapse; width: 100%; margin: 4px 0 8px; }
th { text-align: left; font-weight: 400; color: #c5c5c5; font-size: 12px; padding: 6px 8px; border-bottom: 1px solid rgba(255,255,255,.08); }
td { padding: 8px; border-bottom: 1px solid rgba(255,255,255,.05); }
"""

NAV = [('home', 'Home'), ('ps5', 'PS5'), ('xbox', 'Xbox'), ('saves', 'Saves'), ('bolt', 'Weapons'), ('car', 'Garage'),
       ('pin', 'Teleport'), ('person', 'Player'), ('unlock', 'Cheats'), ('flag', 'Progress'),
       ('settings', 'Settings')]


def page(selected, body):
    nav = ''.join(f'<div class="item{" sel" if label == selected else ""}">{icon(key)}{label}</div>' for key, label in NAV)
    logo = (pathlib.Path(__file__).resolve().parent.parent / 'docs' / 'images' / 'icon-256.png').as_uri()
    return f"""<!doctype html><html><head><meta charset="utf-8"><style>{CSS}</style></head><body><div class="win">
<div class="titlebar"><img src="{logo}" width="16" height="16">Leonida Editor: GTA VI save editor for Xbox and PS5
<div class="ctl"><span>&#8212;</span><span>&#9744;</span><span>&#10005;</span></div></div>
<div class="main"><div class="nav"><div class="brand"><img src="{logo}" width="22" height="22"><div><b>Leonida Editor</b>
<small>GTA VI save editor for Xbox and PS5</small></div></div>{nav}
<div class="status"><i></i>Engine running<br><span style="margin-left:16px">Engine 1.60.1</span></div></div>
<div class="layer">{body}</div></div></div></body></html>"""


PICKER = ('<div class="row" style="min-height:52px"><div class="ic">' + icon('saves') + '</div><div class="tx">Editing'
          '<small>Changes wait on this PC until you send the save back.</small></div>'
          '<div class="btn" style="min-width:260px;text-align:left">Story mission 14 &nbsp;&#8964;</div></div>')


def lines(items):
    out = ''
    for label, sub, status, button in items:
        st = f'<span class="cap" style="margin-right:16px">{status}</span>' if status else ''
        out += (f'<div style="display:flex;align-items:center;padding:8px 12px;border-bottom:1px solid rgba(255,255,255,.07)">'
                f'<div style="flex:1">{label}<span class="cap">{sub}</span></div>{st}<div class="btn" style="min-width:88px">{button}</div></div>')
    return out


def row(ic, title, sub, *buttons):
    btns = ''.join(f'<div class="btn{" " + cls if cls else ""}">{text}</div>' for text, cls in buttons)
    return f'<div class="row"><div class="ic">{icon(ic)}</div><div class="tx">{title}<small>{sub}</small></div>{btns}</div>'


def steps(current):
    names = ['Connect', 'Download', 'Edit', 'Send back'] if current[0] == 'ps5' else ['Sign in', 'Download', 'Edit', 'Send back']
    out = []
    for i, name in enumerate(names, 1):
        state = 'done' if i < current[1] else 'cur' if i == current[1] else ''
        mark = icon('check', 14) if state == 'done' else str(i)
        line = '<div class="line"></div>' if i < 4 else ''
        out.append(f'<div class="step {state}"><div class="disc">{mark}</div><span>{name}</span>{line}</div>')
    return f'<div class="steps">{"".join(out)}</div>'


# Sample weapon names in the style of the game's list (the real list comes from each save).
GUNS = ['Hunting Knife', 'Diving Knife', 'Compact Pistol', 'Service Carbine', 'Pump Shotgun', 'Heavy SMG',
        'Marksman Rifle', 'Combat MG']

SCREENS = {
    'weapons': page('Weapons', f"""
<h1>Weapons</h1>
<p class="sub">Give Lucia and Jason guns, every ammo type and full pocket items. Guns are added the way the game adds a gun you buy.</p>
{PICKER}
<div style="font:600 20px/28px 'Segoe UI', Inter, sans-serif;margin:22px 0 4px">Lucia</div>
<h2 style="margin-top:8px">Guns</h2>
<div class="row" style="display:block">
<div style="display:flex;align-items:center;gap:8px;margin-bottom:10px"><div style="flex:1;color:#c5c5c5">17 guns can be added. Guns arrive in the car&rsquo;s trunk or the weapon locker.</div>
<div class="btn" style="min-width:100px">Select all</div><div class="btn accent" style="min-width:140px">Add selected guns</div></div>
<div style="display:grid;grid-template-columns:1fr 1fr;gap:6px 16px">{''.join(f'<div style="display:flex;gap:10px;align-items:center"><span style="width:18px;height:18px;border-radius:4px;{"background:#60cdff" if i in (2,3,5) else "border:1px solid #9a9a9a"};display:grid;place-items:center;color:#000;font-size:12px">{"&#10003;" if i in (2,3,5) else ""}</span><div>{g}<span class="cap">{["Melee","Melee","Pistol","Assault rifle","Shotgun","Heavy SMG","Sniper rifle","Machine gun"][i]}</span></div></div>' for i, g in enumerate(GUNS))}</div></div>
<h2>Ammo and pocket items</h2>
{row('bolt', 'Ammo types', 'Doesn&rsquo;t carry 17 ammo types yet: Pistol ammo, Revolver ammo, SMG ammo, Assault rifle ammo&hellip;', ('Add every ammo type', ''))}
"""),
    'garage': page('Garage', f"""
<h1>Garage</h1>
<p class="sub">Add cars and bikes to the garages you own. These are road vehicles the game itself keeps in garages.</p>
{PICKER}
<div class="row" style="min-height:52px;margin-top:8px"><div class="ic">{icon('car')}</div><div class="tx">26 free garage spots left. Each car goes into the first free one.<small>1 car waiting to be sent.</small></div>
<div class="btn" style="min-width:220px;text-align:left;color:#c5c5c5">Search by name</div><div class="btn" style="min-width:180px;text-align:left">Sports &nbsp;&#8964;</div></div>
{lines([('Banshee', 'Sports', '', 'Add'), ('Comet S2', 'Sports', 'Will be added', 'Add'), ('Elegy RH8', 'Sports', '', 'Add'),
        ('Infernus', 'Sports', 'You own one', 'Add'), ('Jester', 'Sports', '', 'Add'), ('Pariah', 'Sports', '', 'Add')])}
"""),
    'cheats': page('Cheats', f"""
<h1>Cheats</h1>
<p class="sub">Unlock the game&rsquo;s own cheat codes without meeting their conditions. Enter a code on the controller in the game to use it.</p>
{PICKER}
{row('unlock', '3 of 62 unlocked or waiting to be sent.', 'Using a cheat turns off trophies and saving for that play session.', ('Unlock all cheats', 'accent'))}
{lines([('<b style="font-weight:600">Drunk</b>', 'Instantly makes you and your partner drunk. &nbsp; &uarr; &larr; &rarr; &uarr; &uarr; &larr; &rarr; &uarr; &larr; &rarr;', '', 'Unlock'),
        ('<b style="font-weight:600">$250,000</b>', 'Instantly gives you $250,000. &nbsp; &uarr; &rarr; &darr; &larr; &uarr; &larr; &darr; &rarr;', 'Unlocked', 'Unlock'),
        ('<b style="font-weight:600">Super Jump</b>', 'Increases the height of your jump by 10x with no fall damage. &nbsp; &darr; &uarr; &uarr; &darr; &uarr; &darr; &uarr; &darr; &uarr; &uarr;', 'Will be unlocked', 'Unlock')])}
"""),
    'home': page('Home', f"""
<h1>Edit your GTA VI story save</h1>
<p class="sub">Pick where your save is. Leonida Editor copies it to this PC, you change what you want, and it goes back to your console. Your original is backed up first.</p>
<h2>Where is your save?</h2>
{row('ps5', 'PlayStation 5', 'Not connected. Your PS5 sends saves over your home network.', ('Set up PS5', 'accent'))}
{row('xbox', 'Xbox Series X|S <span style="color:#fce100;font-size:12px">&nbsp; Experimental</span>', 'Not signed in. Uses the Xbox app&rsquo;s sign-in on this PC.', ('Set up Xbox', ''))}
<h2 style="margin-top:28px">Before you start</h2>
<div style="display:grid;grid-template-columns:28px 1fr;gap:12px 0;max-width:680px;color:#c5c5c5">
<div style="color:#fff">{icon('lock', 16)}</div><div>Every save is backed up on this PC before anything changes. You can put the original back from the Saves page.</div>
<div style="color:#fff">{icon('info', 16)}</div><div>Start small. Change one thing, send it back, and check it loads in the game before you change more.</div>
<div style="color:#fff">{icon('globe', 16)}</div><div>PS5 saves are decrypted and re-encrypted by GarlicSaves, an online service. Xbox saves go through Microsoft's cloud storage with the Xbox app's sign-in.</div></div>
"""),
    'ps5': page('PS5', f"""
<h1>PlayStation 5</h1>
<p class="sub">Your PS5 sends its save to this PC with its own Data Transfer feature. No jailbreak, nothing installed on the console.</p>
{steps(('ps5', 2))}
<h2>Decryption service</h2>
{row('person', 'GarlicSaves', 'Signed in')}
<h2>Your PS5</h2>
{row('ps5', 'PS5 at 192.168.1.20, system software 14.23', 'Paired', ('Search the network', ''), ('Use last PS5', ''))}
<h2>Move your save</h2>
{row('download', 'Copy your GTA VI saves to this PC', 'They&rsquo;re backed up, then decrypted so you can edit them.', ('Download saves', 'accent'))}
{row('edit', 'Edit your saves', 'Money, weapons, vehicles, teleport, player, cheats and more.', ('Edit saves', 'dim'))}
{row('upload', 'Put the edited save on your PS5', 'Your save is packed and checked before you change anything on the PS5.', ('Send back to PS5', 'dim'))}
"""),
    'xbox': page('Xbox', f"""
<h1>Xbox Series X|S</h1>
<p class="sub">Leonida Editor downloads your GTA VI cloud save through the Xbox app on this PC, and the console picks up the edited save the next time it syncs.</p>
<div class="note">{icon('warning', 18)}<div>Experimental. Players have used it on Xbox Series X|S, but it hasn't been fully tested yet. Keep the backups until you've checked your save loads.</div></div>
{steps(('xbox', 3))}
<h2>Account</h2>
{row('person', 'Player, connected to Grand Theft Auto VI', 'Leonida Editor never sees your password.', ('Open Xbox app', ''), ('Check account', ''))}
<h2>Saves</h2>
<table><tr><th>Slot</th><th>Mission</th><th>Completion</th><th>Saved</th></tr>
<tr><td>SARC0003</td><td>Story mission 14</td><td>41.5%</td><td>2026-12-13 11:48</td></tr>
<tr><td>SARC0002</td><td>Story mission 12</td><td>38%</td><td>2026-12-05 22:11</td></tr>
<tr><td>SARC0001</td><td>Story mission 9</td><td>31.2%</td><td>2026-11-19 20:06</td></tr></table>
{row('edit', 'Open the downloaded saves for editing', 'Then pick an edit page on the left: Saves, Weapons, Garage and more.', ('Edit saves', 'accent'))}
"""),
    'saves': page('Saves', f"""
<h1>Saves</h1>
<p class="sub">Change a value, then select Save edits. Nothing reaches your console until you send it back.</p>
<div class="split"><div class="list">
<div class="li sel">Story mission 14<small>Manual save, 2026-12-13 11:48</small></div>
<div class="li">Story mission 12<small>Manual save, 2026-12-05 22:11</small></div>
<div class="li">Autosave<small>Autosave, 2026-12-13 12:02</small></div></div>
<div><div style="font:600 20px/28px 'Segoe UI', Inter, sans-serif">Story mission 14</div><span class="cap">Manual save, 2026-12-13 11:48</span>
<h2>Money</h2>
<div class="val"><div>Bank<span class="cap">Up to 500,000</span></div><div class="box edit">500,000</div><div class="btn" style="min-width:64px">Max</div></div>
<div class="val"><div>Lucia's cash<span class="cap">Up to 20,000</span></div><div class="box">8,450</div><div class="btn" style="min-width:64px">Max</div></div>
<div class="val"><div>Jason's cash<span class="cap">Up to 20,000</span></div><div class="box">12,000</div><div class="btn" style="min-width:64px">Max</div></div>
<h2>Ammo</h2>
<div class="val"><div>Pistol ammo (Jason)<span class="cap">Up to 100</span></div><div class="box">36</div><div class="btn" style="min-width:64px">Max</div></div>
<div class="bar"><div class="btn">Undo all edits</div><div><div class="btn" style="min-width:88px">Discard</div><div class="btn accent">Save edits</div></div></div>
</div></div>
"""),
}


def main(out_dir):
    out = pathlib.Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    with sync_playwright() as p:
        browser = p.chromium.launch(executable_path='/usr/bin/google-chrome' if pathlib.Path('/usr/bin/google-chrome').exists() else None)
        tab = browser.new_page(viewport={'width': 1280, 'height': 800}, device_scale_factor=1.5)
        for name, html in SCREENS.items():
            tmp = out / f'.{name}.html'
            tmp.write_text(html, 'utf-8')
            tab.goto(tmp.resolve().as_uri())
            tab.screenshot(path=str(out / f'screen-{name}.png'))
            tmp.unlink()
        browser.close()


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else 'docs/images')
