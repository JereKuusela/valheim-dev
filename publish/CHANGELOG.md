- v1.120
  - Fixes location IDs working without Expand World Data mod (which removes invalid locations).

- v1.119
  - Fixes location and vegetation ID sync issues (shared code with UW and EWD). Thanks JPValheim!

- v1.118
  - Adds new setting "Autocomplete equals" to select if autocomplete shows equal signs when value is needed. Thanks Zeall!!
  - Adds support for specifying which keys to setting "Disable debug mode keys". Thanks Zeall!
  - Adds new setting "Kill and remove exclusions" to replace "Kill destroys spawners" setting. Supports more detailed control over kill and remove commands. Thanks Zeall!
  - Adds support for modifying permission groups to permission commands. Thanks Zeall!
  - Fixes broadcast and message autocomplete showing no options after typing <. Thanks Zeall!
  - Fixes auto complete not fully working for commands that wrapped other commands.
  - Fixes `server` not showing the result of multiple commands or `search_component location`. Thanks Zeall!
  - Fixes character `yes` not overriding group `no` for commands in permissions. Thanks Zeall!
  - Fixes many server side commands not working for non-admins even when allowed in permissions. Thanks Zeall!
  - Fixes a mistake in permissions.yaml, alias.yaml or binds.yaml erasing loaded data. Thanks Zeall!
  - Fixes Automatic god mode turning on too late to prevent instant death when joining a server. Thanks Zeall!
  - Fixes the mouse cursor jumping to the screen center while the console is open. Thanks Zeall!
  - Fixes permission groups not being case insensitive. Thanks Zeall!
  - Fixes blueprint locations not showing in autocomplete. Thanks JPValheim!
  - Improves permission system to apply admin status to all admin checks (previously only affected this mod). Thanks Zeall!
  - Improves permission system to apply admin status changes immediately. Thanks Zeall!

- v1.117
  - Fixed for the new update.

- v1.116
  - Adds mouse scrolling and scroll bar to the console window. Thanks Zeall!
  - Adds pin type to `resetpins` commands for specifying which pins to reset. Thanks Zeall!
  - Adds support for showing better autocomplete automatically for vanilla commands. Thanks Zeall!
  - Adds better autocomplete for `setkey`, `removekey` and `setworldmodifier` commands. Thanks Zeall!
  - Changes "Automatic item pick up" setting to not do anything by default.
  - Fixes `find` and `move_spawn` commands not using player position as default on single player. Thanks Zeall!
  - Fixes wildcard matching dropping last character from search input. Thanks Zeall!
  - Fixes key binds executing while in password dialog. Thanks Zeall!
  - Fixes autocomplete cache not always resetting when modifying the entries. Thanks Zeall!
  - Fixes the new setting to properly disable the `help` command. Thanks Zeall!
  - Fixes command descriptions showing for unavailable commands. Thanks Zeall!

- v1.115
  - Adds new setting to disabled `help` command.
  - Fixes alternative biome text using wrong coordinate.

- v1.114
  - Adds alternative biome to minimap texts.
  - Fixes bind system trying to execute invalid or missing commands (shows warning when this occurs).
  - Fixes some commands not working on single player if automatic devcommands was not enabled. Thanks kmatsumari!

- v1.113
  - Removes pointless error about "Unable to find the peer to set private position."
