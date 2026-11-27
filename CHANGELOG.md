# Changelog

Changes to Crawl Further Core and to the repository. What changed in the game for players is in
[thunderstore/CHANGELOG.md](thunderstore/CHANGELOG.md).

## 1.5.0

The chaos update: built without `NO_CHAOS_NEXT`, so big rooms, chaos pace and test mode's Chaos page are back, and
chaos is on again. Rot Gardens stays out (`ROT_GARDENS`).

### Core
- `ContinueGame` asks at the end of every run, won or lost (running out of boss tries no longer needs an earlier
  win). The prompt offers Continue, Continue in chaos and End run; chaos is only turned on by Continue in chaos
  (`AddTries(bool chaos)`). The game's `MenuPrompt` holds two choices, so `PromptExtraChoice` adds the third to its
  menu (`MenuTextMenu.AddItem`, message to the menu's `m_owner`) and grows the backing by half a row. If that
  fails the prompt falls back to Continue and End run. In a game that is already chaos, the chaos choice is left
  out. Self-test 1450 checks the prompt members it reaches by name.
- Rot Gardens is held back while it is redesigned: its pack, its `ChaosBiomes` setting, its pause page and
  `art/out_biomes` are only built with `ROT_GARDENS=1` (build.sh and package.sh). Without it `Biomes.Enabled` is
  false.
- `ChaosShop`: on a chaos game's first floor (`MapGenerator.Start` prefix), the first room spawned off the root
  while the chain to the stairs is built (`SpawnFromDoor` postfix, past a corridor) is the first room. No side
  rooms grow off it (`IncrementCurrentDoor` prefix once `m_finalRoom` is set), and the store placement
  (`CoroutineSpawnRoomRandomlyOnMap` with the store prefab) is taken over: the store goes on one of its free doors,
  using the game's `DoorRayTest` and `CoroutineRoomBodyCollidedTest`, then the room after it, then the game's own
  placement. The first room gets no enemy spawners (`Room.SpawnEnemySpawners`), no statues (`Room.SpawnProps` with
  `m_prefabStatues`) and no door lock (`m_roomsSinceLocks` held at 0 during its `SpawnRoomContent`). Self-test 1476.
- `ChaosBalance` head start. When a new chaos game loads its first floor (`SystemMain.LoadLevel("SceneGame")`
  prefix, `SystemGame` not started and on level 0), every active player is levelled to `HeadStartLevel` (4) with
  `OnCollectXP` and given `HeadStartGoldPerLevel` x level (40 x 4) gold. `NoLoweredStats` raises any hero stat a
  god or origin set below `Constants.m_heroStats[].m_starting` back to it (also on Continue in chaos), then
  `HeadStartStatBonus` (1) goes onto Vitality, Strength and Agility. Their level-ups pay no wrath to the others
  (`OnOtherPlayerLeveledUp` skipped) and skip the chaos XP and gold scaling. `OnLevelStart` then clears the
  floor's stats, so the evolve screen shows the levels as already had.
- The players then go to `SceneMenuEvolve` instead of the floor, with `MenuEvolve.m_debugSkipResults` set (the
  game's own skip straight to the evolve menus). There, evolving a starting monster costs nothing
  (`Player.GetEvolveCost` postfix) and its evolutions count as unlocked (`SystemUnlocks.GetUnlocked` postfix).
  Everything else costs as usual and nobody has wrath, so each line goes up one step. Bots pick through the
  game's own bot logic. When the screen loads the floor, any line still on tier 1 evolves at random.
- `SystemGame.OnStartGame` fallback: a chaos game that reaches its first floor without the head start (another
  route in, or a continue) gets it then, with random evolutions.
- The old `SetStartingMonsters` postfix (random tier 2 at deity pick) is gone.
- Self-test section 1475 checks the members the head start reaches by name.

### Content
- Pause > Tips: the CHAOS topic names the head start and the pick.

## 1.4.6

Released without the chaos work: `build.sh` defines `CHAOS_NEXT` unless `NO_CHAOS_NEXT=1`, and the release is built
and packaged with `NO_CHAOS_NEXT=1`. Compiled out: `ChaosBalance`, `ChaosRooms`, `Biomes`, `Art.Recolour`,
`Objects.PropKit`, `Content.Chaos.RotGardens`, test mode's Chaos page, the Run page's chaos switch and self-test
sections 1470 and 1480. Chaos itself is off too (`ChaosMode.Enabled = false`, the [Game] Chaos setting not read): no
menu entry, and a continued game stays normal. The
package leaves out `art/out_biomes`, and the CHAOS pause topic carries `"define": "CHAOS_NEXT"` (merge_tips wraps it
in `#if`). The player text for the chaos update waits in `docs/chaos_next_notes.md`.

### Core
- `FxKit.Finisher(template, name, scale, damageMult, status, knockMult, leaves, speedMult, trail, trailDist)`: a
  combo finisher's own copy of an effect, keeping the template's spawn hook.
- `KrnSplitFx` takes a shard count and spread (the Scarab Magus's Sunburst).
- `tools/hitbox_audit.py` reads `Kit.Scale`; `tools/challenge_model/modx.py` reads `FxKit.Finisher`.

### Content
- Finishers rebuilt where the third step was the same hit again or more of the same shot. Ranged: Stormcaller,
  Wire Gremlin, Storm Herald, Fuse Sapper, Scarab Magus, Fortune Teller, High Roller, Brood Urchin, Tallow Sow,
  Wick Hag, Lantern Wraith, Veil Witch, Prism Oracle, Nasute, Nightshade, Hourglass, Gilt Regent, Grand
  Treasurer and the Astrarch. Melee: Anvil Smith, Forgemaster, Polarity Warg, Snake-Eyes, Card Soldier, Natural
  Twenty, Ouroboros, Nutcracker, One-Armed Bandit, Bone Lancer, Gravedigger, Gravetusk, Barghest, Tombwright,
  Coffin Bearer, Razorback, Cerberus, Church Grim, Brine Lamprey, Gulper Eel, Reef Champion, Wickworm, Tallow
  Colossus, Candle Wyrm, Fuse Scorpion, Ashen Seraph, Rime Lurker, Shard Hermit, Hoarclaw, Snow Wraith, Pit
  Antlion, Hunting Wasp, Blood Gorger, Botfly Matron, Sun Scarab, Glass Widow, Comet Stag, Grotesque and
  Lachrymosa. Tips' attack lines follow.
- Tide Matriarch's thrust, the Undertow's bite and the Pendulum's spin scaled up 1.3 to 1.35 (art and hit) to reach
  the game's own tier 4 sizes.

## 1.4.5

### Core
- `Game.Biomes`: chaos floor kinds. A `BiomeDef` names a game environment to build on, colour functions for floors and
  everything else, floor detail, prop lists, the share of the game's own props, floor names and a room spawn hook. The
  environment is a clone of the game's (`MonsterFactory.ClonePrefab`) with its room groups, shop, portal and doors
  swapped for recoloured copies, built the first time it is picked. `SystemGame.CalcEnvironment` postfix: in a chaos
  game each new stretch of floors rolls each biome's chance; a stretch keeps its pick. `GoNow` for test mode.
- `Art.Recolour`: a sprite frame cut from its atlas (read on the GPU), run through a colour function and put back as a
  one-frame atlas; clips copied with recoloured frames; `Tree` over a whole object. `Hsv` keeps shading and moves hue.
- `Objects.PropKit`: props in mod art from the game's floor splotch (`Decal`), large stalagmite (`Still`), large barrel
  (`Breakable`, spawns a given effect when it breaks) and torch (`Wall`).
- `ChaosRooms`: `MarkBig`/`AreaOf` tag a big room through a spawn hook (a plugin component on a template is not
  copied by Instantiate in Unity 5.4); `Pair` links a recoloured room to its recoloured big copy.
- Self-test section 1480 checks the members biomes reach by name and that each biome built its props.

### Content
- Rot Gardens (`Content.Chaos.RotGardens`), built on the Caves. 24 sheets in `art/out_biomes`, drawn by
  `tools/sprites/biome_rot.py`.
- Pause > Tips: a CHAOS topic.

## 1.4.4

### Core
- Test mode's Chaos page: chaos on or off for this game, `ChaosRooms.Mixing` (mostly big, only big, the game's own),
  grow this floor's rooms now, and a list of this floor's rooms with their sizes (or why one keeps its size) that
  reloads the floor around the picked room's big copy (`ChaosRooms.Featured`, weighted 1000 to 1).
- `ChaosRooms`: groups are mixed per setting from one list of entries per game group; `RoomsOf(env)` reads an
  environment's room groups from their fields; `WhyNot`, `Tried`.

### Repository
- `docs/testing.md`: the Chaos page.

## 1.4.3

The release that ships 1.4.0 to 1.4.2 (built but never uploaded) and what follows to players. The player notes cover
everything since 1.3.0.

### Core
- `Game.ChaosRooms`: chaos floors draw from room groups (`Environment.GetRoomGroup`, `GetRoomGroupStarting`) that
  hold, beside each room, a big copy weighted 4 to 1. The copy is the game's prefab cloned without Awake
  (`MonsterFactory.ClonePrefab`) and grown on one seam per axis: up to 1.6 x wider and 1.35 x deeper, at most
  320 x 160. Seams avoid doors and set pieces and sit in the widest run of plain floor. The gap takes strips of the
  room's own floor and back wall from near the seam, each the best match for the edge before it, and only strips that
  look like the floor at the seam (`Unlike`, a smoothed column difference). The pictures are read from the atlas on the
  GPU (`SpriteUtil.CopyTexture`), rebuilt and put back with their lower left corner kept. Walls crossing a seam get
  longer. Doors, set pieces, the outline (`CollisionShape2D` points and meshes) and the camera frame move out, and wall
  bricks, column bases and stray boards in a copied strip are copied. Props, traps and spawner caps scale with the area
  (`ChaosRoomTag`), enemy spawners by half the extra area. `[Game] ChaosBigRooms` turns it off. Self-test section 1470.
- `Game.ChaosBalance`: in chaos the starting monsters are moved one evolution in (one the player has opened first), hero XP
  x1.5, wrath (Vitae) x1.5, gold x1.2 (pickups, trades and favour paid out as gold).

### Content
- Jinx, Kaurn, Ossivar, Vhorrul and Ysveld tier 2 and 3 basics, and the gold, silver and statue secret monsters'
  basics, rebuilt as three-step combos like 1.4.2's. Unchanged: Jinx House of Cards and Grand Jester, Kaurn Lode
  Hound, Ossivar Charnel Rider, Vhorrul Waxen Knight, Moth Matron, Reliquary and Chandelier, Ysveld Widow Matron, Loom
  Widow, Glasswing, Winter Bride, Rime Colossus and Geode, and the Sixfold Idol. Quirks that pick their basics
  (`PicksBasics`) keep their override and the rest clear it.
- Three finishers that put an event past their clip's last frame are kept inside it (Barghest, Renderer, Candle Wyrm).

### Repository
- `tools/chaos/room_stretch.py`: the big rooms drawn from the asset dump the way `ChaosRooms` builds them, before and
  after (`build/chaos_rooms/`). `tools/chaos/sheet.py` puts several on one sheet.

## 1.4.2

A test build (not uploaded).

### Content
- Sylvene, Umbrael, Bel'Mora and Zhekra: tier 2 and 3 basics rebuilt as three-step combos (`Attacks.eAttackOrderType.Combo`,
  reset 0.55 to 0.65 s; steps 0.35 to 0.5 s apart, finishers 1.6 to 2.4 s). Finishers reuse each god's own effects
  (seeds, brine, peals, waves, darkness pools, sand columns) and a few new templates (`LanceBloom`, `NeedlePlain`,
  `BileLob`/`BileSpray`, `Constrict`, `QueenSiphon`). Unchanged: Briar Champion, Nailshade, Hollow King, Eclipse Wyrm,
  Sundered, Drowned Bell, Crown of Thorns, and the Zhekra quirks that pick their basics (Spitter, Soldier, Scarab,
  Bloater, Mortar, Stag, Grub).
- `BelBehaviour`/`ZhkBehaviour`: the game never clears `Attacks.SetNextAttackOverride`, and every quirk set basic 0 on
  enable. Only quirks that pick their basics (`PicksBasics`) keep an override now; the rest clear it (-1).

### Repository
- `tools/primary_audit.py`: what each tier 2/3 basic fires, whether it moves, and its own events.

## 1.4.1

A test build (not uploaded).

### Core
- `Strike.Boxify`: capsule hit colliders become boxes of the same footprint and the game's own 230 depth. A capsule's
  round cross-section also limits z, which follows screen height, so capsule hits lost reach up and down the floor.
  `Strike.Collider` and `FxKit.TimedHit`'s `colliderScale` box first.
- `HitFloor`: after a mod monster's kit, every strike (a damage effect that neither flies nor ticks) is boxed, and a
  tier 2 or 3 monster's strikes are raised to the least size for its tier (body 24 x 18 / 30 x 22, thrusts 14 / 16
  tall, ground 44 x 18 / 56 x 24). Strikes that show their own art grow at most 15% past their authored size.
