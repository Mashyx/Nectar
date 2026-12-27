Nectar for macOS
================

Install
1. Drag Nectar.app to your Applications folder.
2. Open Terminal (Applications > Utilities) and run this command once:

       xattr -cr /Applications/Nectar.app

3. Open Nectar from your Applications folder.

Why the command is needed
Nectar is not notarized by Apple, so macOS blocks it after downloading and may say
that the app is "damaged". The command removes the download mark from Nectar, which
lets it open. Only do this if you got Nectar from a source you trust.

Update
Close Nectar, drag the new Nectar.app to Applications, choose Replace, and run the
command from step 2 again. Your settings and bingo boards are kept.

Uninstall
Move Nectar.app to the Trash. Your data is in
~/Library/Application Support/Nectar; delete that folder too if you want it gone.

Which download do I need?
Apple menu > About This Mac. "Apple M..." chip: macos-arm64. Intel processor: macos-x64.
