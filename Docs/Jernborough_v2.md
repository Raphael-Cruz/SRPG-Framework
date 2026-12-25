# Jernborough v2: the isolated rail outpost and Gunnar's investigation

Started 2026-12-18. It replaces the 2026-12-03 rail-yard scene. The old scene is kept as `Assets/Scenes/Old/Jernborough_v1.unity` and the old builder is left untouched.

The user's brief:
- Recreate Jernborough with the Kirkestrand techniques: kitbash, editable pieces, nature inside the industry, and a mountain ring like the one around Kirkestrand.
- Use three density levels.
- Build at least four areas, exterior and interior.
- Put the investigation into the scenery, playing as Gunnar in third person.
- Make this the first meeting with the rebels.
- Jernborough is a far-off outpost that can only be reached by train.

## 1. Mood and place

- **Time of day:** dusk with a light drizzle and overcast sky (the first reference image). Lamps and furnace glow are warm against cool slate and wet cobbles. Smoke rises from every stack.
- **The valley:** a narrow mountain valley closed on every side by pine-covered cliffs.
  - The railway is the only way in. It enters through a tunnel portal in the west cliff and leaves east over a stone viaduct across the gorge.
  - A river runs along the south edge, with a quay, a coal barge and a jib crane.
  - There is no road out, except the old service road to the east, closed by a palisade gate (the hideout, the next step of the quest).

## 2. The areas (one scene each, loaded together for the trip)

| # | Scene | Area | Type | Density |
|---|---|---|---|---|
| 1 | `Jernborough` | **Jernborough Station** (the yard, following the user's first reference) | exterior hub | low by the tracks and platform, high at the coal hall and dock |
| 2 | `Jernborough_Warehouse` | **Goods Warehouse** | interior | high |
| 3 | `Jernborough_Lane` | **Railwaymen's Lane** (workers' alley, palisade gate) | exterior | medium in the street, high in the courtyards |
| 4 | `Jernborough_Office` | **Dispatch Office / Signal Box** (telegraph, ledgers) | interior | high |

- `Jernborough` lists the other three in `CompanionScenes`. Each scene has an `ExplorationDistrict` with `deactivateWhenAway` on, and doors between them are `SceneDoor`s to the target district (an instant switch, no loading). `ExpeditionTrip` treats the companions as part of the trip: their lights stay on, and they are unloaded on the way home.
- **Density in practice:**
  - **Low:** wide cobbles and rails, an open platform, sightlines to the architecture.
  - **Medium:** facades, doors, stalls, people.
  - **High:** workshops, racks, desks and machinery, where most clues sit.

## 3. Playing as Gunnar

From the moment the Supervisor's arrival talk ends until the report, the player is **Gunnar**.
- `PlayerAvatarSwap` hides Ivar's meshes and shows Gunnar's model, driven by the player's animator parameters.
- While Gunnar investigates, Ivar, Mads and Ingrid stand with the Supervisor as NPCs.
- Mads sends Gunnar ahead: "You read places like this better than any of us."

## 4. The investigation system (`Assets/Scripts/Investigation`)

- **ClueData** (asset): id, title, text, Gunnar's thought, kind (Trace / Object / Document / Testimony), all in EN and PT.
- **CaseData** (asset): the clues, and deductions (clue A + clue B → a conclusion, which can complete a quest objective). Once all deductions are made, the case is solved.
- **CaseLog:** found clues and deductions are kept in WorldMemory (`clue:<id>`, `deduction:<id>`), so they are saved with the game.
- **ClueSpot:** a place in the scenery.
  - It shows "[E] EXAMINE" up close.
  - It glows when Gunnar's Instinct is held, and can be seen through walls within about 14 m.
  - Examining it adds the clue and shows the clue card.
  - Its spot can depend on a quest condition.
- **ClueOnTalk:** a talk with a witness gives a testimony clue.
- **Gunnar's Instinct:**
  - Hold **F** (keyboard) or **RT** (controller).
  - The screen gets a cold vignette, clues pulse, and hidden traces (footprints, drag marks) show up.
  - Only available while playing as Gunnar.
- **Gunnar's Notebook:** **J** (keyboard) or **Select/View** (controller) opens the case board.
  - It lists the clues found and their texts.
  - **Connect** picks two clues. A right pair writes the conclusion; a wrong pair gets Gunnar's "That doesn't fit."

## 5. The case: "Silent Rails" / "Trilhos Silenciosos"

