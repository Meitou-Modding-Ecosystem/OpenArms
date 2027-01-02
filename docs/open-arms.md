# Open Arms

Every prisoner in the game, from any faction and any mod, can be talked into joining the player. The player's side decides what its "better
world" is, so the lines speak of "our way" and "our cause", never of a fixed morality. Open Arms replaces Recruit Prisoners; with both installed,
a setting picks whose lines its prisoners hear.

## Who gets it

Open Arms works in the late data pass (`IModDataPhase.EditLateData`, Meitou 0.24.5 and newer), after every data file and every other code mod's
data phase, so it sees every character and squad template, whichever mod added them. It adds one DIALOGUE_PACKAGE, `1-OpenArms.mod`, and puts
it in package lists:

- The game picks one list per NPC: a squad leader its SQUAD_TEMPLATE `dialog leader`, else its CHARACTER `dialogue package`, else `dialog squad`;
  other members `dialog squad`, else their own (MeitouClient `docs/game/dialogue.md`, "Who has which dialogue"). Every package in the picked
  list is read.
- So the package is added to every non-empty `dialogue package`, `dialog leader` and `dialog squad`, after what is there.
- An empty `dialogue package` gets it unless the character can lead a squad with an empty `dialog leader` and a non-empty `dialog squad`:
  filling it would make that squad's leader take its own list instead of the squad's. It can lead when the squad's `leader` names it, or,
  with no `leader`, its `choosefrom list` or `squad` does (else `squad2`), since the first member spawned leads. A plain member of such a
  squad takes `dialog squad` there anyway, and may have nothing else in another squad (UWE's Holy Servants in Holy Army Patrols).
- A list is left alone when it already has the package, or when one of its packages is a unique's own prisoner lines: a package that only one
  CHARACTER names (in any list or `inheritsFrom`) with a talk root of its own that needs DC 14 IS_IMPRISONED or DC 63 IS_IN_LOCKED_CAGE (Bo,
  Phoenix, Esata). Shared packages with prisoner roots don't count: the game's "imprisoned" (inherited by "npc basic human"), "Caged bandit"
  and "Imprisoned merc", and what mods add to them, would otherwise keep the package from nearly every NPC. Recruit Prisoners' packages don't
  count either (below).
- Animals (ANIMAL_CHARACTER records) and the players' own lists (`dialogue package player`, a faction's `dialog default`) are not touched.

The log says how many characters and squads got it.

## Conversation

The package's roots answer the player's Talk To (event 1) while the speaker is imprisoned (DC 14), or is the player's captive (5232), and Open
Arms speaks for it (5205). The roots for the player's captives need 5232 and carry `score bonus` 100, so they outscore the game's shared
prisoner roots ("captured - meets imprisoner" and the like) and what mods add to the same packages: the game says the passing root with the
highest score. Anyone else's prisoner keeps the game's lines, and the taunt (`score bonus` -20) plays only when nothing else answers.

| Prisoner | Root | Conditions |
| --- | --- | --- |
| The player's captive, in a locked cell or on a locked pole, unarmed | its category's offer | DC 14, 5232, 5202 Secured, 5203 Armed false, 5204 its category |
| The player's captive, holding a cutting weapon | "I'll hack you to pieces" threats, each telling the player to take the weapon first | DC 14, 5232, 5200 |
| The player's captive, holding a blunt weapon | "I'll clobber you" threats, each telling the player to take the weapon first | DC 14, 5232, 5201 |
| The player's captive (a prisoner held or a slave owned), unarmed, not secured, caged or not | it talks but hears no offer until it is locked in: the talk line, the enslave line, "Not now" | 5232, 5202 false, 5203 false |
| Anyone else's prisoner, unarmed, not secured | taunts telling the player to lock it in, no offer | DC 14, 5202 false, 5203 false, 5232 false |

- The offer: the prisoner's opening line, then the player's offer or "Not now". The offer rests 6 game hours after it is made (`repetition
  limit` 2), and the prisoner answers one offer a game day: asked again the same day, it gives the same answer. It accepts or refuses by its resistance ("Volatility and resistance"); an acceptance is answered by the player's recruit line, which carries
  DA 3 JOIN_SQUAD_WITH_EDIT. So the game's own recruiting runs: the faction cap of 30, the active squad, the character editor.
- Each category has its own lines for every step (`OpenArms/Lines.cs`). A robot gets the reboot puzzle instead (below).
- The weapon is the one the game's DC 48 IM_UNARMED tests (the fighter's drawn or preferred weapon). It cuts when its cut multiplier is at least
  its blunt one, else it is blunt.
- Secured: imprisoned in a holder whose lock is effectively locked (the test of DC 64). Irons are not needed for the offer, only for enslaving.
- Writing: as people talk in a story, no dashes or semicolons (a test checks every line).

## Categories

Each prisoner is sorted from the merged data (`Classifier`), as the conversation opens: the race it has in the world, its CHARACTER record and
its squad's template. The first rule that matches wins. Race is the one it has, not the record's: a CHARACTER may name no race and take one of
its faction's `races` when it spawns (Universal Wasteland Expansion's Scorched Ones are skeletons of a dozen robot races), so robot and hive go by
it before the faction is read. The F10 report below has no world character, so it reads the record's first race.

| Category (5204 value) | Rule |
| --- | --- |
| Robot (1) | its race has `is robot` |
| Hive (2) | its race, or a RACE_GROUP listing its race, has "Hive" in the name |
| Cannibal (3) | the squad's `AI packages` or the faction's `AI fallback` hold a package of `signal func` 1, 4, 25, 27 or 32 |
| Slaver (4) | such a package of signal 10, 11, 24 or 28, or NPC class Slaver |
| Bandit (5) | faction `fundamental type` 8, or NPC class Bandit |
| Law (6) | faction `fundamental type` 1 or `offers bounties`, or NPC class Law Enforcement |
| Civilian (7) | faction type or NPC class Trader, Civilian or Diplomat, or a squad with `is trader` |
| Neutral (0) | anyone else |

The faction is the template's `faction`, else the first faction listing the template in `squads` or `squad default`, else the character's own.
The F10 row "Open Arms: prisoner categories" writes every faction's characters by category to the log, so a misread mod is easy to spot.

## Robot reboot

A secured, unarmed robot (category Robot) has no offer. Its root says a panel line ("ACCESS PANEL OPEN. AWAITING INPUT.") with two replies:
"Watch the lights on the panel." and "Leave it be." The panel is plain dialogue lines (`PrisonerDialogue.RebootLines`, appended after every
other record so the earlier records keep their ids), run by `RebootAttempts`:

- Watching the lights opens the panel (effect 5234): a new random code (`RebootPuzzle`, Reboot code length symbols, 6 by default). The robot
  says the first three symbols (`/OPENARMS_CODE/`), and the player gets a reply per symbol (press the triangle, circle, square or diamond)
  and "Leave it be."
- Each press (effect 5235, the symbol as its value) picks the robot's answer by what it did (condition 5236): "INPUT ACCEPTED." and the
  symbols again while the round goes on; the next round, one symbol longer, and the symbols again when a round is done. The code shows only
  on the line that gives the round, so after the first press the player enters it from memory.
- The whole code in: the robot barks that it restarted, the talk ends, and the world tags it `awake` (its character tag, kept with its lasting
  id in the save). Talked to again, it says its waking lines and always accepts; the player's answer carries DA 3.
- A wrong press: the robot barks "INCORRECT ENTRY. REBOOTING." and the talk ends. Its panel rests for 4 game hours (tag
  `resting until <hour>`), when the robot only says that it is restarting, and it drops into a 30 second recovery coma (character time; a
  longer running knock-out is kept). The end is effect 5237 on the bark.
- Leaving ends the attempt with no outcome; the next talk draws a new code. Attempts live only while the game runs.

## Volatility and resistance

The game keeps who is a slave (`SlaveState`, owner and master) and who is caged. Open Arms keeps a ledger of the captives the player is involved
with (`Slavery/CaptiveLedger.cs`, saved with the game), by lasting id, both numbers 0 to 100:

- **Volatility**, how close a slave is to escaping or fighting back. Only slaves the player owns have it. It starts at 10.
- **Resistance**, how far a captive is from accepting recruitment. Slaves the player owns and prisoners in the player's cages and poles have it.
  It starts at 100.

Every 0.25 game hours `CaptiveSystem` looks at every living character: a player character the game marks a slave or escaping is
`PlayerIsSlave` (tracked only), a slave the player's faction owns `OwnedByPlayer`, and a prisoner in a cage or on a pole the player's faction
owns `HeldByPlayer`. Anyone in the world and missed as a captive by two looks in a row (freed, recruited, sold, dead) leaves
the ledger; a captive out of the world (an unloaded zone, a load not finished) keeps its record. The first look after a load comes at once, and
the character panel's numbers are published every slow step. The F10 row "Open Arms: captives" writes it to the log.

| What happens | Volatility | Resistance |
| --- | --- | --- |
| Each game day held | its best combat stat (melee attack, melee defence, martial arts, dodge, strength) / 10 | -5, a little each hour |
| Meeting another slave within 20 (looting distance), once per pair and day | +3 | |
| Each six-hourly check (game hours 0, 6, 12, 18): at 80% health or more | +2 | |
| The same check: malnourished (hunger below 2 of 3) / starving (below 1) | -2 / -4 | |
| The same check: knocked out or crawling | -8 | |
| A talk (once each 6 game hours) | -10 | -10 for the day's first only |
| Damage taken (flesh lost to hits) | -1 per 50 | -1 per 100 |
| Knocked out | | -5 |
| Eating | | -1 per 20 nutrition |
| An hour of slave work at a desk's workplace | +1 | -0.5 |
| The same six-hourly check: within 30 m of an overseer on its rounds | -3 | |

