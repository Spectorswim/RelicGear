# Relic Gear

**Upgrade Your Old Gear.**

A client-side Valheim mod that lets you keep upgrading armor, weapons and shields beyond their vanilla limit
(+4 for armor and weapons, +3 for shields), so a favourite piece of gear stays useful in every biome instead of
being replaced by the next tier.

## How it works

At a normal workbench or forge the *Upgrade* tab offers extra steps once an item has reached its vanilla maximum.
One step raises the item's quality by as many levels as it takes to match the strength of the **next tier of the
same kind of item**, and costs about what that next tier costs to make:

- **Armor** climbs from set to set (for example Leather → Troll → Root → Fenris → Lox → ...), matching the total
  armor of the next set. Light, mage and heavy lines are separate.
- **Weapons** climb the ladder of their class (one-handed and two-handed swords, axes, maces, sledges, spears,
  atgeirs, knives, bows, crossbows, fists) by effective damage. Poison and spirit damage and gem bonuses are not
  counted and stay as they are. Every class has a rung in every biome, so a weapon can be upgraded all the way up.
- **Shields** climb by block power in three classes: round, tower and buckler.

Examples of how far gear can go: Leather armor +20, Bronze armor +22, Bronze sword +30, Flint axe +39,
Wood shield +24. Each step is shown in the upgrade panel exactly like a vanilla upgrade ("upgrade quality to N"),
with the real target quality and the real stats in the preview.

### Cost

A step costs the recipe of the next tier (crafting plus upgrades to the vanilla maximum), scaled to the size of the
step. Only materials you can farm are charged: trophies, molds, chains and boss or quest drops are not. The crafting
station level stays the one the item needed for its last vanilla level. The step is computed from the item's real
stats, so an item that is already partly upgraded only pays for the missing levels.

### Not covered

Magic (staves and other Galdr Table items) is not changed: staves differ too much in how they deal damage
(projectile count, area effects, summons, Eitr cost) to be compared fairly across biomes, so they keep their
vanilla upgrade limit.

## Safe to remove

Relic Gear follows the same principle as the game's own Forge of Potential: an upgrade only raises the item's
**quality level**. The mod adds no custom items, prefabs or save data. If you remove it, your gear stays exactly as it
is: a legitimate vanilla item, just upgraded further than usual. You will not be able to continue past the vanilla
limit at a normal workbench or forge without the mod.

The mod is **client-side only**: other players and the server do not need it.

## Compatibility

- Valheim 1.0 (tested on l-1.0.30), BepInEx 5, Jötunn 2.30.
- At the Forge of Potential the mod does nothing and the game works as usual.
- Not tested together with other mods that change recipes or maximum item quality.

## Installation

Install BepInEx and Jötunn, then put `RelicGear.dll` into `BepInEx/plugins/`.

## Console command

`setquality <n>` (needs `devcommands`): sets the quality of the item in the top-left inventory slot. A test helper;
normal play does not need it.

## Building

Set the Valheim installation path in `Environment.props`, then:

```
dotnet build RelicGear.sln
```

## Credits

- Built with [Jötunn](https://github.com/Valheim-Modding/Jotunn) by the Valheim-Modding team (MIT license).
- The project structure is based on the [JotunnModStub](https://github.com/Valheim-Modding/JotunnModStub) template
  (MIT No Attribution, Valheim Modding Community).
- Not affiliated with Iron Gate AB. Valheim is a trademark of Iron Gate AB.

## License

MIT, see `LICENSE`. Use it freely, but please keep the copyright notice (credit Spectorswim).
