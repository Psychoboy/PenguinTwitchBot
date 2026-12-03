# Fish & Shop Management

The Fishing Game Manager gives broadcasters complete control over the fish species, shop inventory, game settings, and player data in the channel's fishing mini-game.

---

## Fish Types Catalog

Under the **Fish Types** tab:
- **Species Parameters**: Configure species name, rarity tier, base weight (kg), base gold payout, and category tags (e.g., *Freshwater*, *Deep Sea*, *Reef*).
- **Rarity Tiers**: Common, Uncommon, Rare, Epic, Legendary, and Mythic. Rarity determines baseline encounter likelihood and gold scaling.
- **Images**: Assign custom artwork for each species. Uploaded images are automatically processed into optimized WebP formats.
- **Active Toggle**: Enable or disable specific fish types to rotate seasonal catches or retire event-exclusive species.

---

## Equipment & Shop Items

Under the **Shop Items** tab, define gear that viewers can purchase with their earned fishing gold:
- **Equipment Slots**: Rod, Reel, Line, Lure, Bait, Hook, Tackle Box, Net, and Special items. Viewers can equip one item per slot (plus permanent passive bonuses).
- **Boost Types**:
  - *General Rarity Boost*: Increases odds of encountering higher rarity tiers (Uncommon+).
  - *Star Boost*: Improves the chance of catching 2-star and 3-star trophy quality fish.
  - *Weight Boost*: Increases the caught fish's physical weight, maximizing leaderboard scores.
  - *Specific Fish / Category Boost*: Targets specific species or families (e.g., Sharks or Salmon).
- **Consumables vs. Permanent Gear**: Items can be permanent equipment (unlimited uses) or consumables with limited uses (such as bait).
- **Generate Defaults**: Click *Generate Default Items* to populate a pre-balanced progression roster of starter rods, lines, and lures.

---

## Overlay & Frenzy

Under the **Overlay & Frenzy** tab, manage OBS visuals, audio, and live frenzy events:
- **Overlay Live Preview & Frenzy Control**: Open the Fishing or Tournament overlays, fire simulated test catches/accidents without touching player data, and start or stop a timed **Fishing Frenzy / Hotspot** event.
- **Overlay Display, Animation & Audio**: Configure **Display Duration (ms)**, LurkBait cast animation timing, overlay sound effects, custom fish volume, and global audio overrides (per-fish audio files in `/fishes/` still override global sounds).
- **Overlay Banner & Reminder Visibility**: Choose whether the Frenzy pill and Tournament Standings stay always visible, show only on casts, or pop up on periodic reminders during long events.

---

## Rewards & Automation

Under the **Rewards & Automation** tab:
- Configure built-in multi-point catch reward rules (Gold-Scaled, Flat, or Weight-Scaled) with optional rarity and category filters, plus quick-add presets.

---

## Settings

Under the **Settings** tab, configure core gameplay, cooldowns, chat announcements, and economy rules:
- **General & Boost Mode**: Toggle Fishing on/off, require the stream to be live (**Online Only**), and configure Boost Mode with a custom rarity multiplier.
- **Cooldowns & Chat**:
  - **Built-in `!fish` Default Command**: Single chat casts are built in as a Default Command (renameable under **Commands -> Default Commands**). If you previously set up a custom `!fish` Action Command, disable or remove it so chat casts do not fire twice. Multi-casts and Channel Point rewards continue to use the `Fishing` sub-action.
  - **Normal Cooldown (sec)** and **Tournament Cooldown (sec)**: Per-user cooldowns shared across the `!fish` Default Command and the web **Cast Line** button. When set above `0`, they automatically override the `!fish` Default Command's own cooldown (multi-casts and Channel Point redemptions bypass). When a tournament starts with a shorter cooldown, any active normal cooldown is shortened to match.
  - **Chat Announcements**: Toggle **Announce Cooldown in Chat**, **Announce Tournament Lead Changes**, and **Announce Tournament Final Countdowns**.
- **Equipment Failure & Accident Chances**: Configure per-attempt probabilities for Line Snap, Rod Snap, Reel Jam, Tackle Box Lost, and Net Break.
- **Item Repair System**: Set the global **Repair Cost Multiplier** (`0` disables repairs).
- **Rarity Thresholds**: Define the `BaseGold` cutoffs for Uncommon through Mythical and sync all fish rarities.
- **Danger Zone**: Permanently reset all player catches, gold, and purchased items while keeping fish types and shop items intact.

---

## Player Management

Under the **Player Management** tab, view individual player profiles, gold balances, equipped loadouts, and catch histories. Admins can grant or deduct gold and items directly.