Truth:
- For three months, the shipments to Kirkestrand were written off as "lost in transit" by the dispatch clerk **Torvald Voss** (the mayor is Halvard, so the clerk is Torvald).
- Voss is a sympathiser of the **Broken Chain**, mountain rebels who feed the starving villages the railway passes by.
- On the night of the attack, he telegraphed "line open". The rebels came in quietly, took only food, medicine and lamp oil (weapons untouched), and jammed the loading cranes to delay any pursuit.
- They left with hand wagons along the old service road east, the user's script.

| Clue | Where | Kind |
|---|---|---|
| Wagon ruts | yard, mud toward the east gate | Trace |
| Jammed crane gears (a rail spike, not smashed) | yard, the dock jib crane | Object |
| Cut padlock on the coal hall gate | yard | Object |
| The bargeman's word (the barge rode low and left at night) | yard, dock NPC | Testimony |
| Emptied racks: food, medicine and oil gone, rifles left | warehouse | Object |
| Repainted crate ("KIRKESTRAND" painted over) | warehouse | Object |
| Chalk mark: a broken chain link | warehouse, the loading door | Trace |
| Dispatch ledger: "lost in transit", always initialed H.V. | office | Document |
| Telegraph tape: "LINE OPEN - NIGHT OF THE 3RD" | office | Document |
| Duty roster: Voss on leave since the attack | office | Document |
| The guard's word (grey scarves, a chain sign) | lane, wounded guard | Testimony |
| Voss's room: rebel leaflet, the same chain mark | lane | Document |

| Deduction | Clues | Conclusion |
|---|---|---|
| Not bandits | emptied racks + guard's word | They took food and medicine: people with a cause. |
| A long theft | ledger + repainted crate | Shipments were faked as lost for months: someone on the inside. |
| The inside man | telegraph tape + roster | Torvald Voss signalled the attack. |
| The Broken Chain | chalk mark + Voss's room | Voss is one of them, and the mark leads to the lane. |
| The way out | wagon ruts + jammed gears | Sabotage to delay pursuit; the wagons went east, by the old service road. |

All five deductions lead to **the first meeting with the rebels**: a Broken Chain lookout waits on the palisade walk at the end of the lane. The talk is tense: the villages starve while the railway feeds the city. She warns Gunnar away from the old storage buildings and vanishes over the wall. Then Gunnar returns to the party, the player is Ivar again, and the user's `Supervisor - Report` talk follows (the service road, the abandoned storage buildings).

## 6. Quest changes ("The Missing Shipment")

- **Stage 3** objectives become `find_clues` (find the clues), `solve_case` (connect them in the notebook) and `meet_rebel` (find the lookout in the lane).
  - The user's stage 3 dialogues (spots A and B, the guard post) stay in the project, unchanged and unused.
- Stages 0–2 and 4–5 are unchanged, with the user's text.

## 7. Builders

- Menus are under `Tools/SRPG/Jernborough v2/...`, one builder per scene (`JernboroughV2*.cs`).
- Every piece is its own object, and the builder rebuilds only its own root.
- Kitbash from individual meshes across packs; materials are copies in `Assets/Art/JernboroughV2/Materials`.

## Built (2026-12-18)

Builder: `Tools/SRPG/Jernborough v2/` (Build All, or one scene at a time). Code: `Assets/Scripts/Editor/JernboroughV2*.cs`.
Each build only replaces its own roots `Jernborough v2 (generated)` and `Jernborough v2 Logic`; meshes go to
`Assets/Art/JernboroughV2/Meshes/<scene>`, materials (made once, free to tweak) to `Assets/Art/JernboroughV2/Materials`.

| Scene | Origin | What is there |
|---|---|---|
| Jernborough (station yard) | 6000,0,6000 | 4 tracks between two tunnel portals, stone viaduct over the east gorge, platform + canopy, station house (door to the office), coal hall, silos + conveyor, gantry crane, goods depot (door to the warehouse), engine shed, wagon repair shop, water tower, signal box, footbridge with pipes, quay with jib crane, barge, bonded store, customs house, north wall with the gate to the lane. Clues: wagon ruts (+ Instinct footprints), jammed crane, cut padlock, bargeman. |
| Jernborough_Warehouse | 7000,0,6000 | Racks (two emptied bays), paint corner, storekeeper. Clues: emptied racks, repainted crate, chalk mark. |
| Jernborough_Office | 7000,0,6200 | Counter, telegraph desk, ledger desk, roster board, line map, clerk. Clues: ledger, telegraph tape, duty roster. |
| Jernborough_Lane | 6000,0,7000 | Half-timber street (Workers District kit), guard-house yard (wounded guard, medic), cooper's yard with Voss's lodging, palisade + gate (closed until stage 5), lookout on the walk. Clues: guard's word, Voss's room. |

Each scene's sun, volume and rain are in the district's "Only When Here" list (the four scenes stay loaded together).
