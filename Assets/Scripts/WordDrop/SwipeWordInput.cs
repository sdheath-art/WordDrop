using System.Collections.Generic;
using UnityEngine;

namespace WordDrop
{
    /// <summary>SWIPE-TO-CLAIM — drag across a straight line of tiles to arm the word you can
    /// see there. Horizontal or vertical, EITHER direction. Costs a move, exactly like a swap.
    /// Built 2026-10-19 (Spencer).
    ///
    /// WHY IT EXISTS: the pivot doc names the accessibility test as "is it fun when you play
    /// BADLY", and records that a random swap produces nothing. Swipe is the floor — MEASURED
    /// on 160 random boards, a claimable 4+ word was present on 160 of them, so the player is
    /// never without a move.
    ///
    /// WHY IT DOESN'T BREAK THE GAME: measured points-per-move, both costing one move —
    ///     hunting the best visible 4+ word   29.2
    ///     building with the best one swap    46.1   (0.63x)
    /// Hunting never beats good play, so it is a safety net rather than a dominant strategy.
    /// And because that build figure assumes a player who spots the optimal swap every turn,
    /// a weaker player's building falls BELOW 29 — so the net catches exactly who it should.
    ///
    /// WHY SWIPING GETS 8 DIRECTIONS WHEN THE AUTO-SCANNER ONLY GETS 2: auto-detecting
    /// backwards doubles the accidental words sitting on a random board (21 -> 42, measured),
    /// which is pure noise and would arm webs nobody intended. A word the PLAYER traces is not
    /// an accident. Intent is the filter, so direction stops being a liability.
    ///
    /// MINIMUM LENGTH is RulesEngine.SWIPE_MIN_LENGTH, now 3 to match the engine-wide
    /// MIN_WORD_LENGTH — see the note there for why the original 4 was wrong.
    ///
    /// GESTURE SAFETY: the board swap is TAP-TAP, not drag, so a press-drag-release collides
    /// with nothing. The one overlap is that pressing down pre-selects a tile as a swap source;
    /// the moment the drag crosses a second cell we call HandManager.AbortPendingSwapSelection.
    /// </summary>
    public class SwipeWordInput : MonoBehaviour
    {
        public static SwipeWordInput Instance { get; private set; }

        /// <summary>True while a drag has crossed 2+ cells — i.e. this gesture is a swipe.</summary>
        public static bool IsSwiping { get; private set; }

        private readonly List<Vector2Int> _path = new List<Vector2Int>();
        private bool _active;
        private Vector2Int _anchor;
        private bool _abortedSwapSelection;
        private bool _didHighlight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance   = null;
            IsSwiping  = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!RulesEngine.SWIPE_WORDS_ENABLED) return;
            var go = new GameObject("SwipeWordInput");
            go.AddComponent<SwipeWordInput>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            if (!RulesEngine.SWIPE_WORDS_ENABLED) return;

            var grid = GridManager.Instance;
            var hand = HandManager.Instance;
            if (grid == null || hand == null) return;

