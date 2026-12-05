clube playtest for macOS
========================

This build isn't signed by Apple, so macOS blocks it until you do the steps
below once. They take about a minute.

1. Unzip
   Double-click the zip. You'll get clube.app. Drag it somewhere easy to
   find, such as your Desktop.

2. Open Terminal
   Applications > Utilities > Terminal, or press Cmd+Space and type
   "Terminal".

3. Run these two commands
   Type the start of each command, then drag clube.app from Finder into the
   Terminal window (that fills in its path), then press Return.
   If clube.app is on your Desktop you can paste them as they are:

     xattr -cr ~/Desktop/clube.app

     chmod +x ~/Desktop/clube.app/Contents/MacOS/*

   - The first removes the "downloaded from the internet" flag. Without it,
     macOS says the app "is damaged" or "can't be opened".
   - The second makes the game runnable again. The zip was made on Windows,
     which drops that setting.

4. Double-click clube.app

5. If macOS still blocks it ("Apple could not verify...")
   Open System Settings > Privacy & Security, scroll down to the message
   about clube, and click Open Anyway. Then open the app again and confirm.
   (Right-click > Open no longer gets past this on recent macOS.)

The first launch may take a few seconds longer than later ones. The game
runs on both Intel and Apple silicon Macs.

If anything looks wrong (pink or missing textures, a crash, very low frame
rate), please send a screenshot and your Mac model.