- Pause > Tips: the mod pages draw their text in the HUD tip font (CrawlLarge) at half its pixel size; wrapping uses its
  widths (`PauseTips.Large`, `BodyFontScale`; `tools/merge_tips.py` matches), line pitch 8.

### Content
- Puffball Brute: `FxSylPuffSlam` ring art, slam and landing rings sized to it, `PuffRoll` body hit through Bounce.
- Cordyceps Saint: Infest (`SporeSpine`, `HeroStalks`, `StalkBurst`); no self-infection.
- Sand Wraith: `FxUmbSandGlass` redrawn as a 12-frame countdown (D/H), picked from the timer; the column falls at 3 s
  with a base hit.
- Ground rings fitted to their art: Bell Toll, Kaurn ring and quake, Ossuary slam, Carrion Vulture dive, Pyre Warden
  censer (R2 art).

### Repository
- `tools/hitbox_audit.py`: every attack's hit area against the game's own monsters by tier (`--vanilla`, `--effects`,
  `--floor` to apply the HitFloor rule, `--why` for moves it cannot measure).

## 1.4.0

The release that ships 1.3.1 to 1.3.4 (built but never uploaded) to players; their entries follow. Nothing in the
mod changed after 1.3.4.

### Repository
- `tools/concepts/`: chaos biome mock-ups rebuilt on the game's own colliders, with painted props (`paint.py`,
  `props.py`), floor and wall detail (`detail.py`), a darkness layer and a collision check (`collision_check.py`).
  Concepts only, not shipped.

