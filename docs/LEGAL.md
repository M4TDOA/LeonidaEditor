# Legal guide

What you need to know to publish Leonida Editor on GitHub now, and on macOS and Linux later. It explains the
obligations this project has and the risks it carries, and how the project meets them.

> **This isn't legal advice.** It was written to help a maintainer understand the rules, not by a lawyer. For a
> specific question (a takedown notice, money, a company name), talk to a lawyer. In Quebec, the
> [Barreau du Québec referral service](https://www.barreau.qc.ca/) and university legal clinics can help at low cost.

## 1. The licence: GPL-3.0

Leonida Editor ships a save engine licensed under the GNU General Public License version 3, so Leonida Editor as a
whole is distributed under the GPL-3.0 too (see [LICENSE](../LICENSE)).

| You may | You must |
|---|---|
| Publish, change and rename the app | Keep it under the GPL-3.0: no closed-source versions |
| Charge money for copies (not recommended, see section 5) | Give everyone who gets the app its complete source code, under the same licence |
| Use your own name, logo and branding | Keep the licence text (`LICENSE.txt` ships next to the app) and all existing copyright notices |
|  | Show "Appropriate Legal Notices" in the app: copyright, no warranty, licence (Settings → Legal) |
|  | Mark your changes as yours (this README, NOTICE.md, `engine/MODIFIED.md` and git history do this) |

**Source code with every release.** The GPL requires the "Corresponding Source" for every binary. Each GitHub
release is built from a tagged commit of this repository, and the engine is pinned as a git submodule, so the tag is
the exact source. Never delete a release tag while its download is still offered.

## 2. The engine's additional terms (the only required mentions)

The engine's NOTICE file adds four terms under section 7 of the GPL. They are why its author's name appears at all,
and they fix exactly where:

| Term | What it requires | Where Leonida Editor meets it |
|---|---|---|
| 1. Attribution | One exact line, unchanged and visible, in the README and in the app's legal notices; keep the NOTICE file | README "Credits and licence"; Settings → Legal; `engine/NOTICE` ships in every build |
| 2. Modified version | Say clearly, in the README and in the app, that it's a modified version and not the official one, and not supported by the engine's author | The sentence right under the attribution line, in both places |
| 3. Money | Never use the engine's or its author's name to ask for money; don't redirect the engine's support links | No donation links at all |
| 4. Name and logo | A distributed modified version must use a different name and logo | "Leonida Editor" and an original icon |

The required line is, word for word:

> Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)

**That is the minimum, and the project keeps to it.** The name appears only in: that line and the modified-version
sentence (README, Settings → Legal, release notes), NOTICE.md and `engine/MODIFIED.md` (licence notices), and
technical identifiers the engine needs to run (the submodule URL, `SAVEGARAGE_*` environment variables, the token
header name, the original strings `tools/brand_engine.py` replaces). Every other screen, document and comment says
"the engine". Removing the required lines would break the licence and let the author file a takedown, so they stay.

The engine's NOTICE also *asks* (it's not a licence term) for a link to the author's support page next to the
attribution. Leonida Editor doesn't include it; that's allowed.

**No engine screen in the app.** Every screen is Leonida Editor's own. The engine's web page isn't shipped: the
build copies only its Python code, the PS5 transfer code and two data files it reads (teleport places and ground
heights). `tools/brand_engine.py` changes one thing in the engine: the name the PS5's Data Transfer screen shows
becomes "Leonida Editor" (term 4). It writes `engine/MODIFIED.md` with the change and the date (GPL section 5a). If an
engine update moves that line, the build stops with a clear message.

## 3. Game, console and service names

- **Grand Theft Auto, GTA VI and Leonida** belong to Take-Two Interactive (Rockstar Games). Using them to *describe*
  what the app works with ("save editor for GTA VI") is generally accepted as nominative use. The app name contains
  "Leonida", a place name from the game: that's a choice with some risk, because a publisher can argue it suggests an
  official product. If Take-Two ever objects to the name, rename the app rather than argue.
- **PlayStation, PS5 and Xbox** belong to Sony and Microsoft. The app names them in text only. Their **logos** are
  not used, and shouldn't be: both companies license their logos only to approved partners.
