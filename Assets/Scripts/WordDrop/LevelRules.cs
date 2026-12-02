using UnityEngine;

namespace WordDrop
{
    /// <summary>PER-STAGE RULES — the seed of the level generator. 2026-10-19 Spencer.
    ///
    /// The game is SCORE-ONLY: a stage clears when you bank its target, and nothing else.
    /// So a "level" is not an objective — it is a set of RULE TWEAKS plus a score target, and
    /// the design lever is WHERE THE POINTS ARE. Put most of a level's target inside ice and
    /// it becomes an ice level without a single line of objective text, because the efficient
    /// route to the target runs through the ice.
    ///
    /// Deliberately a small hand-written table for the first stages, then a formula. That order
    /// matters: the early stages are the ones players actually see, and they want hand-placed
    /// beats. Past the table it repeats the shape with counts climbing.
    ///
    /// EVERY FIELD HERE MAPS TO SOMETHING ALREADY IN THE ENGINE — no new systems:
    ///   IceCount      -> RulesEngine.SpawnFrozenTiles (existed; only IceObjective called it,
    ///                    and objectives do not run in score mode, so ice never appeared)
    ///   MinWordLength -> RulesEngine.MIN_WORD_LENGTH  (was a private const)
    ///   RiseCadence   -> SurvivalManager rise cadence (the real pressure dial)
    ///   BranchPriming -> RulesEngine.BranchPriming    (built, was off)
    ///   FuseOn        -> RulesEngine.FuseDisabled     (built, was off)
    ///   GoldTiles     -> RulesEngine.GoldTilesEnabled (built, off since June)
    /// </summary>
    public struct LevelRules
    {
        /// <summary>Shown to the player. ⚠️ IF A LEVEL CHANGES A RULE, THE NAME MUST SAY SO.
        /// 2026-10-19: level 4 set MIN_WORD_LENGTH = 4 and was called "Four Letter". Spencer
        /// swapped, made three-letter words, and nothing primed — which is indistinguishable
        /// from the game being broken. A rule the player cannot see is a bug no matter how
        /// deliberate it is.</summary>
        public string Name;
        public int    IceCount;       // frozen tiles seeded at stage start (each pays ICE_BOUNTY)
        public int    MinWordLength;  // 3 normally; 4 makes the board read completely differently
        public int    RiseCadence;    // moves per rise. 3 = gentle, 2 = normal, 1 = relentless
        public bool   BranchPriming;  // every new word must touch the existing web
        public bool   FuseOn;         // armed words expire if you sit on them
        public bool   GoldTiles;      // 2x score cells
        public int    FillRows;       // rows of letters on the FRESH board each level starts with
        public float  Density;        // how packed those rows are (0..1)
        public int    Crates;         // FULL BOARD only: crates placed at start; when > 0 the GOAL is "break every crate" (2026-10-21)
        public char   CollectLetter;  // FULL BOARD only: "Collect N of this letter" goal ('\0' = none) (2026-10-21)
        public int    CollectCount;
        public int    Gems;           // FULL BOARD only: "Collect N gems" goal (2026-10-22)
        public int    Ducks;          // FULL BOARD only: "Bring N ducks down" goal (2026-10-22)
        public string Theme;          // FULL BOARD only: "Make N <theme> words" goal — Resources/themes/<Theme>.txt (2026-10-22)
        public int    ThemeCount;
        public int    Moves;          // move budget for this level; 0 = the old MovesFor formula (2026-10-23 curve rebuild)
        public bool   Bonus;          // no-fail coin level (Royal Match L20) — 2026-10-23
        public bool   Treasure;       // 12-02: a Bonus level played as the TREASURE ROOM - normal word rules, coin pieces, a walled chest; no Gold Rush loading
        public string Specials;       // 12-02: authored power-ups, same grid format as CrateLayout without the '@' (top row first): T dynamite, H / V rockets, B bomb
        public string Teach;          // the one new thing this level introduces (tutorial beat key; see TutorialBeats) — 2026-10-23
        public string CrateLayout, IceLayout;
        public int    ShelfStyle;     // 11-03 BOOKSHELF art: 0 = rounded frame, 1 = ornate bookcase (a 2nd shelf gets the other)
        public int    Safes;          // 11-03 SAFE: safes on the floor (6 hits each); > 0 = an "Open N safes" goal
        public int    ShelfBooks;     // 11-03 BOOKSHELF: books on the level's shelf/shelves (RulesEngine.PlaceShelves); > 0 = a Books goal
        public string SafeSkin;      // 11-27: "pig" = this level's safes are piggy banks (RulesEngine.SafeIsPig); null = safes
        public int    StartTnt;      // 11-27: dynamite letters this level starts with (blocker-heavy boards open with 2-3, like Royal Match's pre-placed power-ups); 0 = the usual StartTntFor(stage)
        public int    SafeHits;      // 11-26: words needed per safe on this level; 0 = RulesEngine.SAFE_HITS
        public string Spots;         // 11-26: exact bottom-left squares for this level's shelves / safes ("x,y;x,y", shelves first); null = on the floor
        public string CrateSkin;     // 11-24: "vase" = this level's crates are drawn as vases (Tile.CrateSkin); null = wooden crates. 11-27: "navy" = this level's BOOK TRAYS use the navy case (plum otherwise)
        public string CrateHits;     // 11-03 multi-hit crates: starting layers picked per crate from this list ("1,2,3"); null = all single-hit
        public string Letters;        // 11-30 puzzle levels: fixed letters mask (RulesEngine.FixedLetters: '.' random, A-Z fixed, a-z fixed + frozen); null = none
        public bool   EarnedOnly;     // 11-30 puzzle levels: no rescue tomes - a power-up stays what the word earned
        public string CrateLetters;   // 11-30 puzzle: letters stamped on the plain crates in reading order ('.' = none): only a word with that letter breaks one
        public bool   ChestGoal;      // 11-30 puzzle: opening the chest is the level's goal
        public int    ChestLock;      // 11-30 puzzle: the chest only opens to a touching word of this many letters or more
        public int    LettersPerCrate;   // 11-30 puzzle: the board only gets new letters when a crate breaks - this many each (0 = normal refills)
        public bool   NoPowerUps;     // 11-30 puzzle levels: no power-ups are born on this level
        public int    TomeEvery;      // 12-01: with TomeLen, only every Nth such word leaves a tome (0 / 1 = every word)
        public int    TomeLen;        // 12-01 puzzle levels: every word of this many letters or more leaves a flying tome (0 = normal rules)
        public bool   StrandedTomes;  // 12-01: on this level a rocket / bomb earned while no word can reach the goal still becomes a tome (the old rule)
        public string OwlCols;        // 12-01 puzzle levels: the columns the owls (and their nests) use, e.g. "0,1"; null = spread evenly
        public string DeadRefill;     // 11-30 puzzle levels: columns that refill with dead consonants only, e.g. "0"
        public string NoRefill;       // 11-30 puzzle levels: columns that never refill, e.g. "0" or "0,6"; "all" = the board never refills
        public string Shape;          // board shape (RulesEngine.SHAPES name: octagon, funnel, notches, split, sidenotch, hole, legs); null = rectangle (2026-10-28)
        public int    Grass, GrassSeeds; public string GrassLayout;   // squares of grass to MOW + their starting pattern (GrassSeeds unused since the flip) — 2026-10-23   // designed starting arrangement (RulesEngine.LayoutCells) — 2026-10-23 "bland and repetitive"
        public static bool HasGrassGoal { get { foreach (var g in Goals) if (g.Type == GoalType.Grass) return true; return false; } }
        public static bool HasCrateGoal { get { foreach (var g in Goals) if (g.Type == GoalType.Crates) return true; return false; } }
        public static bool HasBooksGoal { get { foreach (var g in Goals) if (g.Type == GoalType.Books) return true; return false; } }
        /// <summary>BOOKSHELF: books knocked off (counted by the board) whose flight to the goal hasn't launched yet - the badge waits for
        /// them to land, like gems. HUDManager.FlyBook takes one off as it launches.</summary>
        public static int BooksAwaitingFly; public static float BooksAwaitingSince;
        public static bool HasGemGoal { get { foreach (var g in Goals) if (g.Type == GoalType.Gems) return true; return false; } }
        /// <summary>How many more gems the board should carry right now: up to GEM_MIN_ON_BOARD, but never more than the goal
        /// still needs (gems already on the board count toward it).</summary>
        public static int GemGoalRemainingOnBoardNeed(int onBoard)
        {
            foreach (var g in Goals)
                if (g.Type == GoalType.Gems)
                {
                    int stillNeeded = g.Target - Collected;
                    if (stillNeeded <= 0) return 0;
                    // SPARES (2026-10-23 Spencer: "this is when it gets a bit boring. when you see you need to make a lot of moves just
                    // to make the last couple words to clear the objective"). It kept exactly what was still needed (2 left = 2 on the
                    // board, wherever they fell), so the end was a hunt. Royal Match's board is FULL of the goal colour — the last
                    // pieces are a choice. Keep GEM_SPARES extra on the board.
                    // FIXED same day: it was max(4, needed + 3) — an 8-gem level wanted 11 on the board and the first refill turned a
                    // pile of letters into gems (Spencer: "a bunch of letters just turned into gems"). Intended rule: the board holds
                    // GEM_MIN_ON_BOARD gems the whole time the goal is open, so the LAST few are still a choice of 4.
                    return Mathf.Max(0, Mathf.Min(RulesEngine.GEM_MIN_ON_BOARD, stillNeeded + RulesEngine.GEM_SPARES) - onBoard);
                }
            return 0;
        }

        // ── LEVEL GOALS (2026-10-21 Spencer: "the objectives levels seem funner"). A level has one or two goals; it is won
        // when ALL are done (score then only feeds coins / the bonus). Goals belong to GoalsStage — the clear check re-runs
        // on the NEXT stage before it installs (the L2 -> L34 runaway), so a goal only counts on its own stage. ──
        public enum GoalType { Crates, Collect, Ice, Gems, Theme, Ducks, Grass, Books, Safes }   // Books = BOOKSHELF, Safes = SAFE (11-03)
        public class LevelGoal { public GoalType Type; public char Letter; public int Target; public string Theme; }

        // ── THEME WORDS (2026-10-22 Spencer: "sure" to theme words as the next goal) ───────────────────────────────
        // "Make 3 ANIMAL words". The word list is Resources/themes/<theme>.txt (draft lists, filtered to dictionary
        // words of 4-7 letters — Spencer reviews them). Counted when a theme word POPS (RulesEngine.DoExplode), and
        // near-theme-words are planted one swap from done so the goal is findable (RulesEngine.ThemePlantPool).
        // ── BOT PLAYTESTER SUPPORT (2026-10-23) ─────────────────────────────────────────────────────────────────────────────
        // The bot runs on its own hidden engine but goals live in THESE statics, so each simulated game saves the live values,
        // sets up its own, plays, and restores — the live level never sees a thing. SetupSimLevel mirrors Apply()'s FULL-BOARD
        // build call-for-call (fill, plants, short words, crates, TNT, gems, ducks, scrub, ice) — keep the two in step.
        public class SimSnapshot
        {
            public System.Collections.Generic.List<LevelGoal> Goals; public int GoalsStage, Collected, CollectAwaitingFly, ThemeMade, ThemeAwaitingFly, CrateGoal, CrateGoalStage;
            public float PendingThemeSince; public System.Collections.Generic.List<System.Collections.Generic.List<Vector2Int>> PendingThemeWords;
            public System.Collections.Generic.HashSet<string> ThemeWords;
            public int MinWordLength; public bool BranchPriming, GoldTiles;
            public System.Collections.Generic.List<string> ThemePlantPool; public Vector2Int[] ShortWordCells, LastSwapCells; public System.Collections.Generic.List<Vector2Int> LastRefillCells;
            public int RefillGoldPending, CratesBroken;
            public string Shape; public bool[,] ShapeMask;   // 11-03: board shape (the bot left L19's mask live)
        }
        public static SimSnapshot TakeSimSnapshot() { var s = TakeSimSnapshotCore(); RulesEngine.GetShapeState(out s.Shape, out s.ShapeMask); return s; }
        private static SimSnapshot TakeSimSnapshotCore() => new SimSnapshot
        {
            Goals = new System.Collections.Generic.List<LevelGoal>(Goals), GoalsStage = GoalsStage, Collected = Collected, CollectAwaitingFly = CollectAwaitingFly,
            ThemeMade = ThemeMade, ThemeAwaitingFly = ThemeAwaitingFly, CrateGoal = CrateGoal, CrateGoalStage = CrateGoalStage, PendingThemeSince = PendingThemeSince,
            PendingThemeWords = new System.Collections.Generic.List<System.Collections.Generic.List<Vector2Int>>(PendingThemeWords),
            ThemeWords = new System.Collections.Generic.HashSet<string>(s_themeWords),
            MinWordLength = RulesEngine.MIN_WORD_LENGTH, BranchPriming = RulesEngine.BranchPriming, GoldTiles = RulesEngine.GoldTilesEnabled,
            ThemePlantPool = RulesEngine.ThemePlantPool, ShortWordCells = RulesEngine.ShortWordCells, LastSwapCells = RulesEngine.LastSwapCells,
            LastRefillCells = new System.Collections.Generic.List<Vector2Int>(RulesEngine.LastRefillCells),
            RefillGoldPending = RulesEngine.RefillGoldPending, CratesBroken = RulesEngine.CratesBroken,
        };
        public static void RestoreSimSnapshot(SimSnapshot s)
        {
            if (s == null) return;
            Goals.Clear(); Goals.AddRange(s.Goals); GoalsStage = s.GoalsStage; Collected = s.Collected; CollectAwaitingFly = s.CollectAwaitingFly;
            ThemeMade = s.ThemeMade; ThemeAwaitingFly = s.ThemeAwaitingFly; CrateGoal = s.CrateGoal; CrateGoalStage = s.CrateGoalStage; PendingThemeSince = s.PendingThemeSince;
            PendingThemeWords.Clear(); PendingThemeWords.AddRange(s.PendingThemeWords);
            s_themeWords.Clear(); s_themeWords.UnionWith(s.ThemeWords);
            RulesEngine.MIN_WORD_LENGTH = s.MinWordLength; RulesEngine.BranchPriming = s.BranchPriming; RulesEngine.GoldTilesEnabled = s.GoldTiles;
            RulesEngine.ThemePlantPool = s.ThemePlantPool; RulesEngine.ShortWordCells = s.ShortWordCells; RulesEngine.LastSwapCells = s.LastSwapCells;
            RulesEngine.LastRefillCells.Clear(); RulesEngine.LastRefillCells.AddRange(s.LastRefillCells);
            RulesEngine.RefillGoldPending = s.RefillGoldPending; RulesEngine.CratesBroken = s.CratesBroken;
            RulesEngine.SetShapeState(s.Shape, s.ShapeMask);
        }

        /// <summary>Build DISPLAY level <paramref name="stage"/> on the bot's engine and set its goals into the statics. Returns the
        /// move budget. Mirrors Apply()'s full-board branch.</summary>
        /// <summary>11-16: the lesson's planted word(s). L1 (swap + gems, strict gem rule) gets TWO: the gem word first (parked as the beat-2
        /// word, RulesEngine.Teach2*), then beat 1's plain word kept away from it. Other lessons: one word as before.</summary>
        /// <summary>11-17 (Spencer: "you are getting powerups right away"; RM hands the player no power-up on its first levels): the
        /// dynamite letter every full-board level starts with (RulesEngine.FULL_START_TNT) begins at this DISPLAY level. 1 = every
        /// level, as before. Levels 1-5 were bot-tuned WITH it - they need a bot pass.</summary>
        public static int START_TNT_FROM_LEVEL = 6;
        private static int StartTntFor(int stage) => stage < START_TNT_FROM_LEVEL ? 0 : RulesEngine.FULL_START_TNT;
        private static bool PlantLessonWords(LevelRules r)
        {
            var re = RulesEngine.Instance; RulesEngine.Teach2Cells = null; RulesEngine.Teach2Word = null;
            RulesEngine.TeachExtraCells = null; RulesEngine.TeachWord2 = null; RulesEngine.TeachKind = null;
            { string pk = TutorialBeats.KeyFor(r); if (TutorialBeats.POWER_BEATS && TutorialBeats.IsPowerKey(pk)) return re.PlantPowerLesson(pk); }   // 11-17 power-up lessons
            if (r.Teach == "swap" && r.Gems > 0 && !RulesEngine.GEM_ADJACENT_COLLECT && !TutorialBeats.Done("gem"))
            {
                System.Collections.Generic.HashSet<Vector2Int> avoid = null;
                if (re.PlantTeachSwap(throughGem: true))
                {
                    re.ParkTeachAsSecond();
                    avoid = new System.Collections.Generic.HashSet<Vector2Int>(RulesEngine.Teach2Cells) { RulesEngine.Teach2From, RulesEngine.Teach2To };
                    foreach (var c in RulesEngine.Teach2Cells) { avoid.Add(c + Vector2Int.up); avoid.Add(c + Vector2Int.down); avoid.Add(c + Vector2Int.left); avoid.Add(c + Vector2Int.right); }
                }
                bool one = re.PlantTeachSwap(avoid: avoid);
                return one || RulesEngine.Teach2Cells != null;
            }
            return re.PlantTeachSwap(through: r.Teach == "ice" && !RulesEngine.ICE_ADJACENT_THAW);
        }
        // ── END-OF-LEVEL TOME RESCUE, PER LEVEL (11-25, Spencer: "monetization relies on people needing more moves ... if you just
        // give it to them then whats the point"). The rescue (an earned rocket / bomb becomes a flying tome when 3 or fewer goal
        // pieces are left) removes the near-miss: bot, swipe mode, games ending 1-3 pieces short - gems/ice levels 2-5% with it,
        // 15-28% without. Levels up to RESCUE_LAST_LEVEL are the on-ramp (keep players): rescue ON. After that the near-miss is
        // the "Play On" moment: rescue OFF. RulesEngine.ENDGAME_AIRPLANE (FX switch) is still the master switch. ──
        public static int  RESCUE_LAST_LEVEL = 16;
        // 11-26 (Spencer: "i like it just off for the hard levels"): past the on-ramp the rescue is off ONLY on the levels listed
        // here (the hard ones); ordinary levels keep it. Bot 11-26 with it off everywhere past 16: L22 / 24 / 26 won 72-82% with
        // 9-13 turns stuck on the last pieces. Add each new hard level here.
        public static readonly int[] RESCUE_OFF_LEVELS = { 17, 19, 29, 34, 39 };
        // OWL START HEIGHT (11-26, remote bot: L21 casual 42%, no owl-helping move on 69% of turns). Owls started on the TOP row;
        // in swipe mode no falling word pops by itself, so every square under an owl has to be cleared by hand. OwlStartDrop =
        // how many rows below the top the owls start on this level (0 = top). Swipe mode only. OWL_DROP_OVERRIDE >= 0 = bot sweeps.
        public static int OwlStartDrop = 0;
        public static int OWL_DROP_OVERRIDE = -1;
        public static readonly System.Collections.Generic.Dictionary<int, int> CLAIM_OWL_DROP = new System.Collections.Generic.Dictionary<int, int> { { 21, 3 }, { 23, 3 }, { 30, 3 }, { 35, 3 }, { 38, 3 } };   // sweep 11-26 x60 (3 is the most the board allows; n=120): L21 at 40 moves goal-focused 42% -> ~97%, scattered ~89%; drop 2 gave 90 / 73
        public static int OwlDropFor(int stage) => OWL_DROP_OVERRIDE >= 0 ? OWL_DROP_OVERRIDE : (HandManager.CLAIM_MODE && CLAIM_OWL_DROP.TryGetValue(stage, out int d) ? d : 0);
        public static bool RescueFor(int stage) => stage <= RESCUE_LAST_LEVEL || System.Array.IndexOf(RESCUE_OFF_LEVELS, stage) < 0;
        public static bool RescueThisLevel = true;
        public static int SetupSimLevel(RulesEngine sim, int stage, int internalStage)
        {
            var r = For(stage);
            RescueThisLevel = RescueFor(stage); OwlStartDrop = OwlDropFor(stage);
            sim.ClearBoard();
            RulesEngine.MIN_WORD_LENGTH = Mathf.Max(3, r.MinWordLength);
            RulesEngine.BranchPriming   = r.BranchPriming;
            RulesEngine.GoldTilesEnabled = r.GoldTiles;
            RulesEngine.ShortWordCells = null; RulesEngine.LastSwapCells = null; RulesEngine.RefillGoldPending = 0;
            Goals.Clear(); Collected = 0; CollectAwaitingFly = 0; BooksAwaitingFly = 0; GoalsStage = internalStage; CrateGoal = 0; CrateGoalStage = internalStage; BonusLevelActive = r.Bonus; TreasureActive = r.Bonus && r.Treasure;
            ThemeMade = 0; ThemeAwaitingFly = 0; PendingThemeWords.Clear(); s_themeWords.Clear(); RulesEngine.ThemePlantPool = null;
            if (!string.IsNullOrEmpty(r.Theme) && r.ThemeCount > 0)
            {
                var tl = LoadTheme(r.Theme);
                if (tl.Count > 0) { s_themeWords.UnionWith(tl); RulesEngine.ThemePlantPool = tl; Goals.Add(new LevelGoal { Type = GoalType.Theme, Theme = r.Theme, Target = r.ThemeCount }); }
            }
            if (r.Gems > 0)  Goals.Add(new LevelGoal { Type = GoalType.Gems, Target = r.Gems });
            if (r.Ducks > 0) Goals.Add(new LevelGoal { Type = GoalType.Ducks, Target = r.Ducks });
            if (r.CollectLetter != '\0' && r.CollectCount > 0) Goals.Add(new LevelGoal { Type = GoalType.Collect, Letter = char.ToUpperInvariant(r.CollectLetter), Target = r.CollectCount });
            RulesEngine.SetBoardShape(SHAPES_ON ? r.Shape : null);   // shaped board (void cells) - same mask as the live level
            sim.FillBoardNoWords();
            sim.SnapshotForRain(out var before, out var _);
            sim.PlantNearWordsOnBoard(RulesEngine.FULL_START_PLANTS, spreadRows: true);
            sim.SnapshotForRain(out var after, out var _);
            var keep = new System.Collections.Generic.HashSet<Vector2Int>();
            for (int x = 0; x < RulesEngine.COLS; x++) for (int y = 0; y < RulesEngine.ROWS; y++) if (before[x, y] != after[x, y]) keep.Add(new Vector2Int(x, y));
            RulesEngine.FixedLetters = r.Letters; sim.ApplyFixedLetters(keep);
            sim.SeedShortWords(RulesEngine.FULL_START_SHORT_WORDS, keep);
            RulesEngine.CrateLayout = r.CrateLayout; RulesEngine.IceLayout = r.IceLayout; SetPuzzleRules(r);
            RulesEngine.SafeIsPig = r.SafeSkin == "pig"; RulesEngine.ShelfStyleNext = r.ShelfStyle; RulesEngine.ShelfSpotsNext = r.Spots; RulesEngine.SafeHitsNow = r.SafeHits > 0 ? r.SafeHits : RulesEngine.SAFE_HITS; int safes = 0; int books = (r.ShelfBooks > 0 || r.Safes > 0) ? sim.PlaceShelves(r.ShelfBooks, keep, r.Safes, out safes) : 0;   // BOOKSHELF first: crates must not land on its cells (mirrors Apply)
            int crates = r.Crates > 0 ? sim.PlaceCrates(Mathf.RoundToInt(r.Crates * FULL_CRATE_MULT), keep) : 0;
            if (crates > 0) sim.AssignCrateHits(r.CrateHits); sim.AssignCrateLetters(r.CrateLetters); sim.LockChests(r.ChestLock);   // 11-03 multi-hit crates (mirrors Apply)
            if (r.Grass > 0 && RulesEngine.GRASS_ON) { int gp = sim.PlaceGrass(r.Grass, r.GrassLayout); Goals.Add(new LevelGoal { Type = GoalType.Grass, Target = gp }); }
            else sim.ClearGrass();
            sim.PlaceStartTnt(r.StartTnt != 0 ? Mathf.Max(0, r.StartTnt) : StartTntFor(stage), keep);
            if (!r.Bonus) sim.PlaceTreasures(stage, keep);   // TREASURE (bonus loot) - mirrors Apply
            int simGems = r.Gems > 0 ? sim.PlaceGems((RulesEngine.GEMS_FIXED ? r.Gems : Mathf.Min(r.Gems, RulesEngine.GEM_MIN_ON_BOARD + 2)), keep) : 0;
            // 11-17: mirrors Apply - a fixed-gem goal can never ask for more than were placed (the 7x9 survey: 0% on every 6+ gem level)
            if (RulesEngine.GEMS_FIXED && r.Gems > 0) foreach (var gg in Goals) if (gg.Type == GoalType.Gems && gg.Target > simGems) { SimGemShortfall++; gg.Target = simGems; }
            if (r.Ducks > 0) sim.PlaceDucks(Mathf.Min(r.Ducks, RulesEngine.DUCKS_ON_BOARD), keep);
            { int tb = sim.CountTrayBooks(); if (tb > 0 || sim.CountWalls() > 0 || sim.CountChests() > 0) { crates = sim.CountCrateCells(); books += tb; } }   // 11-27 book trays: Books goal, not Crates
            CrateGoal = crates;
            if (crates > 0) Goals.Insert(0, new LevelGoal { Type = GoalType.Crates, Target = crates });
            if (books > 0) Goals.Insert(0, new LevelGoal { Type = GoalType.Books, Target = books });
            if (safes > 0) Goals.Insert(0, new LevelGoal { Type = GoalType.Safes, Target = safes });
            sim.ScrubAccidentalWords(keep);
            if (r.IceCount > 0)
            {
                int placed = sim.SpawnFrozenTiles(r.IceCount);
                if (placed > 0) Goals.Add(new LevelGoal { Type = GoalType.Ice, Target = placed });
            }
            if (RulesEngine.GIFT_WORD_ON && Goals.Count > 0 && !r.Bonus && !TutorialBeats.WantsSwipePlant(r)) sim.PlantGiftWord(out _);   // mirrors the live gift word
            return MovesForRules(stage, r);
        }