## 1.3.4

### Content
- `MonsterBalanceGenerated`: a strength factor for each monster whose kit puts it far from its challenge goal, written
  by `tools/challenge_goals.py`. The check's player is half an expert in `challenge_sim.py` (with him the game's own
  monsters reach 50-69% of their goals); every mod monster now reaches 54-72% (was 33-102%). 31 monsters changed,
  from x0.54 (Waxen Knight) to x1.83 (Bramble Knight). Goals are unchanged.

### Library (CrawlFurther.Core)
- `TierRules.StrengthOf` / `TierRules.Strength(id)`: a per-monster strength factor on top of the tier's numbers;
  `MonsterFactory` puts its square root on health and on hits.

### Repository
- `tools/concepts/ingame.py` and `ingame_biomes.py`: chaos biome rooms mocked up from the game's own rooms, props, prop
  lists, spawn rules and lights, from a local asset dump (not shipped).

## 1.3.3

### Content
- Carrion Saint (`SaintFlock`): Murder looses `Flock` (5) crows one after another from its shoulders in a fan aimed at
  the hero; `CrowWall` lives 1.1 s and seeks (`OssCrowSeekFx.turn`, now a field: 70 for a sent crow, 45 for Murder).
- Jelly Siren (`JellyTrail`): the lash reaches `LashReach` (75 px), drawn as tentacles flung out and drawn back
  (`BelLashOut`), with the hitbox to match; Jet Pulse stretches the trail to `TrailSurge` (140 px) for `Surge` s, then
  it shrinks back.