- Resistance falls no lower than the captive's warden floor ("Warden experience"), 80 until its holder has earned warden experience with its faction.
- The offer is accepted with a chance of 100 minus resistance (`CaptiveChecks.AcceptsOffer`, 5213), less the captive's best combat stat (as for
  volatility, read live) times the setting "Recruit difficulty from combat skill" (`CaptiveRules.AcceptChance`; at 0, the default, no change),
  unless it refuses for strength ("Strength" below). The roll is fixed per captive for each game day, so a captive answers one offer a day and the answer doesn't change
  by asking twice. A prisoner the player holds nowhere (another faction's cage) has resistance
  100 and always refuses. A woken robot still always accepts.
- **Unique characters:** with "Recruit unique characters" off, the offer line (a woken robot's too) needs 5240, false for a captive whose
  CHARACTER record has the game's `unique` flag (`CaptiveChecks.MayRecruit`), so it gets talk, enslave and leave but no offer. A unique with
  prisoner lines of its own (the game's or another mod's) never gets Open Arms' lines, so the setting doesn't reach those.
- The talk: the player asks about the captive's life before (`Lines.Talk`), shown while 5214 holds; the captive answers in its category's
  voice (`Lines.TalkReplies`, one reply per category tested on 5204, a robot's as a skeleton still fogged), and the answer carries effect 5215. It
  is offered to any captive of the player's with resistance, caged or only shackled, not only to one secured for the offer.
- Above 25 volatility, a slave's daily chance of rebelling is volatility minus 25 percent (`CaptiveRules.RebellionChance`, Rebellion below).
- A slave above 25 volatility at any look of a game day practises on a lock once that day (`CaptiveLedger.Practise`, saved): it learns lockpicking
  as from one lock picked (the engine's `XpService.Lockpicking`, 1.2 times its race's lockpicking multiplier on the core curve).
- Each game day's change of both numbers is kept for three days (`CaptiveRecord.Yesterday`, `DailyAverage`), shown on the overseer desk.
- A captive's character panel shows its resistance (RST) over a bar under State and Goal, and a slave's volatility beside its "Slave"
  status (`VOL 35`) through the engine's `UiRegistration.AddCharacterStatusValue`, found by reflection. Pointing at that status explains
  volatility under the game's own text: each cause with its change, and the slave's daily chance to rebel (`Ui/VolatilityTooltip.cs`, a postfix on
  the engine's `TooltipRuntime.BountyPanelRows`, since a value beside a game status has no tooltip of its own; where the game lacks that
  method, the RST line's tooltip explains it in short, as the desk tile's numbers do). On a game without that hook a slave's
  row shows resistance then volatility (`RST/VOL`, `60 / 35`), since the panel has room for one row (`Ui/CaptivePanel.cs`, from the last
  look; the tooltips name them in full). Clicking a cage or pole shows its prisoner's panel, so the numbers are in sight before the overseer desk.
- A slave of the player's learns labouring, cooking, farming and science twice as fast (`CaptiveSystem.TradeGain`, an `IExperienceFilter`).

## Strength

A captive stronger than the fighters of the faction holding it refuses the offer more often (`Strength/`). Every character is priced with
SquadArena's published point formula (`PointFormula`, copied from SquadArena results/point-refit `refit/fit-all.json` and checked against its
`calc2.py`; 100 points to a Dust Bandit), all in the same assumed kit so only training and race count (`CharacterScore`):

- Stats level: the mean of toughness, dexterity, melee attack, melee defence, dodge, athletics and the best weapon skill. Strength counts with
  heavy and blunt weapons.
- Weapon: the class of the best weapon skill (katana, sabre, hacker, heavy, blunt, polearm; martial arts as a katana, crossbows never) at Edge
  Type 1 (level 70). Armour: Standard medium (quality 50).
- Race: the measured races by record id, then by name (Shek, Scorchlander, Hive, Soldierbot, Fog), a robot as a Skeleton, anything else as a
  Greenlander.

A played faction's numbers (`FactionNumbers`): its champion, its best five as a squad and their typical fighter (power mean), and everyone as
one squad. Who counts (`FactionStrength.Counts`): free living people of the faction able to get up; asleep counts, knocked out or crawling
doesn't; no animals, slaves or prisoners. They are measured only when asked and kept one game hour; the captive look (every 0.25 game hours)
asks only while the faction holds captives with resistance, and the offer asks when made.

- The refusal chance is the captive's odds of beating the faction's number the setting "Captives compare themselves with" picks (best five's
  typical fighter by default), A^b / (A^b + D^b) with the formula's b = 5.37, times the setting "Strong captives refuse" (default 100 %), at most
  100 %. An even match refuses half the time at 100 %.
- An offer is accepted only when the accept roll passes and the refusal roll (its own, fixed per captive for each game day) doesn't
  (`CaptiveChecks.RefusesForStrength`).
- The RST tooltip adds the chance while the check is on (`CaptivePanel.ResistanceTips`).
- Desk tiles and the Prisoners window show it too (`DeskViews.Fighters`, `CaptiveStrength`, built with the desks' views every 15 ticks): a
  captive's points, and its refusal chance against its holder while the check is on and it has resistance; the desk's faction's fighters
  (champion, best five, whole faction) only while one of its cages holds a captive.
- A captive refusing for strength says so in its category's voice (`Lines.TooStrong`, condition 5239); 5213 is false then, and the plain refusal
  needs both false.

## Warden experience

A captive's resistance falls no lower than a floor until the faction holding it has earned warden experience with the captive's faction
(`Warden/`). Standings are kept per played faction (each clan's own in multiplayer) and per prisoner faction, saved with the game
(`WardenBook`).

- **Earning:** each prisoner or slave sold to a slaver (`SlaveSale`, the overseer's market errand included) or handed in at a jail
  (`Jails.Jail`, the law errand) credits its strength points (`CharacterScore`, read as it is handed over, its own faction) to the seller's
  standing with its faction (`WardenNotes`). A prisoner weaker than the seller's typical fighter (best five's) gives its points times its share of
  that fighter (`WardenRules.Credit`), so selling weak prisoners in bulk opens little. A played faction's own people give nothing.
- **Tiers:** the floor is the setting "Warden floor" (default 80) at tier 0 and falls by a quarter of it each tier, to 0 at tier 4
  (`WardenRules.Floor`). Tier 1 needs "Warden experience for the first tier" (default 1,000 points); tiers 2, 3 and 4 need 3, 7 and 15 times it.
- **Floor:** the captive look sets each captive's floor from its holder's tier with its faction (`CaptiveSystem`, `CaptiveRecord.ResistanceFloor`,
  not saved); nothing lowers resistance below it, and a captive below a floor (an older save) rises to it at its next change.
- **Reckoning:** once a standing has the next tier's experience, its faction is asked (once a game hour, `WardenSystem`) for the first town
  assault in its FACTION `campaigns` list against the holder's outpost holding most of its people in cages and on poles, else the holder's first
  outpost (MeitouClient `PopulationSystem.RequestCampaign`, so the game's own gates apply). The holder hears "{faction} have heard how many of
  their people you hold". A faction with no assault to send opens the tier at once; a holder with no outpost waits. A raid not ended within 5
  game days is asked for again.
- **Outcome** (`IRaidObserver`, matched by faction, campaign and outpost): defeated, retreated or with no assault package, the tier opens; any
  victory of the raiders costs "Warden experience lost to a raid" (default 25 %) of the standing's experience.
- **After a loss**: the raid's "Warden experience lost to a raid" share comes off, the standing rests 48 game hours, and the next reckoning comes
  once its experience is back over the tier's. Escaping slaves give no experience. Warden book save 7 drops the retry flags save 6 kept.
- The RST tooltip adds the chance while the check is on (`CaptivePanel.ResistanceTips`).
- Desk tiles and the Prisoners window show it too (`DeskViews.Fighters`, `CaptiveStrength`, built with the desks' views every 15 ticks): a
  captive's points, and its refusal chance against its holder while the check is on and it has resistance; the desk's faction's fighters
  (champion, best five, whole faction) only while one of its cages holds a captive.
- A captive refusing for strength says so in its category's voice (`Lines.TooStrong`, condition 5239); 5213 is false then, and the plain refusal
  needs both false.

## Warden experience

A captive's resistance falls no lower than a floor until the faction holding it has earned warden experience with the captive's faction
(`Warden/`). Standings are kept per played faction (each clan's own in multiplayer) and per prisoner faction, saved with the game
(`WardenBook`).

- **Earning:** each prisoner or slave sold to a slaver (`SlaveSale`, the overseer's market errand included) or handed in at a jail
  (`Jails.Jail`, the law errand) credits its strength points (`CharacterScore`, read as it is handed over, its own faction) to the seller's
  standing with its faction (`WardenNotes`). A prisoner weaker than the seller's typical fighter (best five's) gives its points times its share of
  that fighter (`WardenRules.Credit`), so selling weak prisoners in bulk opens little. A played faction's own people give nothing.
- **Tiers:** the floor is the setting "Warden floor" (default 80) at tier 0 and falls by a quarter of it each tier, to 0 at tier 4
  (`WardenRules.Floor`). Tier 1 needs "Warden experience for the first tier" (default 1,000 points); tiers 2, 3 and 4 need 3, 7 and 15 times it.
- **Floor:** the captive look sets each captive's floor from its holder's tier with its faction (`CaptiveSystem`, `CaptiveRecord.ResistanceFloor`,
  not saved); nothing lowers resistance below it, and a captive below a floor (an older save) rises to it at its next change.
- **Reckoning:** once a standing has the next tier's experience, its faction is asked (once a game hour, `WardenSystem`) for the first town
  assault in its FACTION `campaigns` list against the holder's outpost holding most of its people in cages and on poles, else the holder's first
  outpost (MeitouClient `PopulationSystem.RequestCampaign`, so the game's own gates apply). The holder hears "{faction} have heard how many of
  their people you hold". A faction with no assault to send opens the tier at once; a holder with no outpost waits. A raid not ended within 5
  game days is asked for again.
- **Outcome** (`IRaidObserver`, matched by faction, campaign and outpost): defeated, retreated or with no assault package, the tier opens; any
  victory of the raiders costs "Warden experience lost to a raid" (default 25 %) of the standing's experience.
- **After a loss** (`WardenStanding.Retry`, warden book save 6): the next reckoning comes once 48 game hours have passed and the standing is
  stirred (`Stirred`): its holder earned experience with the faction again (a prisoner sold or handed in) or one of the faction's people ran from
  it as an escaping slave (slave state 2, seen by `WardenSystem` each slow step). It comes whatever the experience, below the tier's included. A
  save from before keeps the old rule for a loss it already had: 48 hours and the tier's experience.
- The RST tooltip adds the floor, the tier and either the experience toward the next tier or the reckoning under way
  (`CaptivePanel.WardenTips`). A "Warden floor" of 0 turns it all off.

### Raid leaders

Some reckonings are led by named characters of the faction's own (`RaidLeaders`, records made in the late data pass by `LeaderRecords`). Each
leader has a block of 100 record ids from 6000 (`-OpenArms.mod`): his character, band, package, raid and announcement at 0 to 4, his named
fellows from 5, his lines from 10. Saves hold these ids, so they never change. A leader whose source records are missing is left out.

- A leader leads the reckoning of one tier (`RaidLeader.Tier`) while he is alive and free: not caged, held or in a played faction. Otherwise the
  faction's own assault comes. His raid (a FACTION_CAMPAIGN on the game's standard assault AI, never rolled by the faction) has him as its
  `special leader` and his band first in `squads to use`. Its headcount scales with the raid size setting and his band's recruits with the squad
  size setting, as any raid's do.
- The raid is won or lost as any reckoning: the tier opens when the raid is beaten, whatever becomes of the leader.
- **Dust Bandits, tier 0 (floor 80):** Moe (6100), Larry (6105) and Curly (6106), the Dust Prince's servants. They are unique copies of the Dust
  bandit with combat stats 38, about 300 points each (three plain Dust Bandits). Their band (6101) is the three and six to ten Dust Bandits, and their raid
  (6103) gathers 8.
- **Dust Bandits, tier 3 (floor 20):** the Dust Prince (6000), the Dust King's son. He is a copy of the Dust King with his own words for nine of
  his father's dialogues. His band is the Dust King's raiding party with him at its head, filled up with Dust Bandit squads to 30. A standing that
  was already at tier 4 when he first loaded gets one raid from him as soon as its holder has Dust Bandits in its cages or on its poles again
  (`WardenStanding.LeaderMet`). His raid opens nothing and costs nothing.

### Hunt captains

Every faction with no named leader at tier 0 gets hunt captains for its first reckoning (floor 80), made in the late data pass (`Captains`):
a Hunt Captain with his Tracker and Enforcer, unique copies of the strongest character of its town assaults' squads, and six to ten of the
weakest as recruits, in the strongest's squad. Strength (`Captains.Rank`) is the mean of the priced fighting stats as the character record
makes them (its STATS record, else its stat groups); on a tie a squad's leader makes the captains and a member the recruits, and characters
of another faction and named (unique) ones are passed over while any other is left. A faction with no town assault sends none, but for those
in `Captains.RaidsWithoutAssault` (the Hungry Bandits), which take all their campaigns' squads, else the squad templates that name them. The late pass logs each faction's picks
(`hunt captains, <faction>: captains <character> from <squad>, recruits <character>`). They are a leader as any
other (`RaidLeader`, key `captains@<faction id>`): their band, scaled band and raid, priced at 300 and 100 points ("Reckoning points"), sized
to the outpost ("Reckoning size") and on stage with the runner and a talk of their own ("Staged arrival"). Their band has no fixed home: it
comes from and is homed at the faction's town nearest the outpost, and a faction with no town sends its own assault instead. While the Hunt
Captain is dead or held, the faction's own assault comes.

Each faction's block of 10 ids (character 0, band 1, raid 3, fellows 5 and 6, scaled band 9) starts at 100,000 plus 10 times the FNV-1a hash
of its record id modulo 90,000, the next free slot on a clash, so it does not move when other mods come or go.

### Raid men's own lines

Named men with a `Voice` (`RaidLeader.Voices`, in `RaidLeaders.Men` order: Moe, Larry, Curly) have lines of their own, six of each set
(`Warden/ServantLines.cs`):

- **In a cage:** each man has his own offer (root `Open Arms: offer, <leader key> <number>`, condition 5241 and a higher priority than the
  category offers). His caged lines open it and he answers in his own accept and refuse lines; the offer works as any Bandit offer.
- **Barks** (`LeaderVoices`, stepped with the slow look, nothing saved): a man the players hold caged or as a slave, or who joined them, may say a
  line of his state each game hour (chance 0.25) while awake and out of a fight. When another man of his band is caged, dies or joins, each man
  with the players says a reaction naming him. A man who joined barks in a fight at most every 0.25 game hours, in his brethren lines when his
  target is of his old faction. These chances and gaps are pacing only.
- **Chatter:** when a holder's reckoning led by a leader is beaten (`WardenStanding.Beaten`, warden book save 4), each game hour there is a chance
  of 1 in 3 that one of that faction's awake prisoners it holds says one of the leader's `Chatter` lines.

### Staged arrival

A leader with an `Arrival` comes on stage (`RaidStage`, kept in the warden book):

1. A runner (the Runners faction, 6990 to 6992: a shackled copy of the game's Slave) spawns past the stand-off spot and runs to the gate. The
   mod keeps his faction at relation 0 and at peace with the holder and the player, so nobody shoots him. At the gate he cries the raid (large
   interrupting bubbles, written to the dialogue log), runs off and is taken out of the world after 90 game seconds.
2. The band spawns 1,500 units past the stand-off spot, homed at its home town (Dust King Tower), held in the mod's name, sized as in
   "Reckoning size" below. It walks to the spot.
3. At the spot the leader and his fellows talk (`Arrival.Talk`, a speech chain, each speaker facing the last). Each man has his own place
   round the spot (`RaidStage.Place`); one who strays more than 12 m from it sends the band back to theirs, every 8 s at most. The runner's
   orders keep a clock of their own, so they never take the band's turn. Once any man of the band is in a fight, on the way or during the talk, the raid starts at
   once. Then the hold is released and the
   raid is asked for. The campaign takes the band over, led by the leader.

The stand-off spot (`StandOff`) is the first walkable point along the way from the outpost toward the home town, or along a turn of it, that
lies 20 m past the outpost's edge and past every turret's reach. A turret's reach is its range times the square root of 1.5, the game's
largest height bonus. An outpost nobody is at gets the raid at once: if the runner or the band doesn't load within 240 game seconds, or
the spot can't be found, the raid comes without its stage. Each step also moves on after a time limit. Speech chains are not saved, so a
load during the talk sends the band in.

### Reckoning size

A staged band (`ReckoningSize`) brings at least 60% of the outpost's defenders times the squad size setting, rounded up, and never fewer than
the band as made. Defenders are the living characters inside the outpost's radius who are not down or imprisoned and are either played or of
a faction allied to the holder and hostile to the raiders. A bigger band spawns from the leader's scaled band (`RaidLeader.ScaledBand`, id 9
in his block: his band with 1,000 of each recruit, in no raid's squads) with the spawn's member cap at that size, fellows first. There is no
upper cap. Each reckoning writes its sum to the mod's log, e.g. `reckoning size, moe at Jetsom: 46 defenders x 0.6 x squad size 1.5 = 42,
band as made 12, brings 42`. A reckoning the game gathers itself (an unstaged leader's or a faction's own raid) is not scaled; its log line
gives its `num forces` and the raid size setting.

### Reckoning points

A reckoning's men are priced on the War Orchestration Point Buy (SquadArena `results/point-refit`, the formula in "Strength") in the gear they
spawn with: the class and maker level of the weapon in hand (none: a Catun No.3 katana), the heaviest armour worn above cloth and the mean level
of its pieces, and the race. When the band loads, each man's body stats, strength and melee weapon skills are set to the level at which he is
worth his part: 300 points for the leader and his fellows, 100 for everyone else. The formula prices stats 10 to 70 only, so a man worth more
than his part at stats 10 stays at 10. Each price is logged: `reckoning points, moe's band: Moe (Greenlander, Sabre level 5, Light armour
quality 30) at stats 31.5 = 300 points`.

### Reckoning time

The game ends a town assault that has neither won nor lost 4 game hours after it reached the town (`AssaultTimedOut`). A reckoning instead
runs until 4 hours after its first fight (any raider of the campaign in combat), and 12 hours after it reached the town at most, so a band that
never fights times out at 12. One Harmony prefix on the engine's assault step (`PopulationSystem.UpdateAssault`, the same since Meitou 0.28.0)
hands it hours that time out only then (`ReckoningClock`); other raids keep the game's rule. The first fight's hour is not saved: after a load
the next fight seen starts the 4 hours again, still within the 12.

### Return hunts

Only with Rivalry Core (`rivalry.core` 0.6.6 to 0.6.x, optional, called by reflection in `Warden/RivalryLink.cs`). A leader with a `Returning`
notice (Moe) comes back after a standing beat his reckoning (`WardenStanding.Beaten`), as long as one of his named men can come: alive, not
imprisoned and in no squad in the world (the game makes a unique again only then, so one still walking home or recruited waits, and a dead or
held one is left out of the band). `ReturnHunts`, once a game hour:

1. The quarry is the holder's standing character the raiders' faction holds the largest Rivalry Core grudge against (none: no hunt).
2. The hunt is proposed in Rivalry Core's queue for the one hostile party (source `open.arms.return`, key `<leader>@<holder>`, the grudge, the
   faction's travel hours). Once it holds the slot it keeps it (a 6 h claim, renewed hourly) until it ends.
3. After the travel hours (48 at most) the band spawns 2,200 to 3,400 units round the quarry, homed at the leader's home and held, and the
   holder hears the notice. Its men run to the quarry and, within 150, attack it (its squad holds the quarry as an enemy).
4. It ends when its men are all down, the quarry is down or gone, or after 24 h: the band goes back to the game and the slot is released, which
   starts Rivalry Core's rest between hostile parties. Then it is proposed again, for as long as a named man can come.

Those figures are Rivalry Core's own hit squad ones. A hunt is saved without its platoon, which a load finds again by its named men.

## Enslaving and gear

- **Enslaving:** a prisoner in locked irons in a cage or on a pole the player's faction owns (5216) gets the player line `Lines.Enslave`, each
  starting `[Enslave]` (`Lines.EnslaveMark`) so it never reads as talk. Its answer carries effect 5217, which makes it a slave of the
  player's faction (`FixtureRegistry.Enslave`, the game's own state 1). A player who never says it recruits by resistance alone.
- **Lost locks** (`Slavery/ShackleLocks.cs`): every 60 ticks, lockable shackles with no lock get a locked one from their record (`lock level`,
  `hardness`): worn or carried by any character (bags included), or in a storage of a played faction (the desk's drawer included). The engine's
  item copy drops the lock, so shackles bought or taken from a bench came out lockless: worn, they never counted as locked irons, unworn,
  overseers and capturers passed them over, and a save kept them that way. Picked, cut or broken locks are open locks, never missing ones, and stay as they are.
- **Letting out** (`Slavery/SlaveRelease.cs`): a slave of the player's that leaves its cage or pole while it wears locked shackles stays a slave,
  let out to work. One that leaves without them, or with their lock broken or picked, goes free (`FixtureRegistry.FreeSlave`) with a head start of
  10 game seconds in which no fight starts with it on either side (`ICombatEngageFilter`). A slave running away is left to the game.
- **Recruits** (`Slavery/SlaveRelease.cs`): the game's recruit keeps a slave's slave state, so a recruited slave of the player's counts as a
  player character enslaved by its own side (shackles relocked, put back in a cage, Obedient Slave job given back). Each slow look frees any player
  character in slave state that the player's faction owns (`FixtureRegistry.FreeSlave`), recruits from older saves included.
- **Master squad** (`Slavery/SlaveMasters.cs`): the game takes a slave with no master squad for escaped once it is out of an owned cage, and one
  more than about 350 m from its master squad's leader outside every town (engine `ArrestSystem.EscapeFarFromOwner`). A slave let out in irons
  therefore obeys the squad of the overseer who let it out, or of the nearest character of its owner's faction, unless it already has a led master squad.
- **Gear** (`Slavery/SlaveGear.cs`), made in the late data pass from the game's own records, so any mod's look carries over:

| Gear | Made from | Lock | Hardness | Other |
| --- | --- | --- | --- | --- |
| Rusty Leg Irons | the locked ARMOUR "Prisoner Shackles" (else the first locked "Shackles" not faulty or hive) | 10 | 10 | athletics x0.9, value 60; 1 Iron Plates |
| Leg Irons | the same | 35 | 30 | athletics x0.85, value 250; 1 Copper, 1 Iron Plates |
| Heavy Leg Irons | the same | 60 | 50 | athletics x0.75, value 600; 1 Copper Alloy Plates, 1 Iron Plates |
| Masterwork Leg Irons | the same | 85 | 75 | athletics x0.85, value 1500; 1 Steel bars, 1 Copper Alloy Plates |
| Rusty, plain, Heavy and Masterwork Hive Irons | the locked ARMOUR `SHACKLES-BODY` "Hive Prisoner Shackles" (else the first locked "Hive" "Shackles" not faulty), worn on the body | as the leg irons | as the leg irons | as the leg irons |
| Prisoner Pole (`4910`) | the game's Prisoner Pole `18913-small_changes_otto.mod`, else the first cage building with "Pole" in its name, else the cage | as the original | as the original | as the original |
| Travel Prisoner Pole (`4911`) | the same | bonus -40 | x0.5 | 1 building material, nothing else |
| Crude Prisoner Cage (`4912`) | the game's Prisoner Cage `1783-gamedata.base`, else the first other BUILDING with a cage functionality (`function` 8) | bonus -40 | x0.5 | 1 building material, 1 Copper |
| Prisoner Cage (`4913`) | the same | as the original | as the original | as the original |
| Reinforced Prisoner Cage (`4914`) | the same | bonus +15 | x1.5 | 1 building material, 1 Iron Plates |
| Iron Prisoner Cage (`4915`) | the same | bonus +25 | x2.5 | 2 building materials, 2 Iron Plates, 1 Copper Alloy Plates |

- The irons are sold on every vendor list that sells the shackles they copy, in the same list and on the same terms; their ids are
  `5000-OpenArms.mod` to `5003-OpenArms.mod`, the hive irons' `5004` to `5007`. A race with `no shoes` (hivers) has no boots slot, so it wears
  only the hive irons, as the game puts its hive shackles on such a race. The hive irons have no race limit (`races` and `races exclude`
  dropped), so they go on anyone else too when no leg irons are at hand.
- **Metals:** Copper `42158-gamedata.base`, Iron Plates `42159`, Copper Alloy Plates `42160` and Steel bars `579`, else the first ITEM of that
  name; one the game lacks is left out of a recipe or cost (a cost with none left keeps no `construction`). A cage's cost replaces the original's
  `build materials` and `construction`.
- **Smithing** (`Slavery/IronsSmithy.cs`): the eight graded irons are added to the `armour crafts` of every Weapon Smith tier: Weapon Smith
  (`2033-gamedata.base`), Weapon Smith II (`2102`) and Weapon Smith III (`2105`), each through its functionality in the merged data and the
  game's own one (`2035`, `2103`, `2104`; each tier has its own), to every other functionality whose merged data has `weapon crafts`
  (benches mods add, such as UWE's Weapon Smith IV and V and its faction forges), and to the Heavy Armour Smithy's (`2257`, the game's
  functionality `2296` and its building's in the merged data; it keeps its own armour). Each grade's research enables it (`enable armour`). A pair's recipe
  is its `ingredients`: the original draws each listed item of an armour at its total coverage / 100 (1 for the irons, which cover nothing) and
  ignores the amounts, so each grade lists at most two items, one of each. A Meitou that still charges crafted armour from the bench's
  `consumes` makes every pair cost 1 Iron Plates.
- **Shackle Station** (`4916-OpenArms.mod`, `Slavery/ShackleStation.cs`): a bench in the **OPEN ARMS** build menu category for 10 building
  materials, unlocked by the Rusty Irons research. Its look is `OpenArms/Structures/shackle-station.glb` (the import's `900100-OpenArms.mod`,
  1.25 m tall, its forge and open shelf at the front, the model's +Z side); without it, a copy of the Weapon Smith. Its functionality
  (`4917-OpenArms.mod`) is a copy of the Weapon Smith's (`2035`: crafting, Weapon Smithing, one operator, its clip and sound) whose only crafts
  are the eight irons; each grade shows once its research is done. With the model, two of the game's use nodes (`1183-gamedata.base`) stand
  in front, 4.5 units either side of the middle and 8.5 units out, turned -90 degrees so their marker points at the bench, in place of any the
  look had; the Weapon Smith copy keeps the smith's own.
- The poles and cages are records of their own (`<number>-OpenArms.mod`, fixed), so another mod editing or renaming the game's cage and pole
  leaves them alone; only the look and the other fields come from the original when the game loads. They sit with the desk in the build menu
  category **OPEN ARMS**, each in a row of its own, without the original's upgrades, and are unlocked by the mod's research (below). The game's
  own cage and pole still work as pens.
- **Research** (`OpenArmsResearch.cs`), category **Open Arms** in the research window, each topic costing science books (`16855-nodes_otto1.mod`,
  else the first ITEM named "Book"; free in a game without books). A topic is made only when one of its buildings or irons is, and needs
  another only when that one is made:

| Topic | Id | Level | Time | Books | Needs | Unlocks |
| --- | --- | --- | --- | --- | --- | --- |
| Prisoner Cages | `4920` | 1 | 2 | 1 | | Crude Prisoner Cage, Prisoner Cage, Prisoner Pole |
| Reinforced Prisoner Cages | `4921` | 2 | 4 | 4 | Prisoner Cages | Reinforced Prisoner Cage |
| Iron Prisoner Cages | `4922` | 3 | 4 | 4 | Reinforced Prisoner Cages | Iron Prisoner Cage |
| Overseer Desk | `4923` | 2 | 5 | 4 | Prisoner Cages | Overseer Desk, Travel Prisoner Pole |
| Rusty Irons | `4924` | 1 | 2 | 1 | | Rusty Leg Irons, Rusty Hive Irons, Shackle Station |
| Leg Irons | `4925` | 1 | 3 | 2 | Rusty Irons | Leg Irons, Hive Irons |
| Heavy Irons | `4926` | 2 | 4 | 4 | Leg Irons | Heavy Leg Irons, Heavy Hive Irons |
| Masterwork Irons | `4927` | 3 | 4 | 4 | Heavy Irons | Masterwork Leg Irons, Masterwork Hive Irons |

## Overseer desk

The Overseer Desk (`4900-OpenArms.mod`, `Overseeing/`) is built from the **OPEN ARMS** build menu category for 10 building materials once the Overseer Desk research is done. Its look is `OpenArms/Structures/overseer-desk.glb` (the import's `900000-OpenArms.mod`, 1 m tall, the ledger at its flat back, the model's
-Z side); without it, a copy of the game's first table.

- **Placing:** the desk has two of the game's use nodes (`1183-gamedata.base`) at the overseer's spot (`DeskSpot`, below), 3 units either side,
  turned +90 degrees so their marker points at the desk, in place of any the look had (positions divided by the look's `scale`). The build ghost
  draws them as the green figures and arrows, and haulers stocking the drawer come to that side, since the game takes a building's position
  marker from its use nodes once it has two.

- **Overseer:** Work as: Overseer on the desk's menu gives a player character job 5221 there. Assign in the window lists the overseer job and
  every mission's and gives the one picked to the first selected character (`AssignOverseerCommand`): any overseer job at the desk is taken
  from whoever held it first, so picking another job for the overseer switches its mission and picking another character hands the desk over.
  A desk keeps one overseer: another who takes the job from the menu loses it with the line `Lines.DeskHasOverseer`.
- **Pens:** Manage overseer desk on its panel opens the window: up to 5 cages or poles of the player's in the desk's base
  (`OverseerSystem.BaseReach` below), each with a primary work and an auto-work list of workplaces (a finished building of the player's in the base with a mine, farm, research,
  refinery, crafting or furnace function, `function` 1, 3, 4, 10 or 14) and work hours (default 07:00 to 19:00, through midnight when the end is
  earlier; none when both are equal). Each pen's tile shows the cage's lock, the captive held in it (the pen's slave, else any prisoner in the
  cage, "Prisoner:" and its name), its bounty, its strength, whether it is enslaved with the Auto-shackle box beside it, what it is doing, its numbers,
  yesterday's change and the three day average, then its work, hours, ration, caravan and Remove from desk. The window is 1474 pixels wide and at
  least 716 tall; a tile's text that runs past its width wraps onto up to 3 lines (the last shrunk or cut, its whole text in the tooltip), and
  the window grows taller to fit the tallest tile. The desk window and the Prisoners window are drawn on the overlay's Popup layer (`WindowLayer`), over the HUD and the game's
  windows, so their own controls take the clicks on them; on the default HUD layer the Meitou HUD's panels under them took those first.
  - **Bounty** (`DeskViews.BountiesOf`): "Bounty: c.N", what every faction's bounties on the captive add up to, or "Bounty: none"; its tooltip
    lists each faction and amount, largest first. It counts only bounties a jail still pays: an entry with an amount, not yet claimed
    (`BountyEntry.Claimed`), and not the null key no faction books, which the game's bounty panel leaves out too. The Prisoners window's
    Bounty column shows the same, with the same tooltip.
  - **Strength** ("Strength"): "Strength: N points", red from a 50 % refusal chance; its tooltip says everyone is priced in the same gear (a typical Dust Bandit in its own gear is 100) and gives
    the faction's fighters and the refusal chance.
  - **Help** (the window's header, between Choose cages and the close button) explains each row of a tile and the desk's jobs
    (`DeskWindow.HelpText`). A pen's name is the cage's building name (engine `RenameSite`), so a rename there or on the desk shows in both; names
  set on a desk before 0.4.44 are moved onto the building once, when it has none.
  - **Choose cages** (the window's header, or an empty tile) lists every cage and pole of the player's in the base, 24 a page, each with who is
    inside and which desk runs it ("on this desk", "on" and the desk's name, or "free"). Pressing a free cage adds it and one another desk runs is moved here, while this desk has room; one
    on this desk is taken off. A cage belongs to one desk.
  - **Settings belong to the cage** (`OverseerBoard.Kept`): work, hours, ration, auto-shackle and caravan stay with it when it moves to another
    desk, is taken off a desk, its desk is torn down, or its slave escapes or dies; a new captive put in it inherits them. A cage that is gone is
    forgotten.
  - **A cage owns its slave** (`OverseerBoard.Claim`): the overseer puts a slave back only into the cage that owns it. A player's slave found in
    another of the player's cages (the player put it there) makes that cage its owner, and the old cage is left unused. A cage given a new slave
    lets go of the last. Travel poles never take a slave.
  - While its slave is out (alive, still the player's slave or escaping, not in the cage), the pen keeps its cage (`Reservations`): Capture,
    Capture in Town, the travel poles and a captor of the player never put anyone else in it. Nor does the game's own caging, whoever orders it
    (the player's Put in, another mod's town guard such as Fiefdom's, an arrest): `CageGuard` patches the engine with Harmony so its cage finder
    (`FixtureRegistry.FindCage`, or `FindCageAmong` where the game has it) leaves such a cage out, Put in on it answers "no free cage nearby" (`ArrestSystem.ChosenCage`), and the caging
    itself (`FixtureRegistry.Imprison`) refuses anyone but the pen's slave. A missing target is logged and leaves that way unguarded.
  - With Fiefdom loaded, every cage and pole a desk runs is handed off from it (`FiefdomCages`): one filter given to
    `FiefdomApi.RegisterCageFilter` (by reflection) refuses them, so Fiefdom's guards, jailors, stewards and porters don't cage, sentence,
    enslave, release or feed anyone there. The filter reads the desks live (`OverseerBoard.Run`, published each step and on load), so a cage
    leaves Fiefdom when a desk picks it and comes back when it is taken off. The cage picker shows a cage no desk runs as "controlled by
    Fiefdom" instead of "free". A Fiefdom without the call changes nothing (logged).
  - Set Primary Work (once set, the workplace's name) opens the work picker (`WorkPicker`): every workplace in the base sorted by name, 24 a
    page, with the slave's level in the skill its work uses (the operated function's `stat used`; only the skill's name while the slave is out
    of the world), narrowed by the search box above it (`WorkPicker.Shown`: a caption with the text in it, any case; the pages count what it
    keeps). The current one is greyed; "No primary work" clears it.
  - **Auto-work** (Configure Auto-Work, with copy and paste icons beside it, `gui/copy.png` and `gui/paste.png`): a screen over the tiles
    (`DeskWindow.AutoWork`). On the left, every workplace in the base by name in a scrolled panel as wide as the longest caption needs, filtered
    by the search box above it (any case); those on the list ticked, the primary work greyed. On the right, the cage's ordered list: a workplace
    dragged onto it goes before the entry it is dropped on (a marker shows where) or last over empty space, and a double click adds it; an entry
    dragged moves, dragged back to the left or double-clicked comes off (`AutoList`). "Decide based on work skills" tries the list by the
    slave's level in each workplace's skill, best first, list order among equals. Instructions sit at the foot. Each change is sent at once
    (`SetAutoWorkCommand`), each cage keeps its own list (saved with the pen, at most 64), and the copy icon keeps one list and its box in the
    window that the paste icon sets on another cage.
  - A workplace's panel has **Enable Slave Work** and **Disable Slave Work** while one of the player's desks has it in its base: the first adds
    it to the end of the auto-work list of every cage those desks run (not one whose primary work it is), the second takes it off every such
    list (`SlaveWorkCommand`).
  - A save from before auto-work makes Work 1 the primary work and Work 2 the auto-work list (Work 2 alone becomes the primary work).
- **Rounds** (`OverseerJob`): the overseer walks to the first pen with work and spends 0.05 game hours there, then picks the next; with none, it
  stands behind the desk where it can read the ledger (`DeskSpot`, 1.35 m behind its middle on the -Z side, turned with the desk), faces it and
  looks again every 0.1 game hours. A walk that hasn't arrived after 1 game hour is given up and the next leg picked.
  - **Other jobs while idle** (`OverseerJob.Decide`): while no pen needs it (no leg to a cage, a hungry captive, a body or a storage) and a
    job below the overseer job in the character's list can run, the overseer job steps aside and that job runs (smithing, hauling). The game
    walks the job list again at every think (15 ticks) and the first job that can run wins, so with Overseer at the top of the list the
    overseer drops that work as soon as a pen needs it; a fetch walk under way ends first. With no other job it watches from behind the desk.
    Away from the cages it spots fewer slaves sneaking off, and it doesn't calm slaves near it as an overseer on its rounds does (Volatility).
  - A walk to a cage, the overseer's and a slave's going home alike, ends at its door side (`PenSight.Front`): the use node nearest its middle
    (`FixtureRegistry.ExitSpot`, where the game stands one let out), on the floor there; a pole, with none, at its middle. The middle alone sent
    the walk to the nearest floor, which can be a gap between the cage's back and a wall.
  - It feeds a hungry slave inside first (`Lines.OverseerFeed`): one unit of food (an ITEM of `item function` 3) from its own inventory into the
    slave's, which the slave eats by itself (engine `FeedSystem`). With none on it, it first fetches up to 5 units from the nearest storage of the
    player's in the base that holds food. With none there either, the slave is not fed first (`OverseerBoard.FeedsFirst`,
    `PenSight.FoodAtHand`): the rounds go on as if it were fed, so it is still let out to work or travel, and its tile says "No food in the base"
    (`DeskViews.NoFood`). The base (`OverseerSystem.BaseReach`) is the band of the player's
    town holding the desk (1.5 times its radius, 375 m outside one), never less than 100 m.
  - **Auto-shackle** (each pen, off by default, the check box on its tile): after feeding, it goes to the captive held in the cage (an NPC, or
    another faction's player character; not the cage owner's own player characters or an animal) that wears no locked shackles or is an NPC not
    yet the player's slave, but only when it is new to the cage (`Pen.Checked`) or when it is the slave about to be let out (work hours or the
    caravan) (`OverseerBoard.ShackleNow`). Never in between: a captive that slipped its irons keeps its chance to pick the cage and run. Shackling
    first takes every unworn, unbroken pair its captives carry (not in a bag) into the overseer's pack (`OverseerJob.Confiscate`), so a captive's
    own loose pair goes back on it. A player character is shackled, never enslaved (`Lines.OverseerIrons`, "Waiting for leg irons" on
    the tile, or "Needs leg or hive irons" / "Needs hive irons: none on the overseer, in the drawer or in storage" when no pair at hand fits it; a prisoner left alone
    shows "Prisoner, not enslaved"), through the bars with the cage left locked. A prisoner first drops its boots,
    body armour, helmet and weapons (hip and back) in front of the cage (`Shackling.Strip`). Its irons: a locked pair it wears stays, a worn pair
    whose lock is open is locked again, else it puts on a fitting pair it carries (leg irons first, else hive irons; only hive irons on a race with no
    shoes), else first fetches up to 2 fitting pairs from its desk's drawer, else from the nearest storage of the player's in the base holding
    one. With none to be had, the captive waits. Once its irons are locked a prisoner becomes the player's
    slave (`FixtureRegistry.Enslave`).
  - **Hourly walk past** (`PenAction.Inspect`, every pen, `OverseerBoard.InspectHours`): once a game hour after feeding and shackling, it
    walks to each pen's cage holding a captive. It never checks the irons of a captive sitting still. A captive it sees (its spot meter,
    Overseers' spot meters below) in the act of escaping (the game's escaping state, a rebel at its shackles or the cage's lock,
    `OverseerJob.InTheAct`) is stopped; one it does not see gets away with it. Stopped means: it learns a level of stealth
    (`PickingLesson`, up to 100), its rising ends
    (`RebellionSystem.Quell`), shackles it picked open are locked again, its loose irons go into the overseer's pack, it is the player's slave
    again, and the overseer calls it out (`Lines.OverseerCatchesPicking`). Any character of the player's who sees a slave at its locks stops it
    the same way at any time (`OverseerJob.CatchAtLock`). A caged rebel tries a lock every quarter hour. A runaway already out of its cage is chased at any time (below). The time of the last walk and the captive it found are
    saved with the pen.
  - In the work hours it unlocks the cage of a slave wearing locked shackles and lets it out (`Lines.OverseerLetOut`). A slave without them
    stays in ("Needs locked leg irons to work"), since letting it out would free it.
  - It locks a cage left open on a slave inside (`Lines.OverseerLock`, `LockCheck`), working it for a third of its other work's time (about
    2 s) with the crafting bench clip `generic use` (`LockClip`, a mod combat move; a fight or a stagger interrupts it and it tries again):
    - Quality Q = 25 + the cage record's hardness + its `lock level bonus`, 10 to 95 (Prisoner Cage 75, prisoner pole 55, spiked cage 50).
    - Skill S = 0.75 Engineering + 0.25 Dexterity (with modifiers); skill term T = (S - 40) / 5, rounded.
    - Pass chance P = 50 + 1.2 (S - 40) - 0.5 (Q - 75) times the Lock check difficulty setting, 5 to 95. A roll (0 to 99) gives margin
      m = P - roll: clean (m at least 50) adds 5 to 10, good (above 0) 0 to 5, sloppy (above -30) -20 to -10, botched -35 to -25.
    - The lock is left at Q + T + that term, 5 to 100, and the tile shows "(clean lock)", "(sloppy lock)" or "(botched lock)" until the next.
      The lock line's tooltip gives Q and the desk's overseer's P.
    - It trains Engineering as a lockpicking roll trains Lockpicking: 1.2 passed, 0.24 failed, times the race's Engineering multiplier and the
      Locking XP setting, through the engine's skill curve. Saves before layout 10 keep a sloppy lock as sloppy, any other as good.
  - With no pen work, it feeds the hungry captive in the nearest of the player's cages and poles in the base (`Captives`), prisoner or slave,
    the same way: one held there alive, below 1.5 hunger (150 on the panel) and with nothing to eat on it. A pen's own slave goes by its ration.
  - With no pen work and nobody to feed, it takes a body out of the nearest of the player's cages and poles within 100 m of the desk (a pen's or not) and leaves it
    in front of the cage for others to deal with (`Lines.OverseerCorpse`).
- **Slave duty** (`SlaveDuty`, goal 5220, desire 0.9 in the urgent tier for the slaves a desk let out and 0 for anyone else, listed in every
  race's `AI Goals`): in the work hours the slave works its primary work, else goes down its auto-work list (`SlaveDuty.WorkplaceOf`,
  `Order`, `Choose`). It only goes where there is work (not a farm that needs none while it grows: nothing to harvest or clear, no empty input;
  not a workplace whose work ended by itself for it within the hour) and a free place (fewer characters operating it, or sent there this step,
  than its `max operators`). It keeps at a workplace it fell back to until that work ends by itself or for an hour (`StretchHours`), then
  goes back to a higher one with work and room. With no work anywhere it stays at the first with room; with no room anywhere it waits at the
  desk until a place frees. A player's character keeps at its primary work while it has room, idle farm or not. After the work hours it
  walks back and steps into its cage within 5 m of it, left open for the overseer to lock. Each hour it operates counts as slave work. The game
  ends an operator's work by itself (an input runs empty with none to fetch, a farm needs no work, a haul trip ends) while the duty still holds
  the slave, so a slave no longer operating in its work hours is started again, at most every 3 game seconds (`SlaveDuty.KeptTask`).
- A pen with no workplace that stands (built, whole and the player's, `Workplaces.Has`) keeps its slave locked in through the work hours; only
  its caravan going lets it out.
- **Rations** (each pen, Food on its tile): Scraps, the overseer gives nothing and the game keeps the slave at hunger 1 (malnourished); Meals
  (default), fed when hunger is below 2 and it carries no food; Full, below 2.5.
- **Runaways** (`OverseerChase`): a pen's slave the game tags escaping (state 2, still owned by the player) within 150 m of the desk is attacked by
  the desk's overseer (`Lines.OverseerChase`); one sneaking off only once it is found (`Sneaking.Found`, Rebellion below). Once down it is the player's slave again (`Lines.OverseerCaught`), obeying the overseer's squad,
  and when it wakes its duty walks it back to its cage. The desk shows it as "Ran away".
- **Discipline** (`OverseerDiscipline`): an overseer on its rounds and on no chase beats a pen's slave out of its cage within 30 m of it and
  100 m of the desk when the slave misbehaves, until it is down, then stands down (`Lines.OverseerCaught`). It gives up after a game hour, or
  when the slave dies, is caged again or leaves the desk's reach. The knockout and the damage lower the slave's volatility and resistance by
  the rules above.
  - **Plotting:** a slave whispering of a rebellion (Rebellion below) is beaten whenever the overseer catches it (`Lines.OverseerOverhears`),
    and its plot ends: it doesn't rise.
  - **Temper:** a slave whose volatility is above 25 (where rebellions start) is beaten at most once a game day (`Lines.OverseerPunish`).
- **Drawer:** the desk is a resource storage (the game's `function` 2 functionality) that takes only shackles: every locked ARMOUR, the game's,
  other mods' and Open Arms' irons, with room for 10 of the biggest (5 by 2). A "Hauling to" job on the desk keeps it stocked.
- **On the cage's panel** (`CageAssignment`): each of the player's cages and poles shows bars under its Condition: "Desk: <desk>" (or "Desk:
  none"), then for one on a desk "Overseer: <name>" (or none) and, when it belongs to a slave, "Belongs to: <slave>", with "(on loan)",
  "(with the caravan)" or "(out working)" while the slave is not inside. Refreshed with the desk windows (every 15 ticks).
- The desks and pens are saved with the game.

## Prisoners window

A base of the player's with an overseer desk gets a **Prisoners** line on its town panel (`AddTownPanelLines`, `Ui/PrisonerUi.cs`): its value is
the Open overview button, its tooltip "N held, N restless" (captives in the base's desks' cages and pens; restless = a slave above volatility 25).
The window (`Ui/PrisonerWindow.cs`, 1300 pixels wide) has three tabs; right of them, while a desk measured them, the owner's fighters
("Your fighters: champion N, best five N, whole faction N points", "Strength").

- **Overview:** each desk of the base (name, cages used of 5, overseer, Open desk), a row per cage: name, captive, enslaved, bounty, strength
  ("points (refusal %)", the desk tile's tooltip), status, volatility (slaves only), resistance, and Move, which lists the base's other desks that reach the cage and have room; picking one sends
  `AddPenCommand`, so the cage moves with its settings as from the desk's cage picker. Below, the base's cages no desk runs, each with Give to
  desk.
- **Work and income:** the hours the base's let-out slaves worked over the last 30 days by job, most first: the building they operate (by its
  record's name), a caravan's mining when they operate a node, or Rented out while on loan. Beside it the money slaves earned the base's owner
  over 30 days and today: Rented out (`Loans.LendTo`), Sold (`SlaveSale.SellTo`), Bounties (`Jails.HandOver`), counted for all the owner's
  bases together.
- **Volatility trends:** the average volatility of the newest day against a week before (rising, falling or steady within 1), a bar per day
  (red on a day a slave was restless), and a row per day: average volatility, peak, average resistance, held, restless, hours worked.

`Prisoners/PrisonerSystem.cs` samples every 30 ticks: desks belong to the outpost they are members of (`TownLookup.MemberTown`), hours are the
game hours since the last sample, mood averages each sample's captives. `PrisonerRecords` keeps 30 days per base and per faction and is saved
with the game (layout 1). The view crosses to joined players as `open.arms:prisoners`.

## Put back in cage

With any of the player's characters selected, right-clicking a slave of the player's that is out of every cage shows **Put Back in Cage
(<cage>)** (`Overseeing/HomeCages.cs`, `DeskUi.ReturnRow`). The cage is the one that owns the slave (`Pen.Slave`), on a desk or loose. The
nearest selected character that can carry lifts the slave (awake or downed) with the game's lift order and puts it in that cage with the game's
put in cage order, so the slave gets home while its overseer is down. Shift puts it behind the carrier's orders, so
one character returns several slaves in turn. A runaway has the row once it is down (knocked out or crawling), and the overseer's hourly
walk past makes a caged runaway obey again. The row is greyed while someone else is in the cage, and absent for a runaway on its feet, a
slave on loan, one in a cage, one no cage owns, or one now of another faction than its cage's. The server takes the command only for the sender's own slave (`return-to-cage`). The view
carries each slave's home as `OpenArmsView.Homes`, refreshed with the desk windows.

## Stray slaves

A slave of the player's out of every cage, not carried and owned by no pen is a stray (`Overseeing/StraySlaves.cs`, every 60 ticks). The
nearest desk whose base reaches it takes it into its first pen with an empty cage whose own slave is gone (none, dead, or no longer the
player's slave) and not on loan, one that stays home first. The pen is set to stay home (its caravan behaviour, a jail or sale trip's included, is for the
slave that is gone), and from then on its overseer looks after it as a let out slave, and Put Back in Cage shows that cage. The game's
log says `stray: <slave> had no cage to go home to; the desk by <desk> takes it into its cage <cage>`. A stray no desk reaches, or with no such
pen, is left as it is.

## Panel order

On a Meitou with `UiBuildingAction.Priority` (set by reflection, `Ui/PanelOrder.cs`), Manage overseer desk and a travel pole's buttons show
above other mods' building panel buttons (priority 10); Assign slaves keeps load order (0). Without it the buttons keep load order.

## Capturing

`Capturing/`: jobs 5230 Capture and 5231 Capture in Town. A character has one of them at a time: giving one takes the other's place.

- **Giving them:** with characters selected, right-click a downed hostile for Capture, or a cage, pole or Overseer Desk of the player's for
  Capture in Town. The row is greyed while none of them carries shackles. Choosing it gives the job to those carrying shackles; Shift gives it to
  all of them. Capture takes the downed hostile it was chosen on first.
- **Where:** Capture works on captives within 300 m of the capturer and takes them to cages, poles and desks within 1500 m of it. Capture in
  Town works within 1.5 times the radius of its building's town for all of them, whichever cage, pole or desk it was given on: the band out to
  which the game still counts a character as in that town, so its gates are covered. A town's radius is its `town radius mult` times 250 m
  (the Hub's is 250 m, so 375 m there); an outpost's is its own. A building in no town takes 375 m. It ends with the building.
- **The work**, in this order:
  1. Carrying a captive, the capturer puts it in the nearest free cage or pole, or carries it on until one is free.
  2. A shackled captive on the ground (one the job shackled, or a hostile) is lifted and put in the free cage or pole nearest it (the game's
     lift and put in cage orders). With none free, Capture in Town leaves it where it lies; Capture carries it, or leaves it with the setting
     "Capture only into a free cage" (off by default).
  3. A downed hostile (out cold or crawling, free, in no shackles, of a faction hostile to the player's) the capturer carries a fitting pair for
     is shackled: it walks over and puts them on in about 5 seconds, locked. What the captive wore in that slot goes into its inventory.
  4. With no fitting pair, the capturer fetches up to 2 pairs from the nearest desk whose drawer holds one.
  5. With no pair to be had at all, a downed hostile is lifted and caged as it is, or carried (left, as in 2).
  6. With a first aid kit, a prisoner in one of the player's cages or poles who needs first aid gets it (the game's first aid order).
  7. Carrying no shackles at all, the capturer stocks up at the nearest desk with any.
- The player's own slaves are never captives, whatever faction they came from: the job leaves them alone downed, shackled or carried, so an
  overseer with Capture carrying a slave on a trip keeps it.
- With the setting "Shackle with no free cage" off, steps 3 to 5 wait while no cage or pole in reach is free, so no pair goes on a captive
  left on the ground or carried. Captives already shackled are still caged or carried as in 2.
- Cages and poles are the player's free buildings with a cage functionality, from any mod, but the peeler (`CaptureCages`). Two capturers never
  take captives to the same cage at once.
- Body irons (hive shackles and hive irons) fit anyone; leg irons fit only a race with shoes. Of the pairs at hand, leg irons go on first
  (`CaptureRules.Preference`, `CaptureScan.Best`).
- **Take Out** (`TakeOut`): with characters selected, right-click a prisoner in one of the player's cages or poles, or that cage or pole, for
  Take Out. The nearest selected character that can carry walks there, unlocks it once within 4 m and lifts the prisoner out with the game's
  lift order, awake or not, to put it in another cage. It gives up when the walk stops short or takes over a game hour; the cage is locked again
  when the lift cannot start. Caging locks a cage, and the game lifts no one out of a locked one.
- **Disarming** (`Disarm`): the capturer takes what the captive wears in its hip and back slots when it shackles it, when it lifts it, and when
  it puts away one it carries. The weapons go into the capturer's inventory, else onto the ground at its feet.
- A lift or first aid order that cannot start leaves that character alone for a game hour; a put in cage order, that cage.

## Caravan

`Overseeing/Caravan.cs`: a pen's Configure Caravan Behavior button on the desk opens a screen (`Ui/DeskWindow.Caravan.cs`) that picks what its
slave does with the desk's overseer (`Pen.Caravan`): Stay Home, Go with the Overseer (the mission of the overseer's job, or wherever the player
leads it), Mine Nearby Copper, Stone or Iron, Rent, Sell, or Turn in to Police. Its cage, work and hours stay its own.

- **Rotation** (`Missions.Plan`, `Missions.Next`): the desk's caravan missions are those of its pens, each once, in pen order. The overseer runs
  one a day: when any pen has primary or auto-work, a day of base work (every slave at its work) comes between missions; without, the missions
  follow each other. On a mission's day only that mission's pens go; the rest work at the base. A trip under way finishes before the next day is
  planned, and a loan that is over makes the day a rental's until it is fetched. The screen shows the rotation and today's mission. Saves from
  before keep a slave that went with the overseer on Go with the Overseer.
- **Town** (`Missions.Destinations`, `Desk.Towns`): for Rent, Sell and Turn in to Police the screen lists the towns that keep that dealer (a
  slaver, a borrower, a jail the overseer may use) within 11 km of the desk, and the nearest always, at most 12, nearest first. A picked town
  (shared by the desk's pens with that behaviour) restricts the trip's town and its dealers or cells to that town; Nearest (default) keeps the
  choices below.

- **Leaving:** the overseer lets a slave that goes out of its cage whatever the hour, if it wears locked leg irons ("Needs locked leg irons to
  travel" without). Once every slave that goes is out, the overseer makes no rounds and is the player's to lead.
- **On the road:** each slave out with the caravan follows the overseer in formation (the slave duty goal, `CharacterTask.Follow`), shown as "With
  the caravan". One more than 12 m behind runs to the overseer instead, sent again every 3 game seconds, and follows again within 5 m; a follow
  or catch-up that something stopped while the duty still holds the slave starts again (`SlaveDuty.FallsBehind`). The overseer hands a hungry
  one a unit of food from its own pack within 10 m, by the pen's ration.
- **Travel pole** (`Overseeing/TravelPoles.cs`): a Travel Prisoner Pole (known by its id, `4911-OpenArms.mod`) of the player's offers "Put a caravan slave on the pole" on its panel while a
  slave of a caravan of the pole's owner is out of its cage within 30 m of it, and puts the nearest on it. "Take the slave off the pole" lets it follow again. A poled
  slave stays with the caravan ("On a travel pole"); its own cage stays its home and the game doesn't take it for escaped (it is held by its owner).
- **Working** (Assign slaves): with a character leading a caravan selected, a machine's panel (a building with a mine, research, refinery,
  crafting or furnace function, `function` 1, 3, 4, 10 or 14, anyone's) offers "Assign slaves". The overseer is ordered to operate it, and while it
  does, every slave of its caravan out of its cage operates it too ("Working with the caravan"), counting as slave work. When the overseer stops,
  they follow it again.
- **Coming home:** a slave called home keeps following ("Coming home with the caravan") until the overseer is within 100 m of the desk, so it never
  walks home alone (the game takes a slave far from its master squad's leader for escaped). Then its duty takes it back to work or its cage, and
  the overseer's rounds start again.

### Owner on the road

`Slavery/SlaveOwners.cs`: the game takes a slave more than about 350 m from its owner outside a town for escaped, and without an owner character
it measures from the master squad's leader, who may stay at the base while a caravan travels. Where the running game has the slave owner
character (`FixtureRegistry.SetSlaveOwner`, found by reflection), a slave out with a caravan answers to its overseer and one on loan to its
borrower; back home it answers to its master squad's leader again.

## Missions

`Overseeing/Missions.cs`: besides Work as: Overseer, the desk offers one job per mission (jobs 5224 to 5228 and 5238), on its menu as Work as: market, rental, copper, iron or
stone overseer and Work as: law enforcement (Meitou refuses a caption over 32 characters, and the mod then does not start). Its holder is the desk's overseer
and makes the same rounds, but the pens on caravan duty (Go with the Overseer, or the day's mission in the rotation) go out only when its mission has work, and it leads them itself. Fiefdom
lists every mod's job offers in its Work tab, so a Fiefdom resident can hold one; the desk still keeps one overseer.

- **Take slaves to market:** while a pen on caravan duty holds a slave of the player's, the overseer lets those slaves out, walks them to the
  nearest slaver (a character of a faction not hostile to the player's whose dialogue carries the sale, 5219) and sells them there as the
  sale's dialogue does ([Selling slaves](#selling-slaves)), then walks home.
- **Rent out slaves:** the same, to a borrower (dialogue carrying the loan, 5223) drawn at random among those within 11 km of the desk (the reach
  of the game's merchant visits, FACTION_CAMPAIGN `range far` 11000), else the nearest; never one of a roaming squad (a patrol or caravan, an
  unpinned `Platoon`, `Missions.Roaming`), which would walk off with the slaves; it lends every caravan slave ([Loans](#loans)) and walks
  home. Once a loan is over it walks to each slave and takes it back, then lends them again.
- **Law enforcement** (`Overseeing/Jails.cs`): while a pen on caravan duty holds a prisoner (a slave of the player's, as the caravan's irons make
  it), the overseer walks them to the nearest free cell of a jail: a cage in a police station or barracks (the building's designation 7 or 2,
  from the squad housed in it) of a faction not hostile to the player's that keeps the law (not `not real`, no bandits or slavers, booking bounties
  itself or under its `legal system`) and has no bounty on the overseer. Within 30 m of the cell (on the ground) it hands in every caravan
  prisoner within 50 m, one to each free cell of that faction within 60 m: the game cages it (`FixtureRegistry.Imprison`), it is nobody's slave
  any more, its irons come off into the overseer's pack (left on, unlocked, with no room), and the game's claim pays its bounty from that faction
  (`ArrestSystem.Claim`, "Received c.N reward"; half for the dead). One with such a bounty serves the game's sentence; one without serves 100
  game hours, unpaid. The jail's jailers let it out when its time is served. The overseer says one of `Lines.OverseerJailed` and walks home.
  With no jail loaded it walks to the nearest town of such a faction whose squads (its residents, bar squads and default residents, with the
  faction's `residents` unless the town overrides them) include a police station's or barracks' squad.
- Only characters near the player's are loaded, so a slaver or borrower in a far town is not found. With none loaded, the overseer walks its
  caravan to a town that keeps one (`DealerTowns`): a placed town of a faction other than the player's and not hostile to it, one of whose
  housed squads (residents, bar squads, default residents) has a member whose dialogue carries the sale (or loan). A sale takes the nearest to
  the overseer, a loan one drawn within 11 km of the desk (else the nearest). On the way it looks again every 0.1 game hours and heads for the
  first dealer loaded; reaching the town (its radius, at least 50 m) with none, or finding no such town, it rests 24 h at home.
- A slaver or borrower who takes the overseer for an enemy, or whom the overseer takes for one (the game's enemy test, squad memory and faction
  relations, `CharacterFacts.RegardsEnemy`), is no dealer; a chosen one who turns hostile on the way is dropped for another. Before a sale or
  loan sets out (a loan to fetch back first sets out anyway) the desk checks that a dealer or a town keeping one exists. With none the caravan
  stays home, the desk window shows why in red above the tiles, the desk looks again every game hour, and once each morning (6:00 to noon) the
  overseer by its desk says so (`Lines.OverseerNoSlaver`, `Lines.OverseerNoBorrower`, `Lines.OverseerNoJail`). A law enforcement desk does the
  same with no jail loaded and no town keeping one.
- **Mine copper, iron or stone:** in the work hours of a pen on caravan duty, it walks them to the nearest mining node (a machine with the mine
  function, `function` 1, whose output's name holds copper, iron or stone, nobody's or the player's) and works it with them ("Assign slaves",
  [Caravan](#caravan)); after the hours it walks them home.
  While it stays home the desk window says why in red above the tiles (`Missions.StaysHome`, `Missions.NoNode`): no pen on caravan duty,
  none of their slaves able to leave (`CanLeave`), outside their work hours, or no node of its ore (while it rests a day).
- A trip goes on through any other order: an overseer on a leg found with no walk under way 0.02 game hours after its last send (the
  player's move order done, a walk cut short) is sent on at once, else every game hour or when its goal moves 10 m (`Missions.Resends`). Only
  turning the overseer's jobs off (`CharacterOrders.Jobs`) or taking its mission job away ends the trip.
- On every leg but work at a node the overseer keeps its caravan together (`Missions.PaceFor`): with a slave more than 15 m behind it stops and
  waits, with one more than 30 m behind it walks back to it, and it walks on once the farthest is within 8 m. A slave it could not gather in a
  quarter of a game hour (stuck where no walk leads out, or out of the overseer's reach) is fetched ([Carrying a slave](#carrying-a-slave)),
  unless it is running away: that one is left behind for the rest of the trip.
- **Pace** (`CaravanPace`, as Close Ranks paces a leader): while it leads, the overseer walks no faster than the slowest caravan slave on foot
  (its top speed, or another mod's speed cap on it when lower), and slower while a slave falls behind: at that slave's full pace within 5 m,
  falling to three quarters of it at 15 m, so the slave catches up without the overseer stopping. It holds whatever walk, run or group speed
  the overseer is set to, through the engine's speed caps (key `open.arms.caravan-pace`), and is lifted as soon as the overseer waits, walks
  back, fetches a slave, works a node or the trip ends. Slaves who are down, carried, lent or left behind don't count. Not saved.
- **Fighting back** (`Missions.DefenceFor`): the game's move order makes a character ignore attackers, so an overseer attacked under melee
  (`CharacterFacts.UnderMeleeAttack`) or in a fight while it walks, works a node or lifts a slave for the trip drops that order (and any slave it
  carries) and fights back as the game's AI does. The trip gives it no order while it fights, and sends it on at once when the fight is over.
- A pen's slave counts toward setting out only when it can come along: out of its cage already, or wearing locked shackles, so the overseer
  lets it out (`Missions.CanLeave`). One without them stays in, so a trip for it would wait for a caravan that never forms.
- A deal that sells or lends nobody (no caravan slave within 50 m of the dealer, or a dealer who cannot take them) sends the overseer home to rest
  24 game hours, as a trip with nobody to go to does, instead of setting out to the same dealer again at once (`Missions.RestsAfter`).
- A trip ends once the overseer is within 100 m of the desk; the slaves then go back to work or their cages. A leg that takes over 2 game days
  is given up and the overseer walks home. With no slaver, borrower or node to go to it walks home and waits 24 game hours before it looks again.
- **Where it goes** (`CaravanErrands`): an overseer on a trip has the status "Caravan" in its character panel (the bounty panel's status box,
  shown for a character with no game status), its value what it does: "Taking slaves to market in <town>", "Renting slaves out in <town>"
  (the town it seeks, or the one its slaver or borrower stands in, else the dealer's name), "Gathering slaves for market" while it waits at
  home, "Taking prisoners to the jail in <town>", "Taking slaves to mine iron", "Mining iron with the slaves", "Fetching rented slaves back from <town>" (the town the lent slave stands in, else "Fetching slaves back from a loan"), "Heading home with the
  caravan". The
  game's Goal line shows the walk, not the job, since the trip walks the overseer with a move order. On the way to a town a market or rental
  overseer calls it out in a bark (`Lines.OverseerToMarket`, `OverseerToRent`, 24 lines each) when it first heads there and every game hour
  after (`Missions.Announces`); a rental overseer fetching slaves back calls out their town the same way (`Lines.OverseerToFetch`, 24 lines), and
  a law enforcement overseer the jail's town (`Lines.OverseerToJail`, 24 lines).
- **A caravan slave's talk:** talked to on a trip, a slave of a pen that goes with it opens with what it is taken to do (condition 5233, its
  errand: 1 market, 2 rent or fetching a loan, 3 mining, 4 home, 5 law; `Lines.CaravanOpening`), then offers the talk. Each errand's root scores one
  over the captive root, and a Hiver's (category Hive, "this one") one more. Its lines name the town with the token `/OPENARMS_TOWN/`, which
  reads "town" without one. The roots are made after every other record, so the other records keep their ids.
- **Trip log:** each decision of a trip is one line in the game's log, `trip: <overseer> ...`: setting out and how many slaves are ready, the
  dealer it heads for and how far, waiting at home for its caravan and why (slaves still to be let out, none out of its cage), leading the caravan
  out, a deal, a rest and its reason, and the end of the trip.
- **Debug (F10):** the row "Open Arms: start selected overseer's trip" (`TripDebug`) sets out each selected character's trip at once when its desk
  has a mission, no trip under way, and caravan slaves ready (or, for a rental, a loan over to fetch): it cuts short a 24 hour rest and skips the
  wait for work hours (a mining trip outside them walks home at the node). The status line says what each selected character does, or why not.
- A desk on a trip is saved with the game.

### Carrying a slave

`Overseeing/SlaveCarry.cs`: on a mission leg, an overseer that can carry (awake, left arm good, hands free) picks up a caravan slave that is
knocked out or crawling at once, and one it could not gather (above), with the game's Pick Up order (225), which walks it there. An awake slave is lifted
too ([Picking up slaves](#picking-up-slaves)).

- If it has not picked the slave up within 6 game minutes, or cannot, it moves the slave beside itself (half a metre towards where it stood, on
  walkable ground) when the slave is within 20 m, and tries once more for 6 minutes; a slave farther away is left behind. A moved slave it cannot
  pick up follows from there.
- It carries the slave on with the caravan and puts it down once the slave can walk and is 5 m from where it was lifted: with the game's Put
  Down when it regards the slave as friendly, else it lets go, since the game's Put Down knocks out a body its carrier does not regard as friendly.
  A slave still on its shoulder at the end of the trip is put down at the desk.
- A slave on its shoulder when it reaches the slaver, borrower or jail is let go of at once (`SlaveCarry.Free`) and sold, lent or handed in
  with the rest: the game cages or hands over no body on a shoulder. One the dealer or jail did not take is put down.
- A slave missing a leg (a stump or a crushed leg, `Cripples.Legless`) still on its shoulder at the end of the trip is put into its own
  pen's cage with the game's Put in cage order (108, `SlaveCarry.HomeCageOf`), not put down.
- The caravan guards carry the downed slaves the overseer can't ([Caravan guards](#caravan-guards)): it picks a fallen slave up first.
- A carried slave's duty is not restarted while it rides; one running away is not carried.

### Slaves who can't walk

`Overseeing/Cripples.cs`: a slave who can't walk on its own is one the game makes crawl (awake, a leg down or gone, `MedicalState.Crawling`).

- **Work:** it is not let out in its work hours, nor with a mining caravan: it stays in its cage ("Can't walk, kept in the cage" on the tile).
- **Selling, renting and handing in:** of the caravan pens' slaves who can't walk, one goes (one already out with the caravan, else the first in the desk's
  order, `PenSight.CarriedCage`) and the overseer carries it as above; the others stay in their cages and don't count toward setting out.
- **Missing a leg:** a slave missing a leg is never rented out (`Loans.Lendable`, `Cripples.Carries`): a rental trip leaves it in its cage, and one
  that loses a leg on the road is carried home into its cage. It is still carried to a sale or a jail.
- **Loans:** a rental trip sets out for a loan over whose slave can't walk only while its overseer can carry (`SlaveCarry.CanCarry`), and
  fetches one such slave per trip (`Cripples.Fetchable`); one who can walk is fetched first.
- **On the road:** before lifting a caravan slave who can't walk and needs first aid, the overseer bandages it with the game's First Aid order
  (25), for up to half a game hour (`SlaveCarry.BandageFor`). Without a first aid kit the game refuses the order and it lifts the slave at once.
- Each time, the overseer says one of `Lines.OverseerCrippled`, at most once a game hour per slave.
- A slave lent while the overseer fetches or carries it is put down and left with its borrower.

## Picking up slaves

`Slavery/SlaveLifts.cs`: the game lets a player's character pick up only a body that is down or a standing friend. Open Arms lets any of the
player's characters pick up a slave of its own faction, awake or not, that is not caged, carried or carrying anyone, with two Harmony postfixes:

- on the carry system's standing-friend check (`CarrySystem.AwakeFriend`), which the Pick Up order (225) and a lift's approach each tick ask for a
  player's carrier. It is over 100 bytes of IL, so the JIT never inlines it and the postfix always runs;
- on the context menu's verbs for a standing character (`ContextMenuWindow.StandingVerbs`), adding Pick Up on such a slave where the menu has none.

A game without either method (renamed upstream) logs which is missing, and that part does nothing: slaves are then picked up only when down, or
the menu shows no Pick Up on a standing slave.

## Slaves on the map

`Ui/SlaveMap.cs`: the world map shows each of the player's slaves in the world as a yellow character dot (tooltip "Slave", and for a slave on
loan whom it is lent to and until when, [Loans](#loans)), from the zoom levels
the game shows its characters at. The game draws only the player's own characters, and a slave keeps its own faction.

## First aid comes first

`Patients`: the game's first aid asks its patient, or the patient's carrier while it is carried, to stand still (62 Standing still, urgent
tier), and any order wins over that ask. So while a medic treats, or walks to treat, a character (any other than itself), the mod's tasks hold
off: a mission's trip drops its walk, lift or work order and waits (`Missions.Tends`; the slave on the overseer's shoulder stays there), then
sends the overseer on at once; Capture drops its lift or put in cage order and plans no step until the medic is done, then puts the carried
captive away (`CaptureJob.Tend`); a slave's duty yields while it is treated (`SlaveDuty`). A carrier treating the one it carries keeps its own
first aid order. The trip log says "stands still for first aid" and "is done with first aid and goes on".

## Caravan guards

`Overseeing/GuardJob.cs`: Work as: Caravan guard on the desk's menu gives a player character job 5229 there, any number per desk. While the desk's
caravan is out, a guard follows the desk's overseer among the slaves (`CharacterTask.Follow`); with the caravan home the job doesn't run and the
guard does whatever else it would.

- **Defence** (`GuardJob.Foe`): like the game's Bodyguard (45), a guard fights whoever attacks the overseer, itself or a caravan slave, in that
  order, with the engine's own bodyguard fight (`FollowDefence`): the attacker the Bodyguard plan would take on. The fight ends on its target and
  the guard follows the overseer again. A guard carrying a slave fights too; once the fight is over the downed slave is picked up again.
- **Carrying** (`GuardCarry`): a caravan slave knocked out or crawling is the overseer's to pick up first. A guard takes one only while the
  overseer already fetches or carries another slave, or can't carry: the nearest guard who can carry walks to it with the game's Pick Up order
  (225), tries for 6 game minutes, carries it on behind the overseer and puts it down once it can walk and is 5 m from where it was lifted. At a
  sale or jail the slave is let go of and sold or handed in as above, and one lent is put down by its borrower. When the trip ends a slave still
  on a guard's shoulder is put into its cage if it is missing a leg, else put down. Not saved: after a load the overseer and the guards look again.
  The guards are everyone holding the guard job at the desk (`GuardJob.At`), read from their job lists, and anyone of the overseer's faction who
  follows it by a Follow order or a Bodyguard or Staying close job (`GuardJob.Followers`); those only carry, their fights are the game's.
  A guard keeps giving its pick up order while its own follow takes over, then moves the slave beside itself after six game minutes and gives up
  after as long again, as the overseer does (`SlaveCarry.StepFor`). Each carry, and why nobody picks up a
  downed slave, is a line in the game's log, `guard carry: ...`.

With Fiefdom loaded, the desk's menu offer is replaced by 3 guard places per desk in Fiefdom's Work tab
(`FiefdomApi.RegisterJobKind`, by reflection), so Fiefdom's residents can fill them. Fiefdom is an optional dependency, `>=0.5.6` with no upper
bound: Meitou refuses Open Arms outright while an installed optional dependency is outside its range, and the reflection falls back to the
desk's menu if Fiefdom's API changes.

## Selling slaves

`Slavery/SlaverLines.cs`, `Slavery/SlaveSale.cs`: wherever any mod's dialogue lets the player choose to trade slaves with a character (a player's
choice, a line spoken by 1 T_TARGET or 2 T_TARGET_IF_PLAYER as the game's slave traders' are, carrying DA 41 CHOOSE_SLAVES_SELLING or DA 42 CHOOSE_SLAVES_BUYING, or answered by a line carrying one), the late data pass adds the
player's offer of their own slaves to the same choices (`Lines.SellSlaves`, records `4800-OpenArms.mod` onwards).

- The slaver buys every slave of the player's (state 1, not escaping) within 50 m of it (`Lines.SlaverBuys`, 5218 above 0, effect 5219), a caged
  one taken out of its cage. With none there it says so (`Lines.SlaverSeesNone`).
- It pays for each by its combat skill, the average of its best attack (melee or martial arts), melee defence, dodge, strength and toughness:
  skill x 400 / 3 cats, rounded to 10, at least 400. A fresh recruit fetches 400, one with combat skills around 30 fetches 4000, one around 60
  8000. It says the total (`Lines.SlaverPaid`).
- Each sold slave becomes the slaver faction's slave, obeying the slaver's squad (a slaver with no squad leaves it with no master and no owner
  character, where the game's hand-over keeps the old ones). Its duty ends at once, so a caravan slave stops following the overseer.

## Loans

`Overseeing/LoanLines.cs`, `Overseeing/Loans.cs`: wherever any mod's dialogue lets the player trade (DA 1 TRADE), clear a bounty (DA 49
CLEAR_BOUNTY), sell prisoners (DA 50 PLAYER_SELL_PRISONERS), conscript (DA 44 CHOOSE_CONSCRIPTION) or hire (DA 46 CHOOSE_HIRING_CONTRACT) with a
character, the late data pass adds the player's offer to lend the caravan's slaves to the same choices (`Lines.LoanSlaves`, records
`4810-OpenArms.mod` onwards): merchants, police and barracks of any town and any mod.

- The character, of a faction other than the player's, borrows every slave of a caravan (out of its cage, with the caravan, not on a pole or on
  loan) within 50 m of it for 72 game hours (`Lines.BorrowerTakes`, 5222 above 0, effect 5223). With none there it says so
  (`Lines.BorrowerSeesNone`).
- Each slave pays the player 400 cats and raises the borrower's faction's relation toward the player's by 1.
- A slave on loan stays the player's but obeys the borrower's squad, so it keeps by the borrower (the slave duty goal follows it) and the game
  doesn't take it for escaped. The desk shows "On loan for N more hours", then "Loan over, waiting for the overseer". The slave's own status
  (label "Loan") and its map dot's tooltip say whom it is lent to and until when ("On loan to X until day N, HH:MM"; "a borrower" while the
  borrower is out of the world).
- Once the loan is over, the player walks the desk's overseer to the slave: within 10 m it obeys the overseer's squad again and rejoins the
  caravan (`Lines.LoanCollected`). A borrower that dies or leaves the world ends the loan at once and the slave obeys the overseer again; a slave
  that dies or stops being the desk's faction's ends it too, and the overseer leaves it be.
- The overseer doesn't feed a slave on loan.

## Rebellion

`Rebellion/`: each slave of the player's rolls its rebellion once a day at 20:00 (`RebellionRules.Plots`, the chance above).

- **The night before:** a slave that rolls a rebellion whispers it (`Lines.RebelWhisper`) and the desk shows it "Whispering with the others". It
  rises at a random hour of the next day (`RiseAt`), unless an overseer catches it first (Discipline above).
- **Joining:** when it rises, every other slave of the player's within 500 m of it, or that it met in a volatility interaction that day, rolls
  once and joins at 50 percent (`Joins`).
- **Rising:** each rebel calls out (`Lines.RebelRise`), the game takes it for an escaping slave (state 2) and the desk shows it "Rebelling". It
  rises one way (`WayOf`, percent):

| Way | Chance | What it does |
| --- | --- | --- |
| Pick locks | 25 | Tries its locked shackles, then its cage, every 0.25 game hours; one try opens at 50 plus its lockpicking minus the lock level (1 to 95). Free of both, it sneaks out. |
| Sneak out | 20 | Walks 800 m away from the player's nearest character, sneaking until found (below). |
| Arm | 20 | Without a weapon, goes for one (`FindWeapon`); armed, attacks the player's nearest character within 100 m. |
| Attack | 25 | Attacks the player's nearest character within 100 m. |
| Attack a slave | 5 | Attacks the nearest other slave of the player's within 50 m. |
| Rescue | 5 | Its old faction's people within 300 m attack the player's nearest character while it sneaks out. |

- A caged rebel works its locks (95) or waits for a rescue (5). A fighter with nobody in reach sneaks out instead.
- **Sneaking off:** every fleeing rebel takes the game's sneak order (slower, by its stealth). It counts as found once it fights or an overseer
  spots it (`Sneaking.Found`); from then on it stops sneaking and runs, and its overseer may chase it. Its sneak order is taken off when it is
  found, taken back, quelled or gets away.
- **Overseers' spot meters** (`OverseerLookout`, every 10 ticks, not saved): the game gives a player's character no view cone and no stealth test,
  so its own meter finds any sneaker within sight range in a few seconds. Instead each overseer on duty keeps Open Arms' own meter on each
  sneaking runaway of a human's, filled as the game fills an NPC's on a sneaking player (engine docs/game/perception.md "Spotting a sneaker"):
  in view (the overseer's facing, the range with the light of both, the runaway's stealth, half for a crawler, and the engine's sight ray for
  walls and terrain, `EngineSight.Clear`, ending 1.5 m short of a caged slave so its own bars do not hide it) it fills by the seconds over the game's spot time for the overseer's task; out of view it empties over 260 s. The runaway is spotted
  when the meter was already full. Other characters of the player's do not count for runaways. A slave at its locks (escaping, caged or in
  locked irons and not sneaking off, `OverseerLookout.AtLock`) is watched the same way by every free character of its owner's on its feet,
  with the slave's stealth: a skilled one in the dark or behind their backs gets away with it, a clumsy one is seen within seconds.
- **Success:** a character of the player's knocked out within 15 m of a fighting rebel makes the rebellion a success. Every fighter calls out
  (`Lines.RebelFlee`) and sneaks out.
- **Ending:** a rebel is no longer followed once it is dead, a slave again, or more than 600 m from every character of the player's. A rebel out
  of its cage within 150 m of a desk is chased by its overseer (Runaways above).
- The plots and rebels are saved with the game.

## Playing as a slave

`Captivity/`: a player character a faction enslaves (the game's own capture) is walked through a story from the cage to freedom. Its stage,
standing, guards, bribes, fellow slaves and revolt are saved with the game. It adds no dialogue codes: its talk is replies in the game's
conversation window, its search a verb on containers.

### The start

A player character that starts the game a slave out of any cell (The Slaves, or a mod's start) has no master squad, so the game takes it for
escaped at its first look and its owner's people beat it until it is caged, in the original too. Open Arms (`Captivity/SlaveStart.cs`), for its
first 2 game hours while it was never caged:

- makes the owner's nearest squad its master at once, and undoes an escape the game tagged before that;
- lets nobody start a fight with it unless the player orders it, until it strikes one of its owner's people;
- has the nearest guard walk it to the owner's nearest free cell within 300 m (`CaptivityLines.ToTheCell`) and lock it in; that guard is its owner
  character on the way, where the game has one. The story goes on
  from that cell. With no free cell it stays out, still its owner's and safe in town.

### Capture

- The slaver's leg irons (`CaptivityRecords.Irons`, athletics x0.25: a runner of 16 to 24 mph walks 4 to 6 mph) replace the game's shackles;
  a race with no shoes gets the slaver's hive irons (`5022`), worn on the body.
- The shoes go to the slaver. Everything else the player wore is tagged as theirs, and the guard holding it locks it in the owner's nearest container
  within 200 m. When the player moves to a new cell, a guard carries it along and locks it in by the new cell.

### Reinforcements

The first time a player character is caged at a place, 4 of the owner's own guards walk in from 360 to 440 m away. The place's guards are the owner's
people within 60 m; the squad is saved and leaves an hour after nobody it guards is held there. Reinforcements and the road's escort copy the template of
the owner's squad round the place with the most members up to 4, the nearest of those (`Guards.Template`), never a lone boss when a bigger
squad is there. While the slaves are in, a guard of the squad more than
60 m away walks back to a spot 25 m from the cells, and every 0.8 game hours (about a minute and a half) one guard in turn walks up to the cell
(`Captivity/CageRounds.cs`).

### The first day

A day (the first day, the road) starts at roll call, or within 2 game hours of it for a slave down at 6 am; one up later waits for the next
roll call.

1. **Roll call, 6 am:** the guards let out the player and 2 caged slaves, line them up in front of the cells, search them and speak.
2. **Breakfast:** a slave less than half full is fed a little.

On every other day (caught and caged, waiting to be sold on, on the road) the player gets the same ration once a game day from roll call
(`CaptivityCrew.Ration`), down, carried or caged alike.
3. **The dig:** at the nearest iron, copper or stone deposit within 2 km, until 2 ore or 3 game hours, the ore handed to a guard. With no deposit,
   the guards walk them 25 m round the place picking up rubbish for 2 game hours.
4. **The walk back:** two guards talk of the road ahead, or, where the player is already at its last stop (Rebirth for the Holy Nation, the last
   slave market for anyone else), of it staying there; the slaves are caged.

### Sold on

- The morning after, a slaver escort of 4 comes to the cell (the place's guards stay the player's master until it is there), takes the gear and walks the player in irons town by town (legs up to 15 km) to
  Eyesocket, or to Rebirth for the Holy Nation, which buys no slaves (a player held at Rebirth is the Holy Nation's, whatever its owner's
  faction is called). Where the player is already held at its last stop, it is bought or kept there.
- On the road the escort's guide (its squad's leader on its feet and not fighting, else the nearest member that is) walks to the next town and
  the player follows the guide, as the game walks its own slaves; the guide stops while it is more than 8 m ahead (`Escort.Lead`). The
  player's follow order is given again every quarter hour, at once when it stands idle. Walked to the town itself, its owner behind it, the
  player walked away from its owner by the game's escaping test, and every passer-by of the owner's faction took it for a runaway.
- Each other escort member on its feet and not fighting follows the player (the game's staying close, given again whenever its squad's own AI
  takes it off, `Escort.Keep`). A player
  caught on the road after running is not carried back to the cell it left: the escort takes it on (`CaptivityCrew.CarriedBack`).
- On the road the player's owner character is the nearest escort member on its feet (`Escort.OwnerFor`), so the game's walk-away test (354 m
  from the owner outside a town) measures to whoever is beside it, not to the escort's leader.
- A player down on the road (knocked out or crawling) is tended: the nearest escort member on its feet gives it first aid and the rest stay by it
  until it is up (`Escort.Tend`). A player bleeding on its feet stops while the nearest escort member on its feet gives it first aid
  (`Escort.Bandage`).
- From 14:00 the escort cages the player in the town it reaches (a free cell within 300 m of its centre, the gear locked by it); between towns at
  night, or with no free cell, it camps round the player. It sets out again at roll call.
- At Eyesocket the escort walks the player to the town's nearest slaver within 300 m (a character whose dialogue buys slaves, as the overseer's
  market trip finds), who buys it as the player's own slaves are bought (Selling slaves): the slaver says the price and the player becomes its
  faction's slave. With no slaver there the town's faction takes it. Standing starts again at 0. The Holy Nation keeps its own at Rebirth.
  The new owner's guards come and its nearest person welcomes the slaves.
- Handed over, the escort lets go: a member of another faction carrying the player puts it down, and the rest stop where they stand
  (`Escort.LetGo`). A runaway on the road taken by another faction's slavers within 300 m of its last stop's centre (the game's own catchers at
  Eyesocket) is sold there: it works for them as if the escort had sold it (`Escort.Taken`).

### Daily work

- Each roll call the guards let out the player and up to 6 of the owner's slaves, search and feed them, pick one of the 4 nearest jobs within 300 m
  (a farm, a well, a mine or a refinery, by day), march them there and set them to it. With no job, they walk the rubbish round. At 20:00 they are
  caged again.
- **Leash:** out of the cell, 200 m from every guard and the owner's people brings a warning, 350 m a chase: the guard who saw it and the 3
  guards nearest the player attack, and the downed player is caged again with standing at 0. Only those 4 keep after it; with none of them
  standing, or after 1 game hour, they give up and it is loose. A slave the guards sent to work (the first day's dig,
  the daily job) is measured from the way between its place and that work too, so guards held back by a town's own orders don't make a slave on
  its way a runaway. On the road the leash holds once the escort has set out with the player.
- **Between roll calls** (caged on arrival and waiting for the road) a player the game's own slave work leads out of its cell (its master's Gather
  slaves, Follow slavemaster) is put back at once. To keep it from being led out at all, its cell is on the give-up list of every one of the
  owner's people within 300 m, renewed every step (`CaptivitySystem.HoldCage`): the game's gatherers skip a cage on it.
- **No bounty:** from the start of its guards' chase until 1 game hour after it ends, a slave's crime against its owner's faction is dropped and
  its bounties are held where they stood when the chase began (`Punishment`): hitting back at its owners' blows is no assault for the law.
- **Carried back:** a chased player who goes down is picked up by the nearest standing guard, its chasers first, and carried to its cell, which is
  locked behind it. Not in after 0.8 game hours (1.6 while carried), it is put straight in; with no guard who can lift it, only within 100 m of
  the cell, else it lies where it fell as its owner's slave; up on its own feet, it is let be.
- **Escort lost:** a player whose escort falls on the road is loose through no act of its own (`PlayerCaptive.Lost`, saved): taken back, it
  keeps its standing. One already in a cell when its escort is gone (the game carried it to one) starts again from that cage. An escort on the
  road takes up none of the game's own "find a cage and put in" (goal 112), which carried a downed captive back to the cell the road began at.

### The minder

The game's walk-away test measures from the slave's master squad leader: a move order to a point more than 25 m from that leader, walked away from
it outdoors, makes the slave an escapee at a guard's first look. In a large camp such as Rebirth that leader can stand across the camp, so a step
of a few feet tripped it. `Captivity/Minder.cs` gives each captive a minder, one guard of the owner's nearest squad (spawned 20 to 40 m away, saved,
leaving an hour after it is no longer needed), everywhere but on the road. A minder belongs to the slave's current owner: once the game hands the
slave to another faction, the old owner's minder walks off and the new owner's is sent. A slave out of a cell with no minder standing (after a load
too) gets one; a minder squad still unloaded after 0.2 game hours (about 20 seconds) walks off and another is sent. A minder knocked out or killed
is not replaced while the slave stays out (the slave's chance to run); the next one comes after the slave has been in a cell. A slave in a cell
gets no new minder, and a beaten one, one unloaded that long or one of another owner walks off. A minder wears high quality mercenary plate (each
ARMOUR record named from "Mercenary Plate", in place of what it wore in that slot).

- Out of a cell the minder follows the slave (the game's Staying close, which keeps up as it moves) and is its owner character, so the game
  measures a walk away from the minder and a short step never walks away from its owner. The master squad stays the place's guards, whose slave
  goals the Obedient Slave job works through. On a game without owner characters (`FixtureRegistry.SetSlaveOwner`, found by reflection) the
  minder's squad is the master instead.
- Every 1.5 to 3 game hours (3 to 5 minutes) it says so and walks 25 m off for 0.4 game hours (about 45 seconds): the slave's chance to slip away.
- Off a break, a slave more than 40 m from its minder that is not obeying (sneaking, without its Obedient Slave job, or walking a player's order: a walk, work or follow its guards ordered is no player's order) and
  not off on a search is warned (The warning). An obeying slave its job walked off is caught up with.
- In a cell the place's guards are its master again and the minder goes about its own business.

### The warning

`Captivity/EscapeWarning.cs`. When the game takes a captive out of a cell and out of a revolt for escaping, or its minder finds it far off, it is the
owner's obeying slave again and its minder (else the owner's nearest person within 60 m) calls to it (`CaptivityLines.EscapeWarning`). It then has
0.05 game hours (about 5 seconds):

- Stopped, or back at its Obedient Slave work (not sneaking, no player order under way), it is let be.
- Still walking off, it is escaping: the caller says so (`CaptivityLines.MinderAlarm`) and the captive's guards go for it.
- Fighting the owner's people (its fight aimed at one of them, not a raider it fights for its master), or walking off again within 0.25 game hours (about 25 seconds) of a warning, it is escaping at once.
- A slave off on a search, down or carried, or walking where its guards sent it (an order of ours: following the escort's guide, to work, to
  roll call), is only taken back: no warning, and nothing counts toward escaping or against its standing (`EscapeWarning.Ignores`).
- A tag is nobody's fault when the one the slave answers to (its owner character, else its master squad's leader) is gone or down (the game
  frees a slave whose escort was beaten) or 300 m or more away (the game tags a slave about 354 m from it: its owner walked off). The slave is
  only taken back (`EscapeWarning.NoFault`); one that really ran is caught by the leash, measured from its guards.
- A second tag within 0.25 game hours of a warning is escaping only if the slave went on more than 5 m farther from the one it answers to;
  a burst of tags while it stays (a fight round it) is one incident (`EscapeWarning.WentOn`).
- A warned slave knocked down or carried during its grace is not judged then: its grace waits, and once on its feet it has 0.1 game hours
  (about 10 seconds) to get up and back to its work.
- An escaped slave the game lets lie low to an ex-slave (12 hours after its escape) is still chased and carried back while its guards are after it.
- Escaping with nobody there to call to it, it stops where its guards sent it and is loose.

The owner's people start no fight with a captive that isn't chased, escaped, rising or caged, unless it is a defence or the player ordered it, so the
game's own call of an escapee waits for the warning.

### Obedience

`Captivity/Obedience.cs`:

- With no escort, minder or place guards to obey, a captive keeps a master whose squad leader lives, else the owner's nearest squad with a living
  leader becomes its master, one whose AI gives slaves goals first.
- Every half game hour an obeying captive out of a cage that lost its Obedient Slave job (a removal, a split) gets it back toward its master.
- An escaping captive that stays among its owner's people (one within 60 m) for half a game hour, not chased, rising, fighting, down, sneaking or
  locked up, is its owner's obedient slave again, with standing -20.

### Standing

0 to 100, shown on the character panel with a Last change line; the tooltip lists the last 6 changes with their game day and reason
(`StandingNotes`, `CaptivityUi.Tooltip`, saved with the book). Each loss, a sale, a disgrace and a guard's call back ("no penalty") posts a
message with the reason; a day's work and quiet day post one message at the day's turn; reaching 25, 50, 75 and 100 posts one. A repeat of a
disgrace or a call back within a game hour is the same incident, told and logged once. +2 for each game hour working a machine for the owner or out at the day's work under guard in work hours (within 30 m of the machine it was sent
to, or on the rubbish round), +4 for each game day without trouble; -20 when a guard
within 20 m sees the slave sneaking or at a lock, or catches it scrounging; 0 when recaptured (not after its escort fell) or after striking one
of the owner's people (an aimed blow: a swing that reaches one in a shared fight does not count). A guard
within 20 m who sees a slave working its cage's or its irons' lock stops it and says so (`CaptivityLines.CaughtAtLock`). Seeing is the engine's
own sight test, as for a crime witness (view, light, walls and the slave's stealth while it sneaks, `EngineSight.Sees`, `CaptiveWorld.Witness`;
the ray ends 1.5 m short of a caged slave, so its own cage's bars do not hide it).
A character's senses are not used: they hold no entry on the characters its look did not gather, its own slaves among them. One caught picking
the lock (not cutting or forcing its irons, `CageRounds.Picking`) learns a level of stealth, up to 100 (`PickingLesson`).

### Earned freedom

At 100 standing the slave may ask a guard for its master. The guard sends for it (the master squad's leader, else the owner's nearest squad leader),
it walks over and speaks in its group's voice (slavers, nobles, bandits, the Holy Nation, others), and once the slave thanks it (or after half a game
hour) frees it: the irons come off, the gear stays locked away, and the owner's relation with the player's faction rises by 20 (from 0 if below).
The Holy Nation casts out a slave who isn't a Greenlander or Scorchlander.

### Scrounge

A container verb, offered only while an enslaved player character is selected: the slave walks over and searches it for about 10 seconds (a
notice says when it starts), once per container per game day. Each search is the game's steal roll against the owner with the nearest guard within
40 m who sees the slave watching; caught, it is a theft, standing drops by 20 and the guard searches the slave. Unseen, one search in 10 finds something (of those,
percent): a bandage 45, the cheapest food 40, a knife 10, a hacksaw 3, a small bribe 2 (`CaptivityRecords.Bribe`, value 50). Finds are tagged, so a
search takes them back.

### Bribable guards

- A third of a place's guards take bribes, never fewer than 2. Each guard answers three small talk questions a day (pay, the boss, the slaves); a
  bribable one complains, a loyal one defends the boss or mocks the slaves, and a loyal one answers at most one vaguely.
- A small bribe given to a bribable guard buys one unlock that night after 22:00, the irons or the cage. Given to a loyal guard, it is refused and
  standing drops by 10. Asking one guard for both gets a mocking refusal. The lock closes again at roll call.

### Fellow slaves

A talk a day with each of the owner's slaves raises its trust by 20. At 40 it names a guard who takes bribes, at 60 it teaches (lockpicking and stealth
train twice as fast for a game day), at 80 it gives a blade kept back from the work, at 100 it will rise for certain. Asked to rise, once a day, a slave
agrees at 50 percent plus half its trust.

### Revolt

- A slave who agreed offers three hours for the revolt. At that hour every slave who agreed calls out, becomes an escaping slave
  and rises its own way (Rebellion above, aimed at the owner): ironed or caged rebels work their locks, the rest sneak out, arm themselves or attack
  the nearest guard within 100 m. A guard knocked out within 100 m of a rebel wins it: the fighters flee.
- A rebel 600 m from every guard is free. It makes its way to the Hub (else the nearest town not hostile to it), sneaking while enemies are within
  50 m. When a player character comes within 30 m it walks over and offers to join the player's squad, with no recruitment talk.

## Execution

- Jame's Execution mod (Workshop 3838346946) gives characters a death item, and the game kills a downed body whose death item is taken. The game's
  looting goal (177) has no test for a prisoner, so an NPC guard near the player's cages scavenged a comatose captive and killed it.
- `Slavery/CaptiveLootGuard.cs` guards the player's captives that carry a death item: down, in a cage or on a pole the player's faction owns.
  Each tick it lists them; its desire filter (`IGoalDesireFilter`) puts goal 177 at 0 for any NPC within the finder's range of one (100 units,
  `CarrySystem.ScavengeRange`), both as a goal to pick and as the goal it holds, so a loot already under way stops. Such an NPC loots nothing
  else nearby either while the captive lies there. The player's own looting and every captive job are untouched. Without a death item (no
  Execution) nothing changes.

## With KenZzz

With KenZzz (0.15.0 or newer) loaded, in either load order, Open Arms reads its `KenZzz.KenZzzApi` by reflection (`Overseeing/KenZzzLink.cs`),
never through a reference; without it none of this applies.

- **Setting out:** a mission's overseer with less stamina than **Overseer Caravan Minimum Stamina** (default 50), or one Auto-Sleep has in bed or
  on its way there, stays home; the desk says why.
- **On a trip:** once Auto-Sleep wants the overseer in bed (its faction's Auto-Sleep, Sleep by Day, Sleep at Night), the trip's order is dropped
  and a carried slave put down, since Auto-Sleep sends only a member with no order queued. The leg gives no order while it walks to bed and
  sleeps, and goes on once it is up. Without a bed within an hour (Auto-Sleep's own retry) it heads home and sleeps there.
- **At home:** the overseer job's rounds are a job, which Auto-Sleep's Sleep order interrupts. An overseer Auto-Sleep sent to bed looks for no
  sneaking slaves, chases no runaway and beats no slave, so no order of Open Arms gets it up.

## Multiplayer

- Needs Meitou 0.28.0 (`apiVersion` 9): networked commands and snapshot extras.
- Every player faction counts as the player (`Played`): the host's (`world.Player`) and each of `world.Players.Factions`. A prisoner's
  conversation, a slave's owner, a desk's, cage's and pole's owner, loans, sales and rebellion follow the faction that owns them; money goes to
  that faction (`PlayerFaction.Money`, the host's `world.Player.Money`). A desk works only its own faction's base (`Missions.FactionOf`): its
  cages and poles, workplaces, storages (food and irons), hungry captives and bodies, never those of another faction standing near it. A cage owns, and its desk's overseer watches, chases, takes
  back and beats, only a slave of its own faction: another clan's slave held in it stays that clan's.
- Only the server runs the mod's systems. `Network/ViewSource.cs` publishes `OpenArmsView` (captive numbers, slaves, playing as a slave,
  Capture, desks, cage rows, caravan leaders, poles, errands) with each snapshot, registered as `open.arms:view` (the Prisoners window's
  records as `open.arms:prisoners`); every window, panel line,
  menu row and map dot reads it from the shown snapshot (`ViewFeed`, once a frame), on the host too. Dialogue tokens are worked out on the server
  and read the systems.
- Every setting that changes play is the server's: a game hosted from the title uses the host's, a dedicated server the `modSettings` of its own
  `meitou.user.json`. On a game with server-wide mod settings (engine `ModSettingsGroup.MakeServerWide`, called by reflection in
  `Network/ServerSettings.cs`) every setting but What's new's is server-wide: each player's game holds and shows the server's values, greyed
  for all but the host and admins, whose changes go to the running server. On an older game a joined player's page shows their own values,
  which the server ignores.
- `Network/Commands.cs` registers every command the interface sends (`open.arms:<name>`). The server takes one from a joined player only when the
  desk, cage or pole it names belongs to that player's faction, or every character it names does.
- The desk's jobs on its right-click menu: a Meitou server refuses a joined player's own job order for a mod's job type (until MeitouClient fork
  PR 285 is released), so `Network/OfferedJobs.cs` patches the menu's offered rows (`BuildMode.OfferedJobs`, Harmony postfix) to send
  `take-offered-job` for the mod's rows; the server gives the job to the sender's selection as the game gives an offered job.

## Loading screens

- Seven paintings ship as `OpenArms/gui/loading_screen_openarms_1.dds` to `_7.dds`: each fitted whole into 1920 x 1080 with black bars, never
  cropped, DXT1 like the game's own pictures. The csproj copies `gui/` into the build output, so the package and the Play deploy carry it.
- An engine that shows mods' `loading_screen*.dds` pictures (MeitouClientSandbox `fork`, not yet upstream; the Mods page can turn a mod's off)
  adds them to the Meitou mode loading screen. Other engines ignore the files.

## Settings

| Setting | Values | Effect |
| --- | --- | --- |
| Prisoner lines | Open Arms (default), Recruit Prisoners | whose lines a prisoner Recruit Prisoners covers hears |
| Reboot code length | 3 to 8, default 6 | symbols in a robot's whole reboot code |
| Capture only into a free cage | On, Off (default) | Capture given on a body picks nobody up while no cage or pole in reach is free; off, it carries them until one is. Capture in Town always waits for one |
| Shackle with no free cage | On (default), Off | off, capturers shackle, fetch shackles for and lift downed hostiles only while a cage or pole in reach is free |
| Locking XP | 0 to 300 %, default 100 | Engineering an overseer gains per lock, in percent of one lockpicking roll's training |
| Lock check difficulty | 0 to 200 %, default 100 | how much a cage's quality over 75 lowers the overseer's pass chance (0: never) |
| Recruit unique characters | On (default), Off | off, a captive whose record the game marks `unique` gets no offer ("Unique characters") |
| Strong captives refuse | 0 to 200 %, default 100 | the refusal chance, in percent of the captive's odds of beating your fighters (0: off; "Strength") |
| Captives compare themselves with | Best five (default), Champion, Whole faction | which of the faction's numbers a captive measures itself against |
| Warden floor | 0 to 100, default 80 | the lowest resistance falls at warden tier 0, falling a quarter each tier (0: off; "Warden experience") |
| Warden experience for the first tier | 250 to 5,000 points, default 1,000 | tier 1's experience; tiers 2 to 4 need 3, 7 and 15 times it |
| Warden experience lost to a raid | 0 to 100 %, default 25 | the share of a standing's experience a lost reckoning costs |
| Recruit difficulty from combat skill | 0 to 300 %, default 0 | points the captive's best combat stat takes off the offer's chance, in percent of the stat (100: a fighter of 60 loses 60) |
| Overseer Caravan Minimum Stamina | 0 to 100, default 50, shown only with KenZzz | an overseer under it stays home from a caravan ("With KenZzz") |

## Dialogue codes

| Code | True when the subject |
| --- | --- |
| 5200 | holds a weapon that cuts at least as much as it bludgeons |
| 5201 | holds a weapon that bludgeons more than it cuts |
| 5202 | is imprisoned in a locked cell or on a locked pole |
| 5203 | holds a weapon |
| 5204 | is of the category the value names (compared) |
| 5205 | is spoken for by Open Arms: the setting is Open Arms, or none of the packages the game reads for it is Recruit Prisoners' |
| 5206 | (any subject) the setting is Recruit Prisoners |
| 5207 | is a robot whose reboot code was entered |
| 5208 | is a robot whose panel rests after a wrong code |
| 5209 | is a slave the player owns |
| 5210 | has this volatility (compared, 0 to 100) |
| 5211 | has this resistance (compared, 0 to 100; 100 for a captive the player doesn't hold) |
| 5212 | has been held this many game hours (compared) |
| 5213 | accepts an offer made now (a roll under 100 minus its resistance, fixed for the game day, and no strength refusal) |
| 5214 | is a captive of the player's who can be talked with now (once each six game hours) |
| 5215 | (effect) the captive is talked with: volatility and resistance fall |
| 5216 | is a prisoner in a cage or on a pole the player's faction owns, in locked irons, not a slave |
| 5217 | (effect) the prisoner the player holds becomes the player's slave |
| 5218 | is a slaver: how many slaves of the player's it could buy now (compared) |
| 5219 | (effect) the slaver buys the player's slaves near it |
| 5222 | is of another faction: how many slaves of the player's caravans it could borrow now (compared) |
| 5223 | (effect) it borrows the caravan's slaves near it |
| 5232 | is the player's captive: a prisoner held or a slave owned, by the ledger or by its cage now |
| 5239 | would accept an offer made now but refuses it for strength ("Strength") |
| 5240 | may be offered a place: not a unique character while "Recruit unique characters" is off ("Unique characters") |

## Recruit Prisoners

Recruit Prisoners (Workshop 726254871) ships no licence, so none of its text is in Open Arms; only its records' ids and conditions are read. Its
records are known by an id ending `-RecruitPrisoners.mod`, the file that defined them, or a package name starting `MODRP`.

- Its packages don't count as prisoner lines, so the characters and squads it covers (its compatibility patches' too) get Open Arms' package
  beside its own.
- Its own prisoner roots (talk roots needing DC 14 or 63) get condition 5206: they speak only while the setting is Recruit Prisoners. Then
  5205 keeps Open Arms quiet for those prisoners, and Open Arms still speaks for everyone Recruit Prisoners doesn't cover.
- The log says how many of its roots follow the setting.

## What's new

Once a world runs, when the mod is newer than the version the player last saw, the shared What's new window (GutenStructure
docs/whats-new.md) lists each release since from `OpenArms/changes.json` (newest first). Its X, Esc or a click outside it closes it and keeps
the version in the hidden setting `SeenVersion`. Each player-facing version bump adds an entry at the top.

## Thank you

Once for each player, the first time a world runs after the What's new window (and any other mod's) has closed, a window (`Ui/ThanksWindow`) thanks
them for trying Open Arms and asks for suggestions on the Workshop page, above all about playing as a slave. Open the Workshop page opens the
item in the browser. Its X, Close, Esc or a click outside it closes it for good: the hidden setting `ThanksSeen`, each player's own, like
`SeenVersion`.

## Languages

The mod's text is in every language Kenshi ships (GutenStructure docs/translations.md): `OpenArms/Locale/<code>.json` holds one catalogue per
language, embedded in the assembly. `ModText.Register` gives it to the engine for the settings and other engine-drawn texts; other texts go
through `ModText.Get`/`Format` where the mod makes them. A new or changed text needs its line in all nine catalogues (the shared tests check).

