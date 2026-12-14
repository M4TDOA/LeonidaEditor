# Troubleshooting and FAQ

## The app

**Windows says "Windows protected your PC".**
Releases aren't code-signed yet. Select **More info → Run anyway**. Check the file's SHA-256 against `SHA256SUMS.txt` on the release page if you want to be sure it's the real one.

**"The editing engine isn't running".**
Select **Try again**. If it keeps happening, reinstall, then open **Settings → Logs → Open folder** and attach `engine.log` to a [bug report](https://github.com/M4TDOA/LeonidaEditor/issues/new/choose).

**"Leonida Editor is already open".**
Only one copy runs at a time. Look for it on the taskbar.

## PS5

**No PS5 found.**
Wake the PS5 (not rest mode), check both are on the same router, then enter the PS5's IP address by hand. Guest or "isolated" Wi-Fi networks block devices from seeing each other.

**The transfer never starts.**
Allow Python through Windows Firewall on **private** networks (Windows Security → Firewall & network protection → Allow an app through firewall). Make sure your network is set to *Private* in Windows settings.

**"Another program is using the PS5 transfer ports".**
Close other save tools or anything using TCP 1004-1005 or UDP 1006, then try again.

**GarlicSaves is busy.**
The app waits in GarlicSaves' queue on its own. If it gives up, try again in a few minutes.

## Xbox

**"GTA VI wasn't found on this Xbox account".**
The Xbox app is signed in with another account. Select **Open Xbox app**, switch accounts, then **Check account**.

**The console doesn't show my edited save.**
Fully close GTA VI before sending, then restart the console so it syncs. If it still loads the old save, use **Undo last send** and try again.

**"Xbox cloud saves need Windows with the Xbox app installed".**
Install the Xbox app from the Microsoft Store and sign in.

## FAQ

**Is it free?** Yes, and open source under the GPL-3.0.

**Can I get banned?** Edits are for story mode. Online play is a different system; never take an edited character online. Console and game terms of service apply to you; see [LEGAL.md](../LEGAL.md).

**Does it work on PC (Steam/Epic) saves?** Not yet: this release is for PS5 and Xbox Series X|S saves.

**macOS or Linux?** Planned. See the [roadmap](../ROADMAP.md).

**Where are my backups?** `%LOCALAPPDATA%\LeonidaEditor\engine-data`, or **Settings → Downloads and backups → Open folder**.