- Slime Hag (`HagKnot`): a landed bite wraps the hero (new sheet `FxBelHagKnot`: Wrap, Hold, Tear), roots him, and
  tears for a second bite if he is still within 40 px.
- Finals: `TierRules.T3Health` and `T3Damage` 1.2 after playtests; `challenge_goals.py` divides the buff back out
  (`PLAYTEST`), so goals are unchanged.

### Repository
- `tools/concepts/chaos_biomes.py`: concept room mock-ups for the chaos biomes (not shipped).

## 1.3.2

### Content
- `ChallengeGoalsGenerated`: each mod monster's vault challenge goal, registered as its `ChallengeDef` unless its
  def sets one. `Challenges.GoalByCost` stays as the fallback.
- Tier numbers: starters' hits x1.62 (was 1.45), tier 2 health x1.14 and hits x1.13 (were 1.1 and 1.08). Each tier's
  median monster is about 1.08 of the game's own.

### Library (CrawlFurther.Core)
- Test mode: `[Testing] OpenEverything` in `CrawlMod.Debug.cfg` (on by default) opens everything from the start of
  the game, so menus built at boot show it. The test panel's switch saves to it.

### Repository
- `tools/challenge_goals.py` sets the goals: each monster's simulated score with the in-game tier numbers, half way
  from its tier's goal, inside the game's own range for the tier. Checked against the game's 59 monster challenges,
  the model gets each tier's average right but not the order within a tier, hence the half step.
