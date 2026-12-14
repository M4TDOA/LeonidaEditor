# Edit a PS5 save

Your PS5 sends its GTA VI save to your PC over your home network with its own **Data Transfer** feature. Nothing is
installed on the console and no jailbreak is needed.

<img src="../images/screen-ps5.png" alt="The PS5 screen: the four steps at the top, GarlicSaves sign-in, the PS5 found on the network, and buttons to download, edit and send back." width="720">

*Screens shown with sample data.*

## Before you start

- The PC and the PS5 are on the **same home network** (same router; Wi-Fi or cable both work).
- You have a free **GarlicSaves** account. GarlicSaves decrypts the save so it can be edited, and encrypts it again for your account.
- Close GTA VI on the PS5.

## 1. Connect

1. Open Leonida Editor and select **PS5** on the left.
2. Under **Decryption service**, select **Sign in**. A code appears. Select **Open sign-in page**, sign in to GarlicSaves and enter the code.
3. Under **Your PS5**, select **Search the network**, then **Use this PS5** next to your console.
   If nothing is found, find the PS5's IP address under *Settings > Network > Connection Status > View Connection Status* on the PS5, type it under **Or enter its IP address**, and select **Use this address**.

## 2. Download

1. Select **Pair**. On the PS5, open *Settings > System > System Software > Data Transfer* when the app asks. Pairing happens once per console and system software version.
2. Select **Download saves**. Keep Data Transfer open on the PS5 until the progress bar finishes.

The first time, Windows Firewall asks about **Python**. Select **Allow** for **private networks**. The PS5 needs to reach
your PC on TCP ports 1004 and 1005 and UDP port 1006.

## 3. Edit

Select **Edit saves**, or **Saves** on the left. See [Edit your save](editing.md).

## 4. Send back

Select **Send back to PS5**. Four short steps open below it:

1. **Get your save ready.** Your edited save is packed on your PC first. Keep the save on your PS5 for now.
2. **Read this first.** Tick the box once the app says your save is ready.
3. **Delete the GTA VI save on your PS5, now:** Settings › Saved Data and Game/App Settings › Saved Data (PS5) ›
   Upload or Delete from Console Storage › Delete › Grand Theft Auto VI. Then tick **I deleted the GTA VI save on my PS5**.
4. **Send it.** Select **Send save to PS5**. On the PS5, open Settings › System › System Software › Data Transfer,
   pick **Leonida Editor**, and choose **Start Transfer**.

Then start GTA VI and load the save to check it.

The app only shows step 3 once your save is packed, your backup is checked and GarlicSaves is ready, so you never
delete a save before the new one can go on. If sending fails, your save is still on your PC: send it again.

**If sending doesn't work**, open that section under the steps: you can send over IPv4, over your PC's main IPv6
address (some PS5 Pro), or try replacing the save without deleting it (experimental).

Your original saves stay backed up on your PC. **Undo all edits** puts every save back the way it was downloaded.
