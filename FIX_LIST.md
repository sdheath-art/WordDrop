# WordDrop — running fix list
Started 2026-10-21 during Spencer's playtest. Add as we go; tick off when Spencer confirms.

## From Spencer
- [ ] **Specials SFX** — rocket (fireworks-07, 0-1.8s) + bomb/TNT/combos (explosion.mp3) DONE 2026-10-22, awaiting confirm; disco ball still needs a sound.
- [ ] **Specials VFX pass** — rebuild rocket/bomb/disco effects using the VFX packs already in the project (Hovl, Particle VFX, Hyper Casual, Confetti). Audition first, then pick.

- [ ] Bonus explosion looks wrong in full-board mode ("letters aren't exploding correctly") — need an F9 capture; suspect refill falling in during the rocket ripple.
- [ ] Popup texts over the board (GOLDEN LETTERS!, LETTER SHOWER!, word scores) may be hard to read on a full board.
- [ ] Specials rare in full-board mode (5+ letters needed; mostly 4-letter words) — consider a 4-letter reward.

## Already known (carried over)
- [ ] Commit the uncommitted work (dead-code cleanup + everything since ad0a450) once the checklist passes.
- [ ] Strip the temporary entry-slide perf logging (`HUDManager.ENTRY_PERF_LOG`) once the entry slide is approved.
- [ ] Coins analytics should include the bonus-blast coins.
- [ ] Letter shower has no watchdog if it ever stalls.
- [ ] Fresh-install run (tutorial reset) has never been played on the new game.
- [ ] Tuning round 2 → level order / difficulty curve (after this playtest).

## Waiting on Spencer
- [ ] Add HONK / HONKS / HONKED / HONKING to the dictionary? (needs per-word OK)
- [ ] MOVES number looking smaller — always, or only after a gold letter lands?
- [ ] Keep or delete the old Level/Daily screens and the walking level map?

## Done
- [x] BONUS! text readable — dark plate + shadow (2026-10-21) — awaiting confirm.
- [x] Bonus paid 0 coins on full board (2026-10-21) — awaiting confirm.
- [x] Missing MOVES count in full-board mode (2026-10-21) — awaiting confirm.
- [x] Tiles stuck drawing on top after swaps (2026-10-21) — awaiting confirm.
- [x] Bonus "ray gun" SFX stutter — power-up sound rate-limited (2026-10-21) — awaiting Spencer confirm.
- [x] Row rise firing on level entry before any move (2026-10-21) — awaiting Spencer confirm.
- [x] Rain no longer replaces row rises (2026-10-21) — rain only as the "LETTER SHOWER!" reward.
- [ ] Booster becomes available: the claim SFX plays but nothing draws the eye to WHAT unlocked (2026-11-18, Spencer on phone). Needs a visual cue on the booster itself. Ask on the look before building (art/feel).

## 2026-11-24 (Spencer)
- **Flying Tome (airplane power-up) holds the letters from falling until its flight animation is done.** Spencer: "these are things that need to get done at some point ... even if its risky". Same family as the owl hang fixed today (visual waits on an animation before gravity runs). Not investigated yet.
- **Axe hitting a power-up: the power-up only fires after the chop AND its fall have finished** (Spencer 11-24: "the axe does not trigger boosters until the animation is done"). Log 10:29 run: `[Axe] Chopped column 3: 7 tiles` at frame 1925 (the power-up at (3,5) is left out of the cleared list), the cascade completes at 1961, and only then `[Booster] hit a AIRPLANE at (3,0) -> fires` at 1962 - i.e. it falls to the bottom first and goes off from there ~0.6 s late. Wanted: it fires the moment the blade reaches it, from where it was. Same family as the tome hold.

## 2026-11-24 — vase piece (PARKED 11-24: art not good enough yet; code dormant, PNGs in ~/Documents/WordDrop_Art/vase_piece/parked_from_resources)
- [ ] VASE LOOK: Spencer "something about it is bothering me and im not sure what it is but i guess its fine for now". Revisit with fresh eyes. Candidates: darker than every other piece (raw colour kept at his choice), seen slightly from above while other pieces are front-on, faint shadow, stretched art (x1.10 / x0.88), an urn in a library.
- [ ] VASE SOUND: still the wooden crate break sound.
- [ ] MISSING TILE FACE (13:42 screenshot, L22): a letter tile drew only its shadow + letter after a rocket+bomb combo. Not diagnosed; screenshot dump now logs the cause ([NOTE-NOFACE]).