- `tools/challenge_model/` (`modx.py`, `vanilla.py`, `power.py`): the monsters' combat numbers the model reads.

## 1.3.1

### Library (CrawlFurther.Core)
- Removed the vault challenge's strength adjustment: `ChallengeBoost`, `MonsterFactory.ChallengeStrength`,
  `TierRules.StarterChallenge`, `T2Challenge`, `T3Challenge` and `TierRules.Challenge`. A mod monster is the same
  in a challenge as in a normal game.

### Content
- `PoltergeistLimits`: the Poltergeist can't start its throw within 32 px of the hero or while the hero is in the
  shop (a postfix on `Attacks.CanAttack`), and a hex bolt that reaches the hero in either case does nothing (a
  damage hook).

### Repository
- `tools/challenge_sim.py` models the same strength in challenges as in normal games.

## 1.3.0

### Library (CrawlFurther.Core)
- `Game.ChaosMode`: the chaos game mode. `Active` is true in a game started from the main menu's Chaos entry
  (added under Play by `ChaosMenuEntry`) and for the rest of a game once it is continued. Never in the tutorial,
  vault challenges or attract mode. `Enabled` switches it off.
- `Game.ChaosSpells`: in chaos the hero holds two spells. The game's own spell slot is the first (Special); the
  second is kept with its own live instance and charge and cast with the ghost button, by exchanging the two in
  the game's slot for the cast. Buying a spell with one held fills the second slot; with two held, the game's
  prompt asks which to drop (a bot drops the cheaper). Bots swap in whichever spell is ready. `First`, `Second`
  and `Ratio` read what a player holds.
- `ChaosSpellHud`: a second special bar (blue) on the player HUD, both spell names in the hero stats panel, and
  the shop's "Replaces" line for spells rewritten for two slots.
- `Ghosts.ControlDiagrams`: the join screen's controls pictures (AtlasMenuConnect `controller_diagrams_04` to
  `_09`) repainted at run time with the ghost button, from paint steps in `art/core/ControlDiagrams.json`
  (written by `tools/sprites/control_diagrams.py`). The game's art is never copied into the mod. The redrawn
  picture plays as a clip of its own only for a player whose ghost button is the one drawn
  (`GhostControls.IsPictured`); anyone else keeps the game's picture and the text line under it.
