# Run upgrades

The catalog in `Assets/Resources/Upgrades/PurgatoryUpgrades.json` contains the 43 definitions extracted from **Purgatory Upgrades.xlsx**, including original descriptions, rarity, prerequisites and source row numbers. The workbook is not modified.

For this iteration only the six starter perks without prerequisites are offered. The first cleared wave shows all six as a numbered triangle of diamond icons at the top center. Clicking an icon previews it with a white border; Select confirms the perk. The detail view has the name at upper right, tier at upper left, description below the name and icon at lower left. Keys 1–6 browse, Enter selects and Backspace blocks. Each later offer omits acquired and blocked perks. One Block is allowed per round, independently of the perk choice. Blocking removes the option immediately and for the rest of the run, including from timeout rolls; the allowance resets next round and the ban list resets next game. There is one choice per cleared wave. If the 50-second intermission expires, one of that round's available options is granted at random. A confirmed choice dismisses the local selection UI and timer. Solo advances immediately; co-op advances once every player has selected (or has no available options), with the existing 50-second automatic-choice deadline as fallback. Map-change fades finish before enemies from the next wave begin. An exhausted pool grants no duplicate perk and does not delay the next wave.

| Starter perk | Effect |
| --- | --- |
| Vitality | +25 maximum health and +25 current health, without reviving a dead player. |
| Power | +2 damage to M1, M2 and lunge attacks, before critical multipliers. |
| Force | +2 M2 damage and stronger M2 knockback. |
| Range | Greater M1 target radius and +2 lunge damage. |
| Agility | Faster movement. |
| Precision | Replaces the original critical rolls with a 20% chance of dealing 20% extra damage. |

Values not specified by the workbook are balanced on **Wave System → Run Upgrade Controller** in SampleScene: movement speed bonus 1, M1 range bonus 0.75, baseline slam knockback 0.6 and Force's extra knockback 1. Damage and health amounts follow the workbook. These are design parameters, not player settings.

Upgrades belong to the current run and reset when starting a new game. Settings and keybind persistence are unaffected.

Co-op offers and selections are validated by the host. Each player has their own acquired perks. Choice requests and authoritative state are retransmitted until confirmed; the host also resolves timeout choices. Damage calculations carry the attacking player's perk state, including M2 waves and lunges.

Special-slot upgrades are recorded separately from acquisition history. Selecting another special replaces `ActiveSpecial`; `Has(oldSpecial)` then returns false. Previous specials remain in acquisition history for prerequisites but are not active. The special upgrades and the other prerequisite-gated perks are not offered or given gameplay effects in this starter-only iteration.

Icon textures are referenced from Assets/Images/Upgrades (Assets/Imagens/Upgrades is also supported). Missing icons are hidden without removing the perk. After adding new images, run Tools → Purgatory → Refresh Upgrade Icons to rebuild the icon reference library.

## Inspector appearance configuration

Open **Tools → Purgatory → Upgrade UI Settings**, or select Assets/Resources/Upgrades/UpgradeUISettings.asset. Choose an entry in **Upgrade details** to edit its visible name, tier label, description, image and optional custom diamond color. Gameplay IDs are read-only and display edits do not alter effects or prerequisites.

The remaining foldouts edit the detail screen, diamond borders and defaults, Select/Block colors (including disabled states), text/font sizes, layout/spacing and UI labels. The alpha channel of each color controls transparency. The asset starts with the previous appearance and all 43 catalog entries; the existing starter-only offer pool remains unchanged.

Changes in the Inspector update the open UI in Play Mode, including while paused, without resetting the current offer or focus. Save project changes normally to retain this design configuration. Images assigned here override the initial icon library; clearing an image deliberately hides it.
