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
- An empty `dialogue package` gets it only when the character is not a member of a squad with an empty `dialog leader` and a non-empty
  `dialog squad`: filling it there would make that squad's leader take its own list instead of the squad's.
- A list is left alone when one of its packages (or an ancestor through `inheritsFrom`) already has a talk root that needs DC 14
  IS_IMPRISONED or DC 63 IS_IN_LOCKED_CAGE: vanilla uniques keep their own lines. Recruit Prisoners' packages don't count (below).
- Animals (ANIMAL_CHARACTER records) and the players' own lists (`dialogue package player`, a faction's `dialog default`) are not touched.

The log says how many characters and squads got it.

## Conversation

The package's roots answer the player's Talk To (event 1) while the speaker is imprisoned (DC 14) and Open Arms speaks for it (5205):

| Prisoner | Root | Conditions |
| --- | --- | --- |
| Shackled, in a locked cell or on a locked pole, unarmed | its category's offer | DC 14, 5202 Secured, 5203 Armed false, 5204 its category |
| Holding a cutting weapon | "I'll hack you to pieces" threats | DC 14, 5200 |
| Holding a blunt weapon | "I'll clobber you" threats | DC 14, 5201 |
| Unarmed but not secured | taunts, no offer | DC 14, 5202 false, 5203 false |

- The offer: the prisoner's opening line, then the player's offer or "Not now". The offer rests 6 game hours after it is made (`repetition
  limit` 2). The prisoner accepts or refuses, picked evenly by the game; an acceptance is answered by the player's recruit line, which carries
  DA 3 JOIN_SQUAD_WITH_EDIT. So the game's own recruiting runs: the faction cap of 30, the active squad, the character editor.
- Each category has its own lines for every step (`OpenArms/Lines.cs`). A robot gets the reboot puzzle instead (below).
- The weapon is the one the game's DC 48 IM_UNARMED tests (the fighter's drawn or preferred weapon). It cuts when its cut multiplier is at least
  its blunt one, else it is blunt.
- Secured: imprisoned in a holder whose lock is effectively locked, and wearing locked shackles (the tests of DC 63 and DC 64).
- Writing: as people talk in a story, no dashes or semicolons (a test checks every line).

## Categories

Each prisoner is sorted from the merged data alone (`Classifier`), as the conversation opens: its CHARACTER record and its squad's template. The
first rule that matches wins.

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

A secured, unarmed robot (category Robot) has no offer. Its root says a panel line ("ACCESS PANEL OPEN. AWAITING INPUT.") with "Leave it be."
as the only reply, so the window opens, and `RebootPanel` adds four replies to it (`AddDialogueReplies`): press the triangle, circle, square or
diamond.

- Each showing of the panel line is a new attempt with a new random code (`RebootPuzzle`). The notice line shows the first three symbols; the
  player presses them in order. Each round done shows the code again with one symbol more, until the whole code (Reboot code length, 6) is in.
- The whole code in: the robot wakes. The world tags it `awake` (its character tag, kept with its lasting id in the save) and the conversation
  closes. Talked to again, it says its waking lines and always accepts; the player's answer carries DA 3.
- A wrong press: the panel rests for 4 game hours (tag `resting until <hour>`) and the conversation closes; until then the robot only says that
  it is restarting.
- The attempt's end is a `RebootEnded` command, taken while paused too. The code is the interface's alone and not part of the world.

## Slavery

The ground both slavery milestones stand on: the player's own slaves, and the player as a slave. The game keeps who is a slave
(`SlaveState`, owner and master); Open Arms keeps a ledger beside it (`Slavery/SlaveLedger.cs`, saved with the game).

- Every 0.25 game hours `SlaverySystem` looks at every living character the game marks a slave or escaping. One of the player's characters is
  `PlayerIsSlave`; a slave owned by the player's faction is `OwnedByPlayer`. Others are not in the ledger.
- Each slave is kept by its lasting id: hours enslaved, obedience (starts at 20, rises 0.5 an hour) and hope (starts at 60, falls 0.25 an
  hour), both 0 to 100, and how many times it has tried to escape (each change into escaping counts once).
- A slave no longer seen (freed, dead, gone) leaves the ledger.
- The F10 row "Open Arms: slaves" writes the ledger to the log.

## Settings

| Setting | Values | Effect |
| --- | --- | --- |
| Prisoner lines | Open Arms (default), Recruit Prisoners | whose lines a prisoner Recruit Prisoners covers hears |
| Reboot code length | 3 to 8, default 6 | symbols in a robot's whole reboot code |

## Dialogue codes

| Code | True when the subject |
| --- | --- |
| 5200 | holds a weapon that cuts at least as much as it bludgeons |
| 5201 | holds a weapon that bludgeons more than it cuts |
| 5202 | is imprisoned in a locked cell or on a locked pole and wears locked shackles |
| 5203 | holds a weapon |
| 5204 | is of the category the value names (compared) |
| 5205 | is spoken for by Open Arms: the setting is Open Arms, or none of the packages the game reads for it is Recruit Prisoners' |
| 5206 | (any subject) the setting is Recruit Prisoners |
| 5207 | is a robot whose reboot code was entered |
| 5208 | is a robot whose panel rests after a wrong code |
| 5209 | is a slave the player owns |
| 5210 | has this obedience (compared, 0 to 100) |
| 5211 | has this hope (compared, 0 to 100) |
| 5212 | has been a slave this many game hours (compared) |

## Recruit Prisoners

Recruit Prisoners (Workshop 726254871) ships no licence, so none of its text is in Open Arms; only its records' ids and conditions are read. Its
records are known by an id ending `-RecruitPrisoners.mod`, the file that defined them, or a package name starting `MODRP`.

- Its packages don't count as prisoner lines, so the characters and squads it covers (its compatibility patches' too) get Open Arms' package
  beside its own.
- Its own prisoner roots (talk roots needing DC 14 or 63) get condition 5206: they speak only while the setting is Recruit Prisoners. Then
  5205 keeps Open Arms quiet for those prisoners, and Open Arms still speaks for everyone Recruit Prisoners doesn't cover.
- The log says how many of its roots follow the setting.