            // Don't compete with a resolution in flight, a rising row, or a locked board.
            if (LevelMapPanel.Instance != null && LevelMapPanel.Instance.BlocksBoard) { Cancel(); _queued = false; return; }   // home screen covers the board (2026-10-23)
            // A CARD IS UP (Settings, level card, win card ...) - no drag is tracked, remembered or committed under it. 11-16, found
            // by the monkey test: with Settings open, a drag on the board was "remembered while busy" and then COMMITTED as a real
            // move behind the card ([DragSwap] (3,2)->(3,3) swapped, 2.3 s after Settings opened). The overlay check further down
            // sat BELOW the busy-drag tracking, so it never saw those drags.
            { var cover = SurvivalManager.Instance; if (cover != null && (cover.IsOverlayPaused || cover.OutOfMovesLocked)) { Cancel(); _queued = false; _busyDown = false; _qA = _qB = null; return; } }
            // BOOSTER LESSON UP ("Tap on COMET to select it!") - the dimmed board takes no moves (11-16 Spencer's shot: a word made
            // behind the dim). The lesson switches HandManager.IsInteractable off, but every finished move switches it back on, and a
            // drag made in between was remembered and committed. The lesson's own taps go through the booster aim, not through here.
            if (BoosterIntro.Running || TutorialBeats.Pending) { Cancel(); _queued = false; _busyDown = false; _qA = _qB = null; return; }   // 11-17: + the moment before a lesson appears
            if (PreBoosters.BlocksBoard) { Cancel(); _queued = false; _busyDown = false; _qA = _qB = null; return; }   // pre-level power-ups still to drop in (11-16)
            bool busy = (MatchController.Instance != null && MatchController.Instance.IsProcessing) || !hand.IsInteractable || BoosterManager.CascadeBusy;   // 11-17: a booster's fall + cascade counts as busy
            // REMEMBER A DRAG MADE WHILE BUSY (2026-10-23 Spencer: "when i try to click to move another tile it feels like its stuck and
            // its waiting for something to complete" -> option 1). The board still can't resolve two things at once, but a swap
            // dragged during a pop / fall is no longer thrown away: it's remembered (the TILES, which may still be moving) and
            // committed the moment the board settles.
            if (busy) { TrackBusyDrag(grid); return; }
            if (_queued) { CommitQueued(grid, hand); return; }
            // still holding a drag that began while busy -> hand it to the normal tracker as if it started now
            if (_busyDown && _qA != null && WDInput.GetMouseButton(0))
            {
                _busyDown = false; _path.Clear(); _abortedSwapSelection = false; _didHighlight = false;
                _anchor = new Vector2Int(_qA.Col, _qA.Row); _path.Add(_anchor); _active = true; _qA = _qB = null;
            }
            else _busyDown = false;
            // A booster is aiming (Free Swap's two taps, Mallet's one): taps belong to the booster, not to a swipe/drag trace —
            // a 1-tile trace selects then deselects the tile and would wipe Free Swap's first pick. 2026-10-23.
            if (BoosterManager.Instance != null && BoosterManager.Instance.AimMode) { Cancel(); return; }

            // ── NEVER RUN WHILE AN OVERLAY IS UP. 2026-10-19 ─────────────────────────
            // Spencer cleared a level and the Stage Clear modal froze. debug_log showed the
            // modal SHOWING, then three taps landing as "[Swipe] too short — 1 cells" with no
            // dismiss. The modal's whole backdrop is a tap button (overlayTapBtn.onClick ->
            // OnContinuePressed), so board input must stand down while it is up — this
            // component was polling raw Input every frame regardless of what was on screen.
            // HandManager.IsInteractable stays TRUE during the modal, so it was not enough.
            // ⚠️ DO NOT gate this on StageClearModal/LevelIntroModal.IsShowing. Those read
            // `_canvas.gameObject.activeSelf`, and SetCanvasVisible(false) deliberately keeps
            // the GameObject ACTIVE (it only flips Canvas.enabled + the GraphicRaycaster) — so
            // IsShowing is TRUE FOREVER once a modal has been shown once. Using it here killed
            // swiping permanently after the first level-clear. 2026-10-19.
            // IsOverlayPaused is the real "a modal owns the screen" flag: StageClearModal.Show
            // sets it and FinalizeDismiss clears it.
            var sm = SurvivalManager.Instance;
            if (sm != null && sm.IsOverlayPaused) { Cancel(); return; }

            // THE LEVEL IS WON — STOP TAKING INPUT. 2026-10-19 Spencer: "you shouldn't be able
            // to score more points". MEASURED: [Stage] CLEARED fires ~100 frames before the
            // clear modal appears, so there was a ~1.7s window where a beaten level was still
            // fully playable and still banking score. Nothing should land in that gap.
            if (SurvivalManager.AwaitingNextLevel) { Cancel(); return; }

            bool down = WDInput.GetMouseButtonDown(0);
            bool held = WDInput.GetMouseButton(0);
            bool up   = WDInput.GetMouseButtonUp(0);
            Vector3 screenPos = WDInput.mousePosition;

            if (WDInput.touchCount > 0)
            {
                Touch t = WDInput.GetTouch(0);
                screenPos = t.position;
                down = t.phase == TouchPhase.Began;
                held = t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary || down;
                up   = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
            }

            if (down)
            {
                _path.Clear();
                _abortedSwapSelection = false;
                _didHighlight = false;
                Vector2Int c = CellUnder(screenPos, grid);
                if (c.x >= 0 && !TutorialBeats.AllowsCell(c)) return;   // lesson up: the dimmed tiles don't answer (11-16)
                if (c.x >= 0) { _anchor = c; _path.Add(c); _active = true; PressGlow(grid.GetTile(c.x, c.y)); }
                _downAt = Time.unscaledTime; _lastScreen = screenPos;
                return;
            }

