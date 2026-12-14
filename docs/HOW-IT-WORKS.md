# How saves are pulled, edited and sent back

This page explains, for each platform, where your save travels, what is sent to whom, and what keeps it safe. If you
only want to use the app, the [README](../README.md) steps are enough.

## The short version

| | PS5 | Xbox Series X\|S |
|---|---|---|
| How the save reaches the PC | The PS5's own **Data Transfer** feature, over your home network | **Xbox cloud storage**, with the account you're signed in to in the Xbox app |
| Who decrypts it | **GarlicSaves**, an online service, with your own GarlicSaves sign-in | The app, on your PC (the game's save container is read locally) |
| What leaves your PC | The save and your PSN account ID, to GarlicSaves only | The save, to Microsoft's Xbox cloud storage only |
| How it goes back | Data Transfer again, from the PC to the PS5 | Uploaded back to Xbox cloud storage; the console syncs it next time GTA VI starts |
| Backup | Every original is kept before any change | Same |
| Passwords the app sees | None | None |

The app has no server of its own and collects nothing. There is no account, no telemetry and no crash reporting. The
only request it makes for itself is the optional update check (Settings → Updates), which asks GitHub's public API for
the latest release and sends nothing about you.

## Inside the app

Leonida Editor has two parts that run on your PC:

1. **The window you see** (C#, WPF). It never edits a save byte itself.
2. **The save engine** (Python, shipped inside the app). It reads saves, applies edits and talks to the console or
   cloud.

They talk over a local connection that nothing else can use:

- The engine listens on `127.0.0.1` only (your own PC, never the network), on a port Windows picks at random.
- Every start makes a new 256-bit secret, kept only in memory. The engine refuses any request that doesn't carry it,
  so other programs and other Windows users can't drive it.
- The engine runs with a cleaned environment, so nothing outside the install folder can slip code into it. Windows
  closes it (and anything it started) when the app closes, even after a crash.
- The app never asks for administrator rights. It installs to your user folder and keeps its data in
  `%LOCALAPPDATA%\LeonidaEditor`.

The full list, with what each measure protects against, is in [SECURITY-MODEL.md](SECURITY-MODEL.md).

## PS5

### 1. Pairing

The PS5 has a built-in **Data Transfer** feature for moving data between consoles. The app appears to the PS5 as a
transfer target on your home network:

- The PS5 searches with a broadcast on **UDP 1006**, then connects on **TCP 1004** (commands) and **TCP 1005** (data).
- The PC and the PS5 must be on the same network. Guest Wi-Fi often blocks this ("client isolation").
- Windows Firewall must allow those ports **on Private networks only**. If they're blocked, the Pair step offers a
  button; Windows asks your permission (UAC) and only those two rules are added, limited to your local subnet. The app
  never asks you to paste a command.

You confirm the pairing on the PS5. The app learns only the console's name and its address on your network.

### 2. Pulling the save

1. On the PS5 you choose what to send. The saves arrive on the PC **encrypted**: GTA VI encrypts its saves with keys
   that only the PS5 holds.
2. The app sends each encrypted save to **GarlicSaves**, an online service that decrypts PS5 saves. GarlicSaves needs
   your own GarlicSaves sign-in (done once in your browser) and your **PSN account ID**, because PS5 saves are tied to
   the account that made them.
3. The decrypted save comes back and is stored in your data folder. The encrypted original is kept untouched as a
   backup.

Your PSN password is never asked for or sent. The GarlicSaves sign-in key is stored in your data folder in a file only
your Windows account can read, and is sent to GarlicSaves only.

### 3. Editing

Edits are applied to a fresh copy of the **original** save every time, never on top of an earlier edit, so removing a
change (the Saves page lets you remove a whole area such as Cheats) really removes it.

### 4. Sending back

1. The edited save goes to GarlicSaves to be encrypted again for your PSN account.
2. The PS5 pulls it with Data Transfer, the same way as before, and overwrites the save slot you chose.

If anything fails, the original stays in your data folder. **Restore original** puts it back.

## Xbox Series X|S

GTA VI isn't on PC, so its Xbox saves never sync to the PC on their own. The app reaches them through **Xbox cloud
storage**, the same service your console syncs with.

### 1. Signing in

The app doesn't have its own Microsoft sign-in, and never sees your password. It uses the **Xbox app for Windows**:

- A small helper script runs inside your own Windows account and asks the Xbox app to sign requests for the account
  already signed in there. The Xbox app's credentials never leave it.
- The helper only signs three kinds of request: this account's play history, GTA VI's own title entry, and GTA VI's
  cloud storage. It quits when the app closes, or after a minute if unused.
- You confirm the account (gamertag) before anything is downloaded.

### 2. Pulling the save

1. The app lists GTA VI's saves in your cloud storage and downloads the ones you pick from Microsoft
   (`titlestorage.xboxlive.com`).
2. Xbox saves use the game's own container format. The app opens it **on your PC**; no other service sees the save.
3. The download is kept as a backup before any change.

### 3. Sending back

1. The edited save is packed back into the game's container format and uploaded to the same place in your cloud
   storage.
2. Start GTA VI on the console. It syncs from the cloud and loads the edited save.

Close GTA VI on the console before uploading, or it may sync its own copy over yours.

## Your data on the PC

Everything lives in `%LOCALAPPDATA%\LeonidaEditor` (Settings → Your data → Open folder):

| Folder or file | What it holds | Sensitive? |
|---|---|---|
| `engine-data` | Downloaded saves, backups, edits, the PS5 pairing, the GarlicSaves sign-in key | **Yes.** Don't share it. |
| `logs` | What the app and engine did | The secret is scrubbed out. **Copy diagnostics** also removes IP addresses, account numbers, tokens and your Windows name. |
| `settings.json` | Theme, update check, experimental edits | No |

Uninstalling leaves this folder so you don't lose backups. Delete it yourself to remove everything.

## macOS and Linux

The engine already runs on macOS and Linux; only the window is Windows-only today (WPF). The plan for those builds:

- **PS5:** works the same way. macOS asks for **Local Network** permission and may need a firewall exception for the
  same ports; Linux needs the same ports open on the local subnet.
- **Xbox:** depends on the Xbox app for Windows to sign requests, so Xbox cloud saves stay **Windows-only**. A macOS
  or Linux build would offer PS5 only, or ask you to copy an Xbox save from a Windows PC.
- Security is the same: loopback only, a per-start secret, no administrator rights, data in the user's own folder
  (`~/Library/Application Support/LeonidaEditor` or `~/.local/share/LeonidaEditor`).

## What can still go wrong

- A save edit the game doesn't accept. Backups are made first; edits marked experimental can break a save.
- GarlicSaves being busy or down (PS5 only). The app waits in its queue and tells you.
- Account action from Sony or Microsoft if an edited character goes online. Use story mode only.
- A PC that's already compromised. Nothing an app does can fix that.

Found a security problem? See [SECURITY.md](../SECURITY.md).
