# Changelog

## 0.1.0

The first version. TRKS Core is the shared base of all TRKS mods and adds nothing to the world by itself.

- New: admins can change the settings of all TRKS mods in the game with `/op-trks {mod} {setting} {value}`, for example `/op-trks essentials MaxHomes 3`. Wrong values are refused, and the answer says if a restart is needed.
- New: one start message, one chat message, one update check and one popup for all TRKS mods.
- New: `trkscore.json` holds the settings for messages and updates, once for all TRKS mods. At the first start your old values are taken over.
- New: `/op-trks updates on` and `off` switch the search for updates.
- New: `/op-trks reload core` reads the settings again without a restart.
- New: other mods can use commands, texts, settings, safe teleports and more. The guide is on GitHub.
- TRKS mods from before TRKS Core keep running next to it.
