# RTSSS cheat sheet

Quick lookup for adding content without touching the shared systems.

## Make a ring

1. Right-click in the Project window → **Create → Upgrades → Ring Upgrade**.
2. Add rows to **Stat Bonuses**:

| Field | What to pick |
|---|---|
| Applies To | `Hero`, `Companions` (pets, turrets, summons) or `All Friendly` |
| Only These Characters | Optional. Limits the bonus to the listed characters |
| Ability Slot | `All` (whole unit) or `Ability 1`–`Ability 4` |
| Stat | A stat name from the table below |
| Amount | How much to add. Negative values are penalties |

3. Add the ring to the **Upgrades** list on every Character asset that should be offered it. A ring that is not in a class's list never shows up for that class.

Rings name an ability *slot*, never one class's ability. Only artifacts are tied to a specific ability.

## Stat names

Type these exactly (lower case, underscores).

| Stat | Effect | Read by |
|---|---|---|
| `damage` | + damage | every ability |
| `range` | + range in tiles | every ability |
| `move_range` | + move range in tiles | movement |
| `max_health` | + max health, applied when the unit spawns | every unit |
| `crit_chance` | + critical chance in percent | abilities that can crit |
| `crit_damage` | + critical damage in percent | abilities that can crit |
| `pierce` | + targets an arrow passes through | Arrow Attack |
| `control_rounds` | + rounds a brain control lasts | Brain Control |
| `explosion_radius` | + blast radius in tiles | Bomb Attack |
| `jumps` | + chain lightning jumps | Chain Lightning |
| `bounce_range` | + bounce detection range in tiles | Chain Lightning |
| `stun_chance_percent` | + chain lightning stun chance (0–100) | Chain Lightning |
| `bomb_stun_bonus_chance` | + bomb stun chance (0–1) | Bomb Stun artifact |

Set by artifacts, not meant for rings: `bomb_stun_unlocked`, `bomb_stun_base_chance`, `bomb_stun_duration`, `explosion_knockback`, `melee_turret_heal_percent`, `melee_turret_damage_heal_percent`.

A new class can invent its own stat: type any new name into a ring, and read the same name in the ability with `GetUserStat(user, "my_stat")`. The built-in names are in `Assets/Scripts/Unit/StatKeys.cs`.

## Ability slots

Each ability asset has an **Ability Slot** field. A ring for "Ability 2" applies to whichever ability sits in slot 2 for the class being played.

| Rusty | Slot |
|---|---|
| Melee | 1 |
| Chain Lightning | 2 |
| Bomb | 3 |

## Make a status effect

**Create → Status Effects → Status Effect** (or **Damage Over Time**).

| Field | Meaning |
|---|---|
| Default Duration | Enemy turns it lasts |
| Stacking Mode / Max Stacks | Refresh the duration, or add stacks |
| Prevents Acting | Stun: cannot use abilities |
| Prevents Moving | Root: cannot move |
| Hides Unit | Stealth: other teams cannot target it |
| Incoming Damage Percent | 50 = takes 50% more, -30 = takes 30% less |
| Stat Bonuses | Same stat names as rings, per stack |

Apply it from code:

```csharp
StatusEffectManager.Apply(target, effect, duration, user);   // duration 0 = default
StatusEffectManager.Remove(target, effect);
StatusEffectManager.Has(target, effect);
```

Nothing in the game applies a status effect yet. An ability or passive has to call `Apply`.

## Enemies in an encounter

Each entry under **Enemy Spawn** on an Encounter Definition has:

| Field | Meaning |
|---|---|
| Prefab | The unit. Health, team and abilities come from here |
| Character | Name and passives. Empty = the prefab's own |
| Enemy Id | Only for Defeat Specific Enemy |
| Amount | How many to spawn (bosses always spawn once) |

## Brain Control

**Create → Combat → Abilities → Brain Control**, then add the asset to a character's abilities like any other ability.

| Field | Meaning |
|---|---|
| Control Rounds | How long the target fights for you. 1 = until the end of this round |
| Can Control Bosses | Off by default |
| Max Target Health Percent | Only works on units at or below this health. 100 = any |
| Release When Last Enemy | Ends the control at round end when no other enemy is left |
| Controlled Indicator Prefab | Optional visual shown on the unit while controlled |

Set the ability's Target Type to `Enemy`. A controlled enemy can be selected, moved and used like one of your own units, takes no enemy turn, and is attacked by the other enemies. It still counts as an enemy for winning the fight.

## Ability behaviours (hover keywords)

Under each ability that has any, the info panel shows a **[Behaviour]** link. Hovering it lists the behaviour names (like PERKS); hovering a name opens the second tooltip with what it does and its current numbers.

| Keyword | Comes from | Shows |
|---|---|---|
| Bounce | Chain Lightning | Bounces, bounce detection range |
| Explosive | Bomb Attack | Blast radius, damage falloff, centre/edge damage, knockback |
| Stun | Bomb Attack, once the stun legendary is picked up | Stun chance, duration |
| Pierce | Every Arrow Attack (also at 0) | Targets it passes through (Max Targets - 1, plus the `pierce` stat) |
| Grounded | Any ability with Ground Type = Grounded | Description only |
| Repair | Melee (FrontAttack), once the engineer's turret heal artifact is picked up | Heal per hit and crit heal on your turret |
| Daytime / Nighttime | Every ability of a unit whose AttackUnit has Day Night Type = Day / Night and a non-zero bonus | Damage and Movement bonus, and whether it is active right now |