- `Game.ContinueGame` now runs in Online Crawl games: the host's prompt is mirrored to every client and any
  player can answer it. A client never runs it.
- Self-test section 1460 checks the fields and methods chaos needs.
- Test mode: Run > Chaos in this game switches chaos on or off for the game being played. "Open everything"
  also marks every vault entry found, so all challenges can be played.

### Repository
- `tools/validate.py`: a `control-pictures` check (the paint steps parse, cover every picture the join screen
  plays, and ship in the package).

## 1.2.1

### Library (CrawlFurther.Core)
- `Game.ContinueGame`: when the hero beats the boss, the game's own prompt offers to continue (`ExtraBossAttempts`
  more tries, 2 by default) or end. Continue brings the winner back through the portal the way a failed try does.
  A continued game that runs out of tries asks again, and ending then records the last winner's win. Off in the
  tutorial, vault challenges and Online Crawl games. `Enabled` switches it off.
- `GameEvents.GameContinued(int)`: raised once a continued run is back under way, with the number of continues so
  far, for mods that change the game after a continue.
- A win counts toward `Unlocks.StatWins` once per player per game, however often the game is continued.
- Test mode: Run > Beat the boss now ends the boss fight as a win, to reach the prompt quickly.
- `TierRules.StarterDamage` and `TierRules.StarterMinHealth`: a hit multiplier and a health floor for starting
  monsters (evolve cost exactly 0, `TierRules.IsStarter`). Minions and blobs keep their base's cost and are not
  starters.
- `TierRules.StarterHealth`, `T2Health` and `T3Health`: max health multipliers by tier (`TierRules.Health`).
- `TierRules.StarterChallenge`, `T2Challenge` and `T3Challenge`: strength inside a vault challenge only, above
  or below 1. Health and hits on the hero each get the square root (`ChallengeBoost`,
  `MonsterFactory.ChallengeStrength`).
- All of these default to no change. Crawl: Further sets them so each tier matches the game's own monsters in
  normal games, and players pass its challenges about as often as the game's own (`ContentSetup`).
- `ClipBuilder.HandOff()` marks a clip that ends by handing the body to a behaviour (a charge, a carry, a dig) which
  gives control back itself. `ClipBuilder.HandsOff(clip)` tells the self-test, which no longer reports such a clip
  as never returning control.