        public static int ThemeMade;
        // THEME LETTERS FLY TO THE GOAL (2026-10-23 Spencer: "instead of the words that count towards the objective blowing up
        // ... those letters doing the fly up animation to the goal in the HUD"). OnWordPopped queues the word's cells; the
        // visual detonation lifts those tiles out of the explosion and flies each letter into the theme picture; the badge
        // ticks when the word's LAST letter lands (ThemeAwaitingFly), like gems. false = explode + "ANIMAL!" popup.
        public static bool THEME_FLY_TO_GOAL = true;
        public static int  ThemeAwaitingFly;
        public static float PendingThemeSince;
        public static readonly System.Collections.Generic.List<System.Collections.Generic.List<Vector2Int>> PendingThemeWords
            = new System.Collections.Generic.List<System.Collections.Generic.List<Vector2Int>>();
        public static int DuckGoalTarget { get { foreach (var g in Goals) if (g.Type == GoalType.Ducks) return g.Target; return 0; } }
        public static bool HasDuckGoal { get { foreach (var g in Goals) if (g.Type == GoalType.Ducks) return true; return false; } }
        /// <summary>Ducks the next refill should bring in: never more than DUCKS_ON_BOARD at once, never more than the goal still needs.</summary>
        public static int DuckRefillNeed(int onBoard)
        {
            foreach (var g in Goals)
                if (g.Type == GoalType.Ducks)
                    return Mathf.Max(0, Mathf.Min(RulesEngine.DUCKS_ON_BOARD - onBoard, g.Target - Collected - onBoard));
            return 0;
        }
        private static readonly System.Collections.Generic.HashSet<string> s_themeWords = new System.Collections.Generic.HashSet<string>();
        /// <summary>Theme levels let 3-letter THEME words count (2026-10-22 Spencer: "sure give it a shot") — PIG, CAT, COW are
        /// the first animals anyone looks for, and the full board's 4+ rule refused them.</summary>
        public static bool ThemeShortActive => SurvivalManager.FullBoardActive && s_themeWords.Count > 0 && ActiveTheme != null;
        public static bool IsThemeWord(string word)
        {
            if (string.IsNullOrEmpty(word) || s_themeWords.Count == 0) return false;
            string w = word.ToUpperInvariant();
            if (s_themeWords.Contains(w)) return true;
            char[] rv = w.ToCharArray(); System.Array.Reverse(rv);
            return s_themeWords.Contains(new string(rv));
        }
        public static string ActiveTheme { get { foreach (var g in Goals) if (g.Type == GoalType.Theme) return g.Theme; return null; } }
        /// <summary>Singular label: "ANIMAL" for the animals list — used in "ANIMAL!" pops and the briefing.</summary>
        /// <summary>Picture for a theme goal — something that SAYS the theme (2026-10-22: the book read as "collect 3 books").</summary>
        public static string ThemeIconPath(string theme)
        {
            if (string.IsNullOrEmpty(theme)) return "Goals/book";
            string p = "Goals/theme_" + theme.ToLowerInvariant();
            return Resources.Load<Texture2D>(p) != null ? p : "Goals/book";
        }
        public static string ThemeSingular(string theme)
        {
            if (string.IsNullOrEmpty(theme)) return "";
            string t = theme.ToUpperInvariant();
            return t.EndsWith("S") ? t.Substring(0, t.Length - 1) : t;
        }
        private static System.Collections.Generic.List<string> LoadTheme(string theme)
        {
            var list = new System.Collections.Generic.List<string>();
            var ta = Resources.Load<TextAsset>("themes/" + theme);
            if (ta == null) { Debug.LogWarning($"[Theme] themes/{theme}.txt missing"); return list; }
            foreach (var raw in ta.text.Split('\n'))
            {
                string w = raw.Trim().ToUpperInvariant();
                if (w.Length >= 3 && w.Length <= RulesEngine.COLS && WordDictionary.IsValidWord(w)) list.Add(w);
            }
            return list;
        }
        /// <summary>Called for every popped word. Counts theme words and shows "ANIMAL!" over the word.</summary>
        // BONUS LEVEL (2026-10-23, Spencer: "bonus level now"; Royal Match L20). No goals, no fail: every popped word pays
        // BONUS_COINS_PER_LETTER per letter into the HUD's REWARD panel; the level clears when the moves run out.
        public static bool BonusLevelActive;
        // 12-02 TREASURE ROOM (Spencer on Gold Rush: "the reward levels still need a rework"; picked from mocks Screenshots/treasure_room_v2_MOCK.png
        // + reward_vault_MOCK.png A). A reward level that keeps the bonus level's frame (no fail, the coin counter in the HUD, it ends when
        // the moves do) but plays by the ordinary rules: 4-letter words, swipe to claim, no pre-loaded Gold Rush board, no pay per letter.
        // The board is mostly COIN pieces (RulesEngine.KIND_COIN, worth COIN_PIECE_VALUE each) round a block of letters, with authored
        // dynamite / rockets and one chest walled in by the purple walls (opens only to a word spelled into its mouth).
        public static bool TreasureActive; public static int COIN_PIECE_VALUE = 1, TreasureCoinTarget; public static int[] TreasureCoinCols;   // TreasureCoinTarget: coins the board started with (the refill keeps it there)
        public static int  BONUS_COINS_PER_LETTER = 1;
        // GOLD RUSH (2026-10-30, Spencer: the L20 bonus "is kind of boring and lame" + "there really is no reward for making and
        // firing off the powerups"). Short and loud: GOLD_RUSH_MOVES moves, the board starts LOADED with specials, a swap may
        // make 3-letter words (RulesEngine.ShortWordRejected), every tile a special clears pays coins (HandManager), and the
        // payout multiplier climbs as specials are fired (see v2 below) up to GOLD_RUSH_MAX_MULT. Leftover specials fire in the finale
        // (the end-of-level bonus blast already does that).
        public const  int  GOLD_RUSH_MOVES = 10;
        public static int  GOLD_RUSH_ROCKETS = 3, GOLD_RUSH_BOMBS = 2, GOLD_RUSH_AIRPLANES = 1, GOLD_RUSH_DISCOS = 1, GOLD_RUSH_GAP = 2;
        // 10-30 v2 (Spencer: "what makes the badge climb?" - it was just the move count, i.e. a timer): the payout climbs one
        // step for every GOLD_RUSH_SPECIALS_PER_STEP specials the player fires, so firing early is a (small, smart) choice.
        // Tuned for ~250 coins on a typical run (normal level ~50-70) - his move-based run paid ~340.
        public static int  GOLD_RUSH_SPECIALS_PER_STEP = 2, GOLD_RUSH_MAX_MULT = 3;
        // 10-30 v3 (his first specials-climb run paid ~746 - a 44-tile combo + x4 by move 4): the multiplier now applies to
        // SPECIAL blasts only (words pay a flat 1/letter), specials pay 1 coin per GOLD_RUSH_TILES_PER_COIN tiles, cap x3.
        // Replayed on that run's log: ~281. Words stay steady pocket money; the specials are the jackpot.
        public static int  GOLD_RUSH_TILES_PER_COIN = 2;   // special blasts: 1 coin per this many gold tiles, x the multiplier
        // v4 (2026-10-30, Spencer asked what Royal Match's L20 does: "coins everywhere except a + shaped channel"): the board
        // opens GOLD - every letter is a gold coin tile (v5: no + channel). Coins come ONLY
        // from gold tiles: GOLD_RUSH_COIN_TILE each, times the multiplier, whether a word or a special takes them. Refills
        // fall in gold too (v5). (Gold here = coins, never +1 move.)
        public static int  GOLD_RUSH_COIN_TILE = 1;   // all-gold board = the v3 economy (measured ~206/run, Spencer "felt fine")
        public static bool GOLD_RUSH_GOLD_BOARD = true;   // (forced off while GOLD_RUSH_SAFES - see GoldBoardOn)
        // ── v6 SAFES (2026-11-03, Spencer: the safe is "a good mechanic for the gold level instead of what we have right now"). Three
        // safes on the floor, GOLD_RUSH_SAFE_HITS hits each (two lamps per hit). Each lamp hit pays GOLD_RUSH_LAMP_COINS, each
        // safe that blows pays GOLD_RUSH_JACKPOT. Specials stay loaded - blasts are the fun way to crack safes. No gold board and
        // no multiplier badge: one thing to chase. Words still pay a flat 1 coin/letter. ~3 x (2x10 + 60) + words = ~250-280/run.
        // The level ends early once every safe is open (the finale blast then pays the leftover moves). false = the v5 gold board.
        public static bool GOLD_RUSH_SAFES = true;
        public static int  GOLD_RUSH_SAFE_COUNT = 3, GOLD_RUSH_SAFE_HITS = 3, GOLD_RUSH_LAMP_COINS = 10, GOLD_RUSH_JACKPOT = 60;
        public static bool GoldBoardOn => GOLD_RUSH_GOLD_BOARD && !GOLD_RUSH_SAFES;
        public static int  GoldRushSpecialsFired;
        /// <summary>11-17 (7x9 board; Spencer: "two is fine"): three 2-wide safes cannot sit evenly on 7 columns (two touch, one
        /// stands apart), so a board under 8 wide gets TWO, one each side. GoldRushPay keeps the level's total coins the same.</summary>
        public static int  GoldRushSafeCount => RulesEngine.COLS < 8 ? Mathf.Min(2, GOLD_RUSH_SAFE_COUNT) : GOLD_RUSH_SAFE_COUNT;
        public static int  GoldRushPay(int coins) => GoldRushSafesPlaced > 0 && GoldRushSafesPlaced < GOLD_RUSH_SAFE_COUNT ? Mathf.RoundToInt(coins * (float)GOLD_RUSH_SAFE_COUNT / GoldRushSafesPlaced) : coins;
        public static int  GoldRushSafesPlaced;   // v6: safes this Gold Rush started with (the level ends early when they're all open)
        public static int  GoldRushSafesStage = -1;   // ...and the internal stage they belong to (the early end only applies there)
        private static int s_rushMultShown = 1;
        /// <summary>Gold Rush payout multiplier (1 off the bonus level); announces each step up with the banner.</summary>
        /// <summary>The multiplier right now, no side effects (the HUD badge reads this every frame).</summary>
        public static int GoldRushMultNow()
            => !BonusLevelActive || GOLD_RUSH_SAFES ? 1 : Mathf.Clamp(1 + GoldRushSpecialsFired / Mathf.Max(1, GOLD_RUSH_SPECIALS_PER_STEP), 1, GOLD_RUSH_MAX_MULT);
        public static int GoldRushMult()
        {
            if (!BonusLevelActive) return 1;
            int m = GoldRushMultNow();
            if (m > s_rushMultShown && !RulesEngine.Simulating)
            {
                s_rushMultShown = m;
                BonusPopup.Instance?.Show($"GOLD RUSH x{m}!", new Color(1f, 0.85f, 0.3f), Vector3.zero, 1.3f);
                WDLog.Log($"[GoldRush] payout now x{m} ({GoldRushSpecialsFired} specials fired)");
            }
            return m;
        }
        /// <summary>Loads the Gold Rush board with specials (live build only; the bot never plays the bonus).</summary>
        private static void LoadGoldRush(RulesEngine rules, System.Collections.Generic.HashSet<Vector2Int> keep)
        {
            s_rushMultShown = 1; GoldRushSpecialsFired = 0;
            GoldRushSafesPlaced = 0; GoldRushSafesStage = GoalsStage;   // Apply sets GoalsStage = this level's internal stage first
            if (GOLD_RUSH_SAFES)
            {   // v6: safes first (they're 2x2 on the floor), so the specials land around them
                RulesEngine.SafeHitsNow = GOLD_RUSH_SAFE_HITS;
                rules.PlaceShelves(0, keep, GoldRushSafeCount, out GoldRushSafesPlaced);
            }
            int n = 0;
            for (int i = 0; i < GOLD_RUSH_ROCKETS; i++) n += rules.PlaceStartSpecial(i % 2 == 0 ? RulesEngine.SPECIAL_ROCKET_H : RulesEngine.SPECIAL_ROCKET_V, 1, keep, GOLD_RUSH_GAP);
            n += rules.PlaceStartSpecial(RulesEngine.SPECIAL_BOMB, GOLD_RUSH_BOMBS, keep, GOLD_RUSH_GAP);
            n += rules.PlaceStartSpecial(RulesEngine.SPECIAL_AIRPLANE, GOLD_RUSH_AIRPLANES, keep, GOLD_RUSH_GAP);
            n += rules.PlaceStartSpecial(RulesEngine.SPECIAL_DISCO, GOLD_RUSH_DISCOS, keep, GOLD_RUSH_GAP);
            int g = 0;
            if (GoldBoardOn)
            {   // EVERY letter gold (10-30 Spencer: the + channel "looks kind of stupid unless all the letters are gold") - gold
                // words already glow gold and gold letters already throw gold debris, so the whole level reads gold
                for (int x = 0; x < RulesEngine.COLS; x++) for (int y = 0; y < RulesEngine.ROWS; y++)
                {
                    var d = rules.GetCell(x, y);
                    if (d == null || !char.IsLetter(d.Letter) || d.IsStone || d.SpecialKind != RulesEngine.SPECIAL_NONE) continue;
                    d.IsRainGold = true; g++;
                }
            }
            WDLog.Log($"[GoldRush] board loaded with {n} special(s), {g} gold coin tile(s)");
        }
        private static void PayBonusWord(string word, System.Collections.Generic.List<Vector2Int> cells)
        {
            int coins = word.Length * BONUS_COINS_PER_LETTER;   // flat - the Gold Rush multiplier is for special blasts (v3)
            if (GoldBoardOn)
            {   // v4: only the word's GOLD tiles pay (still on the board here - DoExplode clears them after this call)
                var re = RulesEngine.Instance; var gold = new System.Collections.Generic.List<Vector2Int>();
                if (re != null) foreach (var c in cells) { var d = re.GetCell(c.x, c.y); if (d != null && d.IsRainGold) gold.Add(c); }
                cells = gold;
                coins = gold.Count * GOLD_RUSH_COIN_TILE;   // flat, like v3 - the multiplier is for special blasts
                if (coins <= 0) return;
            }
            CoinWallet.Add(coins);
            SurvivalManager.PendingBonusCoins += coins;
            LevelMapPanel.Instance?.AddPendingCoinReward(coins);
            var gm = GridManager.Instance; var hud = HUDManager.Instance;
            if (gm == null || hud == null || cells == null) return;
            var starts = new System.Collections.Generic.List<Vector3>();
            foreach (var c in cells) starts.Add(gm.CellToWorld(c.x, c.y) + new Vector3(gm.BoardSlideOffsetX, 0f, -0.3f));
            hud.SpawnBonusCoins(starts, coins);
        }