## 2026-11-30 - Level 31 "Keyhole" (stone ring round a chest) - issues from Spencer's playtest
- [ ] **Stone cracked art still looks bad.** The old cracks were "too fine and not cartoonish"; my scripted bold cracks (refined B, currently installed as `Resources/Blockers/stone_cracked.png`) "still look bad". Needs PAINTED damage, shown as missing chunks / a wide split, not lines. Prompt given to Spencer for ChatGPT. Old art kept at `~/Documents/WordDrop_Art/stone_piece/stone_cracked_fine_lines_2026_11_27.png`.
- [ ] **The board re-deals itself with no warning** ("all of a sudden all the tiles changed around out of nowhere. i dont like this mechanic"). It is the dead-board shuffle (log: 0 common-word swaps -> 29 letters re-dealt), silent since the shuffle card was switched off on 10-30. Proposed, NOT built, awaiting his answer: never re-deal - change only the 2-3 letters needed, flip them with a sparkle, and make stuck boards rarer on low-letter levels.
- [x] Rocket opened the chest straight through the stone ring -> a chest with a breakable piece on any of its four sides can no longer be opened by a blast (`RulesEngine.CHEST_GUARDS`). Built 11-30, NOT yet seen running.
- [x] Stones showed no impact when hit -> white impact flash + harder knock on every layer lost (`Tile.PlayImpactFlash`). Built 11-30, NOT yet seen running.
- [ ] No verdict yet on the level itself (fun / not). Ledger: won with 23 of 30 moves (77%, medium), 339 s - but the chest was taken early by the rocket, so the number is not a fair read of the fixed level.

## 2026-11-30 - Level 33 "Bookcase" (Spencer: "probably the most interesting level so far and the most challenging" - KEEP)
- **DECIDED 11-30:** he likes BOTH layouts ("feel free to use a mixure of them in levels"). Long shelves = level 33 (very hard in his play: 50 moves with 3 continues); open two-wide shelves = workbench piece 6 (32 of 36). Both are pool pieces; long, short and mixed shelf rows are all allowed in new levels.
- [ ] **Squares under the long shelves never refill** (8 of them: under a 3-wide unbreakable wall the two outer squares have wall above and on both upper corners; letters only fall straight or one step diagonally). He noticed the blank squares but likes the level as it is. Proper fix = letters sliding SIDEWAYS under an overhang (gravity code - a known desync risk: plan it, bot it, do not hotfix). Layout-only alternative = workbench piece 6 "Bookcase (open)" (two-wide shelves, 0 dead squares) - try it and compare.
- [ ] Thin lines across the wall art at the quarter joins - fix built 11-30 (1 px inset + overlap), not yet seen running.

## 2026-11-30 - Level 36 "Ink Glass" + the ink pot piece
- [ ] **Ink art AND animations need work** (Spencer: "the ink idea is interesting but the art work needs work" + "and animations"). Covers the pot, the ink on covered letters (ink_splat / ink_drip), the burst and the warning wobble - all first-pass. Which bothers him most is not yet known. Mechanic is a keeper in principle.
- [ ] **The level gets stuck**: 21 letters + both pots bursting on the same turn left 0 possible words -> the board re-dealt (his third complaint about the re-deal today). Give the level more letters and stagger the pots.
- [ ] **Replace the dead-board re-deal** game-wide: change only the 2-3 letters needed, flip them visibly, bias refills on low-letter boards. Told Spencer I will build this after the playthrough unless he objects.
- [ ] **Tiles drawn over the room background on shaped boards** (11-30 Spencer, level 36: "the R in the left hand corner i could see the tile on the background before it fell into place off of the board"). A letter falling or sliding diagonally past a notch in the board's outline is not clipped to the board. The clip exists (`GridManager.GRAVITY_CLIP`) but has been OFF since 11-02 "while the 'row turned into rockets' bug is open". To do: re-test with it ON under the monkey tester on shaped levels (31, 36, 28) before switching it on - do not flip it blind. Matters more now that most new levels are shaped.

## Safe lamps (12-01)
- Spencer: "if a safe only needs 3 hits to open it should only have three lights on it". The six lamp sockets are painted into Blockers/safe.png; lamps are spread over the hits (Tile.SafeLampsLit). Needs safe art with the right number of sockets (or sockets drawn in code on a blank door) - mock first. PARKED.