- The self-test accepts a prefab sprite on the first frame of its sheet's own Idle when a kit swaps the body's idle
  clip for a stance (the menus keep the sheet's Idle).

### Repository
- `tools/challenge_sim.py`: a model of the vault challenge, fitted to Steam's global achievement rates, behind the
  1.2.1 monster strengths. It prints the fit and, per tier, normal-game strength against the game's own and the
  share of players passing a challenge, ours against the game's.
- `tools/sprites/bust_painter.py`: the portrait painter (cushion-lit fills, five clean tones a surface, the game's
  god-portrait look). `tools/sprites/origin_portraits.py` redraws the origin portraits with it, close up, and
  `tools/sprites/hero_bust_layers.py` paints the custom hero's portrait layers the same way for `hero_custom.py`.
- `tools/sprites/hero_gear.py` and `hero_custom.py`: the in-game headwear and face pieces are redrawn at the
  vanilla head's scale, edged in each material's own dark tone.
- `tools/sprites/zhekra_v2_t1.py` draws `ZhkRoyalGrub` (the Royal Grub's own sheet). `vhorrul_v2_t3a.py` gives the
  Fuse Scorpion four death poses.
- `tools/validate.py` (text) checks the length limit of every secret line, as the self-test does.

## 1.2.0

### Library (CrawlFurther.Core)
- The join screen's controls picture (`MenuJoinPlayer`, state `InputDiagram`) gets a line under it naming the
  player's ghost button (`GhostControls.Name`), in a copy of the god page's label text.
- A mod monster's vault page without a challenge shows `LibraryEntries.NoChallengeText` ("No challenge
  available") where the challenge lines go, in the same text.
- Mod monsters have the game's own vault challenge: its button, level, HUD, scoring and save, hooked in through
  their vault entries. A monster a player can become (reached from a god's starters, or a secret monster and its
  evolutions) gets the goal for its evolution cost from `Challenges.GoalByCost` (4, 5, 7, 10 at costs 0, 1, 2.5
  and 4: the game's own averages). Minions and ghost blobs get none. `MonsterDef.challenge` / `ChallengeDef` (or
  `Challenges.Register`) sets a goal or takes the challenge away. See [docs/ui.md](docs/ui.md#monster-challenges).
- A mod monster's vault page shows the game's challenge lines under its line, copied from the vault's live text,
  as many as fit above the buttons, best level first (`VaultGrid.ShowChallengePage`). The MONSTERS summary counts
  mod challenges passed. `tools/validate.py` (vaultfit) now keeps monster vault lines to three rows so at least one
  challenge line fits; 23 of Crawl: Further's lines were shortened. The challenge-passed tick is the game's own,
  so the gem of a MONSTERS cell moved to its bottom-left corner.
- No achievement is granted while a mod monster's challenge is played (`AchievementBase.Unlock` is skipped), and mod
  challenges still never count toward the game's challenge achievements.
- Test mode: Run > Monster challenge (from the menus) starts any monster's challenge (`TestGame.StartChallenge`);
  no challenge score is saved while test mode is on.
- Self-test: a "vault challenges" section (every built mod monster has its vault entry, found by prefab and by save
  key, with a goal exactly when it should), and Crawl: Further's "monster challenges" (189 god monsters and 15
  secret monsters have one, the ghost blobs none).

### Repository
- Ghost blobs carry `BlobSpecialInput`: a player in one starts its special with the ghost button, and
  `Player.HandleAlternateInput` is skipped there, so Back only lets the player out (`PropFodder` releases on Back
  up, and the game starts a special on Back down). The gold ghost's jump-out and the mouse player's middle click
  pause give way to it in a blob with a special.
- The origin picker's blob page copied the god list after the picker had switched that list off, so its
  MenuTextMenu never ran and took no input. Every copy of the god list is now switched on when it is made. The
  blob page logs `ModBlobList: ...` when it is built and `Blob step: open / confirm / back / locked blob` as it is
  used.
- The blob choice is its own page of the origin picker, after the ghost form, instead of a row on the ghost page.
  It is a copy of the god list like the origin and form pages, one entry per blob laid over a row of starter
  boxes, with each entry's mouse hotspot set to its column. Every player's input reaches it the way it reaches
  the god list. The old row (`GhostBlobRow`) is gone.
- Text that could be cut or overlap now fits: monster tips are laid out from the drawn text (the OnGUI fallback
  stacked the title over a body taller than it allowed for), the god select's paragraphs keep to four lines
  (`PanelText`), long vault titles and the new-slot banner's lines shrink to fit, and the load banner and test panel
  wrap. `tools/validate.py` has a new `textfit` check for tips, god select texts, banner lines and pause subtitles.

## 1.1.0

### Library (CrawlFurther.Core)
- `GhostBlobs` and `GhostBlobDef`: the blobs a ghost spawns with Back. Every form has the regular blob; a form can
  earn a blob of its own, which becomes its default, and other forms may be allowed to pick it. Picks are kept per
  player and per form. A blob can be locked behind a challenge, limited to some forms and cost more than one body of
  ectoplasm. See [docs/monsters.md](docs/monsters.md#ghost-blobs).
- `Silhouette` is public, for drawing a locked pick as a dark outline.

## 1.0.2

### Library (CrawlFurther.Core)
- `TierRules` holds the rules for evolved monsters. Their hits on the hero are no longer softened (they were 0.85x
  at tier 2 and 0.8x at tier 3), and their specials charge in 0.8x the time the kit sets instead of 1.25x.
- `MonsterDef.damageMult` scales one monster's hits on the hero. `specialChargeTime` and `attackCooldownMult` now
  apply after the kit, so a monster's balance numbers all sit on its def line.
- `MonsterFactory.Tier` gives each built monster's tier. Statue rooms and the self-test use it to find finals.
- `ModUtil.MonsterSource(body)` builds a body's own hits the way the game builds its attacks. It credits
  `Player.GetAttackSpawnerPlayer` (an AI body's hits credit the player who made it) and carries
  `Player.GetDamageModifierStack`, so a hit that a behaviour deals or spawns scales with god perks and runes. The
  hitting body stays the body. `ModMonster.OwnSource` and the gods' and secrets' own sources use it. Before, an AI
  body's hits credited nobody, and a hero killed by one was never replaced (`SystemLevel.CoroutineHeroDeath` gives
  up without a killer).
- `ModUtil.HandOn` passes a source and its modifiers on to a new effect; `FxFactory.SpawnOwned`, the echo spawners
  and Kaurn nodes use it.
- `HeroHandover`: a hero killed in an ordinary room by a hit that still credits nobody (another mod's, say) passes
  the crown to the player behind the body or effect that hit, and the log names the source.

## 1.0.1

### Library (CrawlFurther.Core)
- Online Crawl 0.4.1 and older: when a client comes back before the host timed its old session out (same Steam
  id, within 12 s), the host drops the old session first, so the new one starts clean instead of resuming a stale
  mirror state that left the returning player with an empty or broken screen. The self-test's online section says
  whether this is on.
- `PanelInput` lets go of a player whose holder was destroyed without freeing them, and `SlotEditorUI.End` always
  frees its player, so a player who left mid-edit and joined again is never locked out of their menus.
- `ModMark` places every violet mod gem, one owner per entry: no entry shows two (the vault cell and its big
  picture, the shop pedestal and its popup, a list pip and the portrait). `ModGem.Attach` and `AttachAt` are internal.
- `ModMark.MarkArt` marks art composed at run time; custom hero portraits no longer have the gem painted in.
- `CrawlFurther.UI.cfg` `ModGem = false` hides the gems.
- `tools/validate.py` checks the marks: one call site per context and no gem painted into art.
- The evolve panel's cost and wrath numbers copy their labels' font and material, so a font-swapping translation mod no longer breaks them. Slot-god art that can't be drawn is skipped and logged once.
- Patches that fail to apply are listed in the self-test report.
- `tools/package.sh` builds the source archive with `git archive`, so only committed files go in.

## 1.0.0

### Library (CrawlFurther.Core)
- The mod is split into two assemblies: `CrawlFurther.Core.dll`, a library with no content of its own, and
  `CrawlFurther.dll`, the content mod built on it. Both install to `BepInEx/plugins/CrawlFurther`. The content mod
  keeps its GUID, so configs and saves carry over.
- Public API for mods: `Further.AddMod` and `Further.AddPack`, `GameEvents` and `MonsterEvents`, `GodDef` and
  `DeityFactory`, `MonsterDef`, `Kit`, `FxKit` and `Strike`, `ItemDef` and `WeaponDef`, `ObjectDef`, vault
  categories and pages, secrets and challenges, branding, `ModMusic`, `HudTimers`.
- `Sheet` is renamed `SpriteSheet` and `ArtBank` is renamed `SpriteSheets`.
- `Ex2DExport` writes any loaded atlas or clip to PNG and JSON (F8 with `DebugKeys` on).
- The god select shows the god list as a grid that pages once it is full.
- Works alongside CrawlAPI and boss mods such as CrawlCustomBosses.
- Test mode: an F2 panel for trying gods, monsters and items without a full run, which mods can add pages to.
- A mod whose start callback throws is reported by the self-test.
- Monsters copied from a thief no longer steal the hero's gold unless their traits say so.

### Repository
- `examples/ExampleGod`, a small mod with one god, three monsters and a spell, built by `build.sh`.
- Developer docs in `docs/`, this changelog, `CONTRIBUTING.md` and `LICENSE`.
- Crawl: Further's self-test checks only its own gods' trees, so another mod's god no longer shows as a problem.
- `build.sh` finds the .NET SDK itself (`CSC` overrides it). The tools find the repo from their own path and the
  game dump from `CRAWL_DUMP`, and `validate.py` passes on a fresh clone without previews or the dump.