            if (_active && held)
            {
                _lastScreen = screenPos;
                Vector2Int cur = CellUnder(screenPos, grid);
                if (cur.x >= 0) RebuildPath(cur, grid, hand);
                return;
            }

            if (_active && up)
            {
                PressGlow(null);
                ClearHighlight(grid);
                TryCommit();
                Cancel();
            }
        }

        /// <summary>Recompute the WHOLE path from the anchor cell to wherever the finger is
        /// now, rather than appending cell-by-cell.
        ///
        /// 2026-10-19 — the append approach had two bugs that both produced "highlight shows,
        /// word never primes":
        ///   1. SKIPPED CELLS. Input is sampled once per frame; a quick drag crosses two cells
        ///      in one frame, leaving a step of 2 that BuildExplicitMatch rejects outright.
        ///   2. WOBBLE WAS FATAL. The step was measured against the LAST ADDED cell, so a
        ///      single off-line sample was dropped and every later cell was then 2 steps from
        ///      the last one — the path stalled at 2-3 cells and could never reach 4.
        /// Rebuilding from the anchor is immune to both: it only asks whether the anchor and
        /// the current cell are collinear, and fills in everything between them.</summary>
        private void RebuildPath(Vector2Int cur, GridManager grid, HandManager hand)
        {
            int dx = cur.x - _anchor.x;
            int dy = cur.y - _anchor.y;

            // Must be collinear with the anchor. Horizontal or vertical only unless diagonals
            // are switched on. If the finger strays off-axis we keep the last good path rather
            // than destroying it.
            if (RulesEngine.SWIPE_ALLOW_DIAGONAL)
            {
                if (dx != 0 && dy != 0 && Mathf.Abs(dx) != Mathf.Abs(dy)) return;
            }
            else if (dx != 0 && dy != 0)
            {
                // 11-18 (Spencer: "the drag over is so finnicky ... meaning to drag over words ... its switching just two tiles"): a
                // finger that drifted ONE row / column off the line used to freeze the trace at its last good length - often 2
                // tiles - and letting go there is a swap. A drift of one tile on a trace 2+ tiles long now snaps back onto the line.
                if (!DRIFT_SNAP) return;
                if (Mathf.Abs(dy) == 1 && Mathf.Abs(dx) >= 2) dy = 0;
                else if (Mathf.Abs(dx) == 1 && Mathf.Abs(dy) >= 2) dx = 0;
                else return;
            }

            int steps = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
            int sx = (dx == 0) ? 0 : (dx > 0 ? 1 : -1);
            int sy = (dy == 0) ? 0 : (dy > 0 ? 1 : -1);

            var next = new List<Vector2Int>(steps + 1);
            for (int i = 0; i <= steps; i++)
                next.Add(new Vector2Int(_anchor.x + sx * i, _anchor.y + sy * i));

            if (next.Count == _path.Count && (next.Count == 0 || next[next.Count - 1] == _path[_path.Count - 1]))
                return;   // unchanged

            ClearHighlight(grid);            // only touches tiles WE lit
            _path.Clear();
            _path.AddRange(next);

            if (_path.Count >= 3) HapticsManager.SelectTick();   // 11-17: a tick per tile once the trace is past a swap's two cells
            if (_path.Count >= 2)
            {
                PressGlow(null);
                // Only light the trace once this is genuinely a swipe. A 1-cell path is a TAP,
                // and HandManager has already lit that tile as the swap source — calling
                // SetEditSelected(false) on it during cleanup is what was wiping the cyan
                // selection outline the instant you clicked a tile. 2026-10-19 Spencer.
                Highlight(grid, true);
                _didHighlight = true;
                // Real word under the finger? Light it in the about-to-pop face so the player knows to let go.
                string _rej;
                bool valid = _path.Count >= RulesEngine.SWIPE_MIN_LENGTH && RulesEngine.Instance != null
                             && RulesEngine.Instance.BuildExplicitMatch(_path, out _rej) != null;
                for (int i = 0; i < _path.Count; i++) { var vt = grid.GetTile(_path[i].x, _path[i].y); if (vt == null) continue; vt.SetSwipeValidPreview(valid && SWIPE_STYLE == 0); if (SWIPE_STYLE == 2) vt.SetSwipeLit(valid ? 2 : 1); if (!_litTiles.Contains(vt)) _litTiles.Add(vt); }
                ShowBand(grid, SWIPE_STYLE == 1, valid);
                IsSwiping = true;
                if (!_abortedSwapSelection)
                {
                    hand.AbortPendingSwapSelection();
                    _abortedSwapSelection = true;
                }
            }
        }

        private static Vector2Int CellUnder(Vector3 screenPos, GridManager grid)
        {
            Camera cam = Camera.main;
            if (cam == null) return new Vector2Int(-1, -1);
            Vector3 world = cam.ScreenToWorldPoint(screenPos);
            world.z = 0f;
            return grid.WorldToCell(world);
        }

        // THE TILES WE LIT, not the cells (2026-10-23 Spencer, 4 reports: "a bunch of letters just turned into gems ... always
        // after the letters have just fallen into their new place"; every one followed "[Swipe] too short — 1 cells"). The trace
        // lit tiles BY CELL and cleared BY CELL; a drag that started while letters were still landing lit tiles that then fell
        // out of those cells, so the clear hit whatever had moved in and the lit ones kept the gold "real word" preview face
        // forever (whole rows of them). Clearing now walks the remembered Tile objects.
        private readonly List<Tile> _litTiles = new List<Tile>();
        // 12-02 SWIPE GLOW (Spencer: "i wonder if the gameplay would look better if swiping a word instead of turning the sprite green it
        // would just light up the tiles as you swipe"; mocks Screenshots/swipe_highlight_MOCK.png + _v2; a green band was mocked and he
        // said "i doubt i will like the green band but just a glow + lift would probably look nice"). The tiles keep their own faces
        // while you swipe (a gold gem stays a gold gem, the letters stay navy) and lift as before; a soft halo of light hugs the traced
        // letters - warm white while you are still spelling, GREEN and stronger once it is a real word (the "let go now" signal the
        // green tiles used to give). The halo is one soft frame drawn over the board (order 58, under the FX layer); nothing is put
        // behind the tiles, so no tile's draw order changes. SWIPE_BAND false = the old green tiles.
        // SWIPE_STYLE: 0 = the old green tiles, 1 = this halo (he: "hard to see and looks a bit odd"), 2 = each tile lights up itself
        // (Tile.SetSwipeLit) - the current look.
        public static int SWIPE_STYLE = 2;
        public static float BAND_PAD = 0.0f, GLOW_WIDTH_PX = 15f;   // first film: the halo was a thin line a whole gap away from the word - now a wide soft band right on the tiles' edge   // how far the halo's bright line stands off the tiles (cells); its softness in the 96 px sprite
        public static Color GLOW_SPELL = new Color(1f, 0.96f, 0.82f, 0.7f), GLOW_VALID = new Color(0.5f, 1.7f, 0.4f, 1f);   // second film: the white washed the letters out - a rim of light, not a fill   // HDR: it is added as light
        private SpriteRenderer _band; private static Sprite s_bandSprite; private static Material s_bandMat;
        private static Sprite BandSprite()
        {
            if (s_bandSprite != null) return s_bandSprite;
            const int N = 96; float R = 30f, inset = 12f; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {   // distance from a rounded-square LINE set `inset` px inside the texture; brightness falls off softly either side of it
                float h = N * 0.5f - inset, qx = Mathf.Abs(x + 0.5f - N * 0.5f) - (h - R * 0.6f), qy = Mathf.Abs(y + 0.5f - N * 0.5f) - (h - R * 0.6f);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - R * 0.6f;
                float a = Mathf.Exp(-(d * d) / (2f * (GLOW_WIDTH_PX * 0.5f) * (GLOW_WIDTH_PX * 0.5f)));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            s_bandSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 96f, 0, SpriteMeshType.FullRect, new Vector4(40f, 40f, 40f, 40f));
            return s_bandSprite;
        }
        private void ShowBand(GridManager grid, bool on, bool valid)
        {
            Tile a = on && grid != null && _path.Count >= 2 ? grid.GetTile(_path[0].x, _path[0].y) : null;
            if (a == null) { if (_band != null) _band.enabled = false; return; }
            if (_band == null)
            {
                var go = new GameObject("SwipeWordGlow"); go.transform.SetParent(transform, false);
                _band = go.AddComponent<SpriteRenderer>(); _band.sprite = BandSprite(); _band.drawMode = SpriteDrawMode.Sliced;
                if (s_bandMat == null) { var sh = Shader.Find("WordDrop/AdditiveSprite"); if (sh != null) s_bandMat = new Material(sh); }
                if (s_bandMat != null) _band.sharedMaterial = s_bandMat;   // light, not paint
            }
            float cell = grid.CellSize, unit = 40f / 96f;   // the sliced corner's size in world units at scale 1
            float pad = cell * BAND_PAD + (12f / 96f) - cell * 0.02f;   // the bright line lands on the tiles' outer edge
            Vector3 pa = grid.CellToWorld(_path[0].x, _path[0].y), pb = grid.CellToWorld(_path[_path.Count - 1].x, _path[_path.Count - 1].y), mid = (pa + pb) * 0.5f;
            _band.size = new Vector2(Mathf.Max(unit * 2f, Mathf.Abs(pb.x - pa.x) + cell + pad * 2f), Mathf.Max(unit * 2f, Mathf.Abs(pb.y - pa.y) + cell + pad * 2f));
            _band.transform.position = new Vector3(mid.x, mid.y, a.transform.position.z - 0.5f);
            bool was = _band.enabled, wasValid = _bandValid; _band.enabled = true; _bandValid = valid;
            _band.color = valid ? GLOW_VALID : GLOW_SPELL;
            _band.sortingLayerID = a.FaceSortingLayerID; _band.sortingOrder = 58;
            if (!was || (valid && !wasValid)) _band.transform.localScale = Vector3.one * (valid ? 1.10f : 1.04f);   // a small pulse as it arrives / turns green
        }
        private bool _bandValid;
        private void LateUpdate()
        {
            if (_band == null || !_band.enabled) return;
            if (_band.transform.localScale.x > 1.001f) _band.transform.localScale = Vector3.one * Mathf.MoveTowards(_band.transform.localScale.x, 1f, Time.unscaledDeltaTime * 0.9f);
            if (_bandValid) { var c = GLOW_VALID; c.a = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 9f); _band.color = c; }   // the valid halo breathes
            if (!IsSwiping && _litTiles.Count == 0) _band.enabled = false;   // never left on the board
        }
        private void Highlight(GridManager grid, bool on)
        {
            if (!on)
            {
                foreach (var lt in _litTiles) { if (lt == null) continue; lt.SetEditSelected(false); lt.SetSwipeValidPreview(false); lt.SetSwipeLit(0); }
                _litTiles.Clear();
                ShowBand(grid, false, false);
                return;
            }
            for (int i = 0; i < _path.Count; i++)
            {
                var t = grid.GetTile(_path[i].x, _path[i].y);
                if (t == null) continue;
                if (t.IsStone) continue;   // crates never light up or lift
                t.SetEditSelected(true, false, Tile.SWIPE_LIFT_SCALE);
                if (!_litTiles.Contains(t)) _litTiles.Add(t);
            }
        }

        /// <summary>Clear ONLY a trace this component actually lit. Never touches a tile that
        /// HandManager lit as a swap source.</summary>
        private void ClearHighlight(GridManager grid)
        {
            if (!_didHighlight || grid == null) return;
            Highlight(grid, false);
            _didHighlight = false;
        }

        private void TryCommit()
        {
            var rules = RulesEngine.Instance;
            var hand  = HandManager.Instance;
            if (rules == null || hand == null) return;
            // 11-18 DIAG (Spencer: "the dragging problem is worse now" - no log of what the gesture was judged as). One line per
            // release: tiles in the trace, how far the finger got, how long it took. TEMP - strip once dragging is settled.
            WDLog.Log($"[SwipeDiag] release: {_path.Count} tile(s) from ({_anchor.x},{_anchor.y}) to ({(_path.Count > 0 ? _path[_path.Count - 1].x : -1)},{(_path.Count > 0 ? _path[_path.Count - 1].y : -1)}), reach {ReachCells():F2} tiles, {(Time.unscaledTime - _downAt) * 1000f:F0} ms");
            // TWO CELLS = A SWAP (drag a tile onto its neighbour). Decided on release, so a word
            // swipe passing through its 2nd cell is never mistaken for one. Two-letter words
            // don't exist in this game, so nothing is lost. 2026-10-20 Spencer.
            if (_path.Count == 2)
            {
                hand.CommitDragSwap(_path[0], _path[1]);
                return;
            }
            // 11-17 FLICK = SWAP (Spencer's first phone build: "swapping tiles is getting confused all the time with swiping making it
            // almost unplayable"). With a mouse a drag stops on the neighbour; a FINGER flick carries on into the 3rd or 4th tile
            // (a tile is ~8 mm wide on the phone), and anything over 2 cells was judged as a word swipe -> "not a word". Now a short
            // trace that does NOT spell a word is what it almost always is: a swap of the first tile with the neighbour the finger
            // went to. A real word still claims; a long wrong trace (5+ tiles) still gets the "not a word" shake.
            // 11-18: a short non-word trace is only a swap when it LOOKS like one - 3 tiles, and the finger either never reached the
            // third tile's middle or the whole gesture was a quick flick. A trace that went deliberately across 3-4 letters is a
            // word being tested: if it is not a word, nothing swaps (it gets the normal "not a word" answer below).
            // 11-18 later (Spencer, on the PHONE: "the dragging problem is worse now"): the first version only let a QUICK gesture be
            // a swap under 0.16 s, so an ordinary finger swap that slid into the third tile (the very thing 11-17 fixed, and he
            // confirmed on the phone) was judged a word again; and when its swap made nothing it "let go" with no bounce, which
            // reads as the game ignoring the finger. Now: anything under FLICK_FAST (0.30 s) across up to 4 tiles is a swap - a
            // word being TESTED is traced slower than that - and a slower trace is a swap only if it is 3 tiles and barely
            // entered the third. A swap-shaped gesture always goes to the swap (bounces if it makes nothing, like any swap).
            float held = Time.unscaledTime - _downAt;
            bool looksLikeSwap = held < FLICK_FAST || (_path.Count == 3 && ReachCells() < FLICK_MAX_REACH);
            if (FLICK_SWAP && _path.Count >= 3 && _path.Count <= FLICK_MAX_CELLS && (!FLICK_NEEDS_SWAP_SHAPE || looksLikeSwap))
            {
                string frj;
                bool word = _path.Count >= RulesEngine.SWIPE_MIN_LENGTH && rules.BuildExplicitMatch(_path, out frj) != null;
                if (!word)
                {
                    // 11-18 (Spencer: "when you click and drag and it doesnt make a word the first two letters will still try to swap
                    // and fail"): the short trace became a swap of its first two tiles even when that swap makes nothing, so a
                    // missed swipe ALSO played the no-word bounce. Now it only becomes the swap when the swap would work (it
                    // makes a word, or joins two power-ups); otherwise the trace just lets go, with nothing moving.
                    var ca = rules.GetCell(_path[0].x, _path[0].y); var cb = rules.GetCell(_path[1].x, _path[1].y);
                    bool combo = ca != null && cb != null && ca.SpecialKind != RulesEngine.SPECIAL_NONE && cb.SpecialKind != RulesEngine.SPECIAL_NONE;
                    bool works = combo || rules.WordsIfSwapped(_path[0], _path[1]).Count > 0;
                    if (!FLICK_ONLY_IF_WORD || works)
                    {
                        WDLog.Log($"[Swipe] {_path.Count}-cell trace is not a word - treated as a swap ({_path[0].x},{_path[0].y})->({_path[1].x},{_path[1].y})");
                        hand.CommitDragSwap(_path[0], _path[1]);
                    }
                    else
                    {
                        WDLog.Log($"[Swipe] {_path.Count}-cell trace is not a word and its first swap makes nothing - let go");
                        if (_path.Count == 3 && rules.IsShortRealWord(_path)) TutorialBeats.OnShortWord(_path);   // 11-25: it IS a word, just too short - say so
                    }
                    return;
                }
            }
            // Was a SILENT return — no log, no sound, no feedback of any kind. A refusal the
            // player cannot perceive reads as the feature being broken, which is exactly how it
            // landed. 2026-10-19.
            // Tutorial beat up: drags (2 cells, above) still go through and AllowSwap filters them; only
            // word swipes wait. v1 gated this whole Update, which killed drag-to-swap — Spencer couldn't
            // slide the taught tile. 2026-10-23.
            if (TutorialBeats.BlocksInput && !TutorialBeats.AllowSwipe(_path))
            {
                WDLog.Log("[Swipe] word swipe ignored — tutorial beat up");
                var gg = GridManager.Instance;
                if (gg != null) for (int i = 0; i < _path.Count; i++) gg.GetTile(_path[i].x, _path[i].y)?.ShakeNo();
                return;
            }
            if (_path.Count <= 1) return;   // a TAP, not a swipe — no log, no click (2026-10-23 Spencer: "remove ... that click sound")
            if (_path.Count < RulesEngine.SWIPE_MIN_LENGTH)
            {
                WDLog.Log($"[Swipe] too short — {_path.Count} cells, need {RulesEngine.SWIPE_MIN_LENGTH}");
                GameAudio.Instance?.PlayButtonClick();
                if (_path.Count == 3 && rules.IsShortRealWord(_path)) TutorialBeats.OnShortWord(_path);   // 11-25: a real 3-letter word - say why nothing happened
                return;
            }

            // DIAGNOSTIC 2026-10-19: dump the exact cells and letters the path resolved to,
            // so a reject can be told apart from a grid/rules coordinate mismatch.
            var dbg = new System.Text.StringBuilder();
            for (int i = 0; i < _path.Count; i++)
            {
                var rc = rules.GetCell(_path[i].x, _path[i].y);
                var tl = GridManager.Instance != null ? GridManager.Instance.GetTile(_path[i].x, _path[i].y) : null;
                dbg.Append($"({_path[i].x},{_path[i].y})rules={(rc != null ? rc.Letter.ToString() : "-")}" +
                           $"/tile={(tl != null ? tl.Letter.ToString() : "-")} ");
            }
            WDLog.Log($"[Swipe] path: {dbg}");

            string reject;
            RulesWordMatch match = rules.BuildExplicitMatch(_path, out reject);
            if (match == null)
            {
                WDLog.Log($"[Swipe] rejected ({reject}) — {_path.Count} cells");
                if (GameAudio.Instance != null && GameAudio.Instance.HasKit("swipe_reject")) GameAudio.Instance.PlayKit("swipe_reject"); else GameAudio.Instance?.PlayButtonClick();   // 11-07 Spencer's pick: Squeeze Tight C1 (was a plain button click)
                // Not a word: the traced letters shake "no" (2026-10-20) — a refusal the player can SEE.
                var g = GridManager.Instance;
                if (g != null) for (int i = 0; i < _path.Count; i++) g.GetTile(_path[i].x, _path[i].y)?.ShakeNo();
                // 12-01: a real word refused because it runs through only SOME of the lock letters must say why (wording = placeholder, Spencer to approve)
                if (reject == "locked letters" && g != null && _path.Count > 0) { var mid = g.GetTile(_path[_path.Count / 2].x, _path[_path.Count / 2].y); BonusPopup.Instance?.Show("Use ALL the frozen letters!", new Color(0.75f, 0.92f, 1f, 1f), mid != null ? mid.transform.position + Vector3.up * 0.9f : Vector3.zero, 0.8f); }
                return;
            }

            HandManager.MarkPlayerWordComing();   // QUICK_POP: the swiped word is the player's own (short read hold)
            bool ok = hand.CommitSwipedWord(match);
            if (ok) TutorialBeats.OnSwipeCommitted();
            WDLog.Log($"[Swipe] '{match.Word}' {(ok ? "ARMED" : "refused by registry")} " +
                      $"({match.Cells.Count} cells, {match.Direction}, {match.Score} pts)");
        }

        // PRESS GLOW (2026-10-23 Spencer: "have the tile light up with a faint glow when you are pushing down on it", Royal Match):
        // a soft white bloom on the pressed tile until the finger lifts or the drag turns into a swap / swipe trace.
        public static Color PRESS_GLOW = new Color(1.25f, 1.25f, 1.3f, 1f);
        public static float PRESS_GLOW_ALPHA = 0.45f;
        private Tile _pressed;
        private void PressGlow(Tile t)
        {
            if (_pressed != null && _pressed != t && !_pressed.HasPrimedGlow) _pressed.ClearBloomGlow();
            _pressed = t;
            if (t != null && !t.IsStone && !t.HasPrimedGlow) t.SetBloomGlow(PRESS_GLOW, PRESS_GLOW_ALPHA, forceDesktop: true);
        }

        public static bool  FLICK_SWAP = true;       // 11-17: a short non-word trace = a swap of its first two tiles (false = old: judged as a swipe)
        public static int   FLICK_MAX_CELLS = 4;
        public static bool  FLICK_NEEDS_SWAP_SHAPE = true, DRIFT_SNAP = true;   // 11-18
        public static float FLICK_MAX_REACH = 1.9f;   // tiles from the first tile's centre (the third tile's centre is 2.0)
        public static float FLICK_FAST = 0.30f;       // seconds: quicker than this is a swap flick however far it got (was 0.16)
        private float _downAt; private Vector3 _lastScreen;
        /// <summary>How far the finger is from the first tile's centre, in tiles.</summary>
        private float ReachCells()
        {
            var grid = GridManager.Instance; var cam = Camera.main; if (grid == null || cam == null || _path.Count == 0) return 99f;
            Vector3 w = cam.ScreenToWorldPoint(_lastScreen); w.z = 0f;
            Vector3 a = grid.CellToWorld(_anchor.x, _anchor.y); a.z = 0f;
            float pitch = Mathf.Abs(grid.CellToWorld(1, 0).x - grid.CellToWorld(0, 0).x); if (pitch < 1e-4f) return 99f;
            return Vector3.Distance(w, a) / pitch;
        }
        public static bool  FLICK_ONLY_IF_WORD = false;   // 11-18: false = the 11-17 rule (always try the swap, bounce if it makes nothing)
        public static bool  QUEUE_BUSY_SWAPS = true;
        public static float QUEUE_MAX_WAIT = 3f;   // a remembered swap older than this is dropped
        private bool _queued, _busyDown;
        private Tile _qA, _qB;
        private float _queuedAt;
        private void TrackBusyDrag(GridManager grid)
        {
            if (!QUEUE_BUSY_SWAPS || SurvivalManager.AwaitingNextLevel) { Cancel(); _busyDown = false; return; }
            bool down = WDInput.GetMouseButtonDown(0), held = WDInput.GetMouseButton(0), up = WDInput.GetMouseButtonUp(0);
            Vector3 sp = WDInput.mousePosition;
            if (WDInput.touchCount > 0)
            {
                var tc = WDInput.GetTouch(0); sp = tc.position;
                down = tc.phase == TouchPhase.Began; held = tc.phase == TouchPhase.Moved || tc.phase == TouchPhase.Stationary || down;
                up = tc.phase == TouchPhase.Ended || tc.phase == TouchPhase.Canceled;
            }
            if (down)
            {
                var c = CellUnder(sp, grid);
                _qA = c.x >= 0 ? grid.GetTile(c.x, c.y) : null; _qB = null; _busyDown = _qA != null; _queued = false;
                PressGlow(_qA);
                return;
            }
            if (!_busyDown || _qA == null) return;
            if (held)
            {
                var c = CellUnder(sp, grid);
                var under = c.x >= 0 ? grid.GetTile(c.x, c.y) : null;
                bool touching = under != null && under != _qA && Mathf.Abs(under.Col - _qA.Col) + Mathf.Abs(under.Row - _qA.Row) == 1;
                _qB = touching ? under : (under == _qA ? null : _qB);
                return;
            }
            if (up)
            {
                _busyDown = false;
                if (_qB != null) { _queued = true; _queuedAt = Time.unscaledTime; WDLog.Log($"[Swipe] swap remembered while the board is busy: ({_qA.Col},{_qA.Row})->({_qB.Col},{_qB.Row})"); }
                else PressGlow(null);
            }
        }
        /// <summary>Forget any drag remembered while the board was busy (2026-10-30: a shuffle re-letters the SAME tiles, so a
        /// drag made during it would commit on letters the player never chose - Spencer: "it interupted while i was trying to make
        /// a move"). BoardShuffle calls this when it starts and when it ends.</summary>
        public void DropRemembered()
        {
            _queued = false; _busyDown = false; _qA = _qB = null;
            PressGlow(null);
            Cancel();
        }
        private void CommitQueued(GridManager grid, HandManager hand)
        {
            _queued = false;
            var a = _qA; var b = _qB; _qA = _qB = null;
            PressGlow(null);
            if (a == null || b == null || Time.unscaledTime - _queuedAt > QUEUE_MAX_WAIT || SurvivalManager.AwaitingNextLevel) return;
            if (Mathf.Abs(a.Col - b.Col) + Mathf.Abs(a.Row - b.Row) != 1 || grid.GetTile(a.Col, a.Row) != a || grid.GetTile(b.Col, b.Row) != b)
            { WDLog.Log("[Swipe] remembered swap dropped — the tiles moved apart"); return; }
            WDLog.Log($"[Swipe] remembered swap committed: ({a.Col},{a.Row})->({b.Col},{b.Row})");
            hand.CommitDragSwap(new Vector2Int(a.Col, a.Row), new Vector2Int(b.Col, b.Row));
        }

        private void Cancel()
        {
            PressGlow(null);
            if (_active) ClearHighlight(GridManager.Instance);
            _path.Clear();
            _active = false;
            IsSwiping = false;
        }
    }
}
