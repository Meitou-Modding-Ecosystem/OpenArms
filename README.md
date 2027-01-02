# Open Arms

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod: every prisoner in Kenshi, from any faction and any mod,
can be talked into joining you. "We were enemies, but you can be spared if you accept our vision for a better world", and the player's side
decides what better means. How it works: [docs/open-arms.md](docs/open-arms.md). GPL-3.0-or-later.

Needs Meitou 0.24.5 or newer. Mod id `open.arms`, folder `OpenArms/`.

- Build and run locally with Visual Studio, VS Code or the terminal (this repo's engine or the installed launcher, deployed to the game): [docs/play.md](docs/play.md).
- Setting up the repos on your machine: [docs/local-development.md](docs/local-development.md).
- Instructing agents on a change that spans repos: [docs/agents-across-repos.md](docs/agents-across-repos.md).
- Agent rules for the engine pin, versions, CI and releases: [CLAUDE.md](CLAUDE.md) (same as `AGENTS.md`); step-by-step procedures:
  `.claude/skills/meitou-engine-release`.
- Checking a built mod against the newest Meitou release (CI does it on every PR): [docs/refcheck.md](docs/refcheck.md).
- Publishing the mod to the Steam Workshop for the first time, then on every release: [docs/steam-workshop.md](docs/steam-workshop.md).
- Turning `.glb` models (Meshy, Hi3D, Blender) into buildable structures, no FCS needed: [docs/structures.md](docs/structures.md);
  getting a generated model's polycount, size and textures right first: [docs/model-prep.md](docs/model-prep.md).

## Numbers

Task types and dialogue codes are shared by every loaded mod; Open Arms claims these, inside its block
([mod number blocks](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/numbers.md)).

Block 5200-5299

| Number | Pool | Use |
| --- | --- | --- |
| 5200 | Dialogue condition | the subject holds a weapon that cuts at least as much as it bludgeons |
| 5201 | Dialogue condition | the subject holds a weapon that bludgeons more than it cuts |
| 5202 | Dialogue condition | the subject is imprisoned in a locked cell or on a locked pole |
| 5203 | Dialogue condition | the subject holds a weapon |
| 5204 | Dialogue condition | the subject's category (docs/open-arms.md "Categories"), compared with the value |
| 5205 | Dialogue condition | Open Arms speaks for the subject (the Prisoner lines setting) |
| 5206 | Dialogue condition | the Prisoner lines setting picks Recruit Prisoners |
| 5207 | Dialogue condition | the subject is a robot whose reboot code was entered |
| 5208 | Dialogue condition | the subject is a robot whose panel rests after a wrong code |
| 5209 | Dialogue condition | the subject is a slave the player owns |
| 5210 | Dialogue condition | the subject's volatility, compared with the value |
| 5211 | Dialogue condition | the subject's resistance, compared with the value |
| 5212 | Dialogue condition | the game hours the subject has been held, compared with the value |
| 5213 | Dialogue condition | the subject accepts an offer made now |
| 5214 | Dialogue condition | the subject is the player's captive and can be talked with now |
| 5215 | Dialogue effect | the speaker or target, a captive of the player's, is talked with |
| 5216 | Dialogue condition | the subject is a prisoner in a cage or on a pole the player's faction owns, in locked irons, not a slave |
| 5217 | Dialogue effect | the speaker or target, a prisoner the player holds, becomes the player's slave |
| 5218 | Dialogue condition | how many slaves of the player's the subject, a slaver, could buy now, compared with the value |
| 5219 | Dialogue effect | the speaker or target, a slaver, buys the player's slaves near it |
| 5220 | Task type | Goal: slave duty (a slave a desk let out works, then walks back to its cage) |
| 5221 | Task type | Job: Overseer (offered on the Overseer Desk) |
| 5222 | Dialogue condition | how many slaves of the player's caravans the subject could borrow now, compared with the value |
| 5223 | Dialogue effect | the speaker or target, of another faction, borrows the caravan's slaves near it |
| 5224 | Task type | Job: Overseer: take slaves to market (offered on the Overseer Desk) |
| 5225 | Task type | Job: Overseer: rent out slaves (offered on the Overseer Desk) |
| 5226 | Task type | Job: Overseer: mine copper (offered on the Overseer Desk) |
| 5227 | Task type | Job: Overseer: mine iron (offered on the Overseer Desk) |
| 5228 | Task type | Job: Overseer: mine stone (offered on the Overseer Desk) |
| 5229 | Task type | Job: Caravan guard (offered on the Overseer Desk, or 3 places per desk in Fiefdom) |
| 5230 | Task type | Job: Capture (the Capture row on a downed hostile) |
| 5231 | Task type | Job: Capture in Town (the Capture in Town row on a cage, pole or Overseer Desk) |
| 5232 | Dialogue condition | the subject is the player's captive: a prisoner held or a slave owned, by the ledger or by its cage now |
| 5233 | Dialogue condition | the subject is a slave on a caravan trip, its errand (0 none, 1 market, 2 rent, 3 mining, 4 home, 5 law) compared with the value |
| 5234 | Dialogue effect | the speaker, a robot, opens its reboot panel: a new code, which its next line shows |
| 5235 | Dialogue effect | the symbol of the value is pressed on the speaker's reboot panel |
| 5236 | Dialogue condition | what the last press on the subject's reboot panel did (0 on through the round, 1 round done, 2 whole code, 3 wrong), compared with the value |
| 5237 | Dialogue effect | the speaker's reboot attempt ends: it wakes (value 1) or its panel rests and it drops into a 30 second coma (value 0) |
| 5238 | Task type | Job: Overseer: hand prisoners to the law (offered on the Overseer Desk) |
| 5239 | Dialogue condition | the subject would accept an offer made now but refuses it for strength (it outclasses the asking faction's fighters) |
| 5240 | Dialogue condition | the subject may be offered a place: not a unique character while "Recruit unique characters" is off |
| 5241 | Dialogue condition | the subject is the named raid man of the value (1 on, in raid leader order) |

## Layout

- `engine/`: MeitouClient as a git submodule, pinned to the engine commit the mod builds against. `git pull` does not move it: after
  every pull run `powershell -ExecutionPolicy Bypass -File tools\Update-Local.ps1 -Clean -Build`
  ([keep clones current](docs/local-development.md#keep-clones-current)).
- `OpenArms/`: the mod's project and `meitou.json`. `OpenArms.Tests/`: its tests (synthetic data, no game install needed).
  `<Mod>.Data/` (optional): a generator that writes `<Mod>.mod` from the installed game. `<Mod>/Structures/` (optional): `.glb` models
  imported as buildable structures on deploy ([docs/structures.md](docs/structures.md)).
- `meitou.lock.json`: the framework releases the mods build against
  ([framework lock](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/framework-lock.md)); the Framework update workflow moves it
  to new releases and merges when CI passes ([framework update](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/framework-update.md)).
- `Play/`: one-click build, deploy and run.
- `tools/`: `Update-Local.ps1`, the local pull and engine-pin check ([keep clones current](docs/local-development.md#keep-clones-current));
  `Switch-Engine.ps1` and `Use-ForkEngine.ps1`, local engine switching ([play every mod on the fork](docs/local-development.md#play-every-mod-on-the-fork));
  `refcheck.sh` and `RefCheck/`, the engine-reference check ([docs/refcheck.md](docs/refcheck.md)); `StructureImport/`, the model import ([docs/structures.md](docs/structures.md)); `model-info.py` and `prepare-model.py`,
  model checks and texture shrinking ([docs/model-prep.md](docs/model-prep.md)).
- `Directory.Build.props` imports the engine's, so mods build with the game's settings (warnings are errors).
- `Directory.Build.rsp` stamps the engine references as the oldest Meitou release the mods support, equal to each `gameVersion` floor: the
  game refuses a mod referencing a newer engine stamp, and the submodule builds `1.0.0.0`
  ([versioning](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/versioning.md)). The Meitou compatibility workflow checks the
  mods daily against new Meitou releases ([meitou compat](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/meitou-compat.md)).

## Branches

PRs into `beta`; CI (build and tests) must pass. `beta` is promoted to `main` once tested in play, and production goes through a PR to
`release`. Each merge into `release` tags it `<slug>-v<version>` and publishes the mod's zip (`.github/workflows/release.yml`) unless that
tag exists; `tools\Tag-Release.ps1` is the manual fallback.

- A new repo gets only `beta` from the template; its first push runs `.github/workflows/branches.yml`, which creates `main` and `release`
  from `beta` (without publishing anything). Run it by hand (Actions > Permanent branches) if a branch is ever missing.
- New-repository branch protections and permanent beta/main/release reviews: [docs/branch-policy.md](docs/branch-policy.md). Templates copy source; GutenStructure applies settings through reconciliation.