        public static void OnWordPopped(string word, System.Collections.Generic.List<Vector2Int> cells)
        {
            if (BonusLevelActive && !TreasureActive && !RulesEngine.Simulating && !string.IsNullOrEmpty(word)) PayBonusWord(word, cells);
            if (string.IsNullOrEmpty(word) || s_themeWords.Count == 0) return;
            string theme = ActiveTheme;
            if (theme == null) return;
            string w = word.ToUpperInvariant();
            char[] rv = w.ToCharArray(); System.Array.Reverse(rv);
            if (!s_themeWords.Contains(w) && !s_themeWords.Contains(new string(rv))) return;
            ThemeMade++;
            if (RulesEngine.Simulating) return;   // bot playtester: count it, no flights / popups
            int target = 0; foreach (var g in Goals) if (g.Type == GoalType.Theme) target = g.Target;
            WDLog.Log($"[Theme] '{w}' is a {theme} word — {ThemeMade}/{target}");
            var gm = GridManager.Instance;
            if (THEME_FLY_TO_GOAL && cells != null && cells.Count > 0)
            {   // the letters FLY to the goal picture instead of exploding (HandManager.LaunchThemeFlights picks these up)
                ThemeAwaitingFly++;
                PendingThemeSince = Time.unscaledTime;
                PendingThemeWords.Add(new System.Collections.Generic.List<Vector2Int>(cells));
                return;
            }
            if (BonusPopup.Instance != null && gm != null && cells != null && cells.Count > 0)
            {
                Vector3 c = Vector3.zero; foreach (var v in cells) c += gm.CellToWorld(v.x, v.y); c /= cells.Count;
                BonusPopup.Instance.Show($"{ThemeSingular(theme)}!", new Color(1f, 0.85f, 0.3f), c + Vector3.up * 0.6f, 1.2f);
            }
        }
        public static readonly System.Collections.Generic.List<LevelGoal> Goals = new System.Collections.Generic.List<LevelGoal>();
        public static int GoalsStage = -1;
        public static int Collected;   // target letters destroyed this level (RulesEngine.DoExplode counts them)
        /// <summary>Counted by the rules but not yet launched toward the HUD icon (the tile hides a beat after the rules
        /// count it). The panel shows Collected minus these and the in-flight ones, so it only ever ticks UP, on landing.</summary>
        public static int CollectAwaitingFly; public static float CollectAwaitingSince;        public static char ActiveCollectLetter
        { get { foreach (var g in Goals) if (g.Type == GoalType.Collect) return g.Letter; return '\0'; } }
        public static bool GoalsActiveFor(int stage) => Goals.Count > 0 && GoalsStage == stage && SurvivalManager.FullBoardActive;
        public static int GoalProgress(LevelGoal g)
        {
            var re = RulesEngine.Current;   // the board being played — the bot's while it simulates (was always the live one)
            if (g.Type == GoalType.Crates) return re != null ? Mathf.Clamp(g.Target - re.CountCrateCells(), 0, g.Target) : 0;
            if (g.Type == GoalType.Ice)    return re != null ? Mathf.Clamp(g.Target - re.CountFrozenCells(), 0, g.Target) : 0;
            if (g.Type == GoalType.Safes)  return re != null ? Mathf.Clamp(g.Target - re.CountSafes(), 0, g.Target) : 0;   // opened
            if (g.Type == GoalType.Books)  return re != null ? Mathf.Clamp(g.Target - re.CountShelfBooks(), 0, g.Target) : 0;   // knocked off
            if (g.Type == GoalType.Grass)  return re != null ? Mathf.Clamp(g.Target - re.CountGrass(), 0, g.Target) : 0;   // mowed
            if (g.Type == GoalType.Theme)  return Mathf.Min(ThemeMade, g.Target);
            return Mathf.Min(Collected, g.Target);   // Collect + Gems share the Collected counter (one per level)
        }
        public static bool AllGoalsDone() { foreach (var g in Goals) if (GoalProgress(g) < g.Target) return false; return Goals.Count > 0; }
        public static string GoalsHudTitle()
            => HUDManager.GOAL_ICONS_HUD ? (Goals.Count > 1 ? "GOALS" : Goals.Count == 1 ? (Goals[0].Type == GoalType.Theme ? ThemeSingular(Goals[0].Theme) + " WORDS" : "GOAL") : "SCORE")   // 2026-10-22: the pictures say WHAT
             : Goals.Count > 1 ? "GOALS" : Goals.Count == 1 ? (Goals[0].Type == GoalType.Ducks ? "OWLS" : Goals[0].Type == GoalType.Theme ? Goals[0].Theme.ToUpperInvariant() : Goals[0].Type == GoalType.Crates ? "CRATES" : Goals[0].Type == GoalType.Ice ? "ICE" : Goals[0].Type == GoalType.Gems ? "GEMS" : "COLLECT") : "SCORE";
        public static string GoalsHudText()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var g in Goals)
            {
                if (sb.Length > 0) sb.Append("   ");
                // A lone collect goal shows just "3/15" — the violet letter icon beside it says which letter.
                string label = g.Type == GoalType.Collect ? (Goals.Count > 1 ? $"{g.Letter} " : "")
                             : Goals.Count > 1 ? (g.Type == GoalType.Ducks ? "Owls " : g.Type == GoalType.Theme ? char.ToUpperInvariant(g.Theme[0]) + g.Theme.Substring(1) + " " : g.Type == GoalType.Ice ? "Ice " : g.Type == GoalType.Gems ? "Gems " : g.Type == GoalType.Books ? "Books " : g.Type == GoalType.Safes ? "Safes " : "Crates ") : "";
                bool flies = g.Type == GoalType.Collect || g.Type == GoalType.Gems || g.Type == GoalType.Ducks;
                int shown = flies ? Mathf.Max(0, GoalProgress(g) - HUDManager.CollectInFlight - CollectAwaitingFly)
                          : g.Type == GoalType.Books ? Mathf.Max(0, GoalProgress(g) - HUDManager.BooksInFlight - BooksAwaitingFly) : GoalProgress(g);
                sb.Append($"{label}{shown}/{g.Target}");
            }
            return sb.ToString();
        }
        /// <summary>Crates placed on the current level (0 = score goal). Set by Apply; full-board mode only.</summary>
        public static int CrateGoal;
        public static float FULL_CRATE_MULT = 2f;   // 2026-10-21: 10 crates fell in 3 moves — double them (first guess, retune)
        /// <summary>The internal stage CrateGoal belongs to. The clear check runs again on the NEXT stage before that stage
        /// installs — without this it saw "crate goal, 0 crates left" and cleared stage after stage (2026-10-21: L2 -> L34).</summary>
        public static int CrateGoalStage = -1;
        public static bool CrateGoalFor(int stage) => CrateGoal > 0 && CrateGoalStage == stage && SurvivalManager.FullBoardActive;
        private static LevelRules Make(string name, int ice = 0, int minLen = 3, int cadence = 2,
                                       bool branch = false, bool fuse = false, bool gold = false,
                                       int fillRows = 5, float density = 0.92f, int crates = 0, char collect = '\0', int collectN = 0, int gems = 0, string theme = null, int themeN = 0, int ducks = 0,
                                       int moves = 0, bool bonus = false, string teach = null, string crateLayout = null, string iceLayout = null, int grass = 0, int grassSeeds = 3, string grassLayout = null, string shape = null, string crateHits = null, int shelfBooks = 0, int shelfStyle = 0, int safes = 0, string crateSkin = null, string spots = null, int safeHits = 0, int startTnt = 0, string safeSkin = null)
            => new LevelRules {
                Name = name, IceCount = ice, MinWordLength = minLen, RiseCadence = cadence,
                BranchPriming = branch, FuseOn = fuse, GoldTiles = gold,
                FillRows = fillRows, Density = density, Crates = crates, CollectLetter = collect, CollectCount = collectN, Gems = gems, Theme = theme, ThemeCount = themeN, Ducks = ducks,
                Moves = moves, Bonus = bonus, Teach = teach, CrateLayout = crateLayout, IceLayout = iceLayout, Grass = grass, GrassSeeds = grassSeeds, GrassLayout = grassLayout, Shape = shape, CrateHits = crateHits, ShelfBooks = shelfBooks, ShelfStyle = shelfStyle, Safes = safes, CrateSkin = crateSkin, Spots = spots, SafeHits = safeHits, StartTnt = startTnt, SafeSkin = safeSkin };

        /// <summary>12-01: the puzzle-level fields Make has no parameter for.</summary>
        private static LevelRules With(LevelRules r, string letters = null, string deadRefill = null, string owlCols = null, int tomeLen = 0, bool strandedTomes = false, int chestLock = 0, bool chestGoal = false, string noRefill = null, int tomeEvery = 0, bool noPowerUps = false, bool treasure = false, string specials = null)
        { r.Treasure = treasure; r.Specials = specials; r.NoPowerUps = noPowerUps; r.TomeEvery = tomeEvery; r.NoRefill = noRefill; r.Letters = letters; r.DeadRefill = deadRefill; r.OwlCols = owlCols; r.TomeLen = tomeLen; r.StrandedTomes = strandedTomes; r.ChestLock = chestLock; r.ChestGoal = chestGoal; return r; }

        /// <summary>The authored opening. One named twist per stage — that is what makes a level
        /// feel designed instead of a number going up. Keep each stage to ONE new idea.</summary>
        private static readonly LevelRules[] TABLE_OLD = {
            /* 1  */ Make("Welcome",      cadence:3, fillRows:4, density:0.90f, crates:6),   // 2026-10-21 Spencer: "start off with the crate level" (x2 on the full board = 12)
            /* 2  */ Make("Warm Up",      fillRows:4, density:0.92f, gems:10),   // 2026-10-22: first GEM level (was collect 15 E)
            /* 3  */ Make("Animal Kingdom", themeN:3, theme:"animals"),   // 2026-10-22: first THEME level (inserted; later rows shift down one)
            /* 4  */ Make("Duck Pond",    ducks:4),   // 2026-10-22: first DUCK level (inserted; later rows shift down one)
            /* 5  */ Make("Ice Breaker",  ice:8),
            /* 4  */ Make("4+ Letters Only",  minLen:4, gems:12),
            /* 5  */ Make("Treasure",     gold:true, cadence:3, fillRows:6, density:0.95f, crates:12),
            /* 6  */ Make("Quickening",   cadence:2, crates:14),
            /* 7  */ Make("Branching — Connect to the Web",    branch:true, cadence:3),
            /* 8  */ Make("Deep Freeze — 4+ Letters",  ice:12, minLen:4),
            /* 9  */ Make("Thin Ice",     ice:6, cadence:2, crates:8),
            /* 10 */ Make("Tangle — Connect to the Web", branch:true, cadence:1, fillRows:7, density:0.96f), // BOSS
            /* 11 */ Make("Payday",       gold:true, ice:4, cadence:3, crates:12),     // relief
            /* 12 */ Make("Burning Fuse — Words Expire", fuse:true),
            /* 13 */ Make("Hard Water",   ice:10, fuse:true),
            /* 14 */ Make("Scarcity — 4+ Letters",     minLen:4, cadence:2, crates:16),
            /* 15 */ Make("Crucible — 4+ Letters",     minLen:4, fuse:true, cadence:1),  // BOSS
        };

        // ── LEVEL CURVE 2026-10-23 (level design delegated to Claude; Royal Match L1-20 pacing from Spencer's recording —
        // memory reference_royal_match_levels_1_20). L1-5: no blockers, one power-up taught per level. Then a new blocker about
        // every 4 levels with variations, then mixes; first TIGHT stretch L17-19; L20 = no-fail bonus. crates:N places 2N
        // (FULL_CRATE_MULT). Moves from the two-bot run of 10-23 09:53 (casual p50/p90: crates12 9/17, crates24 15/22,
        // crates28 18/27, gems10 17/30, gems12 20/31, ice8 17/26, ice12 23/41, theme3 6/11, ducks4 38/57) — RETUNE WITH THE BOT.
        // Ducks are slow (casual 15% at 25 moves) — kept out of 1-20. NEW_CURVE=false restores TABLE_OLD. ──
        public static bool NEW_CURVE = true;
        /// <summary>Shaped boards on/off (2026-10-28). false = every level is the plain rectangle again.</summary>
        public static bool SHAPES_ON = true;
        private static LevelRules[] TABLE => NEW_CURVE ? TABLE_NEW : TABLE_OLD;
        private static readonly LevelRules[] TABLE_NEW = {
            // MOVES re-tuned 2026-10-23 from bot run 12:43 (20 games/bot): casual p95 for tutorial/teach levels (target >=98% casual),
            // ~90% for onboarding, L17-19 left as the spike (casual 75-80%), L18 eased 65%->~75% so no two <70% levels sit together.
            // Pass 5c (Spencer's 2nd L1-20 run: spike didn't bite — L17 15/26, L19 14/28 with a win streak): L17 26 -> 22, L19 28 -> 24
            // (casual ~35-45%; RM's spike = the first 'Play On?' moments). L18 stays the breather.
            // Pass 5b (18:53 run, goal-progress bug fixed — expert 95-100%): ice L9-12 -> 24 (88-93%, ~50% left now ice is off the
            // edges), L7 26 (90%), L6 28 (73%), L14 20 (68%), L16 28 (70%, teaches boosters), L17 26 (45% -> ~55%).
            // Pass 5 (Spencer played L1-20 on 7x9: cleared all, no losses, avg ~55% moves left on L6-16 and 19-47% on the L17-19
            // spike vs Royal Match's 20-50% / 0-5% — "theres just way too many moves on most levels"). Moves cut ~20-30%: L1-5 at
            // casual-bot p80, L6-11 p70, L12-16 p65, L17/L19 p50, L18 p70 (17:57 run). Lands in RM's 20-30 move range.
            // Pass 4 (17:57 run, 7x9 board — crates/ice already x63/99 in ScaleForBoard): L1-5 tightened to casual p95 (were 93-100%
            // with 50-58% left), L6-12 loosened (65-80%), L7/12/15/16/19 goal trims, ice spawns off the edges (ICE_AVOID_EDGES).
            // Pass 5 (2026-10-30 10:09 run of pass 4: L1-13 on target 93-100%; L14 73% -> 20, L17 93% (easy) -> 24, L18 85% (relief
            // should be ~95) -> 22, L19 65% -> 23).
            // Pass 4 (2026-10-30, the run 09:44 AFTER the letter-supply fix; casual win jumped from 30-98% to 62-100% at the same budgets):
            // budgets set from the casual bot's own distribution to the research bands. L1-5 kept generous (tutorial); onboarding at
            // 92-96%; L14 the soft check (~82%); L17 the first tight level eased 22->25 (62% -> ~80%); L18 relief (~95%); L19 ~85%.
            // +1 buffer where a cut was over 4 moves (40 games per level = about ±7 points). Tuned with NO win streak.
            // Pass 3 (15:20 run — FIRST human-calibrated: casual wastes 50% of moves, sees common words only, fishing hint + endgame
            // rescue on): goal COUNTS cut to each level's casual p85-p90 so budgets stay 26-34; L2 / L8 single goal (RM mixes kinds from L12).
            // Pass 2 (12:56 run, 40 games/bot): L5 20->22 (teach level at 90%), L10 38->32 (overshot: 100%, 57% left), L19 30->28 (93% — the
            // Gauntlet should bite). Curve now: L1-16 casual 93-98%, L17 the first hard (70%, 28% near-miss), L18 relief 90%, L19 ~85%.
            /* 1  */ Make("First Gems",     gems:6,               moves:22, teach:"swap", shape:"start1"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 14->22.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 13->14.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 15->13.   // 11-06 Spencer L1-10 recording (moves left 17-35% / lost vs RM 50-65% L1-5, 35-50% L6-11): 12->15   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 8->12 moves      // RM L1 "collect 12 red" -> yellow gems   // 11-02 pass 13: 20->14 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 14->12 (bot 11:35 rerun)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 12->13   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 13->11   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 11->8
            /* 2  */ Make("Gem Swipe",      gems:7,               moves:25, teach:"swipe", shape:"start2"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 14->25.   // 11-17 BOT (10:25 x100, casual): 94% at 13, p95 = 14 -> 14.   // 11-04 pass 27 (bot 09:06 x40): 11->13 (80%, tutorial ~95)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 10->11 moves     // ONE goal: RM mixes goal KINDS only from L12 (Spencer 10-23); teaches SWIPE   // 11-02 pass 13: 20->13 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 13->11 (bot 11:35 rerun)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 11->10
            /* 3  */ Make("Rocket",         gems:7,               moves:25, teach:"rocket", shape:"start3"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 16->25.   // 11-18 7x9 PASS 3 (bot 06:45 x40): moves 15->16.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 17->15.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 21->17.   // 11-17 BOT (10:25 x100, casual): 88% at 18, p95 = 21 -> 21.   // 11-17: 14->18. Spencer's own run (no start TNT, spaced gems): 12 of 14 used = 14% left; RM leaves 50-65% on L1-5. PROVISIONAL until the bot pass.   // 11-17 RM ROLLOUT (Spencer: follow RM exactly): was crates:6 band - RM has NO obstacle before L6, the lesson is the only new thing. NOT bot-checked.   // 11-06 Spencer L1-10 recording (moves left 17-35% / lost vs RM 50-65% L1-5, 35-50% L6-11): 11->14   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 9->11 moves    // 5-letter word   // 11-02 pass 13: 18->16 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 16->14 (bot 11:35 rerun)   // 11-02 pass 15: 14->13 (bot 13:18, diagonal crates)   // 11-02 pass 16: 13->12 (bot 13:36)   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 12->8   // 11-03 pass 23 (bot 19:28 full x40): 8->9
            /* 4  */ Make("Bomb",           gems:8,               moves:28, teach:"bomb"),   // 11-20 pass 2 (Spencer run 09:00-09:28: failed / 0 left here): 25->28.   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 17->25.   // 11-17: 13->17. Spencer's own run: 11 of 13 used = 15% left. PROVISIONAL until the bot pass.   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 9->13 moves      // crossing words   // 11-02 pass 13: 20->14 (bot after gem-touch + goal re-deal off)   // 11-02 pass 15: 14->12 (bot 13:18, diagonal crates)   // 11-02 pass 16: 12->11 (bot 13:36)   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 11->9
            /* 5  */ Make("Royal Orb",      gems:9,               moves:28, teach:"disco", shape:"octagon"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 21->28.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 19->21.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 23->19.   // 11-17 BOT (10:25 x100, casual): 81% at 16 (19% near-miss), p95 = 23 -> 23.   // 11-17 RM ROLLOUT (Spencer: follow RM exactly): was crates:6 corners, moves 19 - gems instead (no obstacle before L6). NOT bot-checked.   // 11-06 Spencer L1-10 recording (moves left 17-35% / lost vs RM 50-65% L1-5, 35-50% L6-11): 17->19   // 11-04 pass 30 (bot 10:46 x40): 15->17 (85%, disco teach level wants ~95%)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 13->15 moves   // first SHAPED board (RM L4/5: first shape)     // 6+ letter word   // 11-02 pass 15: 20->17 (bot 13:18, diagonal crates)   // 11-02 pass 16: 17->16 (bot 13:36)   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 16->15   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 15->11   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 11->13
            /* 6  */ Make("Crate Yard",     crates:8,             moves:28, teach:"crates", crateLayout:"pyramid"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 19->28.   // 11-18 7x9 PASS 3 (bot 06:45 x40): moves 17->19.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 21->17.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 22->21.   // 11-06 Spencer L1-10 recording (moves left 17-35% / lost vs RM 50-65% L1-5, 35-50% L6-11): 19->22   // 11-04 pass 27 (bot 09:06 x40): 17->19 (pyramid fixed END-STALL 7.5->3.1; 75%)   // 11-04 pass 26 (bot 08:42 x40, layout pass): wall -> pyramid (fixed crates: a floor slab only shows its top faces - 73%, END-STALL 7.5)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 16->17 moves    // FIRST BLOCKER, big count (RM L6: 48 boxes)   // 10-31 pass 11: 26->23 (bot w/ drags)   // 11-02 pass 13: 23->25 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 25->27 (bot 11:35 rerun)   // 11-02 pass 15: 27->22 (bot 13:18, diagonal crates)   // 11-02 pass 16: 22->24 (bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 24->22   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 22->14   // 11-03 pass 23 (bot 19:28 full x40): 14->16
            /* 7  */ Make("Stacked",        crates:5,             moves:36, crateLayout:"pillars", crateHits:"2"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 24->36.   // 11-04 pass 28 (bot 09:30 x40): 23->24 (90%)   // 11-04 pass 27 (bot 09:06 x40): 21->23 (85%)   // 11-04 pass 26 (bot 08:42 x40, layout pass): 26->21 moves (100%, 52% left)   // 11-04 LAYOUT PASS (RM structure study; fixed crates; bot 08:03 END-STALL): columns -> pillars, crates 8 -> 5 (x2 = two 5-tall pillars: rows 5-9 stay full width for across-words) + hits 1,2 -> 2 (20 hits vs ~24) (edge crates had one open face, END-STALL 6.9)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 22->26 moves, 9->8 crates   // 11-02 pass 13: 27->25 (bot after gem-touch + goal re-deal off)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 25->22   // 11-03 multi-hit crates: "1,2"
            /* 8  */ Make("Crate Run",      crates:9,             moves:15, crateLayout:"lid", shape:"funnel"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 12->15.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): crates 6->9, moves 15->12.   // 11-17 RM ROLLOUT (Spencer: follow RM exactly): the Flying Tome lesson moved to L10 (L8 already has the first booster-slot lesson).   // 11-06 Spencer L1-10 recording (moves left 17-35% / lost vs RM 50-65% L1-5, 35-50% L6-11): 12->15   // 11-04 pass 26 (bot 08:42 x40, layout pass): 25->12 moves (100%, 75% left; airplane teach level stays generous)   // 11-04 LAYOUT PASS (RM structure study; fixed crates; bot 08:03 END-STALL): pyramid -> lid, crates 10 -> 6 (x2 = 12 = the whole lid; GOAL-DEAD 40%: the pyramid sat in the funnel tip)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 21->25 moves, 12->10 crates  // ONE goal (was crates + gems); airplane flies to a crate   // 11-02 pass 13: 26->31 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 31->33 (bot 11:35 rerun)   // 11-02 pass 15: 33->30 (bot 13:18, diagonal crates)   // 11-02 pass 16: 30->28 (bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 28->31   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 31->17   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 17->21
            /* 9  */ Make("Ice Breaker",    ice:11, iceLayout:"spread", moves:18, teach:"ice"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 12->18.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): ice 7->11, moves 15->12.   // 11-06 Spencer L1-10 recording (moves left 17-35% / lost vs RM 50-65% L1-5, 35-50% L6-11): 13->15   // 11-06 Spencer recording: lost the ice lesson level at 12 (bot 85% vs ~95% teach target): 12->13   // 11-04 pass 30 (bot 10:46 x40): 11->12 (85%, ice teach level wants ~95%)   // 11-04 pass 25 (bot 06:48 x40): 13->11 moves (overshot: L9 100%, L10 98%, L17 80% vs 65, L19 85% vs 70)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 8->13 moves, 9->7 ice       // SECOND BLOCKER (grass tried here 10-23: "lame ... boring and it looks bad" — tiles hide the lawn; code kept, GRASS_ON)   // 10-31 pass 11: 18->12 (bot w/ drags)   // 11-02 pass 13: 12->11 (bot after gem-touch + goal re-deal off)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 11->8
            /* 10 */ Make("Cold Snap",      ice:13, iceLayout:"spread", moves:21, teach:"airplane"),   // 11-20 pass 3 (one power-up per explosion, bot 09:50 x100): 20->21.   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 13->20.   // 11-19 BIGGER GOAL: Spencer cleared this in 2-3 moves with hints (expert bot p50 3-4); ice 8->13 (5->8 on the 7x9 board) (moves pending a bot run).   // 11-18 7x9 PASS 3 (bot 06:45 x40): moves 12->13.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 15->12.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 12->15.   // 11-17 BOT (10:25 x100, casual): 100% at 14, p90 9 -> back to 12.   // 11-17 RM ROLLOUT (Spencer: follow RM exactly): Flying Tome lesson here (RM teaches nothing on L10); 12->14 as a lesson level. NOT bot-checked.   // 11-04 pass 27 (bot 09:06 x40): 14->12 (no notches: GOAL-DEAD 54->31%, 98%)   // 11-04 pass 26 (bot 08:42 x40, layout pass): shape notches -> plain (GOAL-DEAD 54%, 11 word swaps/turn vs ~18)   // 11-04 pass 25 (bot 06:48 x40): 17->14 moves (overshot: L9 100%, L10 98%, L17 80% vs 65, L19 85% vs 70)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 10->17 moves, 11->8 ice   // 10-31 pass 11: 16->13 (bot w/ drags)   // 11-02 pass 13: 13->12 (bot after gem-touch + goal re-deal off)   // 11-02 pass 16: 12->14 (bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 14->11   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 11->8   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 8->10
            /* 11 */ Make("Deep Freeze",    ice:14, iceLayout:"spread", moves:15, shape:"notches"),   // 11-20 pass 2 (Spencer run 09:00-09:28: failed / 0 left here): 13->15.   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 10->13.   // 11-19 BIGGER GOAL: Spencer cleared this in 2-3 moves with hints (expert bot p50 3-4); ice 9->14 (6->9) (moves pending a bot run).   // 11-18 7x9 PASS 3 (bot 06:45 x40): moves 11->10.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 13->11.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 14->13.   // 11-17 shape added for variety (Spencer: the same board every level "gets pretty stale") - bot to confirm.   // 11-04 pass 27b (bot 09:06): shape lanes -> plain (GOAL-DEAD 39%, END-STALL 5.7 - same fix as L10)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 9->14 moves, 12->9 ice   // 10-30: was "split" (goal dead 52% of turns)   // RM L11 split board   // 11-02 pass 13: 13->11 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 11->13 (bot 11:35 rerun)   // 11-02 pass 15: 13->14 (bot 13:18, diagonal crates)   // 11-02 pass 16: 14->13 (bot 13:36)   // 11-02 pass 17 CURVE: 13->10 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 10->11   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 11->12   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 12->9
            /* 12 */ Make("Frozen Crates",  crates:5, ice:10,     moves:16, crateLayout:"ring", iceLayout:"spread", crateHits:"1,2"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 12->16.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 15->12.   // 11-04 pass 29 (bot 10:06 x40): 14->15 (78%, soft check ~82)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 12->14 moves                    // FIRST goal MIX (RM: L12)   // 10-31 pass 11: 20->19 (bot w/ drags)   // pass 12: 19->16   // 11-02 pass 13: 16->19 (bot after gem-touch + goal re-deal off)   // 11-02 pass 15: 19->16 (bot 13:18, diagonal crates)   // 11-02 pass 16: 16->15 (bot 13:36)   // 11-02 pass 17 CURVE: 15->12 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 12->10   // 11-03 multi-hit crates: "1,2"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 10->12   // 11-19 BIGGER GOAL: ice 6->10 (4->6), same reason as L10-11; moves pending a bot run.
            /* 13 */ Make("The Library",    shelfBooks:6,         moves:32),   // 11-20 pass 3 (one power-up per explosion, bot 09:50 x100): 30->32.   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 22->30.   // 11-04 pass 29 (bot 10:06 x40): 21->22 (85%)   // 11-04 pass 28 (bot 09:30 x40): 20->21 (90%)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 19->20 moves   // 11-03 BOOKSHELF intro (Spencer's library piece; alone, per the one-new-thing rule). Was: Make("Gem Mine",       gems:6, crates:4,     moves:11, crateLayout:"diamond", crateHits:"2"),                    // was "Animal Kingdom" (theme) — Spencer 10-23: "the animal words idea isnt fun"; theme goals = vocabulary luck. Stone (2-hit crate) planned here   // 10-31 pass 11: 20->16 (bot w/ drags)   // 11-02 pass 13: 16->19 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 19->14 (bot 11:35 rerun)   // 11-02 pass 15: 14->13 (bot 13:18, diagonal crates)   // 11-02 pass 17 CURVE: 13->11 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 11->10   // 11-03 multi-hit crates: "2"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 10->11   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 10->17   // 11-03 pass 22 (bot 17:37 x80, diagonal-aware bot): 17->19
            /* 14 */ Make("Crate & Ice",    crates:5, ice:4, crateLayout:"lid", iceLayout:"spread", moves:20, crateHits:"1,2"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 15->20.   // 11-18 7x9 FINAL (bot 06:57 x100): 84% at 13, p90 14 / p95 16 -> 15.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 15->13.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 18->15.   // 11-17 BOT (10:25 x100, casual): 99% at 21 (the new fill rule made it easier), p95 = 17 -> 18.   // 11-04 pass 27b (bot 09:06): pyramid -> lid (END-STALL 7.2: the pyramid floor row shows only its top faces)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 17->21 moves   // 11-02 pass 17 CURVE: 20->18 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 18->13   // 11-03 multi-hit crates: "1,2"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 13->14   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 14->17
            /* 15 */ Make("Triple",         crates:5, ice:4, gems:4, moves:29, crateLayout:"lid", iceLayout:"spread", crateHits:"1,2"),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 22->29.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 21->22.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 22->21.   // 11-17 BOT (10:25 x100, casual): 82% at 19 (17% near-miss; spaced gems), p90 22 -> 22.   // 11-04 pass 26 (bot 08:42 x40, layout pass): 25->19 moves (100%)   // 11-04 LAYOUT PASS (RM structure study; fixed crates; bot 08:03 END-STALL): corners -> lid (END-STALL 6.8: corner crates)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 19->25 moves, gems 5->4                 // first THREE-goal level   // 10-31 pass 11: 26->24 (bot w/ drags)   // 11-02 pass 13: 24->26 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 26->24 (bot 11:35 rerun)   // 11-02 pass 15: 24->21 (bot 13:18, diagonal crates)   // 11-02 pass 17 CURVE: 21->20 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 20->16   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 16->19   // 11-03 multi-hit crates: "1,2"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 19->16   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 16->19
            /* 16 */ Make("Gearing Up",     crates:5, ice:4,      moves:31, teach:"boosters", crateLayout:"pillars", iceLayout:"spread", crateHits:"1,2", shape:"octagon"),   // 11-20 pass 2 (Spencer run 09:00-09:28: failed / 0 left here): 27->31.   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 23->27.   // 11-18 7x9 PASS 3 (bot 06:45 x40): moves 21->23.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 23->21.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 22->23.   // 11-17 shape added for variety (Spencer: the same board every level "gets pretty stale") - bot to confirm.   // 11-04 pass 26 (bot 08:42 x40, layout pass): 30->22 moves (100%)   // 11-04 LAYOUT PASS (RM structure study; fixed crates; bot 08:03 END-STALL): columns -> pillars, crates 6 -> 5 (x2 = 5-tall pillars)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 26->30 moves, ice 6->4, crateHits 2,3->1,2  // RM L16: booster pick before play   // 10-31 pass 11: 24->21 (bot w/ drags)   // 11-02 pass 13: 21->23 (bot after gem-touch + goal re-deal off)   // 11-02 pass 15: 23->21 (bot 13:18, diagonal crates)   // 11-02 pass 16: 21->20 (bot 13:36)   // 11-02 pass 17 CURVE: 20->17 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 17->21   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 21->19   // 11-03 multi-hit crates: "2,3"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 19->24   // 11-03 pass 23 (bot 19:28 full x40): 24->26
            /* 17 */ Make("The Squeeze",    shelfBooks:6, crates:6, moves:32, crateLayout:"band", crateHits:"2,3", shelfStyle:1),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 21->32.   // 11-04 pass 31: 20->21 (same settings over 4 runs x40: 70/48/65/45% = ~57% avg vs ~65% target)   // 11-04 FIXED CRATES: 8 crates in "band" = one FULL-WIDTH row, which now seals the rows below it (nothing can slide past) and starves the shelf on the floor. 6 = cols 1-6, the edge columns feed letters down; hits 1,2,3 -> 2,3 keeps the total (~16 -> ~15).   // 11-04 pass 25 (bot 06:48 x40): 23->20 moves (overshot: L9 100%, L10 98%, L17 80% vs 65, L19 85% vs 70)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 18->23 moves   // 11-03 v2: bot 19:50 casual 43% (expert 98%, near-miss 41%) with "2,3" -> mix in single-layer crates (~6 fewer hits) toward ~65%.   // 11-03 CONTENT-HARD (Spencer: hard via content, not fewer moves - RM style): shelf (L13) + 2-3 layer crates, same 18 moves; target ~65%. Was: Make("The Squeeze",    crates:10, ice:5,     moves:18, crateLayout:"diamond", iceLayout:"spread", crateHits:"1,2,3"),   // 10-31: was wall + sidenotch (goal dead 46%, help in 90% of games)                    // FIRST TIGHT (RM: won with 1 move) — target ~60%   // 10-31 pass 11: 18->16 (bot w/ drags)   // 11-02 pass 13: 16->19 (bot after gem-touch + goal re-deal off)   // 11-02 pass 15: 19->18 (bot 13:18, diagonal crates)   // 11-02 pass 16: 18->16 (bot 13:36)   // 11-02 pass 17 CURVE: 16->10 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 10->12   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 12->11   // 11-03 multi-hit crates: "1,2,3"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 11->15   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 15->18
            /* 18 */ Make("The Vault",      safes:1,              moves:26),   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 18->26.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 15->18.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 18->15.   // 11-04 pass 28 (bot 09:30 x40): 16->18 (88%, relief target ~92)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 14->16 moves   // 11-03 SAFE intro (Spencer's safe; alone, relief slot). Was: Make("Cold Hands",     ice:7, gems:6,        moves:11, iceLayout:"spread", shape:"hole"),                    // relief-ish ~80%   // 10-31 pass 11: 22->19 (bot w/ drags)   // pass 12: 19->17   // 11-02 pass 13: 17->14 (bot after gem-touch + goal re-deal off)   // 11-02 pass 14: 14->12 (bot 11:35 rerun)   // 11-02 pass 15: 12->13 (bot 13:18, diagonal crates)   // 11-02 pass 16: 13->14 (bot 13:36)   // 11-02 pass 17 CURVE: 14->13 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 13->12   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 12->11   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 12->16   // 11-03 pass 22 (bot 17:37 x80, diagonal-aware bot): 16->14
            /* 19 */ Make("Gauntlet",       crates:6, ice:6, gems:6, moves:36, crateLayout:"lid", iceLayout:"spread", crateHits:"2", shape:"arch"),   // 11-20 pass 3 (one power-up per explosion, bot 09:50 x100): 33->36.   // 11-20 TILES STAY (bot 07:48 x100, casual): moves 21->33.   // 11-18 7x9 PASS 3 (bot 06:45 x40): moves 20->21.   // 11-17 7x9 PASS 2 (bot 15:17 x40): moves 22->20.   // 11-17 7x9 PASS 1 (bots 14:21 + 14:51 x40; the 8x10 numbers live in tag checkpoint-2026-11-17-8x10-phone-pass): moves 15->22.   // 11-17 shape added for variety (Spencer: the same board every level "gets pretty stale") - bot to confirm.   // 11-16 SEEDED (reroll 1, bot 07:12 x100): 20->15 (96% -> 82% casual; 2 seeds both ~95% at 20)   // 11-04 pass 30 (bot 10:46 x40): gems 5->6 (83%, expert 95%; content not moves toward ~75%)   // 11-04 pass 29 (bot 10:06 x40): 22->20 (90% after ice 4->6; 75% quantile = 19)   // 11-04 pass 28 (bot 09:30 x40): ice 4->6 + moves 24->22 (95% / expert 100% / END-STALL 2.2 - fair now, too easy for the ~70% hard slot; content first, 2 moves)   // 11-04 pass 27b (bot 09:06): arch shape removed + hits 2,3 -> 2 (expert only 83%, END-STALL 8.5, 12 word swaps/turn: luck-decided; keep the lid as the structure)   // 11-04 pass 26 (bot 08:42 x40, layout pass): 23->24 moves (60%, target ~65-70)   // 11-04 LAYOUT PASS (RM structure study; fixed crates; bot 08:03 END-STALL): ring -> lid, crates 7 -> 6 (x2 = 12 = the whole lid), hits 1,2 -> 2,3 (93% vs ~70% target: hard by STRUCTURE - goals under a 2-3 layer roof)   // 11-04 pass 25 (bot 06:48 x40): 26->23 moves (overshot: L9 100%, L10 98%, L17 80% vs 65, L19 85% vs 70)   // 11-04 pass 24 STRICT RULES (bot 04:22 x40, casual quantile): 21->26 moves, ice 6->4, gems 6->5, crateHits 2,3->1,2   // 10-30: was "legs" (goal dead 45%)                 // tightest ~65% (RM: won on the last move)   // 10-31 pass 11: 22->19 (bot w/ drags)   // 11-02 pass 17 CURVE: 19->12 (Spencer "the game is pretty easy now"; L11-13/15-16 ~88%, L14 ~80%, L17 ~65%, L18 relief, L19 ~75%; casual-bot quantiles, bot 13:36)   // 11-03 pass 18 (8x10, bot 11-02 20:24 casual quantile): 12->14   // 11-03 pass 19 (bot 07:08, 8x10 + bigger bombs): 14->15   // 11-03 multi-hit crates: "2,3"   // 11-03 pass 20 (wild power-ups + bot moves specials + multi-hit crates, bot 10:20): 15->18   // 11-03 pass 21 (bot 17:17, shelf/safe/upright rocket/graded crates): 18->21
            /* 20 */ With(Make("Treasure Room",  bonus:true, moves:20, crates:34, crateLayout:"@......./c.....c/c.....c/......./c.....c/c.....c/c.W.W.c/c.WGW.c/c.WWW.c", startTnt:-1), treasure:true, specials:"......./.T...T./......./V.....V/......./.T...T./......./......./......."),   // 12-02 REWARD LEVEL v1 (replaces Gold Rush - his 11-20 verdict "boring, brainless"; row kept below): coins round a block of letters, four dynamite + two rockets on the block's edges, the chest in a vault of walls at the foot of the block (a word down the centre column into its mouth opens it). Stage 1: coins do NOT refill yet
            // /* 20 */ Make("Gold Rush",      bonus:true,           moves:GOLD_RUSH_MOVES, teach:"bonus"),     // no fail: preloaded specials, 3-letter swaps, climbing payout (10-30)
            /* 21 */ Make("Night Owls",     ducks:5,              moves:30),   /* 11-24 pass 4 (Spencer "five owls is fine"): 7 -> 5, the middle five columns, no edge columns. Moves 40 -> 30 = a guess (his 7-owl runs: first five home in ~60% of the moves used). */   /* 11-24 pass 3: one owl per column, each over its own nest, all on the board from the start. Moves a guess until the bot runs. */   // 11-24 pass 2 (Spencer: "very easy to pass"; RM L451 = 12 birds, many on screen): 3 -> 6 owls, 3 on the board at a time (DUCKS_ON_BOARD), refills bring the rest at the top. Moves 26 -> 32 = still a guess until the bot runs.     // 11-24 TEST ROW (Spencer: "ducks should probably be owls"): the drop-to-bottom piece, first run since October - on 7x9 with tiles-stay. Moves are a guess, NOT bot-tuned.
            // 11-24 OWL RUN 22-25 (level design is Claude's call; RM cadence: the new piece alone on the x1 level, then the SAME piece on new
            // structure, one change per level). All UNTESTED, moves are guesses until the bot plays them. No gems with owls (they share
            // LevelRules.Collected). Owls stay 5, columns 1-5.
            // 11-24 pass 2 (Spencer: "just having a funnel board isnt really a big enough change"): the funnel-only level is CUT - its foot is
            // exactly the five owl columns, so it played like L21. Everything moved up one; the funnel is now the ice level's board; L25 is
            // the no-owl breather (RM L21-30: the new piece is in 7 of 10, with a run of levels without it).
            // 11-24 pass 3 (Spencer, after playing L21 many times: "these kind of levels get a bit samey so i think we just pepper in the owls
            // every now and again"). Owls are a GOAL TYPE, not a blocker: every owl level asks the same thing (clear columns), so they are
            // spaced out - 21 (taught), 23 (reinforced once, with crates), then ~every third level. Held back for later owl slots:
            // owls + ice on the funnel ("Cold Feathers", ducks:5, ice:6, shape funnel) and crate towers ("Roost Towers", ducks:5, crates:3 pillars 1,2).
            /* 22 */ Make("Gem Cellar",     gems:9, crates:3,     moves:30, crateLayout:"lid", crateHits:"1,2", shape:"octagon"),   // no owls: gems under a row of crates on the octagon. 11-24: was the first VASE level - vases PARKED (Spencer: ChatGPT's vase art "is lacking pretty badly" next to a Royal Kingdom pot; "maybe we just leave out the vases for now"). To bring them back: crateSkin:"vase" + the two PNGs in Resources/Blockers.
            /* 23 */ Make("Under the Roof", ducks:5, crates:2,    moves:34, crateLayout:"lid"),   // owls again, once, so the lesson sticks - now with 4 crates under four of them (col 5 open = one easy owl)
            /* 24 */ Make("Cold Storage",   ice:10, gems:5, iceLayout:"spread", moves:26, shape:"arch"),   // no owls: two letter goals on the arch board
            /* 25 */ Make("Safe House",     safes:1, crates:3,    moves:34, crateLayout:"band", crateHits:"2,3"),   // no owls: the safe behind a band of tough crates (L17's squeeze with the L18 safe)
            /* 26 */ Make("Overgrown",      grass:28, grassLayout:"wall", moves:30),   // 11-24 TEST LEVEL for the grass art + the mowing goal (built 10-23, never played on 7x9 / tiles-stay): grass under the bottom four rows, the top five bare (Spencer: grass should not cover the whole board). Moves = a guess.
            // 11-26 LEVELS 27-40 (Spencer approved the one-line concepts + new board shapes: "sure"). One idea per level; table moves
            // are placeholders - swipe mode reads CLAIM_MOVES (set from the remote bot). Hard = 29 / 34 / 39 (rescue off there).
            // PASS 2 (bot 10:35-11:38 x60, pass 1: all winnable; 28 / 30 / 34 / 37 ran 37-52 moves, 32 + 38 stalled ~20 turns on the last pieces, owl levels had no owl-helping move on 50-67% of turns): goals cut, owls start 3 rows down on 30 / 35 / 38, Strongroom off the hourglass (-> bite), Thin Ice takes the hourglass, The Clearing back to a plain board.
            // 11-30 LOOK REWORK: rows 27-36 replaced (the 11-26 versions are in git 6993bb9). Rules: own outline per level, one or two kinds
            // of piece in bold masses, a focal point, a small letter area, 2 start TNT. Free-form '@' masks: e egg, # crate, s stone,
            // r/g/y book trays, W wall, i ink pot, G chest (one per level at most). Move budgets below are PLACEHOLDERS until the bots run.
            /* 27 */ Make("Egg Nest",    crates:38, crateLayout:"@......./eee.eee/ee...ee/e.....e/e.....e/ee...ee/eee.eee/eeeeeee/eeeeeee", moves:36, startTnt:2),   // a diamond of letters inside a field of eggs
            /* 28 */ Make("Two Towers",  crates:24, crateLayout:"@......./......./......./......./......./eee.eee/eee.eee/eee.eee/eee.eee", moves:36, shape:"bridge", startTnt:2),   // two separate boards, letters over eggs
            /* 29 */ Make("The Dig",     crates:30, crateLayout:"@......./......./......./.#####./.#####./.#####./.#####./.#####./.##G##.", moves:36, shape:"tee", startTnt:3),   // HARD: letters across the top, a shaft of crates, the chest at the bottom
            /* 30 */ Make("Landslide",   crates:21, crateLayout:"@......./......./......./e....../ee...../#ee..../##ee.../###ee../####ee.", moves:34, shape:"staircase", startTnt:2),   // a diagonal slide of eggs over crates
            /* 31 */ Make("Keyhole",     crates:11, crateLayout:"@......./......./..sss../.ssGss./..sss../......./......./......./.......", moves:30, shape:"keyhole", startTnt:2),   // first stone: a ring round the chest
            /* 32 */ Make("Stone Belt",  crates:7,  crateLayout:"@......./......./......./......./sssssss/......./......./......./.......", moves:26, shape:"cross", startTnt:2),   // a belt of stone cuts the cross in two
            /* 33 */ Make("Bookcase",    crates:20, crateLayout:"@......./r.g.y.r/WWW.WWW/......./y.r.g.y/WWW.WWW/......./......./.......", moves:36, startTnt:2),   // 11-30 KEEP AS PLAYED: Spencer "probably the most interesting level so far and the most challenging" (ran out at 36 with no head start). Its three-wide shelves leave 8 squares that never refill - known, on the fix list; the open two-wide version is workbench puzzle 6.
            /* 34 */ Make("Twin Safes",  safes:2, spots:"1,4;4,4", safeHits:4, crates:8, crateLayout:"@......./......./......./......./......./.##.##./.##.##./......./.......", moves:36, shape:"octagon", startTnt:2),   // HARD: two safes, crates under each
            /* 35 */ Make("The Keep",    crates:17, crateLayout:"@......./......./......./.sssss./.s...s./.s.G.s./.s...s./.sssss./.......", moves:36, shape:"castle", startTnt:2),   // a stone keep round the chest, battlements on top
            /* 36 */ Make("Ink Glass",   crates:28, crateLayout:"@......./.eeeee./.eeiee./..eee../......./..eee../.eeiee./.eeeee./.......", moves:36, shape:"glass", startTnt:2),   // first ink pots: one in each bulb of the hourglass
            /* 37 */ Make("The Keel",        crates:12, crateLayout:"@......./......./..eee../......./.A...A./......./.#####./..###../...#...", moves:28, shape:"diamond", startTnt:2),   // 12-02 (Spencer: "make a level 37 please and i will play it" - the slot had been the puzzle workbench since 11-30, last holding the chest-only Long-word Lock he called not a real level; the 11-26 draft under it was 'Bookends', two shelves on the arch, never played): the DIAMOND board - three eggs up top that sink as letters clear, two anchors in the waist, crates filling the point at the bottom so the dig narrows to one square
            /* 38 */ Make("Cold Feathers",   ducks:3, ice:4, iceLayout:"spread", moves:38, shape:"funnel"),   // owls + ice on the funnel (held back since 11-24)
            /* 39 */ Make("The Keep",        safes:1, spots:"2,4", crates:12, crateLayout:"@......./......./.####../.#..#../.#..#../.####../......./......./.......", crateHits:"2", moves:44),   // HARD. 11-26 Spencer picked mock A: the safe mid-board with 12 crates all the way round it (was: safe on the floor, a crate ring round a letter, ice). Ice goal dropped: break in, crack the safe.
            /* 40 */ Make("Harvest",         grass:21, grassLayout:"wall", gems:6, crates:5, crateLayout:"lid", crateHits:"1,2", moves:46, shape:"octagon"),   // chapter finale: lawn + gems + crates
            // 12-01 BATCH 1 (plan to 100: batches of ten built from the families Spencer has approved; he plays the batch and gives one
            // word each; order comes later from his ledger). Every layout was checked for squares that can never refill; the only ones
            // are the four floor squares under 41's long shelf (his call: long shelves are a keeper). Move budgets are bot-set below.
            /* 41 */ Make("Reading Room", crates:8,  crateLayout:"@......./.rg.yr./.WW.WW./......./......./......./y.r.g.y/WWW.WWW/.......", moves:32, shape:"shelffoot", startTnt:2),   // shelves, mixed: open pair high, long pair on the floor
            /* 42 */ Make("Deep Dig",     crates:28, crateLayout:"@......./......./......./......./eeeeeee/#######/.#####./.##s##./.##G##.", moves:48, shape:"funnel", startTnt:3),   // dig: eggs, then crates, a stone over the chest
            /* 43 */ Make("Rockfall",     crates:21, crateLayout:"@......./......./......./......e/.....ee/....ee#/...ee##/..ees##/.ees###", moves:44, startTnt:2),   // landslide family: eggs over stone over crates
            /* 44 */ Make("Tower Bridge", crates:24, crateLayout:"@......./......./......./......./......./......./eee.eee/eee.eee/###.###", moves:40, shape:"bridge", startTnt:2),   // towers: eggs over crates, stone feet
            /* 45 */ Make("Top Shelf",    safes:1, spots:"2,7", safeHits:4, crates:29, crateLayout:"@ee..eee/ee..eee/eeeeeee/......./......./......./#.....#/##...##/###.###", moves:38, startTnt:2),   // 12-01 v2 (Spencer on v1, a safe on the floor in a crate ring: "very samey and boring"): the safe hangs at the TOP among eggs that sink as letters clear; crate steps in the bottom corners
            /* 46 */ Make("Ink Wells",    crates:24, crateLayout:"@......./......./##...##/i#...#i/##...##/......./......./.eeeee./eeeeeee", moves:50, startTnt:2),   // ink: a pot boxed in on each side, eggs on the floor
            /* 47 */ Make("Egg Drop",     crates:21, crateLayout:"@eeeeeee/eeeeeee/eeeeeee/......./......./......./......./......./.......", moves:34, shape:"funnel", startTnt:2),   // falling eggs: a ceiling of eggs that sinks as letters clear
            /* 48 */ With(Make("Key Letter",  ice:3, crates:3, crateLayout:"@......./......./......./......./......./......./#....../#....../#......", crateHits:"1", moves:18, shape:"keycol2", startTnt:-1), letters:"D....../V....../X....../W....../K....../Q....../......./......./.uiz...", deadRefill:"0", strandedTomes:true),   // QUIZ: the Q comes down three crates to the frozen U I Z
            /* 49 */ With(Make("Owl Perch",   ducks:2, crates:7, crateLayout:"@......./......./......./......./......./.....#./.....##/.....##/.....##", crateHits:"1", moves:18, shape:"owlcol_r", startTnt:-1), letters:"......./.....WP/.....EI/.....NR/.....GC/......H/......./......./.......", owlCols:"5,6", tomeLen:4),   // owl strip on the right: swap E and I for WING + PERCH
            /* 50 */ Make("Grand Library", crates:20, crateLayout:"@......./.r.g.y./.W.W.W./......./......./......./eeeeeee/###G###/sssssss", moves:40, startTnt:3),   // finale: shelves above, eggs, crates round the chest, a stone floor
            // 12-01 BATCH 2 (levels 51-60). Three "unlock something by forming words elsewhere" puzzles (Spencer after level 48: more of
            // that logic, as variations) + seven from the families he rated good in batch 1. Slots follow the chart: 55 hard, 59 super
            // hard, 60 the block's finale. All ten checked for squares that can never refill: none.
            /* 51 */ With(Make("Middle Key",   ice:3, crates:5, crateLayout:"@......./......./......./......./.#...../.#...../.#...../.#...../.#.....", crateHits:"1", moves:20, shape:"keymid", startTnt:-1), letters:"......./.W...../.X...../.A...../......./......./......./......./j.zz...", deadRefill:"1", tomeLen:4),   // JAZZ: the A comes down five crates and lands BETWEEN the frozen J and Z Z
            /* 52 */ Make("Nest Egg",     crates:16, crateLayout:"@......./......./..eee../.e###e./.e###e./..eee../......./......./.......", moves:16, shape:"octagon", startTnt:2),   // 12-01: replaces Open Sesame (pulled - see the note below): a block of crates in a ring of eggs
            // PULLED 12-01 after three rounds (Spencer: "idk this level just seems bugged out to me"): OPEN SESAME - the key C comes down an isolated column to spell C-H-E-S-T with frozen H E S T on the floor and open a walled-in chest. Problems: frozen lock letters look like ordinary ice (which any word melts) but refuse every word except the full one; the board kept offering STAB / ST__ words through them. Bring it back only with the locked-tile art for lock letters. Row kept for reference:
            // /* 52 */ With(Make("Open Sesame",  ice:4, crates:3, crateLayout:"@......./......./......./......./......./......./#.W..../#.GW.../#......", crateHits:"1", moves:22, shape:"keycol2", startTnt:-1), letters:"W....../V....../X....../K....../N....../C....../......./......./.hestKV", deadRefill:"0", strandedTomes:true, chestLock:5, chestGoal:false),   // 12-01 v2 (Spencer on v1, a gap in a frozen word inside the board: "too easy. i could just easily bring an E down to win" - any letter the player can SWAP is no lock). The key C now comes down an isolated column to make C-H-E-S-T, and that word is the only thing that touches the walled-in chest
            /* 53 */ With(Make("Tome Corners", crates:4, crateLayout:"@......./r.....y/......./......./......./......./......./......./g.....r", crateHits:"1", moves:34, shape:"corners2", startTnt:-1), tomeLen:4, noRefill:"0,6"),   // 12-01 (replaces Long Word Lock - Spencer: "makes no sense. the objective goals dont even match whats on the board": its goal bar showed a wooden crate x6 over a board of eggs, a stone and a chest). His Royal Kingdom find: a 5x5 board, a 3-book tray in each far corner, every word sends a tome; ONE goal, books x12
            /* 54 */ Make("Ink Cross",    crates:15, crateLayout:"@......./..###../......./..eee../..eie../..eee../......./......./..###..", moves:40, shape:"cross", startTnt:2),   // one ink pot in a nest of eggs at the heart of the cross   // HARD (Spencer 12-01: "keep it as a hard level"; he won in 36 of 40) - place it in a hard slot when ordering.   // 12-01 KEEP AS PLAYED: the three crates across the top stem SEAL it (the row under them never refills), so once its letters are spent only a tome or a rocket reaches them. I 'fixed' that, then Spencer: "i beat it and it was kind of cool to have to use a tome" - restored. The unsealed variant is "..#.#.." (14 pieces).
            /* 55 */ With(Make("Quarry",       crates:25, crateLayout:"@......./......./......./.eeeee./......./.#####./.##s##./.#####./.##G##.", moves:46, shape:"tee", startTnt:3), chestLock:5),   // HARD slot: a dig with a band of letters inside it
            /* 56 */ Make("Archive",      crates:6,  crateLayout:"@......./r.....y/W.....W/......./..g.r../..W.W../.eeeee./y.....g/W.....W", moves:42, startTnt:2),   // shelves: six short ones, a row of eggs between
            /* 57 */ Make("Egg Rain",     crates:15, crateLayout:"@..eee../.eeeee./eeeeeee/......./......./......./......./......./.......", moves:16, shape:"keyhole", startTnt:2),   // egg ceiling in the round head of the keyhole; they pour down the stem
            /* 58 */ With(Make("Safe Hallway", safes:1, spots:"2,0", safeHits:2, crates:8, crateLayout:"@......./......./......./..##.../..##.../..ss.../..ss.../......./.......", crateHits:"1", moves:24, shape:"hall", startTnt:-1), tomeLen:4, tomeEvery:2),   // Spencer's Royal Kingdom find (mock C)
            /* 59 */ Make("Twin Spires",  crates:24, crateLayout:"@......./......./......./......./......./eee.eee/eee.eee/###.###/###.###", moves:46, shape:"bridge", startTnt:2),   // SUPER HARD slot: towers, eggs over crates over stone feet
            /* 60 */ Make("Anchorage",    crates:20, crateLayout:"@......./.A...A./......./...A.../......./......./eeeeeee/#######/###G###", moves:46, startTnt:3),   // block finale: anchor blocks above, eggs and crates round the chest
            // 12-02 BATCH 3 (levels 61-70, the ice area's first half). New here: the PIGGY BANK (built 11-27, never used in a level) on
            // 61-62, and THE WELL - a chest boxed in by anchor blocks that only a word spelled down its shaft opens (Spencer's idea on
            // level 60; rule RulesEngine.ANCHORED_CHESTS) on 63, 68 and as the optional reward on 70. Slots follow the chart: 65 hard,
            // 69 super hard, 70 the half-way finale. No piece on the top row, one chest per level at most.
            /* 61 */ Make("Piggy Bank",   safes:1, spots:"5,0", safeHits:3, safeSkin:"pig", crates:8, crateLayout:"@......./......./......./......./......./......./....###/...##../..###..", moves:24, shape:"peaks", startTnt:2),   // the new piece alone: a pig in the corner behind steps of crates
            /* 62 */ Make("Piggy Pair",   safes:2, spots:"0,0;5,0", safeHits:3, safeSkin:"pig", crates:14, crateLayout:"@......./......./......./......./......./ee...ee/ee#.#ee/..#.#../..#.#..", moves:40, shape:"igloo", startTnt:2),   // 12-02 v2 (he: "okay, it was very easy"; + more board shapes): the IGLOO - a pig either side of the doorway under eggs, crates lining the door
            /* 63 */ With(Make("The Well",     ice:2, crates:4, crateLayout:"@......./......./......./..###../..A#A../..A.A../..A.A../..AGA../..AAA..", crateHits:"2", moves:16, shape:"tee", startTnt:-1), letters:"......./......./......./......./......./...e.../...s.../......./......."),   // 12-02 v3. v1 (bare shaft, chest the only goal, 12 moves): "too easy, it needs more blockers or some kind of challenge". v2 added the crate cap + frozen E S. v3 (he: "instead of the chest sitting at the bottom row could you put a row of anchors below it like its fortified around an island of them with one open space"): the chest sits INSIDE an island of anchors on the tee board - anchors left, right and below, one way in from the top. Goal = melt E S + break four crates; the chest is the reward that word opens   // 12-02 his run of v3: "good but very easy" (won in 8 of 20, 39 s) -> the four crates take TWO hits, 20 -> 16 moves
            /* 64 */ Make("Thaw",         ice:10, iceLayout:"spread", crates:5, crateLayout:"@......./......./.s...s./......./...s.../......./.s...s./......./.......", moves:24, startTnt:2),   // ice letters round five stone blocks   // 12-02 his run: GOOD, but he ran out at 22 and finished on a continue at 27 -> 28 (casual bot p50 17 / p90 25)   // second run: "good but very easy", won in 10 of 28 -> 24 (his two runs: 27 with a continue, then 10)
            /* 65 */ Make("Snowed In",    crates:29, crateLayout:"@......./......./......./......./eeeeeee/#s###s#/.#####./.##s##./.#####.", moves:36, shape:"funnel", startTnt:3),   // HARD slot: a deep dig under four rows of letters
            /* 66 */ Make("Ice Library",  crates:5, ice:6, iceLayout:"spread", crateLayout:"@......./......./.r...y./.W...W./......./...g.../...W.../.r...y./.W...W.", moves:36, startTnt:2),   // five short shelves and frozen letters between them
            /* 67 */ Make("Ink Rink",     crates:18, crateLayout:"@......./......./.###.../.#i#.../.###.../...###./...#i#./...###./.......", moves:18, startTnt:1),   // two ink pots, each boxed in a ring of crates, corner to corner
            /* 68 */ With(Make("Deep Well",    ice:2, crates:5, crateLayout:"@......./......./......./......./..###../.#A.A#./..A.A../..AGA../..AAA..", crateHits:"2", moves:24, shape:"keyhole", startTnt:-1), letters:"......./......./......./......./......./...n.../...g.../......./.......", chestLock:5),   // 12-02 v3. v1 (bare shaft, silver chest the only goal): no objective on the level card + "pretty lame with just a treasure chest ... maybe on a smaller board or added blockers". v2 (keyhole, a straight band of five 1-hit crates + 1 dynamite): bots finished in 3-6 moves - one rocket took the whole band. v3: the keyhole's stem IS the anchor island (chest fortified, anchors below it), five TWO-hit crates in an arch over the way in, no dynamite, frozen N G in the shaft. Any word down it ending in NG wins (SING, LONG); a FIVE-letter one (BRING, ALONG) also opens the silver chest
            /* 69 */ Make("Avalanche",    crates:30, crateLayout:"@......./......./......./e.....e/ee...ee/#ee.ee#/##e.e##/s##.##s/ss#.#ss", moves:50, startTnt:2),   // SUPER HARD slot: two slopes of eggs over crates over stone, a one-wide valley between
            /* 70 */ Make("Ice Harbour",  crates:23, crateLayout:"@......./......./A.....A/......./eeeeeee/#######/##A#A##/##AGA##/..AAA..", moves:50, startTnt:3),   // half-way finale: a dig with the reward chest down a well in the middle of it   // 12-02 island version, his run: GOOD, but he ran out at 46 and finished on a continue at 48 -> 50
        };

        /// <summary>BLAST-LIMIT PROTOTYPE switch (2026-10-20). True = each level gives a fixed number
        /// of blasts and rows do NOT rise from moves; false = the rising-row game exactly as before.
        /// See SurvivalManager.BlastMode for the rules.</summary>
        /// <summary>MOVE LIMIT switch (2026-10-20). Each level: score the target within MovesFor(stage) moves.
        /// See SurvivalManager.MoveLimitMode. false = unlimited moves, rising-row top-out as before.</summary>
        public static bool MoveLimitMode = true;
        /// <summary>Moves per level. 2026-10-20 pass 2: 18 was too tight — Spencer's first LEVEL 1 under the limit
        /// failed at 1,097/1,200 (91%) with 18+1 moves at ~58 pts/move; the first level must be a win. 24 lets
        /// that pace clear L1 with ~4-5 spare; +1 every 3 levels while targets grow x1.15, so the points-per-move
        /// demand climbs ~12%/level (L1 50, L3 67, L5 84, L8 123). TUNE FROM tools/balance_report.py.</summary>
        public static int MovesFor(int stage) => 24 + (Mathf.Max(1, stage) - 1) / 3;

        public static bool HARD_BY_LIST = true;
        public static readonly int[] HARD_LEVELS = { 14, 17, 19, 29, 34, 39 };
        /// <summary>Royal-Match-style base coins for clearing a level (2026-10-21): 10 normal, 20 hard, 30 boss.
        /// Boss = every 5th level from 10 (the table's BOSS rows and the procedural slot-4 boss). Hard = a 4+ letter
        /// minimum, heavy ice (8+), or a rise every move.</summary>
        public static int BaseCoinsFor(int stage)
        {
            stage = Mathf.Max(1, stage);
            if (stage >= 10 && stage % 5 == 0) return 30;
            // 11-20: inside the authored table "hard" = the levels the bot finds hard (casual win rate lowest: 14, 17, 19), not
            // the drop-game test below - that paid 20 on L11 (ice count) and 10 on the two hardest levels.
            if (HARD_BY_LIST && stage <= TABLE.Length) return System.Array.IndexOf(HARD_LEVELS, stage) >= 0 ? 20 : 10;
            var r = For(stage);
            if (r.MinWordLength >= 4 || r.IceCount >= 8 || r.RiseCadence <= 1) return 20;
            return 10;
        }

        // ── 4+ LETTER LEVELS (2026-10-20 tuning, Spencer "sure") ──────────────────────────────────────────
        // Measured: LEVEL 4 ("4+ Letters Only") 0/4 clears, every loss ~91%, 2-3 board-full penalties per try —
        // 3-letter words don't pop there, so the board fills and the -3 penalties ate 6-9 moves. The rule should
        // be the challenge, not the penalties stacked on it: such levels rise one move slower and get extra moves.
        public const int MIN4_EXTRA_MOVES = 4;
        public const int MIN4_EXTRA_CADENCE = 1;
        // ── SWIPE-TO-CLAIM MOVE COUNTS (11-25). The table's moves were bot-tuned for auto-pop, where one falling word per move
        // pops for free. With the SWIPE TO CLAIM switch on nothing pops by itself, and the casual bot's win rate at the table's
        // numbers fell from 87-97% to 57-87% (bot run 11-25 09:03, 60 games/level). These apply ONLY while the switch is on, so
        // the live game is untouched. L1-4: the bot's 95% point (onboarding must be near-unfailable). L5-16 + L18: its 85% point.
        // L17 / L19 (the hard levels): the count that gives the same win rate they had under auto-pop (79% / 82%).
        // L22, L24, L25: 85% point. L21, L23 (owls) and L26 (grass): not set - they need more than moves (see session log). ──
        public static readonly System.Collections.Generic.Dictionary<int, int> CLAIM_MOVES = new System.Collections.Generic.Dictionary<int, int>
        {
            { 1, 27 }, { 2, 32 },   /* 11-30 small opening boards: L2 28 -> 32 (casual bot 88% at 28 on the 7x5 strip; level 2 should be near-certain) */ { 3, 39 }, { 4, 39 }, { 5, 33 }, { 6, 35 }, { 7, 50 }, { 8, 16 }, { 9, 22 }, { 10, 28 },
            { 11, 19 }, { 12, 20 }, { 13, 33 }, { 14, 24 }, { 15, 33 }, { 16, 33 }, { 17, 38 /* 11-26: 34 -> 38, scattered bot won 42% / 35% at 34 over two runs (p50 37-38) - too harsh even for a hard level */ }, { 18, 26 /* 11-26: 22 -> 26, scattered bot 70% at 22 (p90 27) */ }, { 19, 44 },   /* bot 11:39, rescue off on these: L17 80% at 34; L18 98% at 28 (p90 18) -> 22 as the short relief level between the two hard ones; L19 ~78-80% at 44 over two runs */   // L17 41 -> 35 (11-25): no rescue from L17 on; bot (goal-focused, rescue off) wins ~82% at 35, 78% at 46 on L19 with ~1 loss in 5 a near-miss
            { 21, 40 }, { 23, 38 /* 11-26: 42 -> 38 with the owls starting 3 rows down (98 / 93% at 42, p90 29-38) */ },   // PROVISIONAL, 3 owls (run 09:18): casual bot p50 40 / 33, wins ~50% / ~75% here; owl levels are past the tester build's last level (20)
            // 11-26 L27-40, first counts (remote bot sweeps x60, goal-focused / scattered casual): ordinary levels aimed at ~85-92% blended,
            // hard ones (29, 34, 39) at ~65-75%. PASS 3 choices: 28 grass 10, 30 two owls, 32 four words per safe, 34 gems 5 + 7 crates.
            { 27, 40 }, { 28, 36 }, { 29, 36 }, { 30, 34 }, { 31, 30 }, { 32, 26 }, { 33, 36 }, { 34, 36 }, { 35, 36 }, { 36, 36 },   /* 27-36: 11-30 PLACEHOLDERS for the look rework - set from the bots */ { 37, 22 /* 12-02 The Keel: bots x20 expert 7 / casual 20 (p90 30); he won in 12 of 26, "kinda easy" -> 22 */ }, { 38, 44 }, { 39, 44 }, { 40, 42 },
            { 22, 26 }, { 24, 33 }, { 25, 41 }, { 26, 44 },   // L26: bot 80% point after tomes learned to fly to grass (run 09:09)   // 11-26 (remote bot x60): L14 21->24 (goal-focused 90% -> 97%, scattered 77%; Spencer failed it twice at 21). Trims of 6/7/9/13/25 to the goal-focused 95% point were TRIED and undone: the scattered player fell to 65-80% there.
        };
        // OWLS under swipe-to-claim (11-25): with 5 owls the casual bot needed 62 moves on L21 (13% win at 30, 16 of 60 games not
        // done in 80) and 41 on L23; Spencer failed L21 three times and L23 twice. Owls only drop when the tiles under them clear,
        // and the free falling-word pops were doing much of that. More moves alone would make a 60-move level, so the swipe mode
        // sends 3 owls (columns 1, 3, 5) instead. Only while the switch is on.
        public static readonly System.Collections.Generic.Dictionary<int, int> CLAIM_DUCKS = new System.Collections.Generic.Dictionary<int, int> { { 21, 3 }, { 23, 3 } };
        /// <summary>11-30 puzzle levels: hand the level's letter rules to the engine (both the live build and the bot's).</summary>
        private static void SetPuzzleRules(LevelRules r)
        {
            RulesEngine.FixedLetters = r.Letters; RulesEngine.PuzzleNoPowerUps = r.NoPowerUps; RulesEngine.PuzzleEarnedOnly = r.EarnedOnly; RulesEngine.NoRefillCols.Clear();
            if (r.NoRefill == "all") RulesEngine.NoRefillCols.Add(-1);
            else if (!string.IsNullOrEmpty(r.NoRefill)) foreach (var t in r.NoRefill.Split(',')) if (int.TryParse(t, out int c)) RulesEngine.NoRefillCols.Add(c);
            RulesEngine.RefillPerCrate = r.LettersPerCrate; RulesEngine.RefillBudget = 0; RulesEngine.ChestIsGoal = r.ChestGoal;
            RulesEngine.DeadRefillCols.Clear();
            RulesEngine.DuckColsFixed = null;
            RulesEngine.PuzzleTomeLen = r.TomeLen;
            RulesEngine.PuzzleTomeEvery = r.TomeEvery; RulesEngine.PuzzleTomeSeen = 0;
            RulesEngine.PuzzleStrandedTomes = r.StrandedTomes;
            if (!string.IsNullOrEmpty(r.OwlCols)) { var oc = new System.Collections.Generic.List<int>(); foreach (var t in r.OwlCols.Split(',')) if (int.TryParse(t, out int o)) oc.Add(o); RulesEngine.DuckColsFixed = oc.ToArray(); }
            if (!string.IsNullOrEmpty(r.DeadRefill)) foreach (var t in r.DeadRefill.Split(',')) if (int.TryParse(t, out int c2)) RulesEngine.DeadRefillCols.Add(c2);
            RulesEngine.FallingCrateCols.Clear();   // 12-01: crates fall in the stand-alone columns (key column, owl strip)
            foreach (int fc in RulesEngine.DeadRefillCols) RulesEngine.FallingCrateCols.Add(fc);
            if (RulesEngine.DuckColsFixed != null) foreach (int fc in RulesEngine.DuckColsFixed) RulesEngine.FallingCrateCols.Add(fc);
        }
        public static int MovesForRules(int stage, LevelRules r)
        {
            if (r.Moves > 0 && OVERRIDES.ContainsKey(stage)) return r.Moves;   // 11-30: a workbench override brings its own move count
            if (HandManager.CLAIM_MODE && !r.Bonus && CLAIM_MOVES.TryGetValue(stage, out int cm)) return cm;
            return r.Moves > 0 ? r.Moves : MovesFor(stage) + (r.MinWordLength >= 4 ? MIN4_EXTRA_MOVES : 0);
        }
        public static int CadenceForRules(LevelRules r) => Mathf.Max(1, r.RiseCadence) + (r.MinWordLength >= 4 ? MIN4_EXTRA_CADENCE : 0);

        /// <summary>Cap on fresh-board fill density. 2026-10-20: at 0.90-0.96 the opening board was packed with
        /// accidental words, so the first moves cascaded LEVEL 1 to a win in 2-4 moves (CASE->ROB->ETA, 288).
        /// 0.80 keeps cascades common but less automatic.</summary>
        public static float FRESH_BOARD_DENSITY_CAP = 0.80f;

        public static bool BlastLimitMode = false;   // 2026-10-20 Spencer tried it: "meh ... at least with the row rising there was some pressure and it introduces new letters"
        /// <summary>Blasts per level. One number for every level while the idea is being felt —
        /// per-level tuning comes after we know whether it is fun.</summary>
        public static int  BlastsPerLevel = 5;

        /// <summary>SMALL BOARD (2026-10-23): blocker counts were tuned on 99 cells — on 7x9's 63 the same crates would be over a
        /// third of the board. Crates and ice scale by the cell ratio (63/99); gems / theme / ducks are about words, not area,
        /// and keep their counts. Moves get re-tuned from the bot.</summary>
        public static float SMALL_BOARD_BLOCKER_SCALE => RulesEngine.COLS * RulesEngine.LEVEL_ROWS / 99f;   // 11-02: by cell count (7x9 63/99, 8x10 80/99)
        /// <summary>Bot: sim games whose gem goal had to be lowered because the gems did not all fit (should stay 0).</summary>
        public static int SimGemShortfall;
        private static LevelRules ScaleForBoard(LevelRules r)
        {
            if (!RulesEngine.SMALL_BOARD) return r;
            if (r.Crates > 0) r.Crates = Mathf.Max(1, Mathf.RoundToInt(r.Crates * SMALL_BOARD_BLOCKER_SCALE));
            if (r.IceCount > 0) r.IceCount = Mathf.Max(1, Mathf.RoundToInt(r.IceCount * SMALL_BOARD_BLOCKER_SCALE));
            return r;
        }

        /// <summary>11-26 LEVEL OVERRIDES: level -> a replacement row, filled by the editor's BotRemote ("spec=" request lines) so a level
        /// can be reshaped and re-run by the bots / the visible bot with NO recompile (each compile pops Unity windows that took the
        /// mouse out of Spencer's other app). Empty in every build - nothing fills it outside the editor.</summary>
        public static readonly System.Collections.Generic.Dictionary<int, LevelRules> OVERRIDES = new System.Collections.Generic.Dictionary<int, LevelRules>();
        // 11-30 PUZZLE WORKBENCH (Spencer: one level at a time, he playtests, order comes later). The puzzle under test REPLACES level 37
        // (a draft row) from the moment the game loads, so it is there however level 37 is reached - the FX menu button, the level
        // jump, or the map. His first try jumped to 37 without the button and got the old 'Bookends'. Remove before a tester build.
        public const int WORKBENCH_LEVEL = 37;
        public static int WorkbenchPuzzle = 0;   // 12-02: OFF - level 37 is a real level again (The Keel). The FX menu PUZZLE buttons still install a test puzzle on 37 for that session.   // was 5;   // 12-01: Owl Strip under test (was 4)   // 11-30: puzzle 3 (lettered crates) DROPPED - Spencer read the stamped crates as letter tiles and tried to spell POST through the P crate   // which puzzle level 37 starts as (FX Test Menu buttons switch it). 11-30: puzzle 2 DROPPED by Spencer, back to Key Letter
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InstallWorkbench() { if (WorkbenchPuzzle > 0) InstallPuzzle(WorkbenchPuzzle); }
        public static void InstallPuzzle(int n)
        {
            var row = TABLE[WORKBENCH_LEVEL - 1];
            row.Grass = 0; row.Crates = 0; row.CrateLayout = null; row.CrateHits = null; row.Safes = 0; row.ShelfBooks = 0; row.Gems = 0; row.Ducks = 0; row.Spots = null; row.IceCount = 0; row.IceLayout = null; row.Shape = null;
            row.Letters = null; row.NoRefill = null; row.DeadRefill = null; row.NoPowerUps = false; row.EarnedOnly = false; row.LettersPerCrate = 0; row.CrateLetters = null; row.ChestLock = 0; row.ChestGoal = false; row.StartTnt = 0; row.OwlCols = null; row.SafeHits = 0; row.TomeLen = 0; row.TomeEvery = 0; row.StrandedTomes = false;
            if (n == 1)
            {   // KEY LETTER v2 (Spencer after v1: the column must not spell anything; "chip away one layer at a time maybe through rockets
                // ... stacked crates with one letter that makes the word"). The key F stands on three crates in a column the board cannot
                // touch. A rocket fired by a word clears its whole row, crate included, so each layer needs a rocket (a 5+ letter word)
                // set off on that row. When F reaches the floor it sits beside the frozen U Z Z: swipe FUZZ.
                row.Name = "Key Letter"; row.IceCount = 3; row.Shape = "keycol2"; row.Moves = 14; row.StrandedTomes = true; row.StartTnt = -1; row.DeadRefill = "0"; row.EarnedOnly = false;
                // TUNING SO FAR (Spencer's plays, 11-30): tomes from every earned power-up + 3 crates + 22 moves = won in 7 ("too easy");
                // no tomes (aimed rockets only) + 3 crates + 14 moves = 2 crates down after 19 moves, not won after 29 and 3 continues
                // ("definitely harder" - too hard). Now the middle: tomes back, a taller stack of FOUR crates, 14 moves.
                row.Crates = 4; row.CrateHits = "1"; row.CrateLayout = "@......./......./......./......./......./#....../#....../#....../#......";
                row.Letters = "W....../V....../X....../Q....../F....../......./......./......./.uzz...";   // 11-30 Spencer: fill above the F with letters that cannot make a word (all consonants)
            }
            if (n == 2)
            {   // LAST LETTERS: the board NEVER refills - the letters you see are all you get. Six rows of letters over a pyramid of
                // one-hit crates; every word spends letters for good, so which word you make next to which crates matters.
                // v2 (Spencer after v1: "when you run low on letters you cannot pass the level"): THE CRATES HOLD THE LETTERS - nothing
                // falls in by itself, every crate broken pays 3 new letters. Running low now pushes you at the crates.
                row.Name = "Last Letters"; row.LettersPerCrate = 3; row.Moves = 14;
                row.Crates = 15; row.CrateHits = "1"; row.CrateLayout = "@......./......./......./......./......./......./..###../.#####./#######";
            }
            if (n == 3)
            {   // LETTERED CRATES: every crate carries a letter and only a touching word that CONTAINS that letter breaks it. No blast or
                // tome opens one. A normal full board - the puzzle is reading the stamps and planning words around them.
                row.Name = "Lettered Crates"; row.Moves = 18; row.Crates = 7; row.CrateHits = "1"; row.CrateLetters = "SPRATLE";   // two vowels in the seven: the bots cannot judge this level (they are not letter-aware), so the first number comes from Spencer
                row.CrateLayout = "@......./......./......./......./......./......./......./#######/.......";
            }
            if (n == 4)
            {   // THE VAULT SHOT: the chest sits inside unbreakable walls - no word can touch it. Only a rocket or a bomb reaches it.
                row.Name = "The Vault Shot"; row.Moves = 16; row.Crates = 9; row.ChestGoal = true; row.CrateLayout = "@......./......./......./......./......./......./..WWW../..WGW../..WWW..";   // 11-30: the vault stands on the floor (mid-board it left a dead square under its bottom wall)
            }
            if (n == 5)
            {   // LONG-WORD LOCK: the chest only opens to a touching word of five letters or more. Short words clear and set up.
                row.Name = "Long-word Lock"; row.Moves = 16; row.Crates = 1; row.ChestLock = 5; row.ChestGoal = true; row.StartTnt = -1; row.CrateLayout = "@......./......./......./......./......./......./......./......./...G...";   // 12-01 v3: the chest stands on the floor (three squares touch it, not four) and is the ONLY goal piece, so the goal bar shows the chest itself; it draws silver with the navy 5 padlock
            }
            if (n == 6)
            {   // BOOKCASE, OPEN VERSION (11-30): shelves two wide with a free column each side, so no square under a shelf is cut off
                // from refills. A second piece for the pool - level 33 keeps the long shelves Spencer liked.
                row.Name = "Bookcase (open)"; row.Moves = 36; row.StartTnt = 2; row.Crates = 16;
                row.CrateLayout = "@......./.rg.yr./.WW.WW./......./.yr.gy./.WW.WW./......./......./.......";
            }
            if (n == 7)
            {   // OWL STRIP (12-01 Spencer, mock A2 + "give them some letters that can make enough words to lower [them] down ... and start
                // them at the top of the board"): two owls at the top of a two-wide strip the board cannot touch. Under each: letters, then
                // crates. Words in a two-wide strip can only be spelled DOWN a column, so the letters are one swap from NEST and ROOST
                // (swap the O and the E). That drops the owls onto the crates; the crates need rockets / tomes from the 4-wide board.
                row.Name = "Owl Strip"; row.Shape = "owlcol"; row.Ducks = 2; row.OwlCols = "0,1"; row.Moves = 28; row.StartTnt = -1; row.TomeLen = 4;   // 12-01: every word on the board sends a tome at the strip
                row.Crates = 7; row.CrateHits = "1"; row.CrateLayout = "@......./......./......./......./......./#....../##...../##...../##.....";
                row.Letters = "......./NR...../OE...../SO...../TS...../.T...../......./......./.......";
            }
            if (n == 8)
            {   // SAFE HALLWAY (12-01 Spencer, from a Royal Kingdom screenshot; he picked mock C): five rows of letters, a two-wide hallway
                // that starts inside them - two rows of crates with letters on three sides, then two rows of stone, then ONE safe on
                // the floor. Words in the hallway only fit downwards, so the deep rows lean on rockets and tomes.
                // The mock's second row was two-hit crates: hits cannot be authored per square yet (CrateHits is a random mix), so plain crates.
                row.Name = "Safe Hallway"; row.Shape = "hall"; row.Moves = 30; row.StartTnt = -1; row.TomeLen = 4;   // 12-01 bots x60: without it casual median 42 moves (stuck 20 turns on the last 3); with it 22 / p90 29
                row.Safes = 1; row.Spots = "2,0"; row.SafeHits = 2;
                row.Crates = 8; row.CrateHits = "1"; row.CrateLayout = "@......./......./......./..##.../..##.../..ss.../..ss.../......./.......";
            }
            if (n == 9)
            {   // TOME CORNERS (12-01 Spencer, from Royal Kingdom's propeller intro level; mock A, then "try just one in each corner"):
                // a 5x5 letter board with one crate in each far corner that no word can touch. Every word leaves a flying tome
                // (TomeLen 4) and the tomes fly out to the corners. Columns 0 and 6 hold only the pockets, so they never refill.
                // 12-01 v2 (Spencer: "make the objectives keep dropping even if they are destroyed ... into these one slots"): each corner is
                // now a BOOK TRAY - three books in one slot, one flies to the goal per tome, 12 to collect. A true "new piece falls
                // into the slot" respawn is NOT built: both goal counts are read from what is left on the board, and a piece under a
                // fixed one cannot be refilled by the fall - that needs a planned change, not a patch.
                row.Name = "Tome Corners"; row.Shape = "corners"; row.Moves = 20; row.StartTnt = -1; row.TomeLen = 4; row.NoRefill = "0,6";
                row.Crates = 4; row.CrateHits = "1"; row.CrateLayout = "@r.....y/......./......./......./......./......./......./......./g.....r";
            }
            if (n == 10)
            {   // ANCHOR BLOCKS, first look (12-01): Spencer's indestructible harbour piece ('A'), five of them standing alone so no
                // square is cut off from refills, over two rows of eggs and a crate floor.
                row.Name = "Anchors"; row.Moves = 30; row.StartTnt = 2;
                row.Crates = 21; row.CrateHits = "1"; row.CrateLayout = "@......./.A...A./......./...A.../......./.A...A./eeeeeee/eeeeeee/#######";
            }
            WorkbenchPuzzle = n; OVERRIDES[WORKBENCH_LEVEL] = row;
        }
        public static LevelRules TableRow(int stage) => TABLE[Mathf.Clamp(stage, 1, TABLE.Length) - 1];
        public static int TableLength => TABLE.Length;
        public static LevelRules For(int stage)
        {
            if (stage < 1) stage = 1;
            if (stage <= TABLE.Length)
            {
                var tr = ScaleForBoard(OVERRIDES.Count > 0 && OVERRIDES.TryGetValue(stage, out var ovr) ? ovr : TABLE[stage - 1]);   // a struct: this is a copy, the table is untouched
                if (HandManager.CLAIM_MODE && tr.Ducks > 0 && CLAIM_DUCKS.TryGetValue(stage, out int cd)) tr.Ducks = cd;
                return tr;
            }

            // Past the table: repeat the 5-beat shape with counts climbing. slot 4 = boss,
            // slot 0 = the valley right after it. Peaks AND valleys both trend up.
            int over  = stage - TABLE.Length - 1;
            int block = over / 5;
            int slot  = over % 5;
            var r = Make($"Stage {stage}");
            switch (slot)
            {
                case 0: r = Make("Breather",  ice: 2 + block,      cadence: 3, gold: true);                  break;
                case 1: r = Make("Climb",     ice: 4 + block,      cadence: 2, crates: 10 + block * 2);                              break;
                case 2: r = Make("Pressure — 4+ Letters",  ice: 6 + block,      cadence: 2, minLen: 4);                   break;
                case 3: r = Make("Squeeze — Words Expire",   ice: 8 + block,      cadence: 2, fuse: true, crates: 12 + block * 2);                  break;
                default:r = Make("Boss — 4+ Letters, Connect",      ice: 10 + block * 2, cadence: 1, minLen: 4, branch: true);     break;
            }
            return r;
        }

        /// <summary>Last stage whose ICE was seeded, so a repeated InstallLevel in the same
        /// stage cannot stack ice on top of ice. The rule switches are idempotent and can
        /// safely re-apply; seeding is not.</summary>
        private static int s_icedStage  = -1;
        private static int s_giftStage = -1;
        /// <summary>Last stage this ran for (-1 = none yet this run). Any change of stage — INCLUDING the
        /// first install of a run since 2026-10-20 — gets a fresh LevelRules board; a repeated install of
        /// the same stage does not. (The first level used to keep OpeningSeed's sparse board; see Apply.)</summary>
        private static int s_lastStage  = -1;
        /// <summary>Next Apply rebuilds the board even on the same stage (full-board / rising-row toggle).</summary>
        public static void ForceFreshBoardOnNextApply() => s_lastStage = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_icedStage = -1; s_lastStage = -1; s_giftStage = -1; }

        /// <summary>Forget the previous run. Called by SurvivalManager.StartSurvival. These statics used to
        /// reset only on domain reload, so Play Again carried the last run's stage: a stage-11 restart
        /// after dying at 13 counted as a TRANSITION (double board), and a stage already iced last run had
        /// its ice silently skipped. Found by the 2026-10-20 audit.</summary>
        public static void ResetForNewRun() => ResetStatics();

        /// <summary>Push this stage's rules into the engine. Called at the end of
        /// ObjectiveManager.InstallLevel, once per stage.</summary>
        /// <summary>True when THIS table is the one that seeds the board for a given stage, so
        /// the older ObjectiveManager per-level reseed must stand down.
        ///
        /// 2026-10-20 — measured in a live log, one frame after CONTINUE was pressed on LEVEL 1:
        ///     [Vault] SeedVaultBoard: startFillRows=5 density=0.65     <- ObjectiveManager
        ///     [LevelTable] Install L12 ... Generated level 2 'Warm Up'
        ///     [Vault] SeedVaultBoard: startFillRows=4 density=0.92     <- LevelRules
        /// Two full board wipes and rebuilds back to back. LevelRules runs last so its board is
        /// the one that survives, but the player still watches the first one get built and
        /// animated in before it is thrown away — which is exactly the report "there was already
        /// a board that was there before i entered the level and then another board animated over
        /// top of it". One owner, decided in one place.</summary>
        public static bool OwnsBoardSeed(int internalStage) =>
            SurvivalManager.ScoreRunMode && !LevelMapPanel.IsTutorialLevel(internalStage);

        /// <summary>The whole player-facing briefing for a level: the points target, then any
        /// rule that makes THIS level different, then — for the first few levels — how the game
        /// is actually played.
        ///
        /// 2026-10-20 Spencer: "take out the goals and just say how many points you need to pass
        /// the level and any instructions as to what the certain conditions are". The modal used
        /// to show a tile-cluster icon and the level's internal NAME ("Warm Up"), which tells a
        /// new player nothing — it named the level instead of explaining it.
        ///
        /// Built HERE rather than in the modal because this file already owns every rule being
        /// described. A rule added to the table above and not described below is a rule the
        /// player has to discover by losing, so the two belong in one file. (That failure
        /// already happened once: LEVEL 4's hidden 4-letter minimum read as "swaps do nothing".)
        ///
        /// The core-loop lines stop after LEVEL 3 — by then it is clutter above the PLAY button,
        /// and the only thing worth saying is what is different about today.</summary>
        // ── FULL-BOARD BRIEFING (2026-10-22 Spencer: "for each level can you fix the instructions on the panel before the level
        // to explain the objectives"). The rising-row briefing led with "Score N points" on every level, even crate / gem / duck
        // levels that are won by the GOAL, and taught rows rising and lit words — neither exists on the full board. This one
        // leads with GOAL (house rule: every level modal has a GOAL heading), one line per goal with the real count, then
        // one line on HOW, then the basics on the first three levels only. ──
        public struct GoalIconInfo { public GoalType Type; public int Count; public char Letter; public string Theme; }
        /// <summary>The level's goals with their counts, for the intro card's picture row (2026-10-22 Spencer: "if it
        /// involves some sort of an icon or tile it would be helpful to have a visual representation"). Same counts as
        /// the briefing text — both read GoalCountFor.</summary>
        public static System.Collections.Generic.List<GoalIconInfo> GoalIconsFor(int internalStage)
        {
            var list = new System.Collections.Generic.List<GoalIconInfo>();
            if (!SurvivalManager.FullBoardActive) return list;
            var r = For(Mathf.Max(1, LevelMapPanel.RunLevel(internalStage)));
            void Add(GoalType t, int planned, char l = '\0') { if (planned > 0) list.Add(new GoalIconInfo { Type = t, Count = GoalCountFor(internalStage, t, planned), Letter = l }); }
            RulesEngine.MaskCounts(r.Crates > 0 ? r.CrateLayout : null, out int maskCrates, out int trayBooks);   // 11-27: a free-form mask knows its own counts (book trays -> Books)
            bool masked = r.Crates > 0 && !string.IsNullOrEmpty(r.CrateLayout) && r.CrateLayout[0] == '@';
            Add(GoalType.Safes, r.Safes);
            Add(GoalType.Books, r.ShelfBooks + trayBooks);
            Add(GoalType.Crates, masked ? maskCrates : r.Crates > 0 ? Mathf.RoundToInt(r.Crates * FULL_CRATE_MULT) : 0);
            Add(GoalType.Ice, r.IceCount);
            Add(GoalType.Grass, r.Grass);
            Add(GoalType.Gems, r.Gems);
            Add(GoalType.Ducks, r.Ducks);
            Add(GoalType.Theme, !string.IsNullOrEmpty(r.Theme) ? r.ThemeCount : 0);
            for (int i = 0; i < list.Count; i++) if (list[i].Type == GoalType.Theme) { var t = list[i]; t.Theme = r.Theme; list[i] = t; }
            Add(GoalType.Collect, r.CollectLetter != '\0' ? r.CollectCount : 0, char.ToUpperInvariant(r.CollectLetter));
            return list;
        }
        /// <summary>Real count once the level is installed (ice can place fewer than asked); the planned count before.</summary>
        private static int GoalCountFor(int internalStage, GoalType t, int planned)
        {
            if (GoalsStage == internalStage) foreach (var g in Goals) if (g.Type == t) return g.Target;
            return planned;
        }

        private static string FullBoardBriefing(int internalStage, int stage, LevelRules r, int target)
        {
            var sb = new System.Text.StringBuilder();
            int moves = MovesForRules(stage, r);
            if (r.Bonus && r.Treasure)   // 12-02 Treasure Room (wording is a placeholder for his approval)
                return $"<b>Treasure Room!</b>\nYou can't lose this one. Make words beside the coins to collect them - you have <b>{moves} moves</b>. Spell a word into the vault to open the chest!";
            if (r.Bonus && GOLD_RUSH_SAFES)   // v6 (11-03): crack the safes
                return $"<b>Gold Rush!</b>\nYou can't lose this one. Crack open the <b>{GoldRushSafeCount} safes</b> in <b>{moves} moves</b> - every hit pays, and each safe you blow open pays a <b>jackpot</b>. Specials hit hardest!";
            if (r.Bonus)   // BONUS LEVEL (2026-10-23): nothing to lose, just coins
                return $"<b>Gold Rush!</b>\nYou can't lose this one. <b>{moves} moves</b>, 3-letter swaps count, and every letter you pop pays coins. <b>Fire specials</b> to raise the payout!";
            // Real counts once the level is installed (ice can place fewer than asked); planned counts before that.
            int GoalCount(GoalType t, int planned) => GoalCountFor(internalStage, t, planned);
            RulesEngine.MaskCounts(r.Crates > 0 ? r.CrateLayout : null, out int maskCrates, out int trayBooks);   // 11-27 (see GoalIconsFor)
            bool masked = r.Crates > 0 && !string.IsNullOrEmpty(r.CrateLayout) && r.CrateLayout[0] == '@';
            int crates = masked ? (maskCrates > 0 ? GoalCount(GoalType.Crates, maskCrates) : 0) : r.Crates > 0 ? GoalCount(GoalType.Crates, Mathf.RoundToInt(r.Crates * FULL_CRATE_MULT)) : 0;
            int ice    = r.IceCount > 0 ? GoalCount(GoalType.Ice, r.IceCount) : 0;
            int gems   = r.Gems > 0 ? GoalCount(GoalType.Gems, r.Gems) : 0;
            int ducks  = r.Ducks > 0 ? GoalCount(GoalType.Ducks, r.Ducks) : 0;
            int themeN = !string.IsNullOrEmpty(r.Theme) && r.ThemeCount > 0 ? GoalCount(GoalType.Theme, r.ThemeCount) : 0;
            int collectN = r.CollectLetter != '\0' && r.CollectCount > 0 ? GoalCount(GoalType.Collect, r.CollectCount) : 0;
            char L = char.ToUpperInvariant(r.CollectLetter);
            string themeWord = themeN > 0 ? ThemeSingular(r.Theme).ToLowerInvariant() : "";

            var goals = new System.Collections.Generic.List<string>();
            var how   = new System.Collections.Generic.List<string>();
            int grassN = r.Grass > 0 ? GoalCount(GoalType.Grass, r.Grass) : 0;
            if (grassN > 0)  { goals.Add($"Mow <b>{grassN} grass</b>");
                               how.Add("<b>Grass</b> is mowed when a letter on it pops — words, rockets and bombs all mow it."); }
            int safesN = r.Safes > 0 ? GoalCount(GoalType.Safes, r.Safes) : 0;
            if (safesN > 0 && r.SafeSkin == "pig") { goals.Add(safesN == 1 ? "Smash <b>the piggy bank</b>" : $"Smash <b>{safesN} piggy banks</b>");
                               how.Add("Each word <b>touching a piggy bank</b> cracks it. Break it open - and keep the coins inside!"); }
            else if (safesN > 0)  { goals.Add(safesN == 1 ? "Crack open <b>the safe</b>" : $"Crack open <b>{safesN} safes</b>");
                               how.Add($"Each word <b>touching the safe</b> lights a lamp. Light all {RulesEngine.SAFE_HITS} to open it - and keep the coins inside!"); }
            int booksN = r.ShelfBooks + trayBooks > 0 ? GoalCount(GoalType.Books, r.ShelfBooks + trayBooks) : 0;
            if (booksN > 0)  { goals.Add(r.ShelfBooks > 0 ? $"Knock <b>{booksN} books</b> off the shelf" : $"Collect <b>{booksN} books</b>");
                               how.Add(r.ShelfBooks > 0 ? "Make a word <b>touching the bookshelf</b> to knock a book off. Rockets and bombs knock books off too." : "Make a word <b>touching a book tray</b> to take a book. Rockets and bombs take books too."); }
            if (crates > 0)  { goals.Add($"Break <b>{crates} crates</b>");
                               how.Add("<b>Crates</b> break when you make a word right next to them. Rockets and bombs smash them too."); }
            if (ice > 0)     { goals.Add($"Melt <b>{ice} ice</b>");
                               how.Add("<b>Frozen letters</b> can't be moved. Make a word that runs <b>through</b> one to melt it. Rockets and bombs melt ice too."); }
            if (gems > 0)    { goals.Add($"Collect <b>{gems} gems</b>");
                               how.Add(HandManager.GEMS_LOCKED
                                   ? "<b>Gems</b> can't be moved — make a word that uses a gem's letter to collect it. Rockets and bombs grab them too."
                                   : "<b>Gems</b> are collected when their letter is used in a word. Rockets and bombs grab them too."); }
            if (ducks > 0)   { goals.Add($"Bring <b>{ducks} owls</b> to their nests");
                               how.Add("<b>Owls</b> drop when the letters under them clear. An owl is home when it lands in its <b>nest</b> under the board."); }
            if (themeN > 0)  { goals.Add($"Make <b>{themeN} {themeWord} words</b>");
                               how.Add($"Any word that names a <b>{themeWord}</b> counts, even short ones like {(r.Theme == "animals" ? "CAT" : r.Theme == "food" ? "PIE" : "SUN")}. Some are hiding <b>one swap</b> from complete."); }
            if (collectN > 0){ goals.Add($"Collect <b>{collectN} {L}'s</b>");
                               how.Add($"Every <b>{L}</b> you pop counts. They're the blue tiles."); }

            // (The card shows the GOAL heading and a picture of each goal above this text.)
            if (goals.Count == 0) sb.Append($"Score <b>{target:N0} points</b> in <b>{moves} moves</b>.");
            else
            {
                sb.Append(string.Join("  and  ", goals));
                sb.Append($" in <b>{moves} moves</b>.");
            }
            foreach (var h in how) sb.Append("\n\n").Append(h);

            if (r.GoldTiles)
                sb.Append("\n\n<b>Gold tiles score double.</b> Use them in a word.");

            if (stage <= 3)
            {
                sb.Append(HandManager.AdjacentSwapsOnly
                    ? $"\n\n<b>Swap</b> two touching letters or <b>swipe</b> a word. Words need <b>{RulesEngine.EffectiveMinWordLength}+ letters</b>."
                    : $"\n\n<b>Swap</b> any two letters or <b>swipe</b> a word. Words need <b>{RulesEngine.EffectiveMinWordLength}+ letters</b>.");
                sb.Append("\n<b>Power-ups:</b> 5 letters = rocket, 6+ = disco ball, crossing words = bomb.");
            }
            else if (r.MinWordLength > RulesEngine.FULL_MIN_LEN)
                sb.Append($"\n\nOnly words of <b>{r.MinWordLength}+ letters</b> count on this level.");
            return sb.ToString();
        }

        public static string BriefingFor(int internalStage, int target)
        {
            int stage = Mathf.Max(1, LevelMapPanel.RunLevel(internalStage));
            var r = For(stage);
            if (SurvivalManager.FullBoardActive && MoveLimitMode) return FullBoardBriefing(internalStage, stage, r, target);
            var sb = new System.Text.StringBuilder();

            sb.Append(BlastLimitMode
                ? $"Score <b>{target:N0} points</b> in <b>{BlastsPerLevel} blasts</b>."
                : MoveLimitMode
                    ? $"Score <b>{target:N0} points</b> in <b>{MovesForRules(stage, r)} moves</b>."
                    : $"Score <b>{target:N0} points</b>");

            // ── what is different about THIS level ───────────────────────────────
            // Each line names the rule AND what to do about it. "4+ letters only" alone
            // leaves the player staring at a board; saying it refuses shorter words tells
            // them why nothing is happening.
            if (r.MinWordLength > 3)
                sb.Append($"\n\nOnly words of <b>{r.MinWordLength} letters or more</b> count here — " +
                          "shorter ones will not light up.");
            if (r.Gems > 0 && SurvivalManager.FullBoardActive)
                sb.Append($"\n\n<b>Collect {r.Gems} gems!</b> Use a gem's letter in a word to collect it — rockets and bombs grab them too.");
            if (r.Ducks > 0 && SurvivalManager.FullBoardActive)
                sb.Append($"\n\n<b>Bring {r.Ducks} owls to their nests!</b> Clear the letters under an owl and it drops. It's home when it lands in its nest.");
            if (!string.IsNullOrEmpty(r.Theme) && r.ThemeCount > 0 && SurvivalManager.FullBoardActive)
                sb.Append($"\n\n<b>Make {r.ThemeCount} {ThemeSingular(r.Theme).ToLowerInvariant()} words!</b> Any word that is a {ThemeSingular(r.Theme).ToLowerInvariant()} counts — look for ones that are one swap away.");
            if (r.CollectLetter != '\0' && r.CollectCount > 0 && SurvivalManager.FullBoardActive)
                sb.Append($"\n\n<b>Collect {r.CollectCount} {char.ToUpperInvariant(r.CollectLetter)}'s!</b> Every {char.ToUpperInvariant(r.CollectLetter)} you blow up counts — they're the blue tiles.");
            if (r.Crates > 0 && SurvivalManager.FullBoardActive)
                sb.Append($"\n\n<b>Break every crate!</b> Make words next to them — rockets and bombs smash them too.");
            if (r.IceCount > 0 && SurvivalManager.FullBoardActive)
                sb.Append($"\n\n<b>Melt all the ice!</b> Frozen letters can't move — make a word THROUGH one to melt it. Rockets and bombs smash ice too.");
            else if (r.IceCount > 0)
                sb.Append($"\n\n<b>{r.IceCount} frozen tiles.</b> You cannot move them. Make a word " +
                          $"THROUGH one and blow it up to melt it — worth <b>{RulesEngine.ICE_BOUNTY}</b> each.");
            if (r.BranchPriming)
                sb.Append("\n\nYour first word can be anywhere. After that, <b>every new word must " +
                          "touch the ones you have already lit.</b>");
            if (r.FuseOn)
                sb.Append("\n\n<b>Lit words burn out</b> if you leave them too long. Set them off " +
                          "before they go dark.");
            if (r.GoldTiles)
                sb.Append("\n\n<b>Gold tiles are worth double.</b> Work them into a word before you blow it up.");
            // Cadence 2 is the DEFAULT, so stating it is noise on a level where nothing is
            // unusual — it reads as a special condition when it is just Tuesday. Only the
            // relentless setting earns a warning line; the fact that rows rise AT ALL is
            // taught once, below, to players who have never seen it.
            if (CadenceForRules(r) <= 1 && !BlastLimitMode)   // no move-rises in blast mode
                sb.Append("\n\nA new row pushes up <b>every single move</b>. Keep the board low.");

            // ── how the game works, for someone who has never played ─────────────
            // Order matters: how to act, what that does, and THEN how points happen. The
            // third line is the one most new players get wrong, and since 2026-10-20 it is
            // literally the only way to score — making a word pays nothing on its own.
            if (stage <= 3)
            {
                sb.Append(HandManager.AdjacentSwapsOnly
                    ? "\n\n<b>Swap</b> two touching tiles, or <b>swipe</b> across a word you spot."
                    : "\n\n<b>Swap</b> any two tiles, or <b>swipe</b> across a word you spot.");
                if (HandManager.InstantPopMode)
                    sb.Append("\n\nEvery word you make <b>pops</b> and scores. Letters fall — " +
                              "<b>new words they make pop too.</b>" +
                              "\n\n<b>Longer words score far more.</b> Watch the new rows for a word " +
                              "that is <b>one swap</b> from complete.");
                else
                {
                    sb.Append("\n\nThe word <b>stays lit on the board</b> instead of vanishing.");
                    sb.Append("\n\n<b>Tap a lit word to blow it up — that is the only way to score.</b> " +
                              "Lit words that touch go off together, and each one in the chain is worth more " +
                              "than the last.");
                }
                if (MoveLimitMode)
                    sb.Append("\n\nNew rows push up every few moves. <b>If the board is full, the top row " +
                              $"breaks off and costs you {SurvivalManager.OVERFLOW_MOVE_PENALTY} moves.</b>");
                else if (BlastLimitMode)
                    sb.Append("\n\nEach blast uses one of your blasts — <b>a bigger web is worth far more</b>, " +
                              "so build before you fire.");
                else
                    sb.Append("\n\nNew rows push up from the bottom as you play. Reach the top and the run ends.");
            }

            return sb.ToString();
        }

        public static void Apply(int internalStage)
        {
            if (!RulesEngine.Simulating) { PlaytestLedger.LevelStarted(); AnalyticsManager.Log("level_start", "stage", internalStage, "level", LevelMapPanel.DisplayNum(internalStage)); PlaythroughStats.Reset(); }   // 11-04 play log: start line + fresh pace clock
            // ⚠️ INTERNAL STAGE != THE LEVEL THE PLAYER SEES. 2026-10-19 — Spencer started a run,
            // saw "LEVEL 1", and it had ice in it. Cause: with the tutorial complete a run begins
            // at INTERNAL stage 11 (RunStartStage = TUTORIAL_LEVELS + 1), and LevelMapPanel maps
            // internal 11 -> displayed "LEVEL 1". This table was keyed on the internal index, so
            // the player's first level was pulling table row 11 ("Payday", 4 ice).
            // LevelMapPanel's own comment says it: "everything player-facing goes through these
            // transforms." This is player-facing, so it goes through them too.
            if (LevelMapPanel.IsTutorialLevel(internalStage))
            {
                // The tutorial levels are hand-authored with rigged boards and gated input.
                // They must not get generated rules — but DO reset the switches, or a value
                // left over from a previous run (4-letter minimum, branch priming) leaks in.
                RulesEngine.MIN_WORD_LENGTH  = 3;
                RulesEngine.BranchPriming    = false;
                RulesEngine.GoldTilesEnabled = false;
                return;
            }

            int stage = Mathf.Max(1, LevelMapPanel.RunLevel(internalStage));
            var r = For(stage);
            RescueThisLevel = RescueFor(stage); OwlStartDrop = OwlDropFor(stage);
            WDLog.Log($"[LevelRules] end-of-level tome rescue {(RescueThisLevel && RulesEngine.ENDGAME_AIRPLANE ? "ON" : "OFF")} on level {stage}");

            // The next level is now genuinely starting — release the lock that has been
            // holding input and pinning the HUD since the previous level's target was met.
            SurvivalManager.ClearAwaitingNextLevel();
            HUDManager.Instance?.ExitRewardMode();                // REWARD panel back to SCORE for the new level
            HUDManager.Instance?.SnapScoreReadoutForNewLevel();   // 0 / new target before the HUD is seen (2026-10-21)
            HUDManager.MovesDisplayOverride = -1;                 // bonus-blast moves display ends with the old level
            SurvivalManager.Instance?.ClearRiseQueueForNewLevel();
            if (MoveLimitMode && SurvivalManager.Instance != null)
            {
                SurvivalManager.Instance.SetStageMoveBudgetOverride(MovesForRules(stage, r));
                SurvivalManager.Instance.SetMoveLimitTopOut(true);
                SurvivalManager.Instance.ResetStageMoves();
            }
            if (BlastLimitMode)
            {
                SurvivalManager.Instance?.ResetBlasts(BlastsPerLevel);
                SurvivalManager.SetBlastRefillOccupancy(r.FillRows * r.Density / RulesEngine.ROWS);
            }
            RulesEngine.MIN_WORD_LENGTH = Mathf.Max(3, r.MinWordLength);
            RulesEngine.BranchPriming   = r.BranchPriming;
            RulesEngine.FuseDisabled    = !r.FuseOn;      // field is inverted: Disabled == no decay
            RulesEngine.GoldTilesEnabled = r.GoldTiles;
            SurvivalManager.SetRiseCadenceOverride(CadenceForRules(r));

            // ── FRESH BOARD ON EVERY NEW LEVEL ───────────────────────────────────────
            // Spencer: "a brand new starting board with a different configuration of starting
            // letters". AdvanceToNextStage only queued replenish RISES, so the next level
            // inherited the previous one's picked-over board. A reseed per level also makes
            // each level a distinct puzzle rather than a continuation.
            //
            // Same sequence ObjectiveManager already uses for its per-level reseed — including
            // ResetTurnCounter, which is THE documented trap: ClearBoard zeroes GlobalTurn and
            // MatchController's cached _currentTurn must be reset to match or the turn counter
            // desyncs. RebuildFromRulesEngine (not SyncToRulesState) because a full rebuild also
            // wipes stale per-tile visual state like leftover primed glow.
            var rules2 = RulesEngine.Instance;
            // 2026-10-20: LEVEL 1 gets a fresh board too. It used to keep OpeningSeed's board — built for the
            // old 6-column grid, 17 tiles = 17% full, just under the Starved line (18%) — so the empty-board
            // check queued two refill rows the moment Play was pressed and they rose as soon as the board slid
            // in. Spencer: "upon entry to level one why it immediately did a row rise". Built while the home
            // screen still covers the board, same as every transition reseed.
            bool isTransition = s_lastStage != internalStage;
            if (isTransition && rules2 != null)
            {
                CrateGoal = 0;
                RulesEngine.ChestsPending = 0; ChestRewardModal.ClearHover(); Goals.Clear(); Collected = 0; CollectAwaitingFly = 0; BooksAwaitingFly = 0; GoalsStage = internalStage; GoldRushSafesPlaced = 0;   // 11-03: a new level never inherits Gold Rush's early end
                BonusLevelActive = SurvivalManager.FullBoardActive && r.Bonus; TreasureActive = BonusLevelActive && r.Treasure;
                ThemeMade = 0; ThemeAwaitingFly = 0; PendingThemeWords.Clear(); s_themeWords.Clear(); RulesEngine.ThemePlantPool = null;
                if (SurvivalManager.FullBoardActive && !string.IsNullOrEmpty(r.Theme) && r.ThemeCount > 0)
                {
                    var tl = LoadTheme(r.Theme);
                    if (tl.Count > 0)
                    {
                        s_themeWords.UnionWith(tl);
                        RulesEngine.ThemePlantPool = tl;
                        Goals.Add(new LevelGoal { Type = GoalType.Theme, Theme = r.Theme, Target = r.ThemeCount });
                        WDLog.Log($"[Theme] LEVEL {stage}: make {r.ThemeCount} '{r.Theme}' words ({tl.Count} in the list)");
                    }
                }
                if (SurvivalManager.FullBoardActive && r.Gems > 0)
                    Goals.Add(new LevelGoal { Type = GoalType.Gems, Target = r.Gems });
                if (SurvivalManager.FullBoardActive && r.Ducks > 0)
                    Goals.Add(new LevelGoal { Type = GoalType.Ducks, Target = r.Ducks });   // shares Collected with gems/collect — don't combine them on one level
                if (SurvivalManager.FullBoardActive && r.CollectLetter != '\0' && r.CollectCount > 0)
                    Goals.Add(new LevelGoal { Type = GoalType.Collect, Letter = char.ToUpperInvariant(r.CollectLetter), Target = r.CollectCount });
                Tile.CollectLetter = ActiveCollectLetter;   // tint the target letter BEFORE the board is built
                if (SurvivalManager.FullBoardActive)
                {
                    // FULL BOARD (2026-10-21): every cell filled, no word spelled by accident; then the usual plants,
                    // then scrub anything the plants spelled with their neighbours.
                    RulesEngine.SetBoardShape(SHAPES_ON ? r.Shape : null);   // shaped board (2026-10-28): void cells never get a tile
                    rules2.FillBoardNoWords();
                    rules2.SnapshotForRain(out var before, out var _);
                    rules2.PlantNearWordsOnBoard(RulesEngine.FULL_START_PLANTS, spreadRows: true);
                    rules2.SnapshotForRain(out var after, out var _);
                    var keep = new System.Collections.Generic.HashSet<Vector2Int>();
                    for (int x = 0; x < RulesEngine.COLS; x++) for (int y = 0; y < RulesEngine.ROWS; y++) if (before[x, y] != after[x, y]) keep.Add(new Vector2Int(x, y));
                    RulesEngine.FixedLetters = r.Letters; rules2.ApplyFixedLetters(keep);   // 11-30 puzzle levels: authored letters go in before anything else is placed
                    RulesEngine.TutorialSwipeCells = null;
                    if (TutorialBeats.WantsSwipePlant(r)) { var sw = rules2.PlantSwipeWord(keep, out _); if (sw != null) foreach (var c in sw) keep.Add(c); }
                    int shortWords = rules2.SeedShortWords(RulesEngine.FULL_START_SHORT_WORDS, keep);
                    RulesEngine.CrateLayout = r.CrateLayout; RulesEngine.IceLayout = r.IceLayout; SetPuzzleRules(r);
                    Tile.CrateSkin = r.CrateSkin;   // 11-24 vases: set before the board's tiles are (re)built
                    RulesEngine.SafeIsPig = r.SafeSkin == "pig"; RulesEngine.ShelfStyleNext = r.ShelfStyle; RulesEngine.ShelfSpotsNext = r.Spots; RulesEngine.SafeHitsNow = r.SafeHits > 0 ? r.SafeHits : RulesEngine.SAFE_HITS; int safes = 0; int books = (r.ShelfBooks > 0 || r.Safes > 0) ? rules2.PlaceShelves(r.ShelfBooks, keep, r.Safes, out safes) : 0;   // BOOKSHELF (11-03) first: crates must not land on its cells
                    int crates = r.Crates > 0 ? rules2.PlaceCrates(Mathf.RoundToInt(r.Crates * FULL_CRATE_MULT), keep) : 0;
                    if (crates > 0) rules2.AssignCrateHits(r.CrateHits); rules2.AssignCrateLetters(r.CrateLetters); rules2.LockChests(r.ChestLock);   // 11-03 multi-hit crates
                    if (r.Grass > 0 && RulesEngine.GRASS_ON) { int gp = rules2.PlaceGrass(r.Grass, r.GrassLayout); Goals.Add(new LevelGoal { Type = GoalType.Grass, Target = gp }); }
                    else rules2.ClearGrass();
                    TreasureCoinTarget = 0; TreasureCoinCols = new int[RulesEngine.COLS];
                    if (TreasureActive) { for (int x = 0; x < RulesEngine.COLS; x++) for (int y = 0; y < RulesEngine.ROWS; y++) { var cd = rules2.GetCell(x, y); if (cd != null && cd.IsStone && RulesEngine.IsCoin(cd.CrateKind)) { TreasureCoinTarget++; TreasureCoinCols[x]++; } } WDLog.Log($"[Treasure] {TreasureCoinTarget} coin(s) on the board"); }
                    int tnt = rules2.PlaceStartTnt(r.StartTnt != 0 ? Mathf.Max(0, r.StartTnt) : StartTntFor(stage), keep);
                    if (!r.Bonus) rules2.PlaceTreasures(stage, keep);   // TREASURE (2026-10-27): random bonus loot, never a goal
                    if (BonusLevelActive && !TreasureActive) LoadGoldRush(rules2, keep);   // GOLD RUSH (10-30): the bonus starts loaded with specials
                    if (!string.IsNullOrEmpty(r.Specials))
                    {   // 12-02 authored power-ups (the Treasure Room): put on whatever letter stands in that square
                        var srows = r.Specials.Split('/'); int sp = 0;
                        for (int ri = 0; ri < srows.Length && ri < RulesEngine.ROWS; ri++) for (int x = 0; x < srows[ri].Length && x < RulesEngine.COLS; x++)
                        {
                            char ch = srows[ri][x]; int kind = ch == 'T' ? RulesEngine.SPECIAL_TNT : ch == 'H' ? RulesEngine.SPECIAL_ROCKET_H : ch == 'V' ? RulesEngine.SPECIAL_ROCKET_V : ch == 'B' ? RulesEngine.SPECIAL_BOMB : RulesEngine.SPECIAL_NONE;
                            if (kind == RulesEngine.SPECIAL_NONE) continue;
                            var sd = rules2.GetCell(x, RulesEngine.ROWS - 1 - ri); if (sd == null || sd.IsStone || !char.IsLetter(sd.Letter)) continue;
                            sd.SpecialKind = kind; keep.Add(new Vector2Int(x, RulesEngine.ROWS - 1 - ri)); sp++;
                        }
                        WDLog.Log($"[Treasure] {sp} authored power-up(s) placed");
                    }
                    WinStreak.Apply(rules2, keep);   // 2026-10-23: streak rockets / bombs / disco (live only — the bot's SetupSimLevel skips it)
                    int gemsPlaced = r.Gems > 0 ? rules2.PlaceGems((RulesEngine.GEMS_FIXED ? r.Gems : Mathf.Min(r.Gems, RulesEngine.GEM_MIN_ON_BOARD + 2)), keep) : 0;
                    // fixed gems: the board can't get more later, so the goal can never ask for more than were placed
                    if (RulesEngine.GEMS_FIXED && r.Gems > 0)
                        foreach (var gg in Goals) if (gg.Type == GoalType.Gems && gg.Target > gemsPlaced) { WDLog.Log($"[Gems] only {gemsPlaced}/{gg.Target} placed — goal lowered"); gg.Target = gemsPlaced; }
                    int ducksPlaced = r.Ducks > 0 ? rules2.PlaceDucks(Mathf.Min(r.Ducks, RulesEngine.DUCKS_ON_BOARD), keep) : 0;
                    { int tb = rules2.CountTrayBooks(); if (tb > 0 || rules2.CountWalls() > 0 || rules2.CountChests() > 0) { crates = rules2.CountCrateCells(); books += tb; } }   // 11-27 book trays: Books goal, not Crates
                    Tile.CrateGoalKind = rules2.UniformCrateKind();   // 11-27: an all-egg / all-stone / all-pot level shows that piece as its goal icon
                    CrateGoal = crates; CrateGoalStage = internalStage;
                    if (crates > 0 && !TreasureActive) Goals.Insert(0, new LevelGoal { Type = GoalType.Crates, Target = crates });   // the Treasure Room has no goal: coins are loot
                    if (books > 0) Goals.Insert(0, new LevelGoal { Type = GoalType.Books, Target = books });
                    if (safes > 0) Goals.Insert(0, new LevelGoal { Type = GoalType.Safes, Target = safes });
                    int scrubbed = rules2.ScrubAccidentalWords(keep);
                    WDLog.Log($"[FullBoard] start structure: {shortWords} short word(s), {crates} crate(s) (goal), {tnt} TNT");
                    HUDManager.Instance?.SnapScoreReadoutForNewLevel();   // redraw now the crate goal exists (it read 0/6000 — snapped before the crates)
                    if (BonusLevelActive) HUDManager.Instance?.EnterRewardMode(0);   // bonus level: the panel counts coins from the start
                    MatchController.Instance?.ResetTurnCounter();
                    GridManager.Instance?.RebuildFromRulesEngine(rules2);
                    GridManager.Instance?.RebuildCellGridForShape();   // sockets + shaped frame for this level's shape (rectangle restores the old art)
                    var gm = GridManager.Instance;   // the rebuild doesn't paint specials — put the TNT on now, not a sync later
                    if (gm != null) for (int x = 0; x < RulesEngine.COLS; x++) for (int y = 0; y < RulesEngine.ROWS; y++)
                    { var d = rules2.GetCell(x, y); if (d != null && d.SpecialKind != RulesEngine.SPECIAL_NONE) gm.GetTile(x, y)?.SetSpecial(d.SpecialKind);
                      if (d != null && d.HasGem) gm.GetTile(x, y)?.SetGem(true);
                      if (d != null && d.IsRainGold) gm.GetTile(x, y)?.SetRainGold(true);   // Gold Rush gold board (10-30)
                      if (d != null && d.IsDropTarget) gm.GetTile(x, y)?.SetDropTargetVisual(true); }
                    WDLog.Log($"[FullBoard] fresh FULL board for LEVEL {stage} — {keep.Count} planted cell(s), {scrubbed} accidental word cell(s) redrawn");
                    // 12-01 (Spencer on level 51: "the ice had already been broken"): the ice is spawned once per stage (s_icedStage), but a
                    // SECOND load of the same level - the level jump applies twice, and so does home > Play after a jump - built a brand-new
                    // board and then skipped the ice because the stage had "already been iced". His log: first load "ice 3/2", every
                    // later load "ice 0/2" - the frozen J and Z Z were plain letters, so JAZZ could never be the lock. A fresh board
                    // has no ice, so the guard is cleared here and the spawn below runs again.
                    s_icedStage = -1;
                }
                else {
                RulesEngine.SetBoardShape(null);
                rules2.SeedVaultBoard(r.FillRows, Mathf.Min(r.Density, FRESH_BOARD_DENSITY_CAP), 0, 0, 0, 0, 0, 0, 0); // 0 vaults = fill only
                // SETTLE IT. SeedVaultBoard scatters at `density`, so at 0.65 a third of the
                // cells are holes — including holes UNDER letters, which is the "massive gaps
                // with no letters" and the floating single tiles. Gravity packs them into solid
                // rows from the bottom, which is what a starting board should look like.
                // 2026-10-19 Spencer.
                rules2.ApplyGravityInDataPublic();
                // Something to hunt from move 1 — not only once a row has risen. 2026-10-20 (RNG pass).
                if (HandManager.InstantPopMode) rules2.PlantNearWordsOnBoard(RulesEngine.PLANTS_ON_FRESH_BOARD);
                MatchController.Instance?.ResetTurnCounter();
                GridManager.Instance?.RebuildFromRulesEngine(rules2);
                WDLog.Log($"[LevelRules] fresh board for LEVEL {stage} — {r.FillRows} rows @ {Mathf.Min(r.Density, FRESH_BOARD_DENSITY_CAP):P0}");
                }
            }
            s_lastStage = internalStage;

            int placed = 0;
            if (r.IceCount > 0 && RulesEngine.Instance != null && s_icedStage != internalStage)
            {
                placed = RulesEngine.Instance.SpawnFrozenTiles(r.IceCount);
                s_icedStage = internalStage;
                // SpawnFrozenTiles only picks from OCCUPIED cells, so a sparse board yields
                // fewer than asked. The log reports both so a shortfall is visible rather than
                // looking like the feature failed.
                // Reconcile, not plain sync: this is the ONE path that drives frost onto
                // already-existing tiles, and a cell frozen in DATA but not showing frost is
                // unselectable while looking perfectly normal (TryEnterRewriteMode and
                // TryBoardSwap both refuse on cell.IsFrozen). 2026-10-19.
                GridManager.Instance?.ReconcileSpecialVisuals(RulesEngine.Instance);
                // ICE GOAL (2026-10-21 Spencer: "for the ice level shouldnt it just be melt the ice to pass the level?").
                if (SurvivalManager.FullBoardActive && placed > 0 && GoalsStage == internalStage)
                {
                    Goals.Add(new LevelGoal { Type = GoalType.Ice, Target = placed });
                    HUDManager.Instance?.SnapScoreReadoutForNewLevel();
                }
                int dataFrozen = RulesEngine.Instance.CountFrozenCells();
                if (dataFrozen != placed)
                    Debug.LogWarning($"[LevelRules] ICE MISMATCH — spawned {placed} but board reports " +
                                     $"{dataFrozen} frozen cells. Stale ice from a previous level?");
            }

            // GIFT WORD (2026-10-30): one ready-made word through / beside a goal piece, swipeable as an opening move. Once per level,
            // after every goal piece (crates, gems, ice) is placed; not on the swipe-lesson level (it has its own) or the bonus level.
            if (RulesEngine.GIFT_WORD_ON && SurvivalManager.FullBoardActive && RulesEngine.Instance != null && s_giftStage != internalStage
                && Goals.Count > 0 && GoalsStage == internalStage && !BonusLevelActive && RulesEngine.TutorialSwipeCells == null)
            {
                s_giftStage = internalStage;
                RulesEngine.TeachCells = null; RulesEngine.TeachWord = null;
                // 11-02: a lesson level gets a TEACHING word (one easy swap, beside a goal piece) instead of the gift word
                if (TutorialBeats.WantsTeachPlant(r)) { if (PlantLessonWords(r)) GridManager.Instance?.SyncToRulesState(RulesEngine.Instance); }
                else if (RulesEngine.Instance.PlantGiftWord(out _) != null) GridManager.Instance?.SyncToRulesState(RulesEngine.Instance);
            }

            var sm = SurvivalManager.Instance;
            if (r.MinWordLength > 3)
                WDLog.Log($"[LevelRules] ⚠️ LEVEL {stage} refuses words under {r.MinWordLength} letters — " +
                          $"if swaps 'do nothing' here, that is why. Name says so: '{r.Name}'");
            WDLog.Log($"[LevelRules] LEVEL {stage} (internal {internalStage}) '{r.Name}' — " +
                      $"TARGET {(sm != null ? sm.CurrentStageTarget : -1)} " +
                      $"(score so far {(sm != null ? sm.CurrentStageScore : -1)}), " +
                      $"ice {placed}/{r.IceCount}, " +
                      $"minLen {r.MinWordLength}, cadence {CadenceForRules(r)}, moves {MovesForRules(stage, r)}, " +
                      $"branch {r.BranchPriming}, fuse {r.FuseOn}, gold {r.GoldTiles}");
        }
    }

    /// <summary>Per-level play stats for TUNING (2026-10-20 Spencer: "if i just play through over and over will we
    /// be able to dial the numbers a bit better?"). Attached to the stage_clear / stage_fail analytics events,
    /// which persist per session under Application Support/.../WordDrop/analytics. Reset when a level installs.</summary>
    public static class StageStats
    {
        public static int Len3, Len4, Len5, Len6Plus, PlantsMade, PlantsSolved, Overflows, GoldMoves, SpecialsMade, SpecialsFired, Showers, Rains, SmartSeeds;
        /// <summary>Moves the player actually MADE this level (2026-10-23). "moves_used" was budget-minus-remaining, which goes
        /// NEGATIVE when gold letters refund moves (GoldMoves) — e.g. -10 on a fast level full of gold.</summary>
        public static int MovesMade;
        private static readonly System.Collections.Generic.HashSet<string> s_planted = new System.Collections.Generic.HashSet<string>();
        public static void Reset() { Len3 = Len4 = Len5 = Len6Plus = PlantsMade = PlantsSolved = Overflows = GoldMoves = SpecialsMade = SpecialsFired = Showers = Rains = SmartSeeds = MovesMade = 0; s_planted.Clear(); }
        public static void RecordPlanted(string word) { if (string.IsNullOrEmpty(word)) return; PlantsMade++; s_planted.Add(word.ToUpperInvariant()); }
        public static void RecordOverflow() => Overflows++;
        /// <summary>Bot playtester: save/restore the live level's tallies around simulated games.</summary>
        public static int[] Save() => new[] { Len3, Len4, Len5, Len6Plus, PlantsMade, PlantsSolved, Overflows, GoldMoves, SpecialsMade, SpecialsFired, Showers, Rains, SmartSeeds, MovesMade };
        public static System.Collections.Generic.HashSet<string> SavePlanted() => new System.Collections.Generic.HashSet<string>(s_planted);
        public static void Load(int[] v, System.Collections.Generic.HashSet<string> planted)
        {
            if (v == null || v.Length < 13) return;
            Len3 = v[0]; Len4 = v[1]; Len5 = v[2]; Len6Plus = v[3]; PlantsMade = v[4]; PlantsSolved = v[5]; Overflows = v[6]; GoldMoves = v[7];
            SpecialsMade = v[8]; SpecialsFired = v[9]; Showers = v[10]; Rains = v[11]; SmartSeeds = v[12]; if (v.Length > 13) MovesMade = v[13];
            s_planted.Clear(); if (planted != null) s_planted.UnionWith(planted);
        }
        public static void RecordPopped(string word)
        {
            if (string.IsNullOrEmpty(word)) return;
            int n = word.Length;
            if (n <= 3) Len3++; else if (n == 4) Len4++; else if (n == 5) Len5++; else Len6Plus++;
            if (s_planted.Remove(word.ToUpperInvariant())) PlantsSolved++;
        }
        /// <summary>Key/value pairs to append to an analytics event.</summary>
        public static object[] Fields() => new object[] {
            "words_3", Len3, "words_4", Len4, "words_5", Len5, "words_6p", Len6Plus,
            "plants_made", PlantsMade, "plants_solved", PlantsSolved, "overflows", Overflows, "gold_moves", GoldMoves,
            "specials_made", SpecialsMade, "specials_fired", SpecialsFired, "showers", Showers, "rains", Rains, "smart_seeds", SmartSeeds };
    }
}