- **No game artwork in your own files.** The icon, screenshots and README images are original or show this app only.
  The engine's web folder holds GTA VI artwork that the engine marks as Rockstar's and *not* covered by the GPL
  (`engine/ui/art`, see the engine's NOTICE). Leonida Editor's builds leave the whole web folder out, so none of it ships.
- **Disclaimers** in Settings → Legal and the README state the app isn't made or endorsed by any of these companies.

## 4. Editing saves, encryption and the law

Two different questions:

**Copyright and anti-circumvention.** Game saves are encrypted. Laws in Canada and the United States restrict breaking
"technological protection measures":

- **Canada:** section 41.1 of the *Copyright Act* prohibits circumventing such measures and providing tools for it.
  Section 41.12 makes exceptions for **interoperability**; it was widened in November 2024 (Bill C-294, S.C. 2024,
  c. 27) to cover making a program or a device interoperable with other programs, devices or components. Whether a
  save editor fits that exception has not been decided by a court.
- **United States:** the DMCA (17 U.S.C. § 1201) has similar rules and a narrower interoperability exception.
- How this app works matters: on **PS5**, decryption and encryption are done by GarlicSaves, a separate online
  service, not by this app. On **Xbox**, the engine reads the save container with keys that are published for the
  game format. Either way, this is the main legal grey area for save editors.

**Terms of service.** Using the app may break the terms of the game, PlayStation Network or Xbox network, which can
lead to account action (not a crime, but real). Keep it to **story mode**; edited characters must never go online.
The app says so; users accept the risk.

**What publishers have done.** Take-Two has sent cease-and-desist letters and filed lawsuits over GTA mods and tools,
particularly where online play, paid features or reverse-engineered game code were involved. Rockstar has said it generally won't act
against **single-player, non-commercial** PC mods that respect others' IP. That statement is about PC mods, not
console save editors, and isn't a licence.

## 5. Keep it non-commercial

The lowest-risk way to publish:

- No price, no paid features, no ads, no paywalled builds.
- If you add a donation link, make it clearly for your own work, never with the engine's or its author's name (term 3).
- No GTA VI artwork, logos or leaked material in the repository, releases or social posts.
- Nothing for GTA Online: no online currency, unlocks or anything that affects other players.

## 6. Privacy

The app collects nothing and has no server. What leaves the PC goes straight to the services the user chooses:
the save and PSN account ID to GarlicSaves (PS5), and saves to Microsoft's Xbox cloud storage (Xbox). The README says
this. If you ever add telemetry, crash reporting or accounts, you'll need a privacy policy and consent first
(Quebec's Law 25 and Canada's PIPEDA apply to you as a Quebec developer).

## 7. If you get a takedown notice

GitHub processes DMCA notices by disabling the repository or files named in them.

1. Don't panic, and don't delete history in a hurry. Read exactly what is claimed.
2. If it's about something you can remove (artwork, a name), remove it and say so.
3. If it's from the engine's author about the licence terms, fix the attribution or naming they point to.
4. If you think it's wrong, GitHub allows a counter-notice, which is a legal statement. Talk to a lawyer first.

## 8. macOS and Linux releases

The same rules apply on every platform: GPL source for each binary, the attribution and modified-version notices in
the app's legal screen, original name and icon. Platform-specific points:

- **macOS:** to avoid Gatekeeper warnings, builds must be signed with an Apple Developer ID and notarized (Apple Developer Program, about US$99 per year). Apple's developer agreement allows GPL software distributed outside the Mac App Store. The Mac App Store itself has terms that conflict with the GPL; don't publish there.
- **Linux:** ship as AppImage, Flatpak or a tarball. Flathub reviews apps and may question game-related tools; a GitHub release is enough.
- **Xbox cloud saves** rely on the Windows Xbox app and stay Windows-only.

## 9. Release checklist

Before every release:

- [ ] Settings → Legal still shows the exact attribution line and the modified-version statement
- [ ] README "Credits and licence" unchanged in substance
- [ ] `engine/NOTICE` and `LICENSE` ship in the build (build.ps1 copies them)
- [ ] `engine/MODIFIED.md` is in the build (`tools/brand_engine.py` writes it)
- [ ] The release is built from a tag that stays published
- [ ] No game artwork, logos or leaked material added to this repository
- [ ] No price, paywall or donation request using the engine's or its author's name
- [ ] The engine submodule update was reviewed (its NOTICE terms can change between versions)