Add one to your own ability:

```csharp
public override void AddBehaviours(List<AbilityBehaviour> behaviours, AttackUnit user)
{
    base.AddBehaviours(behaviours, user);   // keeps Grounded
    behaviours.Add(AbilityBehaviour.Pierce().AddStat("Pierces", "2 targets"));
}
```

New keywords and their wording go at the bottom of `AbilityBehaviour.cs`.

## Run stats in upgrade tooltips

Hovering an upgrade in the perk bar shows its name, description, its numbers and what it did this run. Rings list their stat bonuses.

- Count something: `RunStats.Add(RunStats.TurretHeals)` or `RunStats.Add("my_key", amount)`.
- Show it: override `AppendTooltipStats(StringBuilder builder)` on the upgrade and call `AppendStat(builder, "Label", RunStats.GetInt("my_key"))`.
- Counters reset with a new run and are saved with the run.

## Write a new ability

Derive from `AbilitySO` and override only what you need.

| Override | When |
|---|---|
| `Use(user, target)` | The ability is used on a unit |
| `UseAtTile(user, grid, tile)` | The ability is used on a tile |
| `GetRangeTiles` | Custom range shape |
| `GetHitboxTiles` | What one use hits, if smaller than the range |
| `CanHit` / `CanHitTile` | Extra placement or targeting rules |
| `IsDirectional` | Aimed with the mouse; the preview follows the cursor |
| `CanTargetFriendlyUnits` | Clicking your own unit uses the ability on it |
| `IsHealing` | Preview uses the healing colours |
| `TryOverrideTargetValidity` | Special target rules (for example your own turret) |
| `OnAttackStart` | Wind-up visuals and sounds |
| `FinishesOnExternalSignal` | The attack ends when a spawned object reports back |
| `TryGetCustomStatLine` | Replace the "Damage / Range / Crit" tooltip line |
| `AppendTooltipLines` | Extra tooltip lines |
| `TryGetImpactPreview` | Area preview on hover (bomb blast) |

Helpers every ability has:

| Helper | Gives you |
|---|---|
| `GetEffectiveDamage(user)` / `GetEffectiveRange(user)` | Value including rings, effects and unit state |
| `GetUserStat(user, "stat")` | Any other stat bonus for this ability |
| `CalculateDamage(user, damage, out isCritical)` | Rolls the critical hit |
| `FindGrid()` | The grid, looked up once |
| `FindComponent<T>(obj)` | Component on the object, its parents or children |
| `AimsWithMouse(user)` | True for player-controlled units |
| `GetMouseDirection` / `GetFacingDirection` | Aim direction on the grid |

Deal damage with the attacker included, so passives and kill credit work:

```csharp
health.TakeDamage(amount, GetDamageType(), user);
```

The ability's **Launch SFX** plays once when it is used.

## Give a unit special behaviour

Put a component on the unit and implement one of these (`Assets/Scripts/InterFaced/UnitHooks.cs`):

| Interface | Use it for |
|---|---|
| `IRoundStartListener` | Something at the start of each round |
| `IRoundEndListener` | Something after the enemy turn |
| `ISkipsEnemyTurn` | An enemy that never acts (the egg) |
| `ICustomEnemyTurn` | Replace the normal enemy turn (the lobster retreat) |
| `IIncomingDamageModifier` | Change damage on its way in |
| `IStatBonusSource` | Add to stats while a state is active (charged turret, bear form) |

## Options, audio, tutorial

| Want to | Do |
|---|---|
| Open the options menu from your own button | Add `OptionsMenuButton` to the Button |
| Use your own tutorial checkbox | Add `TutorialToggle` to the Toggle |
| Play a one-off sound | `AudioFXManager.Instance.Play(clip, volume)` |
| Play a sound at a position | `GameAudio.PlaySfxAtPoint(clip, position)` |
| Make your own AudioSource follow the sliders | `GameAudio.Register(source, AudioChannel.Sfx)` or `AudioChannel.Music` |
| Read a setting | `GameSettings.MasterVolume`, `.MusicVolume`, `.SfxVolume`, `.ScreenShake`, `.Fullscreen`, `.VSync`, `.TutorialEnabled` |
| Change the tutorial texts | Edit `MapTip` and `CombatTips` in `TutorialManager.cs` |

Using your own button or checkbox hides the automatic one in the corner.

## Where things live

| Thing | Path |
|---|---|
| Rusty's rings | `Assets/Scripts/SO/Resources/Upgrades/Rusty/` |
| Artifact scripts | `Assets/Scripts/SO/Resources/Upgrades/scipts/` |
| Ability scripts | `Assets/Scripts/SO/Abilities/` |
| Ability assets | `Assets/Scripts/SO/Abilities/PlayerAbilities/` |
| Status effect scripts | `Assets/Scripts/SO/StatusEffects/` |
| Stat names | `Assets/Scripts/Unit/StatKeys.cs` |
| Unit interfaces | `Assets/Scripts/InterFaced/UnitHooks.cs` |
| Settings and audio | `Assets/Scripts/Technical/GameSettings.cs`, `Assets/Scripts/Technical/Audio/` |
| Options menu and tutorial | `Assets/Scripts/UI/OptionsMenu.cs`, `Assets/Scripts/Technical/TutorialManager.cs` |