## Level 41 (12-01)
- Spencer: a sliding letter "turned black for a second" (level 41, near the long floor shelf). Not reproduced. Guess: the letter slides diagonally past the wall and is drawn under the wall / its shadow for a moment. Needs a recording to confirm.
- 12-01 SAME LEVEL, second report + screenshot claude_20261201_074254.png: the H at (2,0) - the floor square directly under the end of the long shelf, reached by a diagonal step ("[FallRoute] H (3,2) -> (3,1) -> (2,0)") - shows only its letter and shadow, no cream face, and "flickers in and out". The screenshot dump says the tile is NORMAL (face on, order 5, no mask, tint white), identical to its healthy neighbour (3,0) - so the state is right and something about the DRAWING is wrong. CHECKED and ruled out: stale ShelfPart flag, refill clip mask left on, wall quarter art covering the square. NOT FOUND. Next step: a screen recording of it happening, or a watch run on level 41 with fast shots. Likely the same thing as the "turned black while sliding" report.

## Ink pot damage (12-01)
- Spencer (level 46): a rocket went through a pot and it survived; "theres nothing that shows the ink pot has been damaged though so its a bit confusing". Pots take 2 hits (RulesEngine.INK_POT_HITS) and look the same at 1 left. Needs a cracked-pot picture (his art) + a hit reaction, or drop pots to 1 hit. Part of the ink art + animation pass.
- 12-01 more from Spencer on the ink pot: "i really liked the inkpot thing ... the art needs an overhaul cause we need a damaged version and better animation for the ink spreading, the big gloop hitting the screen looks a bit cheezy and confusing". TO DO in the ink pass: (1) damaged pot art, (2) replace the big screen gloop with the ink visibly spreading from the pot onto its letters, (3) hit reaction.

## Falling in narrow / one-square parts of a board (12-01, recording Movie_046, level 51; frames Screenshots/narrow_fall_weirdness_FRAMES.png)
- Spencer: "the falling letters in those narrow board openings still looks weird". Two things seen:
  1. FLOATING CRATES: tomes break the key column's crates in any order; crates never fall (FIXED_CRATES), and the column has no neighbour to slide from, so the last crate hangs over an empty four-square shaft with the letters stacked on top. Proposed: crates in an isolated authored column (key column, owl strip) fall like eggs, so the stack always sits on the floor.
  2. LETTERS OUT OF THE FRAME: a one-square pocket (the squares left and right of the key column's foot) refills from "above", but there is only frame above it - the new letter is clipped and slides out from under the gold rim. Proposed: a square with nothing open above it gets its new letter by popping in, in place.
  Both touch the shared fall plan (data + drawing) - PLAN first, not a patch (gravity = desync landmine). Same family as the level 33 / 36 notes (dead squares, tiles over the background, GRAVITY_CLIP).

- [ ] 12-02 BLANK TILE again (level 1, screenshot claude_20261202_121311): (1,1) drew only its shadow + letter. A BOMB had just fired in that square (LORD) and the new letter landed there. Tile note showed nothing wrong (renderer on, sprite set, white tint - identical to neighbours). Same symptom as 11-20 / 11-24. Diagnostic extended (texture, material, visible, bounds).
- [ ] 12-02 DICTIONARY CLEAN-UP (Spencer: MIDGET was accepted in play; "make a note that we have to do this later"). MUST be done before any store build. A sweep of the playable lists found 54 slurs / crude words still accepted (46 in dict_core, 8 more in dict_intentional) - earlier clean-ups edited the files and left plurals and other forms behind. Plan: one blocked-words file (Resources/dict_blocked.txt) checked by WordDictionary for every tier, so a blocked word cannot be swiped, planted on a board or shown as a hint. Groups: (1) slurs - remove: midget(s), retard, faggot, coon, gypsy / gypsies, spastic, squaw, mulatto, dykes, poof, pansy, cripple, sissy; (2) crude / sexual - remove: plural and past forms of the f-, c- and s-words, sluts, whores, bitches, twats, pricks, pussy, piss(ed), semen, boner, nazis; (3) mild / two-meaning - HIS CALL, lean keep: lame, dwarf, idiot, moron(s), lunatic, psycho, queer(s), savage, slave(s), lynch(ed), bastard, ass(es), crap, damn, hell, sex, turd, fart, jews. Re-run the sweep against a fuller public list when doing it.
