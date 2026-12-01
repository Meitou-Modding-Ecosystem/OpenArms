# Open Arms

Every prisoner in the game, from any faction and any mod, can be talked into joining the player. The player's side decides what its "better
world" is, so the lines speak of "our way" and "our cause", never of a fixed morality.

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
  IS_IMPRISONED or DC 63 IS_IN_LOCKED_CAGE: vanilla uniques, Recruit Prisoners' characters and its compatibility patches keep their own lines.
- Animals (ANIMAL_CHARACTER records) and the players' own lists (`dialogue package player`, a faction's `dialog default`) are not touched.

The log says how many characters and squads got it.

## Conversation

The package's roots answer the player's Talk To (event 1) while the speaker is imprisoned (DC 14):

| Prisoner | Root | Conditions |
| --- | --- | --- |
| Shackled, in a locked cell or on a locked pole, unarmed | the offer | DC 14, 5202 Secured, 5203 Armed false |
| Holding a cutting weapon | "I'll hack you to pieces" threats | DC 14, 5200 |
| Holding a blunt weapon | "I'll clobber you" threats | DC 14, 5201 |
| Unarmed but not secured | taunts, no offer | DC 14, 5202 false, 5203 false |

- The offer: the prisoner's opening line, then the player's offer or "Not now". The offer rests 6 game hours after it is made (`repetition
  limit` 2). The prisoner accepts or refuses, picked evenly by the game; an acceptance is answered by the player's recruit line, which carries
  DA 3 JOIN_SQUAD_WITH_EDIT. So the game's own recruiting runs: the faction cap of 30, the active squad, the character editor.
- The weapon is the one the game's DC 48 IM_UNARMED tests (the fighter's drawn or preferred weapon). It cuts when its cut multiplier is at least
  its blunt one, else it is blunt.
- Secured: imprisoned in a holder whose lock is effectively locked, and wearing locked shackles (the tests of DC 63 and DC 64).

## Dialogue codes

| Code | True when the subject |
| --- | --- |
| 5200 | holds a weapon that cuts at least as much as it bludgeons |
| 5201 | holds a weapon that bludgeons more than it cuts |
| 5202 | is imprisoned in a locked cell or on a locked pole and wears locked shackles |
| 5203 | holds a weapon |

## Recruit Prisoners

Recruit Prisoners (Workshop 726254871) ships no licence, so none of its text is in Open Arms. With it installed, its characters keep its
lines: their packages already hold prisoner roots.
