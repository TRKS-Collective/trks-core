# Changelog

## 0.2.0

- New: one window for all TRKS mods, with `Keypad 0` or `/trks`. It shows which TRKS mods run on the server and leads to their windows. You need TRKS Core in your own game for it.
- New: admins change the settings of all TRKS mods in this window, with switches and fields instead of commands. Wrong values are refused, and it says if a restart is needed.
- New: admins find a tab "Rights" for every mod in this window. It lists all its commands, also the ones for admins, with the players who may use them, and what you can change about it is at the top.
- New: the tab "Items" shows all items and blocks of a mod with a picture and the code for `/giveitem`. One click copies it.
- New: all windows of the TRKS mods share one look of soft leather, with tabs by topic, short names and an explanation for everything.
- New: the windows of the game get this look too. That is only in your own game. Under "Just for you" in the TRKS window you switch it off or choose the colour: brown, dark or night blue.
- New: `/help trks {mod}` works like `/help {mod}`.
- Changed: `/op-trks {mod}` shows the own commands of a mod at the end, where you see them right away.

## 0.1.0

The first version. TRKS Core is the shared base of all TRKS mods and adds nothing to the world by itself.

- New: admins can change the settings of all TRKS mods in the game with `/op-trks {mod} {setting} {value}`, for example `/op-trks essentials MaxHomes 3`. Wrong values are refused, and the answer says if a restart is needed.
- New: one start message, one chat message, one update check and one popup for all TRKS mods.
- New: `trkscore.json` holds the settings for messages and updates, once for all TRKS mods. At the first start your old values are taken over.
- New: `/op-trks updates on` and `off` switch the search for updates.
- New: `/op-trks reload core` reads the settings again without a restart.
- New: when an admin changes something in a TRKS mod, a message in the chat says who changed what. `ChangeMessage` in `trkscore.json` decides who sees it: `all`, `admins` or `off`.
- New: the admin who switches on the test mode with `/op-trks debug on` loses no health, hunger or thirst until it is off again. That includes the thirst of the mod Hydrate or Diedrate.
- New: other mods can use commands, texts, settings, safe teleports and more. The guide is on GitHub.
- TRKS mods from before TRKS Core keep running next to it.
