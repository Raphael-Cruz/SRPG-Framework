# Jernborough: design for the "The Missing Shipment" scene

Main quest 4 (after "A Day Off"). The user's script covers sections 1 to 6 of the quest log. This doc is how it maps onto the game.

## 1. The place

A new exploration scene, `Assets/Scenes/Jernborough.unity`, far from the city at world (6000, 0, 6000). It is a working Jernrail railway complex in the middle of the day, damaged by the attack: grey sky, smoke from chimneys and from the train, wet ground.

North is +Z and east is +X. The walkable yard is about 190 x 70 m; beyond it are background buildings, chimneys and cranes that the player cannot reach.

```
 z
 105 |            [ A  STORAGE WAREHOUSE ]               (background brick / chimneys)
     |            [ racks, empty slots   ]
  74 |            [______ big door ______]      [ C SECURITY POST ]  ==> EAST GATE
  66 |   ......... cobbled apron .........      [ guards, cots   ]      (old service road,
  63 |=== T4 siding ==============#==========#=====================       closed for now)
  58 |=== T3 ===========X=========#==========#=====================
  54 |             [ island platform: crates, workers ]
  48 |             [_____ iron footbridge above ______]
  45 |=== T2 ===========X=========#==========#=====================
  40 |=== T1 [ THE TRAIN ]=======#==========#=====================
  37 |[ PASSENGER PLATFORM + canopy ]   [ B LOADING DOCK: damaged cranes ]
  30 |[ STATION BUILDING           ]   [ goods shed (brick)             ]
  14 |   (supervisor's office)
     +---------------------------------------------------------------- x
     0        50           100          150         190
   # = plank level crossings (the only places where the tracks can be crossed)
   X = footbridge columns
```

- **Arrival:** the party gets off the train on the passenger platform. The train is the only one in the scene; it is the continent's train and stands on Track 1 with steam rising.
- **Supervisor:** at the head of the platform, by the station office. He has no name yet; the placeholder is "Supervisor Brenn".
- **A, the Storage Warehouse (north):** the player walks inside. There are shelving racks with clear gaps where crates were taken, and full racks the thieves left alone. There are also lanterns, hanging chains and a skylight.
- **B, the Loading Dock (south-east):** a raised stone dock beside Track 1. Its hand cranes are wrecked and tools are scattered around. The rails, the train and the station itself are untouched.
- **C, the Security Post (north-east):** a guardhouse with sawhorse barricades and a wounded guard on a cot. The east gate to the old service road (the user's reference 4) stays closed until the end of the step.
- **Damage everywhere:** broken windows, roped-off areas and extra guards.

## 2. Quest flow ("The Missing Shipment", id `missing_shipment`)

| Stage | Objective(s) | How it happens |
|---|---|---|
| 0 | `see_mayor` | Mads (in the city) brings Ivar to the mayor: a `QuestSceneVisit` to MayorOffice. The mayor explains that the Jernrail is the only safe supply route and that private traders risk their lives on the roads. |
| 1 | `board_train` | War Room codex: DEPART, the new "travel" kind of deploy. The trip card reads "JERNBOROUGH". |
| 2 | `meet_supervisor` | In Jernborough: talk to the Supervisor (the user's dialogue). |
| 3 | `inspect_storage`, `inspect_platform`, `talk_guards` | Done in any order. Each site plays its party talk (Ivar+Mads / Ingrid+Mads / Guard+Mads). |
| 4 | `report_supervisor` | Second Supervisor talk (the old service road). |
| 5 | `locate_hideout` | The east gate opens, and walking to it ends this step. The next step (the abandoned storage buildings, the battle) comes later. |

The intelligence summary (section 6) becomes the quest's codex entry and a short "facts / open questions" text. All new text is in EN and PT.

## 3. Systems to add

- **ExpeditionTrip:** a trip to another town where the player walks. It works like the battle trip: the whole city sleeps, the destination is loaded additively, and the player is put on its SpawnPoint. Coming back (the train home), the player wakes up in the War Room. Days Away applies.
- **QuestData:** a `travelScene` field, so DEPART can travel instead of starting a battle.
- **QuestInspectSpot:** an investigation point ("[E] EXAMINE" / "[E] EXAMINAR") that plays a talk and completes an objective. It is reusable for later investigations.

## 4. Assets

- **Structure:** the Steampunk Clock Factory kit is URP-ready: iron arches, H-beams, glass walls, crane supports, scaffolding, stairs, pipes, tools and a tool cart. Also usable: RetroPolice building 04 (brick), the Port City aged copies, Abandoned Village wood, Flooded Grounds factory chimneys and Cartoon FX smoke.
- **HDRP-only packs** (they render magenta in URP): FireWatchTower, RetroPolice buildings 03/05/06 and the Cyberpunk Port City originals. URP copies of their materials go in `Assets/Art/Jernborough/Materials`; the originals are not touched.
- **Rails:** generated in code (steel rails plus wooden sleepers on a gravel bed).
- **Locomotive:** the only one in the project is `MeshyImports/Industrial District/LOCOMOTIVE.obj`. It is one 50k-triangle mesh of a whole small train, too low in detail for a hero asset seen up close. It is used as a placeholder until the real train exists.

## 5. Build order

1. Scene, ground, tracks, platforms, building shells, lighting and fog, walkable area, spawn. Then a look in play mode.
2. Dressing: crates, racks, cranes, damage, smoke and steam, lamps, the people (workers, guards).
3. The quest data, the dialogues (EN+PT) and the three investigation spots.
4. ExpeditionTrip plus DEPART travel, the mayor's scene, the train home.
5. A full play-through, then the FPS (the perf tour gets Jernborough).

## 6. Working on the scene together (you by hand, Claude through the builder)

`Tools > SRPG > Jernborough > Build Scene` can be run again at any time; it never throws away hand work.

- **Terrain (`Jernborough Terrain`) is yours.** The builder makes it once (TerrainData in `Assets/Art/Jernborough/Terrain/`, layers Mud / Gravel / Cobbles) and never touches it again. Sculpt, paint, add layers, trees and details freely. Track beds, platforms and buildings sit on y = 0, so keep the ground near 0 where they stand.
- **Every part under `Jernborough (generated)` has a `GeneratedSection` component.**
  - Any change you make in a part (move, rotate, scale, add, delete, rename, switch on/off) is noticed: the next build **keeps** that part and says so in the Console (`KEPT ... (edited)`).
  - Tick **Locked** to keep a part for good, even if it looks unedited.
  - To let the builder remake a part: delete it, or untick Locked and use the component's menu **Reset Hash**.
- **Materials, terrain layers, Sun, Global Volume, `Jernborough Logic` and the quest/dialogue/memory assets are made once.** Edit them in place; the builder only creates what is missing.
- Your own objects belong at the scene root or inside a part (that part then stays as you left it).

## 7. Phase 3 state (quest data)

- Quest `Assets/Data/Quests/The Missing Shipment.asset` (stages 0 mayor, 1 train, 2 supervisor, 3 investigate A/B/C, 4 report, 5 hideout).
- Dialogues: `Assets/Data/Dialogues/Quests/The Missing Shipment/` (EN + PT, from the script).
- Codex memory: `Assets/Data/Memories/Clue - The Jernborough Attack.asset` (confirmed facts + open questions), learned at the report.
- Spots: `Quest - Investigation Spots` (A racks, B crane). Guard C: `People/Post Sergeant`. East gate and gate barricades hide from stage 5 (QuestPresence).
- Play-tested 2026-12-03: stage 2 -> 5, memory learned, gate opens.
- The land past the east gate is not walkable yet (next step of the quest: the abandoned storage buildings).

## 8. Phase 4 state (the trip)

- **Start:** two days into "A Day Off", Mads (the Day Off Mads in Kirkestrand's QuestWorld) says the mayor sent for them; that ends A Day Off (its stage now needs only "wait for Mads"; its follow-up is this quest).
- **Stage 0:** `QuestWorld/The Missing Shipment - Visit` (QuestSceneVisit) plays `MayorOffice` / `Cutscene - The Missing Shipment` (a copy of the report cutscene, its own camera and spots), then Mads' "come to the War Room".
- **Stage 1:** the quest is deployable with a **Travel Scene** (`Jernborough`, 2 days away). DEPART in the War Room's codex runs `ExpeditionTrip`: the city sleeps, Jernborough is loaded on top, the player arrives on `SpawnPoint`, "Take the train" is done.
- **Home:** the Conductor by the train (`Quest - Train Home`, TrainHome component) asks "Take the train back?"; on yes the scene unloads, 2 days pass, the player wakes up in the War Room. DEPART can take the party back while the quest is active.
- Re-run everything: `Tools > SRPG > Jernborough > Wire City and Mayor` (only adds what is missing).
- Play-tested 2026-12-03: Day Off -> Mads -> mayor -> DEPART -> Jernborough (only its sun on) -> conductor -> War Room, day +2.
