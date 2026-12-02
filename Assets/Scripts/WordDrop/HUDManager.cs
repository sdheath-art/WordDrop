using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

namespace WordDrop
{
    /// <summary>
    /// HUD Manager for the Scrabble-drop game (Job 10 rewrite).
    ///
    /// Layout (top bar):
    ///   LEFT:   P1 score  (green)
    ///   CENTER: Turn N/40 + Swaps: N below
    ///   RIGHT:  AI score  (orange)
    ///   FAR-LEFT edge: Reset button (small)
    ///
    /// Word-found overlay: brief popup in the middle of the screen.
    /// No combo pill. No target word blanks. No round label.
    ///
    /// Built entirely in Awake() so it's ready before SceneBootstrap.Start() runs.
    /// </summary>
    public class HUDManager : MonoBehaviour
    {
        public static HUDManager Instance { get; private set; }

        // ── Canvas / Panel ────────────────────────────────────────────────────────

        private Canvas _canvas;

        // ── Score labels ──────────────────────────────────────────────────────────

        private TextMeshProUGUI _playerScoreText;   // "P1:" label (static)
        private TextMeshProUGUI _playerScoreNum;    // number only (animated)

        // ── SCORE HUD (2026-09-08 Spencer) ──────────────────────────────────────────
        // The swap pivot went score-based endless, but the HUD still showed a LEVEL-game
        // TARGET panel driven by a fake LongWord goal of 999999 — a target that can never
        // be reached, sitting where the score should be. Meanwhile the score was being
        // fully calculated and never shown, so the whole risk/reward curve on detonation
        // (2x / 6x / 13x / 20x / 27x by web size) was invisible. A bet you cannot see is
        // not a bet.
        // ScoreHudMode repurposes the TARGET panel as SCORE. The objective stays alive
        // underneath so CurrentExplosionCounts and the fly-up plumbing keep working — and
        // because the fly-up aims at the objective icon, which lives in this panel, the
        // detonated letters now fly INTO the score. Which is where they should land.
        public static bool ScoreHudMode => SurvivalManager.ScoreRunMode;  // one source of truth
        private TextMeshProUGUI _scorePanelNum;     // score shown in the (repurposed) TARGET panel
        private Coroutine _scoreCountUp;
        private int       _scoreTarget;      // where the running count-up is headed
        // Letters land ~0.07s apart. A count-up must finish INSIDE that gap or the jumps
        // stack up and the last one trails past the final impact sound. Each hit resolves
        // with its own thud; the drama comes from the punch and the shake, not from a long
        // roll that outlives the audio. 2026-09-09 Spencer.
        private float _scoreShown;           // what the label currently reads
        private float _scoreTickAt;          // last tick sound

        /// <summary>The single rolling counter. Runs while the shown value is behind the
        /// target and exits when it catches up; new points just move the target, so the
        /// roll is never restarted mid-flight.</summary>
        /// <summary>Master switch for showing "score / target" instead of a bare score.</summary>
        public static bool SHOW_SCORE_TARGET = true;

        /// <summary>Formats the score readout. With SHOW_SCORE_TARGET on and a stage running,
        /// renders "score/needed" where `needed` is the ABSOLUTE PlayerScore that clears the
        /// current stage — not the stage delta. Keeping the left number as the running total
        /// preserves the climbing-score payoff the chase animation exists for, while still
        /// answering "how much further". Falls back to a bare number outside survival, or when
        /// no stage target applies. 2026-10-19 Spencer.</summary>
        private int _shownStageIdx  = -1;
        private int _shownAbsTarget = 0;

        private string ScoreLabel(int shown)
        {
            // CRATE LEVELS (full board): the panel tracks crates broken, not points.
            var smC = SurvivalManager.Instance;
            if (smC != null && (LevelRules.GoalsActiveFor(smC.CurrentStageIndex) || (SurvivalManager.AwaitingNextLevel && LevelRules.Goals.Count > 0 && SurvivalManager.FullBoardActive)))
                return GoalsOnHud ? "" : LevelRules.GoalsHudText();   // goal pictures carry the count — no "0/11" behind them
            if (!SHOW_SCORE_TARGET) return shown.ToString("N0");
            var sm = SurvivalManager.Instance;
            if (!SurvivalManager.IsSurvivalMode || sm == null) return shown.ToString("N0");
            int delta = sm.CurrentStageTarget;
            if (delta <= 0) return shown.ToString("N0");

            // LATCH THE TARGET. 2026-10-19 Spencer: "when you achieve the goal all of a sudden
            // the /number changes... it shouldn't change until you go onto the next level."
            // AdvanceToNextStage() bumps _currentStageIndex AND _stageStartScore the instant
            // the stage clears — before the StageClearModal has even shown — so reading the
            // target live made it jump under the player mid-celebration. Hold the old number
            // until the clear overlay is dismissed and the next stage is actually in play.
            // PROGRESS WITHIN THIS LEVEL, not the running total. 2026-10-19 Spencer:
            // "im starting off the next level with 1490 without doing anything." It was not a
            // bug — the left number was PlayerScore (which carries across levels) and the right
            // was the absolute total needed. That reads as starting a level part-finished. A
            // level counter should start at zero, so show CurrentStageScore / CurrentStageTarget.
            // 2026-10-21: latch on AwaitingNextLevel (the cleared level's celebration), NOT IsOverlayPaused — the home
            // screen and level card are overlays too, so the old 100% stayed latched straight into the next level.
            if (_shownStageIdx != sm.CurrentStageIndex && !SurvivalManager.AwaitingNextLevel)
            {
                _shownAbsTarget = delta;                 // this level's own target
                _shownStageIdx  = sm.CurrentStageIndex;
            }
            else if (_shownStageIdx < 0)
            {
                _shownAbsTarget = delta;
                _shownStageIdx  = sm.CurrentStageIndex;
            }

            if (_shownAbsTarget <= 0) return shown.ToString("N0");

            // A LEVEL YOU HAVE BEATEN READS AS FINISHED. 2026-10-19 Spencer.
            // AdvanceToNextStage resets _stageStartScore the moment the target is crossed, so
            // CurrentStageScore drops to ~0 while the player is still looking at the level they
            // just won — the counter appeared to reset mid-level and start climbing again. It
            // should PIN at full until the next level actually begins. The clearing cascade can
            // also keep scoring after the target is crossed; that score belongs to the level
            // just cleared (SurvivalManager pins it there via _clearedThisResolution), and it
            // must never read as progress toward the next one.
            if (SurvivalManager.AwaitingNextLevel)
                return _shownAbsTarget.ToString("N0") + "/" + _shownAbsTarget.ToString("N0");

            // `shown` is the ROLLING total the count-up animation drives, so convert it to this
            // level's progress rather than reading CurrentStageScore directly — otherwise the
            // number would jump instead of rolling. Clamped to the target so an overshoot on
            // the clinching move cannot show more than 100% of a level.
            int baseline  = (ScoreManager.Instance != null ? ScoreManager.Instance.PlayerScore : shown)
                            - sm.CurrentStageScore;
            int inLevel   = Mathf.Clamp(shown - baseline, 0, _shownAbsTarget);
            return inLevel.ToString("N0") + "/" + _shownAbsTarget.ToString("N0");
        }

        /// <summary>Drop the latched stage target so the next read recomputes it. Call on run
        /// start/reset, or the previous run's target survives into the new one.</summary>
        public void ResetScoreTargetLatch() { _shownStageIdx = -1; _shownAbsTarget = 0; }

        /// <summary>A new level has been installed: show 0 / new target NOW — no roll from the old value, no waiting for
        /// the first score event to repaint. 2026-10-21 Spencer: "when you start a new level you start out with 100
        /// percent of the points already in the HUD. it should zero out before it shows the HUD". Called by
        /// LevelRules.Apply right after AwaitingNextLevel is released.</summary>
        public void SnapScoreReadoutForNewLevel()
        {
            if (_scoreCountUp != null) { StopCoroutine(_scoreCountUp); _scoreCountUp = null; }
            int total = ScoreManager.Instance != null ? ScoreManager.Instance.PlayerScore : Mathf.RoundToInt(_scoreTarget);
            _scoreTarget = total;
            _scoreShown  = total;
            ResetScoreTargetLatch();
            CollectInFlight = 0; LevelRules.CollectAwaitingFly = 0;
            BooksInFlight = 0; LevelRules.BooksAwaitingFly = 0;   // BOOKSHELF (11-03)
            SyncCollectIcon();
            if (_scorePanelNum != null)
            {
                if (!_rewardMode) _scorePanelNum.text = ScoreLabel(total);
                _scorePanelNum.rectTransform.localScale = Vector3.one;
            }
        }

        public static bool SCORE_TICK_SOUND = false;   // 11-07 Spencer: "remove the score ticking sound after every pop since there isnt any score anymore"
        private IEnumerator ScoreChase()
        {
            while (_scorePanelNum != null && _scoreShown < _scoreTarget - 0.5f)
            {
                float gap = _scoreTarget - _scoreShown;
                // Speed proportional to the gap gives a natural ease-out for free; the
                // floor stops small remainders crawling.
                float speed = Mathf.Max(gap * 7f, 40f);
                _scoreShown = Mathf.MoveTowards(_scoreShown, _scoreTarget, speed * Time.unscaledDeltaTime);
                int shown = Mathf.RoundToInt(_scoreShown);
                string label = ScoreLabel(shown);
                if (_scorePanelNum.text != label)
                {
                    if (!_rewardMode) _scorePanelNum.text = label;
                    // Punch and pitch ride the GAP, so a big burst is visibly and audibly
                    // louder while it is still catching up, and calms as it lands.
                    float mag = Mathf.Clamp01(gap / 400f);
                    _scorePanelNum.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.06f, 1.34f, mag);
                    if (Time.unscaledTime - _scoreTickAt >= 0.045f)
                    {
                        _scoreTickAt = Time.unscaledTime;
                        if (SCORE_TICK_SOUND) GameAudio.Instance?.PlayScoreTick(Mathf.Lerp(1.55f, 0.95f, mag));   // 11-07 Spencer: no score on screen any more -> silent
                    }
                }
                else
                {
                    _scorePanelNum.rectTransform.localScale = Vector3.Lerp(
                        _scorePanelNum.rectTransform.localScale, Vector3.one, Time.unscaledDeltaTime * 14f);
                }
                yield return null;
            }
            _scoreShown = _scoreTarget;
            if (_scorePanelNum != null)
            {
                if (!_rewardMode) _scorePanelNum.text = ScoreLabel(Mathf.RoundToInt(_scoreShown));
                _scorePanelNum.rectTransform.localScale = Vector3.one;
            }
            _scoreCountUp = null;
        }

        /// <summary>The finale — ONE shake, sized by the whole burst, fired on the last
        /// letter to land. Separate from the per-impact count-up so it cannot stack.</summary>
        public void PlayScoreSlam(int burstTotal)
        {
            // 2026-09-09 Spencer: "the screen shake is often occuring when the tiles hit the
            // score rather than when an explosion happens." Correct — the shake belongs to the
            // IMPACT, not to the accounting that follows it. The letters landing on the counter
            // are a quiet bookkeeping beat; shaking there celebrates the wrong moment.
            // The detonation now owns the shake (HandManager, Exploding step), sized by the
            // same score. This stays as the score-side hook in case a purely HUD-side punch is
            // ever wanted, but it deliberately does nothing to the board.
            _ = burstTotal;
        }
        private TextMeshProUGUI _aiScoreText;       // "AI:" label (static)
        private TextMeshProUGUI _aiScoreNum;        // number only (animated)

        // ── Turn / Swap / Rewrite counters ───────────────────────────────────────

        private TextMeshProUGUI _turnCounterText;
        // 2026-05-28: progress bar replaces text readout in survival HUD.
        private TextMeshProUGUI _stageLabelText;       // "S1", "S2", ...
        private UnityEngine.UI.Image _stageProgressFill;
        private RectTransform _stageProgressFillRT;
        private GameObject     _stageProgressBG;        // bar background (toggled off in objective mode; bar is endless-only)
        private TextMeshProUGUI _stageTargetText;     // "1,240 / 3,000" — the number you are climbing to
        private int _lastStageSeen = -1;
        private TextMeshProUGUI _swapCounterText;
        private TextMeshProUGUI _rewriteCounterText;

        // ── Level-mode HUD (Phase 9.8) ───────────────────────────────────────────
        // Level mode shows a target readout under the player score ("/50" muted
        // divider) and a MOVES counter in the right slot where the AI score used
        // to live. Solo-mode's HideAIScore() keeps the AI widgets inactive so
        // these overlay cleanly. Activated via HandleLevelStarted; deactivated
        // on null-data (abort / non-Level boot).
        private TextMeshProUGUI _levelTargetText;
        private TextMeshProUGUI _levelMovesLabelText;
        private TextMeshProUGUI _levelMovesNumText;

        // ── Coin counter (MVP P1) ────────────────────────────────────────────────
        // Reads from CoinWallet.Balance. Lives in upper-right slot shared with
        // AI/MOVES counters — Survival's HideAIScore() makes room for it.
        private TextMeshProUGUI _coinCounterText;
        private RectTransform   _coinIconRT;          // 3D coin sprite left of the counter (2026-07-29)
        /// <summary>Fallbacks only — the live values come from UIConfig so one scale there moves
        /// every coin in the game at once. 2026-07-30.</summary>
        private const float     COIN_HUD_ICON = 36f;  // in-game HUD coin icon size
        /// <summary>Used only if the camera isn't orthographic or the sprite is missing — the old
        /// hardcoded reward-coin scale (Spencer 2026-06-19).</summary>
        private const float     COIN_SCALE_FALLBACK = 1.7f;
        public static bool  CHUNKY_LEVEL_COINS = true;   // 11-18: level coins fly at the menu coin's size
        public static float CHUNKY_SETTLE_FROM = 0.70f;   // ...and shrink to the HUD icon's size over the last 30% of the flight
        private const float     REWARD_COIN_ICON = 60f; // vault-level REWARD panel coin (matches LevelMapPanel.COIN_PILL_ICON)

        // ── Top-out danger indicator (Survival) ───────────────────────────────────
        // Countdown of MOVES until the board tops out (rises × cadence). A white
        // bubble loops behind it (same "pop" language as tier-1 explosions) only when
        // imminent. Created in BuildHUD, refreshed each frame in Update().
        private TextMeshProUGUI _topOutNumText;
        private RectTransform   _movesPanelInner;
        private TextMeshProUGUI _riseSubText;      // move-limit mode: small "rise in N" under the MOVES number

        /// <summary>Move-limit mode: lay the MOVES box out as a big moves-left number over a small
        /// "rise in N" line. Built lazily the first time the HUD needs it. 2026-10-20.</summary>
        private void EnsureRiseSubText()
        {
            if (_riseSubText != null || _movesPanelInner == null || _topOutNumText == null) return;
            var go = new GameObject("RiseSubText", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_movesPanelInner, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0.30f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _riseSubText = go.GetComponent<TextMeshProUGUI>();
            _riseSubText.font = _topOutNumText.font;
            _riseSubText.alignment = TMPro.TextAlignmentOptions.Center;
            _riseSubText.enableAutoSizing = true; _riseSubText.fontSizeMin = 6f; _riseSubText.fontSizeMax = 11f;
            _riseSubText.color = new Color(1f, 1f, 1f, 0.85f);
            _riseSubText.raycastTarget = false;
            // Number keeps the top 70%.
            var nrt = _topOutNumText.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.26f); nrt.anchorMax = Vector2.one;
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;
        }

        /// <summary>A gold letter landed on the MOVES box: gold flash + punch on the number, a sparkle burst, a
        /// rising "+1 MOVE", and a chime. 2026-10-20.</summary>
        /// <summary>True while any letter is still flying to the HUD (e.g. a gold letter about to grant a move).</summary>
        public bool LettersInFlight => _flyToTargetInFlight > 0;

        /// <summary>World position of the MOVES number (bonus-blast rockets launch from here).</summary>
        public Vector3 GetMovesWorldPos(float z)
        {
            var cam = Camera.main;
            if (cam == null || _topOutNumText == null) return Vector3.zero;
            Vector3 sp = _topOutNumText.rectTransform.position;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, Mathf.Abs(cam.transform.position.z)));
            w.z = z; return w;
        }

        public void PlayMovesGained(int n)
        {
            if (_topOutNumText == null) return;
            _topOutDisplay = int.MaxValue;               // the moves readout only counts DOWN unless re-seeded
            _topOutNumText.color = HUD_RECIPE_D ? MOVES_GOLD : new Color(1f, 0.84f, 0.25f);
            AnimateScorePop(_topOutNumText.rectTransform);
            if (_movesPanelInner != null) SpawnSlotSparkleBurst(_movesPanelInner, Vector2.zero);
            GameAudio.Instance?.PlayScorePowerup();
            HapticsManager.Light();

            var go = new GameObject("MovesGainedLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_movesPanelInner != null ? _movesPanelInner : _topOutNumText.transform.parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(120f, 30f);
            rt.anchoredPosition = new Vector2(0f, 6f);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = _topOutNumText.font; t.fontSize = 16f; t.alignment = TextAlignmentOptions.Center;
            t.text = n == 1 ? "+1 MOVE" : $"+{n} MOVES";
            t.color = new Color(1f, 0.86f, 0.3f, 1f);
            t.outlineWidth = 0.25f; t.outlineColor = new Color32(70, 40, 0, 255);
            t.raycastTarget = false;
            var seq = DOTween.Sequence().SetUpdate(true);
            seq.Append(rt.DOAnchorPosY(46f, 0.9f).SetEase(Ease.OutCubic));
            seq.Join(t.DOFade(0f, 0.9f).SetEase(Ease.InQuad).SetDelay(0.35f));
            seq.OnComplete(() => { if (go != null) Destroy(go); });
        }

        /// <summary>Red punch on the MOVES number when the board-full penalty takes moves.</summary>
        public void FlashMovesPenalty()
        {
            if (_topOutNumText == null) return;
            _topOutNumText.color = HUD_RECIPE_D ? MOVES_RED : new Color(1f, 0.3f, 0.25f);
            AnimateScorePop(_topOutNumText.rectTransform);
        }
        private Image           _topOutBubble;
        private Coroutine       _topOutBubbleLoop;
        private int             _topOutLastShown = int.MinValue;
        private Sprite          _bubbleSpriteCache;
        private int             _topOutDisplay   = int.MaxValue; // monotonic-clamped value actually shown
        private int             _topOutLastStrict = -1;          // last headroom; an increase = a clear → allow the count to rise
        private const int       TOPOUT_DANGER_THRESHOLD = 4; // moves; bubble fires at/under this

        // ── Objective readout (the level's goal + progress) ───────────────────────
        private TextMeshProUGUI _objectiveText;       // fallback for objectives with no icon (Icon==None)
        private Image           _objectiveCheck;     // green check, pops in on objective complete
        private RectTransform   _objectivePanelInner; // the TARGET/SCORE panel's inner rect — the check badge clamps to its corner

        // ── In-game TARGET: objective icon + COUNT-DOWN badge (replaces the "Explode words 0/3"
        // text). Icon rebuilt only when the objective TYPE changes; badge number = RemainingCount,
        // ticking down as the player progresses; on completion the check drops onto the badge and
        // replaces the number. 2026-06-15 Spencer. ──
        private RectTransform      _hudBarRT;            // top HUD strip — dropped in on level entry
        private Vector2            _hudBarRestPos;       // captured rest anchoredPosition for the entry drop
        private bool              _hudBarRestCaptured;
        private GameObject        _objectivePanel;      // "TARGET" framed box (left)
        private GameObject        _objectiveIconHolder;
        private GameObject        _objectiveIconGO;     // the built icon (rebuilt on type change)
        private TextMeshProUGUI   _objectivePanelLabel; // "TARGET" (→ "REWARD" on vault levels)
        private int               _displayedReward;     // badge number; ticks UP toward VaultObjective.RewardCoins as coins land
        private GameObject        _objectiveBadge;      // circle behind the count / check
        private TextMeshProUGUI   _objectiveBadgeText;  // the remaining-count number
        private Objective.HudIcon _shownObjectiveIcon = (Objective.HudIcon)(-1); // sentinel → first set always builds
        private string _shownIconWord; // Word icons share HudIcon.Word but differ by spelled word (WORD/FOUR/WORDS) — track so a length change rebuilds
        private GameObject        _movesPanel;          // "MOVES" framed box (right) — hosts the top-out counter
        /// <summary>11-27: the MOVES box, for effects that fly into it (the treasure chest's moves reward).</summary>
        public RectTransform MovesPanelRT => _movesPanel != null ? _movesPanel.transform as RectTransform : null;
        private TextMeshProUGUI   _movesPanelLabel;     // relabelled "RISE IN" in a score run
        private bool _riseWarned;
        private bool _riseCountdownOwnsLabel;
        private GameObject        _levelPanel;          // "LEVEL" framed box (center) — current level = the run goal
        private TextMeshProUGUI   _levelNumText;        // current level number
        private Sprite          _checkSpriteCache;

        // ── Word-found overlay ────────────────────────────────────────────────────

        private GameObject _wordFoundOverlay;
        private TextMeshProUGUI _wordFoundText;
        private Coroutine  _wordFoundCoroutine;

        // ── Colors ────────────────────────────────────────────────────────────────

        // Colors — cohesive purple/gold/pink palette matching the game's visual identity
        private static Color PLAYER_COLOR
        {
            get { return new Color(1.00f, 0.84f, 0.42f, 1f); } // bright gold #FFD66B
        }
        private static Color AI_COLOR
        {
            get { return new Color(1.00f, 0.56f, 0.67f, 1f); } // soft pink #FF8FAA
        }
        private static Color TURN_COLOR
        {
            get { return new Color(0.94f, 0.90f, 0.84f, 1f); } // warm white #F0E6D6
        }
        private static Color TURN_WARN
        {
            get { return new Color(1.00f, 0.80f, 0.35f, 1f); } // warm amber
        }
        private static Color TURN_DANGER
        {
            get { return new Color(1.00f, 0.40f, 0.40f, 1f); } // soft red
        }
        private static readonly Color SWAP_COLOR      = new Color(0.63f, 0.53f, 0.75f, 0.8f); // light purple #A088C0
        private static readonly Color WORD_POPUP_P1   = new Color(1.00f, 0.84f, 0.42f, 1f);   // gold (match player)
        private static readonly Color WORD_POPUP_AI   = new Color(1.00f, 0.56f, 0.67f, 1f);   // pink (match AI)
        private static readonly Color BAR_BG          = new Color(0.10f, 0.27f, 0.50f, 1.0f); // 2026-06-02: deep ocean blue (was #391D78 purple) — candy-palette chrome, cohesive with cyan bg + blue board
        private static readonly Color RESET_NORMAL    = new Color(0.18f, 0.18f, 0.23f, 1f);
        private static readonly Color RESET_HIGHLIGHT = new Color(0.32f, 0.32f, 0.40f, 1f);
        private static readonly Color RESET_PRESSED   = new Color(0.10f, 0.10f, 0.14f, 1f);

        // ── Blitz mode state ──────────────────────────────────────────────────────
        private bool _isBlitzMode = false;

        // ── Unity lifecycle ───────────────────────────────────────────────────────

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildHUD();
//             WDLog.Log("[HUDManager] Awake — HUD built");
        }

        private void OnEnable()
        {
            if (LevelController.Instance != null)
            {
                LevelController.Instance.OnLevelStarted -= HandleLevelStarted;
                LevelController.Instance.OnLevelStarted += HandleLevelStarted;
            }
            CoinWallet.OnBalanceChanged -= HandleCoinBalanceChanged;
            CoinWallet.OnBalanceChanged += HandleCoinBalanceChanged;
            LevelIntroModal.OnPlayStarted -= PlayLevelEntry; // level-entry HUD/board spring-in
            LevelIntroModal.OnPlayStarted += PlayLevelEntry;
        }

        // Royal-Match / Candy-Crush "springs into place" on level entry: the top HUD bar slides down and the
        // board pops in. Fires when a level begins (LevelIntroModal PLAY). 2026-07-13 Spencer.
        public void PlayLevelEntry()
        {
            // Park EVERYTHING off-screen NOW (synchronously, this frame) so the screen is BLANK. In the map-flow the
            // map is still covering the board and about to fade — parking first means it fades into an empty screen,
            // and the map calls AnimateLevelEntryIn() once it's fully gone (LevelMapPanel.FadeMapOut). Non-map flow:
            // the intro has already exited, so park + animate right now. 2026-07-13 Spencer.
            PrepLevelEntry();
            if (LevelMapPanel.MapFlowEnabled && LevelMapPanel.Instance != null && LevelMapPanel.Instance.IsShowing)
                return;
            AnimateLevelEntryIn();
        }

        /// <summary>Park the top bar (above), the bottom HUD (below), and the board + tile holder + SWAPS (off to
        /// the right) so the level begins on a BLANK screen. Runs before the map fade. 2026-07-13 Spencer.</summary>
        public void PrepLevelEntry()
        {
            WDLog.Log($"[EntryDiag] PrepLevelEntry called (frame {Time.frameCount})");
            // Top bar → above the top edge.
            if (_hudBarRT != null)
            {
                if (!_hudBarRestCaptured) { _hudBarRestPos = _hudBarRT.anchoredPosition; _hudBarRestCaptured = true; }
                _hudBarRT.DOKill();
                _hudBarRT.localScale = Vector3.one;
                _hudBarRT.anchoredPosition = _hudBarRestPos + new Vector2(0f, HudHideOffset());
            }
            BoosterHUDSlot.Instance?.PrepBenchEntry();   // bottom HUD (panel + boosters + settings) → below
            GridManager.Instance?.PrepBoardEntry();      // board → off right
            HandManager.Instance?.PrepHandEntry();       // tile holder → off right
            BoosterHUDSlot.Instance?.PrepSwapPanel();    // SWAPS panel → off right
        }

        /// <summary>Two-beat entry (everything already parked by PrepLevelEntry): (1) top bar DROPS down + bottom
        /// HUD POPS UP together — mirror motion, one whoosh; (2) a beat later the board + tile holder + SWAPS slide
        /// in from the right, second whoosh. 2026-07-13 Spencer.</summary>
        public void AnimateLevelEntryIn()
        {
            WDLog.Log($"[EntryDiag] AnimateLevelEntryIn called (frame {Time.frameCount})");
            // Beat 1 — top drops, bottom pops (mirror).
            AnimateHudBarIn();
            BoosterHUDSlot.Instance?.AnimateBenchIn();
            GameAudio.Instance?.PlayWhooshFast();
            // Beat 2 — board + tile holder + SWAPS shoot in from the right AS ONE. A SINGLE tween drives a normalized
            // offset (1 = parked off right, 0 = rest, <0 = overshoot) into all three, so they move in perfect lockstep
            // and overshoot the exact same on-screen distance — no per-element skew. 2026-07-13 Spencer.
            DOVirtual.DelayedCall(BOARD_ENTRY_DELAY, () =>
            {
                DOTween.Kill("levelEntrySlide");
                int   perfFrame = -1;          // TEMP 2026-10-20 [EntryPerf] — strip once the entry jank is diagnosed
                float perfLastT = 1f;
                DOTween.To(() => 1f, t =>
                {
                    if (ENTRY_PERF_LOG && Time.frameCount != perfFrame)
                    {
                        perfFrame = Time.frameCount;
                        WDLog.Log($"[EntryPerf] f{Time.frameCount} dt={Time.unscaledDeltaTime * 1000f:F1}ms norm={t:F3} step={(perfLastT - t):F3} offX={GridManager.Instance?.BoardSlideOffsetX:F2}");
                        perfLastT = t;
                    }
                    GridManager.Instance?.SetEntrySlideNorm(t);
                    HandManager.Instance?.SetEntrySlideNorm(t);
                    BoosterHUDSlot.Instance?.SetSwapSlideNorm(t);
                }, 0f, ENTRY_SLIDE_DUR).SetEase(Ease.OutBack, ENTRY_SLIDE_OVERSHOOT).SetId("levelEntrySlide").SetUpdate(true)
                 .OnComplete(() =>
                 {
                     GridManager.Instance?.EndEntrySlide();
                     HandManager.Instance?.EndEntrySlide();
                     BoosterHUDSlot.Instance?.EndSwapSlide();
                     OnLevelEntryDone?.Invoke();   // pre-level boosters drop in now (PreBoosters)
                 });
                GameAudio.Instance?.PlayWhooshFast();
            }).SetUpdate(true);
        }

        /// <summary>TEMP 2026-10-20: per-frame timing of the board entry slide, to tell a frame hitch from a too-fast
        /// tween. Strip (or set false) once diagnosed.</summary>
        /// <summary>The board has finished sliding in at level start (2026-10-29: pre-level booster drop-in).</summary>
        public static event System.Action OnLevelEntryDone;
        public static bool ENTRY_PERF_LOG = true;
        /// <summary>Bonus blast: show this many moves instead of the live count (which already belongs to the NEXT level
        /// once the target is hit). -1 = off. Cleared by LevelRules.Apply when the next level installs.</summary>
        public static int MovesDisplayOverride = -1;
        public static float BONUS_MOVES_TICK = 0.18f;   // bonus countdown bump (was the 2.2x score pop)
        /// <summary>Board entry slide. MEASURED 2026-10-20 ([EntryPerf], steady 60fps — no hitch): at 0.28s / OutBack 1.6
        /// the board crossed 25% of 12 world units on its FIRST frame, finished in ~10 frames and overshot by 1.08 units
        /// (more than a cell) — read as "catching"/janky. 0.5s / 0.8 ≈ a cell per frame at peak, ~half-cell bump.</summary>
        public static float ENTRY_SLIDE_DUR       = 0.5f;
        public static float ENTRY_SLIDE_OVERSHOOT = 0.8f;
        private const float BOARD_ENTRY_DELAY = 0.06f; // board fires a beat AFTER the top/bottom have started

        /// <summary>Level-EXIT: reverse of AnimateLevelEntryIn — the board + tile holder + SWAPS slide OUT to the right
        /// (as one) while the top bar slides UP off the top and the bottom HUD slides DOWN off the bottom. Called by
        /// the StageClearModal as the beige washes in, so the level "tweens off" the same way it came on. 2026-07-14
        /// Spencer.</summary>
        public void AnimateLevelExitOut()
        {
            // Board + tile holder + SWAPS shoot OUT to the right AS ONE — same shared-norm driver as the entry, run
            // 0 (rest) → 1 (parked off right). Re-snapshot current rests first (tiles/cards changed during play).
            // Ease OutCubic (front-loaded) so the board LEAVES promptly while the beige is still faint — an InBack
            // wind-up delayed the motion until the beige had already covered it (looked like "no slide"). 2026-07-14.
            GridManager.Instance?.PrepBoardExit();
            HandManager.Instance?.PrepHandExit();
            DOTween.Kill("levelExitSlide");
            DOTween.To(() => 0f, t =>
            {
                GridManager.Instance?.SetEntrySlideNorm(t);
                HandManager.Instance?.SetEntrySlideNorm(t);
                BoosterHUDSlot.Instance?.SetSwapSlideNorm(t);
            }, 1f, 0.30f).SetEase(Ease.OutCubic).SetId("levelExitSlide").SetUpdate(true);

            // Top bar slides up off the top; bottom HUD slides down off the bottom.
            if (_hudBarRT != null)
            {
                if (!_hudBarRestCaptured) { _hudBarRestPos = _hudBarRT.anchoredPosition; _hudBarRestCaptured = true; }
                _hudBarRT.DOKill();
                _hudBarRT.DOAnchorPos(_hudBarRestPos + new Vector2(0f, HudHideOffset()), 0.30f)
                    .SetEase(Ease.OutCubic).SetUpdate(true);
            }
            BoosterHUDSlot.Instance?.AnimateBenchOut();
            GameAudio.Instance?.PlayWhooshFast();

            // Once the beige is fully opaque (covering everything), restore the board/hand/SWAPS to their REST
            // positions — invisible under the beige — so the NEXT level's entry snapshot captures correct rests and
            // isn't corrupted by the parked-off-screen offset. 2026-07-14 Spencer.
            DOVirtual.DelayedCall(0.55f, () =>
            {
                GridManager.Instance?.EndEntrySlide();
                HandManager.Instance?.EndEntrySlide();
                BoosterHUDSlot.Instance?.EndSwapSlide();
            }).SetUpdate(true);
        }

        /// <summary>Top HUD bar DROPS down from above and overshoots (position, no scale/warp). The overshoot dips
        /// the bar below rest, which would open a cyan gap above it — the BarTopExtend strip (a child that slides
        /// with the bar) keeps that area filled with the bar colour, so it reads as the panel extending off the
        /// top. 2026-07-13 Spencer.</summary>
        // 10-31 Spencer: at "Chapter complete" the portrait's star badge still poked in at the top - a fixed 200 no longer clears
        // the taller art bar (portrait ring + star hang below the bar rect). Clear it by twice its own height.
        private float HudHideOffset() => _hudBarRT != null ? Mathf.Max(200f, _hudBarRT.rect.height * 2f) : 200f;

        public void AnimateHudBarIn()
        {
            if (_hudBarRT == null) return;
            if (!_hudBarRestCaptured) { _hudBarRestPos = _hudBarRT.anchoredPosition; _hudBarRestCaptured = true; }
            _hudBarRT.DOKill();
            _hudBarRT.localScale = Vector3.one; // no warp
            _hudBarRT.anchoredPosition = _hudBarRestPos + new Vector2(0f, HudHideOffset()); // start above the top edge
            _hudBarRT.DOAnchorPos(_hudBarRestPos, 0.24f).SetEase(Ease.OutBack, 1.4f)
                .OnComplete(() => { if (_hudBarRT != null) _hudBarRT.anchoredPosition = _hudBarRestPos; });
        }

        private void HandleCoinBalanceChanged(int newBalance)
        {
            SetCoins(newBalance);
        }

        private void Start()
        {
            // LevelController may not exist during Awake (SceneBootstrap ordering).
            // Re-subscribe in Start as a safety net — identical pattern to BonusHUD.
            if (LevelController.Instance != null)
            {
                LevelController.Instance.OnLevelStarted -= HandleLevelStarted;
                LevelController.Instance.OnLevelStarted += HandleLevelStarted;
            }
        }

        private void OnDisable()
        {
            if (LevelController.Instance != null)
                LevelController.Instance.OnLevelStarted -= HandleLevelStarted;
            CoinWallet.OnBalanceChanged -= HandleCoinBalanceChanged;
            LevelIntroModal.OnPlayStarted -= PlayLevelEntry;
        }

        // Per-level HUD element gating: SWAP / EDIT charge counters hide on
        // Level-mode levels that don't opt in via hudFlags (design commit:
        // editCharges visible from L4+, swapCharges visible from L5+). Any
        // non-Level mode (data == null — Survival / Daily / debug) keeps both
        // counters visible as the safe default.
        private void HandleLevelStarted(LevelData data)
        {
            // Swap / edit counters only activate when a level explicitly opts
            // in via hudFlags. null-data (AbortLevel on menu return) keeps
            // them hidden — otherwise the Playing→Menu slide briefly flashes
            // SWAP x2 / EDIT x0 over the menu. Survival mode (kill-switched
            // in production) will need a separate show hook in Phase 9.5.
            bool showSwap = data != null
                         && data.hudFlags != null
                         && data.hudFlags.showSwapCharges;
            bool showEdit = data != null
                         && data.hudFlags != null
                         && data.hudFlags.showEditCharges;

            if (_swapCounterText != null)
                _swapCounterText.gameObject.SetActive(showSwap);
            if (_rewriteCounterText != null)
                _rewriteCounterText.gameObject.SetActive(showEdit);

            // Level-mode readouts — target under score, MOVES on the right.
            // Null-data (AbortLevel / non-Level boot) hides them again.
            bool showLevelHud = (data != null);
            if (_levelTargetText != null)
                _levelTargetText.gameObject.SetActive(showLevelHud);
            if (_levelMovesLabelText != null)
                _levelMovesLabelText.gameObject.SetActive(showLevelHud);
            if (_levelMovesNumText != null)
                _levelMovesNumText.gameObject.SetActive(showLevelHud);

            if (showLevelHud)
            {
                SetLevelTarget(data.target);
                SetLevelMoves(data.moveBudget);
            }

            // A completion pop (DOPunchRotation on the holder) interrupted by the level transition freezes the
            // target icon tilted — and when the next level reuses the SAME objective type, EnsureObjectiveIcon
            // skips the rebuild, so the tilt carries over. Kill any running pop and snap the holder + icon +
            // badge back upright at the start of every level. 2026-07-10 Spencer.
            if (_objectiveIconHolder != null)
            {
                _objectivePopTween?.Kill(); // kill via the handle — transform.DOKill() alone can't kill the pop's Sequence
                _objectiveIconHolder.transform.DOKill();
                _objectiveIconHolder.transform.localRotation = Quaternion.identity;
                _objectiveIconHolder.transform.localScale = Vector3.one;
            }
            if (_objectiveIconGO != null)
            {
                _objectiveIconGO.transform.DOKill();
                _objectiveIconGO.transform.localRotation = Quaternion.identity;
            }
            if (_objectiveBadge != null)
            {
                _objectiveBadge.transform.DOKill();
                _objectiveBadge.transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>Sets the "/{target}" divider shown under the player score in Level mode.</summary>
        public void SetLevelTarget(int target)
        {
            if (_levelTargetText == null) return;
            _levelTargetText.text = $"/ {target}";
        }

        /// <summary>Sets the MOVES number in the right HUD slot in Level mode.</summary>
        public void SetLevelMoves(int moves)
        {
            if (_levelMovesNumText == null) return;
            _levelMovesNumText.text = moves.ToString();
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // BUILD
        // ═══════════════════════════════════════════════════════════════════════════

        private void BuildHUD()
        {
            var cfg = UIConfig.Instance; // null-safe: checked per-field

            // ── Canvas ────────────────────────────────────────────────────────────
            GameObject canvasGO = new GameObject("HUDCanvas");
            canvasGO.transform.SetParent(transform, false);

            _canvas = canvasGO.AddComponent<Canvas>();
            _canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = cfg != null ? cfg.referenceResolution : new Vector2(540f, 960f);
            scaler.matchWidthOrHeight  = cfg != null ? cfg.canvasMatchWidthOrHeight : 0.5f;

            canvasGO.AddComponent<GraphicRaycaster>();

            // ── Safe Area container — respects iPhone notch/dynamic island ────────
            GameObject safeAreaGO = new GameObject("SafeArea");
            safeAreaGO.transform.SetParent(canvasGO.transform, false);
            RectTransform safeRT = safeAreaGO.AddComponent<RectTransform>();
            safeRT.anchorMin = Vector2.zero;
            safeRT.anchorMax = Vector2.one;
            safeRT.offsetMin = Vector2.zero;
            safeRT.offsetMax = Vector2.zero;

            // Apply safe area insets
            Rect safeArea = Screen.safeArea;
            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;
            safeRT.anchorMin = anchorMin;
            safeRT.anchorMax = anchorMax;

            // 2026-06-24 Spencer: fill the notch / status-bar strip ABOVE the safe area with the HUD bar
            // colour, so the top reads as ONE continuous bar to the screen edge instead of "bar, then teal
            // background showing above it." Lives on the canvas (outside the safe area) so it can reach the
            // true top; overlaps a few px into the bar to avoid a hairline seam. Zero height on notch-less
            // devices (anchorMax.y == 1), so it's harmless there.
            {
                var topFillGO = new GameObject("HUDTopFill", typeof(RectTransform), typeof(Image));
                topFillGO.transform.SetParent(canvasGO.transform, false);
                topFillGO.transform.SetAsFirstSibling(); // behind the safe-area content
                var topFillRT = topFillGO.GetComponent<RectTransform>();
                topFillRT.anchorMin = new Vector2(0f, anchorMax.y); // safe-area top
                topFillRT.anchorMax = new Vector2(1f, 1f);          // screen top
                topFillRT.offsetMin = new Vector2(0f, -6f);         // overlap into the bar — no seam
                topFillRT.offsetMax = Vector2.zero;
                var topFillImg = topFillGO.GetComponent<Image>();
                topFillImg.color = cfg != null ? cfg.hudBarBgColor : BAR_BG;
                topFillImg.raycastTarget = false;
            }

            // ── HUD Bar — solid flat strip across the top ─────────────────────────
            GameObject barGO = new GameObject("HUDBar");
            barGO.transform.SetParent(safeAreaGO.transform, false);

            RectTransform barRT = barGO.AddComponent<RectTransform>();
            _hudBarRT = barRT; // stored for the level-entry slide-in
            barRT.anchorMin = new Vector2(0f, 1f);
            barRT.anchorMax = new Vector2(1f, 1f);
            barRT.pivot     = new Vector2(0.5f, 1f);
            float barH = cfg != null ? cfg.hudBarHeight : 78f;
            if (Application.isMobilePlatform) barH = Mathf.Min(barH, 60f);
            barRT.offsetMin = new Vector2(0f, -barH);
            barRT.offsetMax = new Vector2(0f,   0f);

            Image barImg = barGO.AddComponent<Image>();
            barImg.color = cfg != null ? cfg.hudBarBgColor : BAR_BG;
            // Force default UI material — guards against a stray Inspector
            // drag-drop (e.g. the FeelSnake particle material wandering in)
            // from changing the bar's look at runtime.
            barImg.material = null;

            // Blue EXTENSION strip above the bar's top edge (child → slides with the bar). When the bar drops in
            // and OVERSHOOTS downward on level-entry, this strip keeps the area above the bar filled with the bar's
            // colour instead of showing the cyan background — the bar reads as extending off the top, no gap.
            // Behind the content (first sibling). 2026-07-13 Spencer.
            {
                var barExtGO = new GameObject("BarTopExtend", typeof(RectTransform), typeof(Image));
                barExtGO.transform.SetParent(barGO.transform, false);
                barExtGO.transform.SetAsFirstSibling();
                var barExtRT = barExtGO.GetComponent<RectTransform>();
                barExtRT.anchorMin = new Vector2(0f, 1f);
                barExtRT.anchorMax = new Vector2(1f, 1f);
                barExtRT.pivot     = new Vector2(0.5f, 0f);   // grows UP from the bar top
                barExtRT.sizeDelta = new Vector2(0f, 200f);
                barExtRT.anchoredPosition = Vector2.zero;
                var barExtImg = barExtGO.GetComponent<Image>();
                barExtImg.color = barImg.color;
                barExtImg.raycastTarget = false;
            }

            TMP_FontAsset heavyFont = GameFont.GetUITMP();

            // ── Left: YOU score ──────────────────────────────────────────────────
            _playerScoreText = MakeLabel(barGO.transform, "PlayerLabel",
                anchorMin: new Vector2(0.08f, 0.60f),
                anchorMax: new Vector2(0.28f, 0.95f),
                pivot:     new Vector2(0f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "",
                size:      12,
                style:     FontStyle.Bold,
                color:     new Color(PLAYER_COLOR.r, PLAYER_COLOR.g, PLAYER_COLOR.b, 0.7f),
                align:     TextAnchor.MiddleLeft);

            _playerScoreNum = MakeLabel(barGO.transform, "PlayerScoreNum",
                anchorMin: new Vector2(0.08f, 0.05f),
                anchorMax: new Vector2(0.22f, 0.65f),   // was 0.28 — tighter right edge
                pivot:     new Vector2(0f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "0",
                size:      30,
                style:     FontStyle.Bold,
                color:     PLAYER_COLOR,
                align:     TextAnchor.MiddleLeft);
            if (heavyFont != null) _playerScoreNum.font = heavyFont;
            // Auto-shrink large scores so 4-5 digit values don't overflow into the
            // swap/edit counters. Min 16 stays readable; max 30 preserves the punch
            // for typical 2-3 digit scores.
            if (_playerScoreNum != null)
            {
                _playerScoreNum.enableAutoSizing = true;
                _playerScoreNum.fontSizeMin = 16;
                _playerScoreNum.fontSizeMax = 30;
                _playerScoreNum.overflowMode = TMPro.TextOverflowModes.Overflow;
            }

            // 2026-06-01: hide the YOU score + label per Spencer — Survival HUD
            // uses the Stage Score chip + coin counter; the "0" leftover from
            // the older HUD layout is no longer needed.
            if (_playerScoreText != null) _playerScoreText.gameObject.SetActive(false);
            if (_playerScoreNum  != null) _playerScoreNum.gameObject.SetActive(false);

            // ── Top-out danger indicator (Survival) — moves-to-top-out + white pulse ──
            // Sits in the freed top-left slot. Bubble created FIRST so it renders behind
            // the number. Both start hidden; Update() shows them in Survival mode.
            {
                var bubbleGO = new GameObject("TopOutDangerBubble", typeof(RectTransform), typeof(Image));
                bubbleGO.transform.SetParent(barGO.transform, false);
                var bubRT = bubbleGO.GetComponent<RectTransform>();
                bubRT.anchorMin = new Vector2(0.085f, 0.5f);
                bubRT.anchorMax = new Vector2(0.085f, 0.5f);
                bubRT.pivot     = new Vector2(0.5f, 0.5f);
                bubRT.sizeDelta = new Vector2(70f, 70f);
                _topOutBubble = bubbleGO.GetComponent<Image>();
                // Soft WHITE circle (Circle04 from Hyper Casual FX — Spencer 2026-06-15). NOT the grey
                // bubble@2x (tint multiplies, so a grey sprite can't go white).
                _topOutBubble.sprite        = LoadBubbleSprite();
                _topOutBubble.raycastTarget = false;
                // White circle; the pulse loop animates alpha (peak ~0.85) so it reads on the cream panel.
                _topOutBubble.color         = new Color(1f, 1f, 1f, 0f);
                bubbleGO.SetActive(false);

                _topOutNumText = MakeLabel(barGO.transform, "TopOutNum",
                    anchorMin: new Vector2(0.02f, 0.05f),
                    anchorMax: new Vector2(0.15f, 0.95f),
                    pivot:     new Vector2(0.5f, 0.5f),
                    offMin:    Vector2.zero, offMax: Vector2.zero,
                    text:      "",
                    size:      28,
                    style:     FontStyle.Bold,
                    color:     Color.white,
                    align:     TextAnchor.MiddleCenter);
                _topOutNumText.gameObject.SetActive(false);
            }

            // ── Objective readout — the level goal + progress. 2026-06-15: PROMOTED into
            // the center HUD slot (where the score progress bar used to live). Royal Match
            // has no progress bar — the objective/target IS the progress. The bar now only
            // shows in endless (no-objective) mode; SetObjective() toggles between them.
            // Band ENDS at 0.66 (well before the coin counter at 0.72+) and STARTS at 0.21 (after the
            // score at ~0.20). Auto-sizing (12–18) shrinks long titles to fit instead of bleeding into
            // the coins — so "Drop to the bottom 0/2" can never overlap the gold. 2026-06-15 Spencer.
            _objectiveText = MakeLabel(barGO.transform, "ObjectiveText",
                anchorMin: new Vector2(0.21f, 0.08f),
                anchorMax: new Vector2(0.66f, 0.92f),
                pivot:     new Vector2(0.5f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "",
                size:      18,
                style:     FontStyle.Bold,
                color:     Color.white,
                align:     TextAnchor.MiddleCenter);
            _objectiveText.enableAutoSizing = true;
            _objectiveText.fontSizeMin = 12f;
            _objectiveText.fontSizeMax = 18f;
            _objectiveText.enableWordWrapping = false;
            _objectiveText.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            _objectiveText.gameObject.SetActive(false);

            // ── TARGET / LEVEL / MOVES panels (Royal Match layout). 2026-06-15 Spencer.
            //    No score on the HUD (goal = highest LEVEL reached per run). Target = objective icon +
            //    count badge; Level = the number you're climbing; Moves = moves-to-top-out (the existing
            //    counter, reparented). Panels stay WITHIN the bar so the rising board never overlaps them.
            var INK = new Color(0.16f, 0.16f, 0.28f, 1f);

            // TARGET (left) — objective icon + count badge.
            // 2026-06-24 Spencer: TARGET widened (0.33 → 0.63) into the space freed by removing the LEVEL
            // box — Royal-Match-style big target field, room for bigger words AND a future stacked-icon grid.
            _objectivePanel = BuildHudPanel(barGO.transform, "TargetPanel", 0.02f, 0.63f, PanelLabel("TARGET"), out var tgtInner);
            _objectivePanelInner = tgtInner as RectTransform;
            _objectivePanelLabel = _objectivePanel.transform.Find("TargetPanelLabel")?.GetComponent<TextMeshProUGUI>();
            {
                var holderGO = new GameObject("ObjectiveIconHolder", typeof(RectTransform));
                holderGO.transform.SetParent(tgtInner, false);
                var holdRT = holderGO.GetComponent<RectTransform>();
                holdRT.anchorMin = holdRT.anchorMax = new Vector2(0.5f, 0.52f);
                holdRT.pivot = new Vector2(0.5f, 0.5f);
                holdRT.sizeDelta = new Vector2(34f, 34f);
                _objectiveIconHolder = holderGO;

                var badgeGO = new GameObject("ObjectiveBadge", typeof(RectTransform), typeof(Image));
                badgeGO.transform.SetParent(holderGO.transform, false);
                var bRT = badgeGO.GetComponent<RectTransform>();
                bRT.anchorMin = bRT.anchorMax = new Vector2(1f, 0f); // icon's bottom-right corner
                bRT.pivot = new Vector2(0.5f, 0.5f);
                // 2026-09-11 (Spencer): "sitting like a badge on the score total". Enlarged and
                // pushed further out so the 3D check reads as a badge clamped onto the panel
                // corner rather than a small icon tucked inside it.
                bRT.sizeDelta = new Vector2(46f, 46f);
                bRT.anchoredPosition = new Vector2(10f, -8f);         // overhang the corner, Royal Match style
                var bImg = badgeGO.GetComponent<Image>();
                bImg.color = new Color(0f, 0f, 0f, 0f);               // NO circle — bare outlined number like RM (Spencer 2026-06-15)
                bImg.raycastTarget = false;
                _objectiveBadge = badgeGO;

                _objectiveBadgeText = MakeLabel(badgeGO.transform, "BadgeNum",
                    anchorMin: Vector2.zero, anchorMax: Vector2.one,
                    pivot: new Vector2(0.5f, 0.5f), offMin: Vector2.zero, offMax: Vector2.zero,
                    text: "", size: 20, style: FontStyle.Bold, color: Color.white, align: TextAnchor.MiddleCenter);
                _objectiveBadgeText.enableAutoSizing = true; _objectiveBadgeText.fontSizeMin = 10f; _objectiveBadgeText.fontSizeMax = 26f;
                if (heavyFont != null) _objectiveBadgeText.font = heavyFont; // 2026-06-24: same HUD number font as MOVES/score/coins
                _objectiveBadgeText.fontStyle    = FontStyles.Bold;                  // RM numbers are bold (Montserrat atlas is clean → safe)
                _objectiveBadgeText.outlineWidth = 0.22f;                            // a little thicker than the old 0.2 — 0.32 melted the small glyph (SDF spread overflows at this size). Spencer 2026-06-24
                _objectiveBadgeText.outlineColor = new Color32(20, 28, 55, 255);

                var checkGO = new GameObject("ObjectiveCheck", typeof(RectTransform), typeof(Image));
                checkGO.transform.SetParent(badgeGO.transform, false);
                var ckRT = checkGO.GetComponent<RectTransform>();
                ckRT.anchorMin = Vector2.zero; ckRT.anchorMax = Vector2.one;
                ckRT.offsetMin = new Vector2(2f, 2f); ckRT.offsetMax = new Vector2(-2f, -2f);
                _objectiveCheck = checkGO.GetComponent<Image>();
                _objectiveCheck.sprite = LoadCheckSprite();
                // WHITE, not green: the 3D check carries its own colour AND shading. Tinting it
                // green would multiply green over green and flatten the render. 2026-09-11.
                _objectiveCheck.color = Color.white;
                _objectiveCheck.preserveAspect = true;
                _objectiveCheck.raycastTarget = false;
                checkGO.SetActive(false);

                // Score readout for ScoreHudMode — same slot, same styling as the other
                // HUD numbers. Hidden unless SetObjective puts the panel in score mode.
                _scorePanelNum = MakeLabel(tgtInner, "ScorePanelNum",
                    anchorMin: Vector2.zero, anchorMax: Vector2.one,
                    pivot: new Vector2(0.5f, 0.5f), offMin: Vector2.zero, offMax: Vector2.zero,
                    text: "0", size: 30, style: FontStyle.Bold, color: INK,
                    align: TextAnchor.MiddleCenter);
                _scorePanelNum.enableAutoSizing = true;
                _scorePanelNum.fontSizeMin = 14f; _scorePanelNum.fontSizeMax = 34f;
                if (heavyFont != null) _scorePanelNum.font = heavyFont;
                _scorePanelNum.gameObject.SetActive(false);
            }
            _objectivePanel.SetActive(false);

            // LEVEL (center) — the run goal: current level number.
            _levelPanel = BuildHudPanel(barGO.transform, "LevelPanel", 0.385f, 0.615f, "LEVEL", out var lvlInner);
            _levelNumText = MakeLabel(lvlInner, "LevelNum",
                anchorMin: Vector2.zero, anchorMax: Vector2.one,
                pivot: new Vector2(0.5f, 0.5f), offMin: Vector2.zero, offMax: Vector2.zero,
                text: "1", size: 26, style: FontStyle.Bold, color: INK, align: TextAnchor.MiddleCenter);
            _levelNumText.enableAutoSizing = true; _levelNumText.fontSizeMin = 10f; _levelNumText.fontSizeMax = 30f;
            if (heavyFont != null) _levelNumText.font = heavyFont;
            _levelPanel.SetActive(false);

            // MOVES (right) — reparent the existing moves-to-top-out counter into the panel.
            _movesPanel = BuildHudPanel(barGO.transform, "MovesPanel", 0.67f, 0.98f, PanelLabel("MOVES"), out var mvInner);
            _movesPanelInner = mvInner as RectTransform;
            _movesPanelLabel = _movesPanel.transform.Find("MovesPanelLabel")?.GetComponent<TextMeshProUGUI>();
            if (_topOutNumText != null)
            {
                var trt = _topOutNumText.rectTransform;
                trt.SetParent(mvInner, false);
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                _topOutNumText.alignment = TMPro.TextAlignmentOptions.Center;
                _topOutNumText.color = Color.white;                       // 2026-06-24: match the count badge — white fill...
                _topOutNumText.outlineWidth = 0.30f;                      // ...with a chunkier dark stroke. The big MOVES glyph can take more than the tiny badge (0.22) without melting. Spencer 2026-06-24
                _topOutNumText.outlineColor = new Color32(20, 28, 55, 255);
                if (heavyFont != null) _topOutNumText.font = heavyFont; // 2026-06-24: match every other HUD number's font (was the default UI font → looked off vs TARGET/score/coins)
                _topOutNumText.enableAutoSizing = true; _topOutNumText.fontSizeMin = 10f; _topOutNumText.fontSizeMax = 30f;
            }
            if (_topOutBubble != null)
            {
                var brt = _topOutBubble.rectTransform;
                brt.SetParent(mvInner, false);
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.sizeDelta = new Vector2(66f, 66f);
                brt.anchoredPosition = Vector2.zero;
                brt.SetAsFirstSibling(); // render BEHIND the Moves number
            }
            _movesPanel.SetActive(false);

            // ── Center: Stage label + progress bar ───────────────────────────────
            // 2026-05-28: replaced "S1 204/400" text readout with a horizontal
            // progress bar that fills as the player closes on the stage target.
            // More visceral than numbers — players read fill % at a glance.
            // The _turnCounterText is kept (zero-size, invisible) so legacy
            // callers that set its .text don't NPE; the bar derives its fill
            // from CurrentStageScore / CurrentStageTarget instead.
            _turnCounterText = MakeLabel(barGO.transform, "TurnCounter",
                anchorMin: new Vector2(0f, 0f),
                anchorMax: new Vector2(0f, 0f),
                pivot:     new Vector2(0f, 0f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "",
                size:      1,
                style:     FontStyle.Bold,
                color:     new Color(0f, 0f, 0f, 0f),
                align:     TextAnchor.MiddleCenter);
            _turnCounterText.gameObject.SetActive(false);

            // 2026-05-28 v3: bar widened so progress is visible at low fill.
            //   Score:  0.08 → 0.22  (existing left)
            //   S1:     0.23 → 0.29  (compact, just before bar)
            //   Bar:    0.30 → 0.70  (centered on 0.50, 40% wide — was 24%)
            //   Coins:  0.72+ (existing right)
            _stageLabelText = MakeLabel(barGO.transform, "StageLabel",
                anchorMin: new Vector2(0.23f, 0.10f),
                anchorMax: new Vector2(0.29f, 0.90f),
                pivot:     new Vector2(0.5f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "S1",
                size:      20,
                style:     FontStyle.Bold,
                color:     new Color(0.65f, 0.92f, 0.98f, 1f),
                align:     TextAnchor.MiddleCenter);
            if (heavyFont != null) _stageLabelText.font = heavyFont;

            // Bar background: pill-shaped, narrow + thin. Both BG and fill
            // use the SAME rounded-pill sprite (radius = h/2). Fill is a
            // child of BG sized via its right anchor (anchorMax.x =
            // stageScore/stageTarget). Both ends of the fill stay curved
            // because the sprite itself is a pill — looks like a smaller
            // pill growing inside the bigger one. No Mask needed.
            Sprite pillSprite = TileRenderer.CreateSolidRoundedRect(200, 60, 30, Color.white);

            var bgGO = new GameObject("StageProgressBG",
                typeof(RectTransform), typeof(Image));
            bgGO.transform.SetParent(barGO.transform, false);
            var bgRT = bgGO.GetComponent<RectTransform>();
            bgRT.anchorMin = new Vector2(0.30f, 0.41f);
            bgRT.anchorMax = new Vector2(0.70f, 0.59f);
            bgRT.offsetMin = Vector2.zero;
            bgRT.offsetMax = Vector2.zero;
            var bgImg = bgGO.GetComponent<Image>();
            bgImg.sprite = pillSprite;
            bgImg.color = new Color(0.10f, 0.12f, 0.22f, 0.92f);
            bgImg.raycastTarget = false;
            _stageProgressBG = bgGO;

            // Fill: child of BG, anchored to BG's left edge. anchorMax.x is
            // driven by the score ratio so the fill grows from left to right.
            // Starts at 0 (empty pill).
            var fillGO = new GameObject("StageProgressFill",
                typeof(RectTransform), typeof(Image));
            fillGO.transform.SetParent(bgGO.transform, false);
            var fillRT = fillGO.GetComponent<RectTransform>();
            fillRT.anchorMin = new Vector2(0f, 0f);
            fillRT.anchorMax = new Vector2(0f, 1f); // width = 0 at start (empty)
            fillRT.pivot     = new Vector2(0f, 0.5f);
            fillRT.offsetMin = Vector2.zero;
            fillRT.offsetMax = Vector2.zero;
            // ── THE NUMBER YOU NEED (2026-09-09 Spencer) ─────────────────────────────
            // Balatro's core retention trick: you ALWAYS know the score you are climbing
            // toward. The stage/target system already existed here — it even calls them
            // "chip targets" — but the HUD only showed "L2" and a bar with no number, so
            // the run had a hidden goal. A target you cannot read is not a target.
            _stageTargetText = MakeLabel(bgGO.transform, "StageTargetText",
                anchorMin: Vector2.zero, anchorMax: Vector2.one,
                pivot: new Vector2(0.5f, 0.5f), offMin: Vector2.zero, offMax: Vector2.zero,
                text: "", size: 15, style: FontStyle.Bold,
                color: new Color(1f, 1f, 1f, 0.95f), align: TextAnchor.MiddleCenter);
            _stageTargetText.enableAutoSizing = true;
            _stageTargetText.fontSizeMin = 9f; _stageTargetText.fontSizeMax = 17f;
            _stageTargetText.outlineWidth = 0.20f;
            _stageTargetText.outlineColor = new Color32(20, 28, 55, 255);
            if (heavyFont != null) _stageTargetText.font = heavyFont;

            _stageProgressFill = fillGO.GetComponent<Image>();
            _stageProgressFill.sprite = pillSprite;
            _stageProgressFill.color = new Color(0.40f, 0.90f, 0.95f, 1f);
            _stageProgressFill.raycastTarget = false;
            _stageProgressFillRT = fillRT;

            // ── Right: AI score ──────────────────────────────────────────────────
            _aiScoreText = MakeLabel(barGO.transform, "AILabel",
                anchorMin: new Vector2(0.75f, 0.60f),
                anchorMax: new Vector2(0.92f, 0.95f),
                pivot:     new Vector2(1f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "AI",
                size:      14,
                style:     FontStyle.Bold,
                color:     new Color(AI_COLOR.r, AI_COLOR.g, AI_COLOR.b, 0.7f),
                align:     TextAnchor.MiddleRight);

            _aiScoreNum = MakeLabel(barGO.transform, "AIScoreNum",
                anchorMin: new Vector2(0.72f, 0.05f),
                anchorMax: new Vector2(0.92f, 0.65f),
                pivot:     new Vector2(1f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "0",
                size:      38,
                style:     FontStyle.Bold,
                color:     AI_COLOR,
                align:     TextAnchor.MiddleRight);
            if (heavyFont != null) _aiScoreNum.font = heavyFont;

            // ── Level-mode readouts (Phase 9.8) ──────────────────────────────────
            // TARGET — small muted label UNDER the player score ("/ 50"). Lives
            // under the player score anchor so it reads as "score / target".
            _levelTargetText = MakeLabel(barGO.transform, "LevelTargetText",
                anchorMin: new Vector2(0.22f, 0.05f),
                anchorMax: new Vector2(0.34f, 0.55f),
                pivot:     new Vector2(0f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "",
                size:      14,
                style:     FontStyle.Bold,
                color:     new Color(PLAYER_COLOR.r, PLAYER_COLOR.g, PLAYER_COLOR.b, 0.55f),
                align:     TextAnchor.MiddleLeft);

            // MOVES label — matches AI label slot (small, bold, muted).
            _levelMovesLabelText = MakeLabel(barGO.transform, "LevelMovesLabel",
                anchorMin: new Vector2(0.75f, 0.60f),
                anchorMax: new Vector2(0.92f, 0.95f),
                pivot:     new Vector2(1f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "MOVES",
                size:      12,
                style:     FontStyle.Bold,
                color:     new Color(TURN_COLOR.r, TURN_COLOR.g, TURN_COLOR.b, 0.65f),
                align:     TextAnchor.MiddleRight);

            // MOVES number — matches AI number slot (big, bold).
            _levelMovesNumText = MakeLabel(barGO.transform, "LevelMovesNum",
                anchorMin: new Vector2(0.72f, 0.05f),
                anchorMax: new Vector2(0.92f, 0.65f),
                pivot:     new Vector2(1f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "0",
                size:      30,
                style:     FontStyle.Bold,
                color:     TURN_COLOR,
                align:     TextAnchor.MiddleRight);
            if (heavyFont != null) _levelMovesNumText.font = heavyFont;

            // All three start hidden — HandleLevelStarted activates them on
            // Level-mode entry; non-Level modes keep them inactive.
            if (_levelTargetText != null) _levelTargetText.gameObject.SetActive(false);
            if (_levelMovesLabelText != null) _levelMovesLabelText.gameObject.SetActive(false);
            if (_levelMovesNumText != null) _levelMovesNumText.gameObject.SetActive(false);

            // ── Coin counter (MVP P1) — upper-right, gold ────────────────────────
            // Uses the same right-side slot as AI/MOVES. Visible by default;
            // hidden in modes that explicitly need the AI score visible.
            _coinCounterText = MakeLabel(barGO.transform, "CoinCounter",
                anchorMin: new Vector2(0.72f, 0.05f),
                anchorMax: new Vector2(0.92f, 0.65f),
                pivot:     new Vector2(1f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "● 0",
                size:      20,
                style:     FontStyle.Bold,
                color:     PLAYER_COLOR,
                align:     TextAnchor.MiddleRight);
            if (heavyFont != null) _coinCounterText.font = heavyFont;

            // 2026-07-29: the "coin icon" here was never a sprite — it was the bullet glyph "●"
            // inside the counter string. Replaced with the real 3D coin as a proper Image.
            // It's a CHILD of the counter with a right pivot, and SetCoins re-positions it to
            // the left of the text each update, so it tracks the number as digits are added
            // (a fixed anchor would drift away from the value, since the text is right-aligned).
            var coinIconGO = new GameObject("CoinIcon");
            coinIconGO.transform.SetParent(_coinCounterText.rectTransform, false);
            _coinIconRT = coinIconGO.AddComponent<RectTransform>();
            _coinIconRT.anchorMin = _coinIconRT.anchorMax = new Vector2(1f, 0.5f);
            _coinIconRT.pivot = new Vector2(1f, 0.5f);
            float hudCoin = UIConfig.CoinHudSize;
            _coinIconRT.sizeDelta = new Vector2(hudCoin, hudCoin);
            var coinIconImg = coinIconGO.AddComponent<UnityEngine.UI.Image>();
            coinIconImg.sprite = GetCoinSprite();
            coinIconImg.preserveAspect = true;
            coinIconImg.raycastTarget = false;
            MenuUI.AddIconDropShadow(coinIconImg, hudCoin);
            UIConfig.RegisterIcon(coinIconImg, UIConfig.IconSlot.CoinHud);   // live-tunable
            if (coinIconImg.sprite == null) coinIconGO.SetActive(false); // no art → fall back to the bare number

            // Sync initial value from wallet so HUD reflects persistent balance on boot.
            SetCoins(CoinWallet.Balance);

            // ── Swaps + Rewrites — compact, under center ─────────────────────────
            Color swapCol = new Color(0.78f, 0.78f, 0.85f, 0.8f);

            // Swap/edit counters moved RIGHT so they don't sit under the growing
            // score label on the left. Was 0.24-0.44 / 0.44-0.64; now 0.30-0.48 /
            // 0.48-0.66 — the score's expanded anchor (up to 0.22) now clears
            // these by ~8% screen width buffer.
            _swapCounterText = MakeLabel(barGO.transform, "SwapCounter",
                anchorMin: new Vector2(0.30f, 0.02f),
                anchorMax: new Vector2(0.48f, 0.28f),
                pivot:     new Vector2(0.5f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "SWAP x2",
                size:      10,
                style:     FontStyle.Bold,
                color:     swapCol,
                align:     TextAnchor.MiddleCenter);

            _rewriteCounterText = MakeLabel(barGO.transform, "RewriteCounter",
                anchorMin: new Vector2(0.48f, 0.02f),
                anchorMax: new Vector2(0.66f, 0.28f),
                pivot:     new Vector2(0.5f, 0.5f),
                offMin:    Vector2.zero, offMax: Vector2.zero,
                text:      "EDIT x1",
                size:      10,
                style:     FontStyle.Bold,
                color:     swapCol,
                align:     TextAnchor.MiddleCenter);

            // Default-inactive: only levels that explicitly set
            // hudFlags.showSwapCharges / showEditCharges activate these via
            // HandleLevelStarted. Prevents scene-transition race windows
            // where the default-visible state was briefly rendered during
            // the first frames of a level load.
            if (_swapCounterText != null) _swapCounterText.gameObject.SetActive(false);
            if (_rewriteCounterText != null) _rewriteCounterText.gameObject.SetActive(false);

            // ── Menu button — small, far right edge ──────────────────────────────
            BuildMenuButton(barGO.transform);

            // ── 2026-10-22 MOCKUP LAYOUT (placeholders until Spencer's art) ─────────
            if (MOCKUP_HUD) ApplyMockupLayout(canvasGO.transform, barGO);

            // ── Word-found overlay ────────────────────────────────────────────────
            BuildWordFoundOverlay(canvasGO.transform);
        }

        // ══ MOCKUP HUD LAYOUT (2026-10-22) ══════════════════════════════════════════════════════════════════════
        // Spencer's layout mockup newboard@2x.png (2358x5112 = exactly 2x the 1179x2556 design space the booster row uses),
        // measured in design units: bar x13-1167 y190-457 · GOAL box x410-868 y233-411 · MOVES box x915-1117 y233-411 ·
        // plaques ~215x64 centred on each box's top edge · portrait ring centre (186,322) d~350 · level star x140-262 y383-511.
        // PLACEHOLDER SHAPES in the mockup's colours — each one is a single sprite to swap when the art lands. The existing
        // GOAL/MOVES panels are RE-LAID-OUT, not rebuilt, so goal pictures, badges, flights and the moves counter keep working.
        // MOCKUP_HUD = false restores the old strip.
        public static bool MOCKUP_HUD = true;
        public static string PROFILE_ASSET = "Goals/profile_placeholder";   // swap for the player's avatar / a character later
        /// <summary>Panel plaque labels in Title Case on the mockup HUD ("Goal", "Moves", "Animal Words") — 2026-10-22 Spencer:
        /// "make it not be all caps", matching his mockup's "Score" / "Moves". Every label write goes through this.</summary>
        public static string PanelLabel(string s)
        {
            if (!MOCKUP_HUD || string.IsNullOrEmpty(s)) return s;
            var parts = s.ToLowerInvariant().Split(' ');
            for (int i = 0; i < parts.Length; i++) if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join(" ", parts);
        }
        private const float MK_W = 1179f, MK_H = 540f;   // the top band of the design space the layout lives in
        private static readonly Color MK_BAR_EDGE  = new Color32(0x3C, 0x0D, 0x78, 0xFF);
        private static readonly Color MK_BAR_BODY  = new Color32(0x5F, 0x28, 0xD9, 0xFF);
        private static readonly Color MK_CREAM     = new Color32(0xFB, 0xF2, 0xE2, 0xFF);
        private static readonly Color MK_CREAM_EDGE= new Color32(0xCA, 0xB1, 0xA3, 0xFF);
        private static readonly Color MK_PLAQUE    = new Color32(0x6A, 0x30, 0xE0, 0xFF);
        private static readonly Color MK_RING_BLUE = new Color32(0x00, 0xAA, 0xFF, 0xFF);
        private static readonly Color MK_STAR_GOLD = new Color32(0xF8, 0xC4, 0x14, 0xFF);
        private static readonly Color MK_STAR_BLUE = new Color32(0x1E, 0x88, 0xF0, 0xFF);
        private static readonly Color32 MK_INK     = new Color32(0x25, 0x12, 0x42, 0xFF);
        private RectTransform _mkRoot; private TextMeshProUGUI _mkStarNum;

        /// <summary>Switch an EXISTING text to another font. Setting .font alone keeps the old atlas material (an outline
        /// had already instanced it), so the new font's glyph UVs sample the OLD font's atlas = garbled letters ("MAL" for
        /// GOAL, an invisible MOVES number — 2026-10-22 screenshot). Give it the new font's own material, then re-apply outline.</summary>
        // ── ROYAL MATCH NUMBER STYLE for the HUD (2026-10-22 Spencer: "you cant really see the number of moves ... come up
        // with something close to what royal match is doing ... for the moves total but use nunito font"). Measured off his
        // RM "12" crop: face cream #FFFDE3 at the top fading to pale butter #F7E9A0 at the bottom, a thick dark navy outline
        // (#013259, ~8% of the glyph), and a deeper navy band UNDER the digits (the 3D lip). Same recipe as the score pop-ups
        // (BonusPopup.ApplyRMScoreStyle), on a UI text: Nunito Black, vertex gradient, one shared material with outline + a
        // hard offset underlay. The moves counter's warning colours (red when low) TINT the gradient, so they still read. ──
        // Re-measured vs RM "10" (2026-10-22): stroke ~4.7% of digit height on top/sides (#003459), bottom ~9% (stroke + a
        // ~4.7% lip). Face #FEFEE3 -> #F6E99C. Atlas padding 9 @ 90pt: outline+dilate must stay under ~0.75.
        public static float RM_NUM_OUTLINE_W = 0.20f, RM_NUM_DILATE = 0.06f, RM_NUM_LIP_Y = -0.22f;   // mockup: 7.5% stroke, 15% bottom
        // 0.45 measured 12-14% of digit height on screen (Spencer: "wayyyy too much") — the unit is ~2.7x what I assumed;
        // 0.17 should land near RM's 4.7%.
        // 2026-10-22 Spencer: "match the colours to our colour palette with the effects you chose". Measured off HIS mockup
        // (newboard@2x.png, "2469"): face #FFFDE3 top -> #ECDFDE bottom (lavender-cream), stroke + lip the HUD ink #22034F,
        // stroke ~7.5% of digit height top/sides, ~15% at the bottom. (RM navy was #003459 / butter #F6E99C.)
        public static Color RM_MOVES_TOP    = new Color32(0xFF, 0xFD, 0xE3, 0xFF);
        public static Color RM_MOVES_BOTTOM = new Color32(0xEC, 0xDF, 0xDE, 0xFF);
        public static Color RM_NUM_OUTLINE  = new Color32(0x22, 0x03, 0x4F, 0xFF);
        public static Color RM_NUM_LIP      = new Color32(0x22, 0x03, 0x4F, 0xFF);
        private static Material s_rmNumMat; private static TMP_FontAsset s_rmNumMatFont;
        public static void ApplyRMNumberStyle(TMP_Text t, Color top, Color bottom)
        {
            if (t == null) return;
            var font = GameFont.GetNumberTMP(); if (font == null) return;
            float k = GameFont.SpreadScaleVsNunito(font);   // values below are tuned on Nunito
            if (s_rmNumMat == null || s_rmNumMatFont != font)
            {
                s_rmNumMat = new Material(font.material) { name = "HUDRoyalMatchNumber" };
                // OUTLINE_ON: Nunito's material is TMP_SDF-Mobile, where the outline is a shader_feature — without the
                // keyword _OutlineWidth does NOTHING. Every outline set this way before 2026-10-22 was invisible.
                s_rmNumMat.EnableKeyword("OUTLINE_ON");
                s_rmNumMat.SetFloat("_OutlineWidth", Mathf.Min(0.9f, RM_NUM_OUTLINE_W * k));
                s_rmNumMat.SetColor("_OutlineColor", RM_NUM_OUTLINE);
                s_rmNumMat.SetFloat("_FaceDilate", Mathf.Min(0.5f, RM_NUM_DILATE * k));
                s_rmNumMat.EnableKeyword("UNDERLAY_ON");
                s_rmNumMat.SetColor("_UnderlayColor", RM_NUM_LIP);
                s_rmNumMat.SetFloat("_UnderlayOffsetX", 0f);
                s_rmNumMat.SetFloat("_UnderlayOffsetY", Mathf.Max(-1f, RM_NUM_LIP_Y * k));
                s_rmNumMat.SetFloat("_UnderlayDilate", Mathf.Min(1f, (RM_NUM_OUTLINE_W + RM_NUM_DILATE) * k));   // lip = the stroked shape, dropped
                s_rmNumMat.SetFloat("_UnderlaySoftness", 0f);
                s_rmNumMatFont = font;
            }
            t.font = font;
            t.fontSharedMaterial = s_rmNumMat;
            t.enableVertexGradient = true;
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
            t.color = Color.white;
            t.UpdateMeshPadding();
        }

        // ── HUD TEXT RECIPE "D" (2026-10-31, Spencer picked D from composition/library_home/game_hud_stroke_options.png; the level
        // star gets a thicker stroke "to stand out in hierarchy"). TEXT_TREATMENT_RESEARCH.md tier 3:
        //   moves number = FLAT dark ink on the cream box (no outline, no drop) - RM/Toon Blast style;
        //   goal counts  = cream face + ink stroke (~5% cap) + hard drop (~7% cap);
        //   level star   = cream face + the star's own dark blue, thicker stroke (~9% cap) + drop.
        // WordSlop Button SDF (pad 9 / pt 90) - Montserrat's atlas (pad 3) can't hold a 7% drop. Units = TMP material units on that
        // asset, starting from ArtButton's fitted 0.19 outline = ~3% cap / -0.6 offset = ~8% drop. Tune here.
        public static bool  HUD_RECIPE_D = true;
        public static Color HUD_INK   = new Color32(0x21, 0x0C, 0x51, 0xFF);   // tab purple at S85 V32
        public static Color HUD_CREAM = new Color32(0xFF, 0xF6, 0xD8, 0xFF);
        public static Color STAR_LINE = new Color32(0x03, 0x37, 0x4C, 0xFF);   // the star's blue at S95 V30
        public static Color MOVES_RED = new Color32(0xC8, 0x24, 0x1C, 0xFF), MOVES_GOLD = new Color32(0xC9, 0x7A, 0x00, 0xFF);
        public static float D_STROKE = 0.16f, D_DROP = -0.75f, STAR_STROKE = 0.16f, STAR_DROP = -0.75f;
        // 11-03 RK NUMBER STYLE (Spencer: match the Royal Kingdom HUD numbers - ref ~/Documents/WordDrop_Art/number_style_1103/rk_hud.png).
        // MEASURED on its "30": fill is a vertical GRADIENT, near-white cream (FFFCEA) at the top -> warm pale yellow (FFF4BC) at the
        // bottom; outline ~3.5% of cap; the dark extrusion goes down ~7% of cap AND right ~3.5% (dx/dy 0.5); outline = the darkest
        // value of the plate it sits on (ours already: HUD_INK / STAR_LINE). false = the 10-31 flat-cream straight-down recipe.
        public static bool  RK_NUM_STYLE = true;
        public static Color RK_FILL_TOP = new Color32(0xFF, 0xFC, 0xEA, 0xFF), RK_FILL_BOT = new Color32(0xFF, 0xF0, 0xB0, 0xFF);
        public static float RK_DROP_X = 0.5f;   // extrusion x as a fraction of its y
        public static bool  MOVES_RK = true; public static float MOVES_RK_SIZE = 1.48f;   // moves number: RK chunky style + size (33% -> 49% of its box)   // 10-31 measured in-game: 0.32 drew ~10% of cap (D = 5%), star 0.55 drew ~17%; Spencer "just do what you did in D"
        private static readonly System.Collections.Generic.Dictionary<string, Material> s_recipeMats = new System.Collections.Generic.Dictionary<string, Material>();
        private static TMP_FontAsset RecipeFont() => Resources.Load<TMP_FontAsset>("WordSlop Button SDF") ?? GameFont.GetNumberTMP();
        private static Material RecipeMat(TMP_FontAsset font, Color line, float stroke, float drop)
        {
            string key = $"{font.name}|{ColorUtility.ToHtmlStringRGB(line)}|{stroke}|{drop}";
            if (s_recipeMats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(font.material) { name = "HUDRecipe_" + key };
            if (stroke > 0f)
            {
                m.EnableKeyword("OUTLINE_ON");
                m.SetFloat("_OutlineWidth", stroke); m.SetColor("_OutlineColor", line);
                m.SetFloat("_FaceDilate", stroke * 0.5f);                       // push the stroke OUTSIDE the letter
                m.EnableKeyword("UNDERLAY_ON"); m.DisableKeyword("UNDERLAY_INNER");
                m.SetColor("_UnderlayColor", line);
                m.SetFloat("_UnderlayOffsetX", RK_NUM_STYLE ? -drop * RK_DROP_X : 0f); m.SetFloat("_UnderlayOffsetY", drop);   // 11-03 RK: the extrusion leans down-RIGHT
                m.SetFloat("_UnderlayDilate", stroke); m.SetFloat("_UnderlaySoftness", 0f);   // the stroked shape, dropped straight down
            }
            else { m.DisableKeyword("OUTLINE_ON"); m.DisableKeyword("UNDERLAY_ON"); m.SetFloat("_OutlineWidth", 0f); m.SetFloat("_FaceDilate", 0.04f); }
            s_recipeMats[key] = m; return m;
        }
        // SIZE FIX (10-31, Spencer: "it shrunk the size of the 1"): WordSlop's line box is ~1.6 em (Montserrat ~1.2) and its cap
        // 0.594 em (Montserrat 0.70), so TMP auto-size - which fits the whole LINE in the rect - drew every number ~35% smaller in
        // the same box. RecipeFit grows the text's area vertically (negative margins, the rect itself untouched) and the max size
        // once, so the digits come back to the Montserrat cap height.
        public static float RECIPE_MARGIN = 0.27f, RECIPE_MAX_MUL = 1.2f, MOVES_NUM_SHIFT = 0.094f;
        private class RecipeFit : MonoBehaviour
        {
            public float shiftDown;   // fraction of the rect height to move the text's centre down
            private TMP_Text _t; private float _h = -1f;
            private void LateUpdate()
            {
                if (_t == null) _t = GetComponent<TMP_Text>(); if (_t == null) return;
                float h = _t.rectTransform.rect.height;
                if (h <= 0f || Mathf.Abs(h - _h) < 0.5f) return;
                _h = h; float m = h * RECIPE_MARGIN, d = h * shiftDown * 2f;   // top margin +2d moves the centre down by d
                _t.margin = new Vector4(0f, -m + d, 0f, -m);
            }
        }
        private static void RecipeSize(TMP_Text t)
        {
            if (t.GetComponent<RecipeFit>() != null) return;                // once per text
            t.gameObject.AddComponent<RecipeFit>();
            if (t.enableAutoSizing) t.fontSizeMax *= RECIPE_MAX_MUL; else t.fontSize *= RECIPE_MAX_MUL;
        }

        /// <summary>Cream face + <paramref name="line"/> stroke + hard drop (goal counts, level star).</summary>
        public static void ApplyRecipeCount(TMP_Text t, Color line, float stroke, float drop, TMP_FontAsset fontOverride = null)
        {
            var font = fontOverride != null ? fontOverride : RecipeFont(); if (t == null || font == null) return;
            t.font = font; t.fontSharedMaterial = RecipeMat(font, line, stroke, drop);
            if (RK_NUM_STYLE) { t.color = Color.white; t.enableVertexGradient = true; t.colorGradient = new VertexGradient(RK_FILL_TOP, RK_FILL_TOP, RK_FILL_BOT, RK_FILL_BOT); }
            else { t.enableVertexGradient = false; t.color = HUD_CREAM; }
            t.fontStyle = FontStyles.Normal; t.UpdateMeshPadding(); RecipeSize(t);
        }
        /// <summary>Flat ink, no outline/drop (the moves number on its cream box).</summary>
        public static void ApplyRecipeFlat(TMP_Text t)
        {
            var font = RecipeFont(); if (t == null || font == null) return;
            t.font = font; t.fontSharedMaterial = RecipeMat(font, HUD_INK, 0f, 0f);
            t.enableVertexGradient = false; t.color = HUD_INK; t.fontStyle = FontStyles.Normal; t.UpdateMeshPadding(); RecipeSize(t);
        }
        private static Color MovesInk  => HUD_RECIPE_D ? HUD_INK : Color.white;
        /// <summary>11-03: the moves number's resting colour - white under the RK gradient style (the vertex gradient IS the colour;
        /// dark ink multiplied it to a blob - Spencer's 11:46 shot), else the old flat ink.</summary>
        private static Color MovesBase => (MOVES_RK && RK_NUM_STYLE) ? Color.white : MovesInk;
        private static Vector3 MovesRestScale => Vector3.one * (MOVES_RK ? MOVES_RK_SIZE : 1f);
        /// <summary>11-03 Spencer: "remove the red colour when you get low on moves ... and take out that bubble that expands behind it".
        /// false = the moves number keeps its normal colour when low, and the danger bubble never shows.</summary>
        public static bool MOVES_LOW_WARNING = false;
        private static Color MovesRed  => !MOVES_LOW_WARNING ? MovesBase : HUD_RECIPE_D ? MOVES_RED : new Color(1f, 0.42f, 0.35f);

        private static readonly System.Collections.Generic.Dictionary<string, Material> s_mkOutlineMats = new System.Collections.Generic.Dictionary<string, Material>();
        private static void MkSetFont(TMP_Text t, TMP_FontAsset font, float outline, Color32 outlineCol)
        {
            if (t == null || font == null) return;
            // Same route as the badges, which render correctly: a material COPIED from this font's own material with the
            // outline baked in, assigned as the shared material. Never the .outlineWidth setter on a reused text — that
            // instanced the material the text already had, which is how the plaques kept garbling.
            string key = font.name + "|" + outline + "|" + outlineCol;
            if (!s_mkOutlineMats.TryGetValue(key, out var m) || m == null)
            {
                m = new Material(font.material) { name = "HUDOutline_" + font.name };
                m.EnableKeyword("OUTLINE_ON");   // TMP_SDF-Mobile: no keyword = no outline
                m.SetFloat("_OutlineWidth", outline); m.SetColor("_OutlineColor", outlineCol);
                s_mkOutlineMats[key] = m;
            }
            t.font = font;
            t.fontSharedMaterial = m;
            t.UpdateMeshPadding();
        }
        private void MkPlace(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0 / MK_W, 1f - y1 / MK_H); rt.anchorMax = new Vector2(x1 / MK_W, 1f - y0 / MK_H);
            rt.offsetMin = rt.offsetMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
        }
        private Image MkImage(Transform parent, string name, Sprite sprite, Color col, bool sliced = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.sprite = sprite; img.color = col; img.raycastTarget = false;
            if (sliced) img.type = Image.Type.Sliced; else img.preserveAspect = true;
            return img;
        }
        private static void Inset(RectTransform rt, float frac)
        {
            rt.anchorMin = new Vector2(frac, frac); rt.anchorMax = new Vector2(1f - frac, 1f - frac); rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        private static Sprite s_mkDisc, s_mkStar;
        /// <summary>Antialiased white disc (4x4 supersampled).</summary>
        private static Sprite MkDisc()
        {
            if (s_mkDisc != null) return s_mkDisc;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N]; float r = N * 0.5f;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                int hit = 0; for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                { float dx = x + (sx + 0.5f) / 4f - r, dy = y + (sy + 0.5f) / 4f - r; if (dx * dx + dy * dy <= (r - 0.5f) * (r - 0.5f)) hit++; }
                px[y * N + x] = new Color(1f, 1f, 1f, hit / 16f);
            }
            tex.SetPixels(px); tex.Apply();
            return s_mkDisc = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }
        /// <summary>Antialiased white 5-point star with soft rounded look (inner radius 0.5), 4x4 supersampled.</summary>
        private static Sprite MkStar()
        {
            if (s_mkStar != null) return s_mkStar;
            const int N = 160; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var poly = new Vector2[10]; float R = N * 0.49f, ri = R * 0.52f; var c = new Vector2(N * 0.5f, N * 0.53f);
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2f + i * Mathf.PI / 5f; float rr = (i % 2 == 0) ? R : ri; poly[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr; }
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                {
                    var p = new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f); bool inside = false;
                    for (int i = 0, j = 9; i < 10; j = i++)
                        if (((poly[i].y > p.y) != (poly[j].y > p.y)) && (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)) inside = !inside;
                    if (inside) hit++;
                }
                px[y * N + x] = new Color(1f, 1f, 1f, hit / 16f);
            }
            tex.SetPixels(px); tex.Apply();
            return s_mkStar = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Restyle one existing HUD panel (frame + label + inner) as a cream box with a purple plaque on its top edge.</summary>
        private void MkRestylePanel(GameObject panel, TextMeshProUGUI label, RectTransform inner, float x0, float x1, TMP_FontAsset font)
        {
            if (panel == null) return;
            panel.transform.SetParent(_mkRoot, false);
            MkPlace((RectTransform)panel.transform, x0, 233f, x1, 411f);
            var frImg = panel.GetComponent<Image>();
            if (frImg != null) { frImg.sprite = TileRenderer.CreateSolidRoundedRect(120, 120, 30, Color.white); frImg.type = Image.Type.Sliced; frImg.color = MK_CREAM_EDGE; }
            if (inner != null)
            {
                inner.anchorMin = new Vector2(0.015f, 0.05f); inner.anchorMax = new Vector2(0.985f, 0.985f); inner.offsetMin = inner.offsetMax = Vector2.zero;
                var inImg = inner.GetComponent<Image>();
                if (inImg != null) { inImg.sprite = TileRenderer.CreateSolidRoundedRect(120, 120, 28, Color.white); inImg.type = Image.Type.Sliced; inImg.color = MK_CREAM; }
            }
            // plaque: 215 x 64 design units, centred on the box's top edge
            float boxW = x1 - x0, halfW = 108f / boxW, halfH = 32f / 178f;
            var plq = MkImage(panel.transform, "Plaque", TileRenderer.CreateSolidRoundedRect(120, 60, 26, Color.white), MK_BAR_EDGE, sliced: true);
            var prt = plq.rectTransform; prt.anchorMin = new Vector2(0.5f - halfW, 1f - halfH); prt.anchorMax = new Vector2(0.5f + halfW, 1f + halfH); prt.offsetMin = prt.offsetMax = Vector2.zero;
            var plqIn = MkImage(plq.transform, "Fill", TileRenderer.CreateSolidRoundedRect(120, 60, 24, Color.white), MK_PLAQUE, sliced: true);
            plqIn.rectTransform.anchorMin = new Vector2(0.025f, 0.09f); plqIn.rectTransform.anchorMax = new Vector2(0.975f, 0.91f);
            plqIn.rectTransform.offsetMin = plqIn.rectTransform.offsetMax = Vector2.zero;
            if (label != null)
            {
                var lrt = label.rectTransform; lrt.SetParent(plq.transform, false);
                lrt.anchorMin = new Vector2(0.06f, 0.08f); lrt.anchorMax = new Vector2(0.94f, 0.92f); lrt.offsetMin = lrt.offsetMax = Vector2.zero;
                label.fontSizeMax = 40f; label.fontSizeMin = 8f; label.enableAutoSizing = true;
                label.color = Color.white;
                if (font != null) MkSetFont(label, font, 0.18f, MK_INK); else { label.outlineWidth = 0.18f; label.outlineColor = MK_INK; }
                label.transform.SetAsLastSibling();
            }
        }

        private void ApplyMockupLayout(Transform canvasRoot, GameObject barGO)
        {
            // the old full-width strip becomes invisible — the mockup floats its bar over the background
            var barImg = barGO.GetComponent<Image>(); if (barImg != null) barImg.color = new Color(0f, 0f, 0f, 0f);
            var ext = barGO.transform.Find("BarTopExtend"); if (ext != null) ext.gameObject.SetActive(false);
            var topFill = canvasRoot.Find("HUDTopFill"); if (topFill != null) topFill.gameObject.SetActive(false);

            var rootGO = new GameObject("MockupHUD", typeof(RectTransform));
            rootGO.transform.SetParent(canvasRoot, false);
            _mkRoot = (RectTransform)rootGO.transform;
            _mkRoot.anchorMin = new Vector2(0f, 1f); _mkRoot.anchorMax = new Vector2(1f, 1f); _mkRoot.pivot = new Vector2(0.5f, 1f);
            _mkRoot.sizeDelta = Vector2.zero; _mkRoot.anchoredPosition = Vector2.zero;
            var fit = rootGO.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight; fit.aspectRatio = MK_W / MK_H;

            // bar: dark edge + body
            var barEdge = MkImage(_mkRoot, "BarEdge", TileRenderer.CreateSolidRoundedRect(160, 160, 60, Color.white), MK_BAR_EDGE, sliced: true);
            MkPlace(barEdge.rectTransform, 13f, 190f, 1167f, 457f);
            var barBody = MkImage(barEdge.transform, "BarBody", TileRenderer.CreateSolidRoundedRect(160, 160, 54, Color.white), MK_BAR_BODY, sliced: true);
            barBody.rectTransform.anchorMin = new Vector2(0.006f, 0.07f); barBody.rectTransform.anchorMax = new Vector2(0.994f, 0.88f);
            barBody.rectTransform.offsetMin = barBody.rectTransform.offsetMax = Vector2.zero;

            // portrait: purple ring > blue ring > photo disc (placeholder)
            var ring = MkImage(_mkRoot, "PortraitRing", MkDisc(), MK_BAR_EDGE); MkPlace(ring.rectTransform, 11f, 147f, 361f, 497f);
            var ringMid = MkImage(ring.transform, "Mid", MkDisc(), MK_BAR_BODY); Inset(ringMid.rectTransform, 0.035f);
            var blue = MkImage(ring.transform, "Blue", MkDisc(), MK_RING_BLUE); Inset(blue.rectTransform, 0.085f);
            var photo = MkImage(ring.transform, "Photo", MkDisc(), new Color(0.86f, 0.90f, 0.97f, 1f)); Inset(photo.rectTransform, 0.13f);
            _mkPortrait = photo;
            // 2026-10-22 Spencer's placeholder avatar (Documents/2profile copy.png -> Resources/Goals/profile_placeholder):
            // a bust, so the disc MASKS it and the shoulders run off the bottom of the circle like a real profile photo.
            var pTex = Resources.Load<Texture2D>(PROFILE_ASSET);
            if (pTex != null)
            {
                var mask = photo.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = true;
                var avatar = MkImage(photo.transform, "Avatar",
                    Sprite.Create(pTex, new Rect(0, 0, pTex.width, pTex.height), new Vector2(0.5f, 0.5f), 100f), Color.white);
                avatar.rectTransform.anchorMin = new Vector2(0.10f, -0.06f); avatar.rectTransform.anchorMax = new Vector2(0.90f, 0.86f);
                avatar.rectTransform.offsetMin = avatar.rectTransform.offsetMax = Vector2.zero;
            }

            // level star
            var star = MkImage(_mkRoot, "LevelStar", MkStar(), MK_STAR_GOLD); MkPlace(star.rectTransform, 132f, 375f, 270f, 515f);
            var starIn = MkImage(star.transform, "Blue", MkStar(), MK_STAR_BLUE); Inset(starIn.rectTransform, 0.13f);
            var numGO = new GameObject("LevelNum", typeof(RectTransform)); numGO.transform.SetParent(star.transform, false);
            var nrt = (RectTransform)numGO.transform; nrt.anchorMin = new Vector2(0.2f, 0.18f); nrt.anchorMax = new Vector2(0.8f, 0.78f); nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            _mkStarNum = numGO.AddComponent<TextMeshProUGUI>();
            var f = BadgeFont(); if (f != null) _mkStarNum.font = f;
            _mkStarNum.alignment = TextAlignmentOptions.Center; _mkStarNum.enableAutoSizing = true; _mkStarNum.fontSizeMin = 8f; _mkStarNum.fontSizeMax = 60f;
            _mkStarNum.raycastTarget = false; _mkStarNum.text = "";
            ApplyRMNumberStyle(_mkStarNum, RM_MOVES_TOP, RM_MOVES_BOTTOM);   // same palette as every HUD number   // 2026-10-22: same treatment as the score pop-ups

            // GOAL + MOVES boxes = the existing panels, re-laid-out
            var labelFont = BadgeFont();
            MkRestylePanel(_objectivePanel, _objectivePanelLabel, _objectivePanelInner, 410f, 868f, labelFont);
            MkRestylePanel(_movesPanel, _movesPanelLabel, _movesPanelInner, 915f, 1117f, labelFont);
            if (_scorePanelNum != null) { _scorePanelNum.fontSizeMax = 64f; _scorePanelNum.color = MK_INK; }
            if (_topOutNumText != null)
            {
                _topOutNumText.fontSizeMax = 72f;
                // 11-03 v2: fontSizeMax didn't grow it - auto-size is capped by the text rect. Scale the drawn number instead.
                _topOutNumText.rectTransform.localScale = MovesRestScale;
                // 11-03 (Spencer "give it a shot"): RK's moves number is the same chunky outlined style as the goal counts, and BIG -
                // measured 49% of its cream box's height (ours was 33%) -> x1.48. The outline is the HUD's dark purple ink.
                if (MOVES_RK) ApplyRecipeCount(_topOutNumText, HUD_INK, D_STROKE, D_DROP);
                else if (HUD_RECIPE_D) ApplyRecipeFlat(_topOutNumText); else ApplyRMNumberStyle(_topOutNumText, RM_MOVES_TOP, RM_MOVES_BOTTOM);
                // 10-31 Spencer: centre the number in the VISIBLE cream (below the Moves tab), not the whole box. Measured: visible
                // y 260-410 (centre 335), digits centred at 317 -> down ~18 of the ~192-unit panel.
                var mfit = _topOutNumText.GetComponent<RecipeFit>(); if (mfit != null) mfit.shiftDown = MOVES_NUM_SHIFT;
            }
            if (_topOutBubble != null) _topOutBubble.rectTransform.sizeDelta = new Vector2(110f, 110f);

            _mkChrome = new[] { barEdge.gameObject, ring.gameObject, star.gameObject };
            foreach (var g in _mkChrome) g.SetActive(false);   // shown with the in-run panels (RefreshMockupHud)
            _hudBarRT = _mkRoot;   // the level-entry drop-in slides the new layout
            if (ART_HUD) ApplyArtHud(barEdge.gameObject, ring.gameObject, star.gameObject, photo);
            WDLog.Log("[MockupHUD] layout applied");
        }
        private Image _mkPortrait; private GameObject[] _mkChrome;

        // ══ ART HUD (2026-10-29) ════════════════════════════════════════════════════════════════════════════════
        // Spencer's in-level HUD from his newboard-Recovered.psd, rebuilt to the style guide (our gold stack, our contact shadows,
        // his purple + panels + baked Goals/Moves/Rewards labels): ~/Documents/WordDrop_Art/vector_buttons/hud/psd_hud
        // (export_text_flat.jsx -> export_1x.jsx -> merge_1x.py -> swap_gold.py -> make_ring.py -> export_game.py).
        // Resources/UI/HUD: hud_bar_goals / hud_bar_rewards = the whole 1179 x 540 band at 2x; ring_track + ring_fill = square crops
        // centred on the ring; ring_cap_start / _end = the rounded fill ends; hud_star; hud_layout.json = positions (design units)
        // + the ring's measured band edges per degree (his ring is slightly elliptical). LIVE on top: goal icons + counts, moves,
        // the level number, the avatar. The PROGRESS RING starts behind the star and fills CLOCKWISE with the level's goal progress.
        // ART_HUD = false -> the placeholder mockup HUD (2026-10-22) as before.
        public static bool ART_HUD = true;
        public static float GOAL_SCALE_1 = 1f, GOAL_SCALE_2 = 1f;   // 10-31 Spencer picked the smaller size (was 1.3 / 1.15, the 10-29 "fill the panel" scale)
        public static float RING_FINISH_SPEED = 0.35f;   // min fill speed (per second) on the way to FULL - no slow tail before the star
        public static float RING_EASE = 2.2f, RING_MAX_SPEED = 0.45f;   // 10-29 Spencer: grow 'a little bit slower' (was 6/s, no cap)                       // ring catch-up speed (per second, exponential)
        // GROWING FX (2026-10-29, Spencer: "can the status bar light up or do something to signify that it is making progress
        // while it grows?"): while the fill is catching up, a bright glow rides its moving end, sparks fly off it, and the cap
        // pulses; all fade out once it has caught up. RING_FX = false turns them off.
        public static bool RING_FX = false;   // 10-29 Spencer: "i dont like the progress bar glow" - off (code kept)
        public static Color RING_GLOW = new Color32(0xB8, 0xE8, 0xFF, 0xFF);
        private Image _artGlow, _artFillLit, _artCapLitB; private float _ringGlowA, _nextSpark;
        // ADDITIVE GLOW v3 (10-29, Spencer: the lit copy "looks cheap ... what would make it look more professional?"):
        // core (hot middle of the filled tube) + halo (glow stack hugging the tube) on WordDrop/AdditiveSprite, both radial-filled
        // with the fill; a SHEEN sprite (34-deg highlight) rotated along the filled arc from the star to the tip; a soft tip bloom.
        public static Vector2 STAR_NUM_CENTRE = new Vector2(0.500f, 0.463f);   // 11-03 v2: MEASURED - digit centre lands on the blue face's bbox centre (0.53 put it 11 px low)   // 11-03: number on the star's optical centre (x, y down); x<=0 = the layout's old box
        public static bool STAR_DEPTH = true; private Image _artStarBack;
        // GOLD PORTRAIT FRAME (11-02, Spencer: "ditch the progress bar and just have the owl bigger inside a golden frame", mock
        // panels/owl_frame_1102/full_compare.png v7 approved: "it looks fantastic"). The progress ring is hidden; the photo grows to
        // fill the old ring and sits on the bar art's OUTER gold ring centre (fitted 204.43,320.48 r161.2 - 1.4px off the photo, so
        // centring on the photo let the old ring peek out at the bottom). The rim copies Royal Kingdom's king-portrait rim (measured:
        // flat saturated gold 5% of the portrait width, bright lip at both edges, orange fall-off inside, 1-2px dark lines).
        // The star moves out to the new rim (+35 down) and hud_star_back.png is now a downward contact shadow, not a purple ring.
        public static bool PORTRAIT_FRAME = true;
        public static float FRAME_CX = 204.43f, FRAME_CY = 320.48f, FRAME_R = 148f, FRAME_STAR_DROP = 35f;
        private const float FRAME_GOLD = 0.10f, FRAME_LINE = 2f, FRAME_SHADOW_PAD = 26f;   // gold width / photo r; outline px; shadow room
        private static Sprite s_frame; private Image _portraitFrame;
        private static Sprite FrameSprite()
        {
            if (s_frame != null) return s_frame;
            const int N = 768; float rIn = FRAME_R, rOut = FRAME_R * (1f + FRAME_GOLD), box = rOut + FRAME_LINE + FRAME_SHADOW_PAD;
            float s = box * 2f / N, c = N * 0.5f;
            var stops = new[] { (0.00f, new Color32(0xEF, 0x96, 0x00, 0xFF)), (0.13f, new Color32(0xFD, 0xCC, 0x05, 0xFF)), (0.32f, new Color32(0xFC, 0xB1, 0x00, 0xFF)),
                                (0.58f, new Color32(0xF9, 0xB7, 0x00, 0xFF)), (0.76f, new Color32(0xFF, 0xCF, 0x00, 0xFF)), (0.90f, new Color32(0xD2, 0x70, 0x08, 0xFF)), (1.00f, new Color32(0xA6, 0x46, 0x0C, 0xFF)) };
            Color line = new Color32(0x20, 0x0A, 0x54, 0xFF), shade = new Color32(0x14, 0x06, 0x32, 0xFF);
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f - c) * s, dy = (y + 0.5f - c) * s, r = Mathf.Sqrt(dx * dx + dy * dy);
                // drop shadow of the frame onto the HUD: 8px down, soft ~10px, outside the frame only (y up: down = +8 on dy)
                float rs = Mathf.Sqrt(dx * dx + (dy + 8f) * (dy + 8f));
                float sh = 0.59f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rs - (rOut + FRAME_LINE) + 10f) / 20f)));
                Color o = new Color(shade.r, shade.g, shade.b, r > rOut + FRAME_LINE - 0.5f ? sh : 0f);
                // dark outline ring (outside 2px + inside 2px)
                float aLine = Mathf.Clamp01(r - (rIn - FRAME_LINE) + 0.5f) * Mathf.Clamp01(rOut + FRAME_LINE - r + 0.5f);
                o = Over(o, new Color(line.r, line.g, line.b, aLine));
                // gold tube
                float aGold = Mathf.Clamp01(r - rIn + 0.5f) * Mathf.Clamp01(rOut - r + 0.5f);
                if (aGold > 0f)
                {
                    float t = Mathf.Clamp01((rOut - r) / (rOut - rIn)); Color g = stops[stops.Length - 1].Item2;
                    for (int i = 1; i < stops.Length; i++) if (t <= stops[i].Item1) { g = Color.Lerp(stops[i - 1].Item2, stops[i].Item2, (t - stops[i - 1].Item1) / (stops[i].Item1 - stops[i - 1].Item1)); break; }
                    g.a = aGold; o = Over(o, g);
                }
                px[y * N + x] = o;
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px); tex.Apply(false, true);
            return s_frame = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }
        private static Color Over(Color under, Color top)
        {
            float a = top.a + under.a * (1f - top.a); if (a <= 0f) return new Color(0, 0, 0, 0);
            Color c = (top * top.a + under * under.a * (1f - top.a)) / a; c.a = a; return c;
        }
        private Image _artStar; private Image _addCore, _addHalo, _addSheen, _addTip, _addTipHalo; private float _sheenT = -1f, _sheenNext; private static Material s_ringAddMat;
        public static float RING_GLOW_MAX = 0.85f, RING_SHEEN_TIME = 0.75f, RING_SHEEN_GAP = 0.35f;
        private static Material RingAddMat()
        {
            if (s_ringAddMat != null) return s_ringAddMat;
            var sh = Shader.Find("WordDrop/AdditiveSprite"); if (sh == null) sh = Resources.Load<Shader>("Shaders/AdditiveSprite");
            if (sh != null) s_ringAddMat = new Material(sh) { name = "RingAdditive" };
            return s_ringAddMat;
        }
        private Image AddRingLayer(string name, string sprite, bool filled)
        {
            var img = MkImage(_artRing, name, ArtSprite(sprite), new Color(1f, 1f, 1f, 0f)); img.preserveAspect = false;
            var m = RingAddMat(); if (m != null) img.material = m;
            if (filled) { Stretch(img.rectTransform); img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Bottom; img.fillClockwise = true; }
            return img;
        }
        /// <summary>FX menu test: >= 0 overrides the ring's progress (0..1); -1 = real goal progress.</summary>
        public static float RING_TEST = -1f;
        private int _ringStage = int.MinValue;
        [System.Serializable] private class ArtHudLayout
        {
            public float bandW, bandH; public float[] ringBox; public float[] ringCentrePx; public float ringBoxPx;
            public float capWidthPx; public float[] bandInPx, bandOutPx; public float[] star, starNum, photo, goalsPanel, movesPanel;
        }
        private ArtHudLayout _art; private Image _artBar, _artFill, _artCapA, _artCapB; private RectTransform _artRing;
        private Sprite _artBarGoals, _artBarRewards; private float _ringShown = -1f; private bool _ringFullFx;
        private static Sprite ArtSprite(string n) => Resources.Load<Sprite>("UI/HUD/" + n);
        private void ApplyArtHud(GameObject barPh, GameObject ringPh, GameObject starPh, Image photo)
        {
            var json = Resources.Load<TextAsset>("UI/HUD/hud_layout");
            _artBarGoals = ArtSprite("hud_bar_goals"); _artBarRewards = ArtSprite("hud_bar_rewards");
            if (json == null || _artBarGoals == null) { WDLog.Log("[ArtHUD] art missing - placeholder HUD kept"); return; }
            _art = JsonUtility.FromJson<ArtHudLayout>(json.text);
            // placeholders off for good (the photo disc is kept: reparented below)
            if (photo != null) photo.transform.SetParent(_mkRoot, false);
            foreach (var g in new[] { barPh, ringPh, starPh }) if (g != null) g.SetActive(false);
            // the bar band, behind everything
            _artBar = MkImage(_mkRoot, "ArtBar", _artBarGoals, Color.white); _artBar.preserveAspect = false;
            MkPlace(_artBar.rectTransform, 0f, 0f, _art.bandW, _art.bandH); _artBar.transform.SetAsFirstSibling();
            // panels: the art draws the boxes, tabs and labels - keep the panels (goal icons, counts, moves live inside) but
            // move them onto the art's boxes and make their own chrome invisible
            ArtPanel(_objectivePanel, _objectivePanelInner, _art.goalsPanel);
            ArtPanel(_movesPanel, _movesPanelInner, _art.movesPanel);
            // ring: track + radial fill (origin bottom = behind the star, clockwise) + two rounded caps
            var ringGO = new GameObject("ArtRing", typeof(RectTransform)); ringGO.transform.SetParent(_mkRoot, false);
            _artRing = (RectTransform)ringGO.transform;
            MkPlace(_artRing, _art.ringBox[0], _art.ringBox[1], _art.ringBox[2], _art.ringBox[3]);
            var track = MkImage(_artRing, "Track", ArtSprite("ring_track"), Color.white); Stretch(track.rectTransform);
            _artFill = MkImage(_artRing, "Fill", ArtSprite("ring_fill"), Color.white); Stretch(_artFill.rectTransform);
            _artFill.type = Image.Type.Filled; _artFill.fillMethod = Image.FillMethod.Radial360;
            _artFill.fillOrigin = (int)Image.Origin360.Bottom; _artFill.fillClockwise = true; _artFill.fillAmount = 0f;
            _artCapA = MkImage(_artRing, "CapStart", ArtSprite("ring_cap_end"), Color.white);    // fixed at the star (6 o'clock)
            _artCapB = MkImage(_artRing, "CapEnd", ArtSprite("ring_cap_start"), Color.white);    // rides the moving end
            _artCapA.preserveAspect = _artCapB.preserveAspect = false;
            _artGlow = MkImage(_artRing, "Glow", WordDropFX.SoftDot(), new Color(RING_GLOW.r, RING_GLOW.g, RING_GLOW.b, 0f));
            _artGlow.preserveAspect = false; _artGlow.gameObject.SetActive(false);
            // WHOLE-BAR LIGHT-UP (10-29 v2, Spencer: effects "a bit much ... focused on the tip ... not the entire status bar"):
            // a lit copy of the fill (lighter, cyan) on top of it, same fill amount, faded in while it grows + a gentle pulse
            _artFillLit = MkImage(_artRing, "FillLit", ArtSprite("ring_fill_lit"), new Color(1f, 1f, 1f, 0f)); Stretch(_artFillLit.rectTransform);
            _artFillLit.type = Image.Type.Filled; _artFillLit.fillMethod = Image.FillMethod.Radial360;
            _artFillLit.fillOrigin = (int)Image.Origin360.Bottom; _artFillLit.fillClockwise = true;
            _artCapLitB = MkImage(_artRing, "CapEndLit", ArtSprite("ring_cap_start_lit"), new Color(1f, 1f, 1f, 0f)); _artCapLitB.preserveAspect = false;
            _artCapA.transform.SetAsLastSibling(); _artCapB.transform.SetAsLastSibling(); _artCapLitB.transform.SetAsLastSibling();
            _addHalo = AddRingLayer("GlowHalo", "ring_add_halo", true);
            _addCore = AddRingLayer("GlowCore", "ring_add_core", true);
            _addSheen = AddRingLayer("Sheen", "ring_add_sheen", false); Stretch(_addSheen.rectTransform);
            _addSheen.rectTransform.pivot = new Vector2(_art.ringCentrePx[0] / _art.ringBoxPx, 1f - _art.ringCentrePx[1] / _art.ringBoxPx);   // rotate about the ring centre
            _addTip = AddRingLayer("GlowCapCore", "ring_add_cap_core", false);   // the moving cap's own core + halo light (make_ring_glow.py)
            _addTipHalo = AddRingLayer("GlowCapHalo", "ring_add_cap_halo", false);
            if (PORTRAIT_FRAME) _artRing.gameObject.SetActive(false);   // 11-02: no progress ring - the goal counter is the progress
            // avatar in the photo well (the art's grey well), then the star + live level number on top
            if (photo != null)
            {
                MkPlace(photo.rectTransform, _art.photo[0] - _art.photo[2], _art.photo[1] - _art.photo[2], _art.photo[0] + _art.photo[2], _art.photo[1] + _art.photo[2]);
                if (PORTRAIT_FRAME) MkPlace(photo.rectTransform, FRAME_CX - FRAME_R - 1f, FRAME_CY - FRAME_R - 1f, FRAME_CX + FRAME_R + 1f, FRAME_CY + FRAME_R + 1f);   // +1: tucks under the inner line
                photo.color = new Color32(0x5C, 0xA6, 0xF0, 0xFF);
                // DEFAULT AVATAR = the preview's (2026-10-29 Spencer: "i dont like that profile icon ... use the one you were using
                // in the preview"): blue ground + soft white bust + recess shading, already circular. The old bust is hidden; a
                // real profile picture can later go into the "Avatar" child again.
                if (PlayerProfile.Avatar != null)
                {
                    PlayerProfile.Bind(photo);   // the SAME picture as the home-screen bar (2026-10-29), kept in sync
                    var oldAv = photo.transform.Find("Avatar"); if (oldAv != null) oldAv.gameObject.SetActive(false);
                }
                OwlPortrait.Attach(_mkRoot, photo);   // 11-01 placeholder mascot: owl in the portrait, head over the ring (under the star)
                if (PORTRAIT_FRAME)
                {   // above the masked photo (+ the owl's mask-edge line), below his unmasked head so the tufts break over the gold
                    var frame = MkImage(_mkRoot, "PortraitFrame", FrameSprite(), Color.white); frame.preserveAspect = false; _portraitFrame = frame;
                    float b = FRAME_R * (1f + FRAME_GOLD) + FRAME_LINE + FRAME_SHADOW_PAD;
                    MkPlace(frame.rectTransform, FRAME_CX - b, FRAME_CY - b, FRAME_CX + b, FRAME_CY + b);
                    frame.transform.SetSiblingIndex(photo.transform.GetSiblingIndex() + 1);
                    var edge = photo.transform.parent.Find("OwlMaskEdge"); if (edge != null) edge.SetSiblingIndex(photo.transform.GetSiblingIndex() + 1);
                }
            }
            // STAR DEPTH (10-31, Spencer: "make the star stick out more from the HUD ... shadow or some depth from the golden ring",
            // picked option 3 of composition/library_home/star_depth_options.png): behind the star, ONE baked image = a soft drop
            // shadow + a thin dark-purple ring hugging the star (its own silhouette grown ~3px), so its gold no longer runs into the
            // portrait's gold ring. hud_star_back.png = hud_star.png's alpha padded 40px (2x art) each side; made by Python 10-31.
            Image starBack = null;
            if (STAR_DEPTH && ArtSprite("hud_star_back") != null)
            {
                starBack = MkImage(_mkRoot, "ArtStarBack", ArtSprite("hud_star_back"), Color.white); starBack.preserveAspect = false;
                const float PAD = 20f;   // 40 art px = 20 design units
                float sd = PORTRAIT_FRAME ? FRAME_STAR_DROP : 0f;
                MkPlace(starBack.rectTransform, _art.star[0] - PAD, _art.star[1] - PAD + sd, _art.star[2] + PAD, _art.star[3] + PAD + sd);
                _artStarBack = starBack;
            }
            var star = MkImage(_mkRoot, "ArtStar", ArtSprite("hud_star"), Color.white); star.preserveAspect = false; _artStar = star;
            float sdrop = PORTRAIT_FRAME ? FRAME_STAR_DROP : 0f;
            MkPlace(star.rectTransform, _art.star[0], _art.star[1] + sdrop, _art.star[2], _art.star[3] + sdrop);
            var oldNum = _mkStarNum;
            var numGO = new GameObject("LevelNum", typeof(RectTransform)); numGO.transform.SetParent(star.transform, false);
            var nrt = (RectTransform)numGO.transform;
            float sw = _art.star[2] - _art.star[0], sh = _art.star[3] - _art.star[1];
            nrt.anchorMin = new Vector2((_art.starNum[0] - _art.star[0]) / sw - 0.08f, 1f - (_art.starNum[3] - _art.star[1]) / sh - 0.06f);
            nrt.anchorMax = new Vector2((_art.starNum[2] - _art.star[0]) / sw + 0.08f, 1f - (_art.starNum[1] - _art.star[1]) / sh + 0.06f);
            if (STAR_NUM_CENTRE.x > 0f)
            {   // 11-03 new star art (Spencer: "the number isnt centered on the star"): centre the number box on the star's OPTICAL centre
                // (fractions of the star image, x right / y DOWN). Measured face centroid (.50, .48); a star reads centred a bit lower.
                Vector2 half = (nrt.anchorMax - nrt.anchorMin) * 0.5f, c = new Vector2(STAR_NUM_CENTRE.x, 1f - STAR_NUM_CENTRE.y);
                nrt.anchorMin = c - half; nrt.anchorMax = c + half;
            }
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            _mkStarNum = numGO.AddComponent<TextMeshProUGUI>();
            if (oldNum != null) _mkStarNum.font = oldNum.font;
            _mkStarNum.alignment = TextAlignmentOptions.Center; _mkStarNum.enableAutoSizing = true; _mkStarNum.fontSizeMin = 8f; _mkStarNum.fontSizeMax = 80f;
            _mkStarNum.raycastTarget = false; _mkStarNum.text = "";
            if (HUD_RECIPE_D) ApplyRecipeCount(_mkStarNum, STAR_LINE, STAR_STROKE, STAR_DROP);   // 10-31 recipe D, thicker stroke for hierarchy
            else ApplyRMNumberStyle(_mkStarNum, Color.white, new Color32(0xE2, 0xDE, 0xEE, 0xFF));   // his star number: white, thick dark outline
            // 11-02: with the gold frame the ring stays off (this list is re-shown every frame - it had switched the ring back on)
            _mkChrome = new[] { _artBar.gameObject, PORTRAIT_FRAME ? (_portraitFrame != null ? _portraitFrame.gameObject : null) : ringGO, star.gameObject, photo != null ? photo.gameObject : null, starBack != null ? starBack.gameObject : null };
            foreach (var g in _mkChrome) if (g != null) g.SetActive(false);   // shown with the in-run panels (RefreshMockupHud)
            _ringShown = -1f;
            WDLog.Log("[ArtHUD] art HUD applied");
        }
        /// <summary>GOAL REACHED on the level star (2026-10-29, Spencer: "that kind of animation [as the coins hitting the coin on the
        /// main menu] on the star when you achieve the goal? maybe have a star aura expanding out or something flashy?").
        /// All additive (WordDrop/AdditiveSprite): a hot white-gold flash behind the star, two STAR-SHAPED auras (the star's own
        /// silhouette) expanding out and fading, a burst of twinkle sparks, and the star itself pops + wiggles. STAR_FX = false = off.</summary>
        public static bool STAR_FX = true;
        public static bool BING_ON_STAR = true;   // 11-01: bing on the star pop + level-number change, not on the checkmark
        private bool _starSwapReady;
        private void StarCelebrate()
        {
            // the new level number lands at the pop's peak - and (11-01, Spencer) the objective-complete BING lands with it, instead of
            // with the checkmark
            DOVirtual.DelayedCall(0.14f, () => { _starSwapReady = true; if (BING_ON_STAR) GameAudio.Instance?.PlayBing(); }).SetUpdate(true);
            GameAudio.Instance?.PlayScorePowerup();
            if (!STAR_FX || _artStar == null) return;
            var srt = _artStar.rectTransform; var mat = RingAddMat();
            Vector2 size = srt.rect.size; Vector3 at = srt.position;
            Image Layer(string n, Sprite sp, Color c, float sizeMul)
            {
                var img = MkImage(_mkRoot, n, sp, c); img.preserveAspect = true; if (mat != null) img.material = mat;
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = size * sizeMul; rt.position = at;
                img.transform.SetAsLastSibling(); return img;
            }
            // 1 hot flash behind (well, over - additive) the star
            var flash = Layer("StarFlash", WordDropFX.SoftDot(), new Color(1f, 0.92f, 0.6f, 1f), 1.6f);
            flash.rectTransform.localScale = Vector3.one * 0.3f;
            var fs = DOTween.Sequence().SetUpdate(true);
            fs.Append(flash.rectTransform.DOScale(1.25f, 0.18f).SetEase(Ease.OutCubic)).Join(flash.DOFade(0f, 0.5f).SetEase(Ease.InQuad).SetDelay(0.05f));
            fs.OnComplete(() => { if (flash != null) Destroy(flash.gameObject); });
            // 2 star-shaped auras expanding out (the star art itself, additive, tinted) - two waves
            for (int i = 0; i < 2; i++)
            {
                var aura = Layer("StarAura", _artStar.sprite, i == 0 ? new Color(1f, 0.85f, 0.35f, 0.9f) : new Color(0.55f, 0.85f, 1f, 0.75f), 1f);
                aura.rectTransform.localScale = Vector3.one; float d = 0.08f + i * 0.14f;
                var aq = DOTween.Sequence().SetUpdate(true).SetDelay(d);
                aq.Append(aura.rectTransform.DOScale(2.4f + i * 0.6f, 0.6f).SetEase(Ease.OutCubic)).Join(aura.DOFade(0f, 0.6f).SetEase(Ease.InQuad))
                  .Join(aura.rectTransform.DORotate(new Vector3(0, 0, i == 0 ? 18f : -18f), 0.6f).SetEase(Ease.OutCubic));
                aq.OnComplete(() => { if (aura != null) Destroy(aura.gameObject); });
            }
            // 3 sparks bursting out
            var tw = WordDropFX.TwinkleSprite != null ? WordDropFX.TwinkleSprite : WordDropFX.SoftDot();
            for (int i = 0; i < 12; i++)
            {
                var sp = Layer("StarSpark", tw, i % 3 == 0 ? new Color(0.6f, 0.9f, 1f, 1f) : new Color(1f, 0.93f, 0.55f, 1f), Random.Range(0.18f, 0.3f));
                float ang = (i / 12f + Random.Range(-0.03f, 0.03f)) * Mathf.PI * 2f, dist = size.x * Random.Range(0.9f, 1.6f);
                var r = sp.rectTransform; r.localScale = Vector3.one * 0.2f;
                var q = DOTween.Sequence().SetUpdate(true).SetDelay(Random.Range(0f, 0.08f));
                q.Append(r.DOScale(1f, 0.14f).SetEase(Ease.OutBack, 2f))
                 .Join(r.DOAnchorPos(r.anchoredPosition + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist, 0.55f).SetEase(Ease.OutCubic))
                 .Join(r.DORotate(new Vector3(0, 0, Random.Range(-90f, 90f)), 0.55f))
                 .Insert(0.22f, sp.DOFade(0f, 0.36f).SetEase(Ease.InQuad));
                q.OnComplete(() => { if (sp != null) Destroy(sp.gameObject); });
            }
            // 4 the star pops + wiggles (and its number with it)
            srt.DOKill(true); srt.localScale = Vector3.one; srt.localRotation = Quaternion.identity;
            var ss = DOTween.Sequence().SetUpdate(true);
            ss.Append(srt.DOScale(1.35f, 0.14f).SetEase(Ease.OutQuad)).Append(srt.DOScale(1f, 0.45f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
            ss.Insert(0f, srt.DOPunchRotation(new Vector3(0, 0, 14f), 0.6f, 8, 0.6f));
            if (_artStarBack != null)   // the ring + shadow move with the star
            {
                var brt = _artStarBack.rectTransform; brt.DOKill(true); brt.localScale = Vector3.one; brt.localRotation = Quaternion.identity;
                var bs = DOTween.Sequence().SetUpdate(true);
                bs.Append(brt.DOScale(1.35f, 0.14f).SetEase(Ease.OutQuad)).Append(brt.DOScale(1f, 0.45f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
                bs.Insert(0f, brt.DOPunchRotation(new Vector3(0, 0, 14f), 0.6f, 8, 0.6f));
            }
            WDLog.Log("[ArtHUD] star celebrate");
        }
        private static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
        private void ArtPanel(GameObject panel, RectTransform inner, float[] box)
        {
            if (panel == null || box == null) return;
            MkPlace((RectTransform)panel.transform, box[0], box[1], box[2], box[3]);
            var fr = panel.GetComponent<Image>(); if (fr != null) fr.color = new Color(1f, 1f, 1f, 0f);
            if (inner != null) { var ii = inner.GetComponent<Image>(); if (ii != null) ii.color = new Color(1f, 1f, 1f, 0f); }
            var plq = panel.transform.Find("Plaque");
            if (plq != null) { var cg = plq.GetComponent<CanvasGroup>(); if (cg == null) cg = plq.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false; }   // NOT '??': Unity's fake-null GetComponent result slips past it
        }
        private void SetArtBarRewards(bool on)
        {
            if (_artBar == null) return;
            var sp = on && _artBarRewards != null ? _artBarRewards : _artBarGoals;
            if (_artBar.sprite != sp) _artBar.sprite = sp;
        }
        /// <summary>Level progress 0..1 = goal units done / goal units total (GoalRemaining honours letters still in flight).</summary>
        private float GoalProgress01()
        {
            if (_rewardMode) return 1f;
            if (LevelRules.Goals.Count == 0 || SurvivalManager.Instance == null || !LevelRules.GoalsActiveFor(SurvivalManager.Instance.CurrentStageIndex)) return 0f;
            float tot = 0f, done = 0f;
            foreach (var g in LevelRules.Goals) { tot += g.Target; done += g.Target - GoalRemaining(g); }
            return tot > 0f ? Mathf.Clamp01(done / tot) : 0f;
        }
        private void RefreshArtRing()
        {
            // 11-02 PORTRAIT_FRAME: the ring is hidden but its progress tracking still runs - it fires StarCelebrate (and the new level
            // number lands at that pop's peak). Spencer: "put back in the star animation ... when you achieve the objective".
            if (_artFill == null || _art == null || (!PORTRAIT_FRAME && !_artFill.gameObject.activeInHierarchy)) return;
            float want = RING_TEST >= 0f ? RING_TEST : GoalProgress01();
            // NEVER GO BACKWARDS WITHIN A LEVEL (10-29, Spencer: "when you achieve the goal all of a sudden the progress bar
            // disappears and then reappears and goes to the end"): at the goal-complete moment the goals stop being 'active' for a
            // beat (GoalProgress01 -> 0, the ring snapped empty) before reward mode reports 1. Within one stage the ring only rises;
            // it resets only when the stage changes.
            int stage = SurvivalManager.Instance != null ? SurvivalManager.Instance.CurrentStageIndex : -1;
            if (RING_TEST < 0f)
            {
                // 10-29 (Spencer: "when you pass the level it is resetting the status bar to zero ... it is saying it is already level
                // 2"): the stage index ticks over as soon as the level is passed, while this level's HUD (reward count-up, win modal)
                // is still on screen. Only reset once the NEW level's goals are actually live; until then the ring holds full.
                bool newLevelLive = !_rewardMode && !SurvivalManager.AwaitingNextLevel && LevelRules.GoalsActiveFor(stage) && !LevelRules.AllGoalsDone();
                if (stage != _ringStage && newLevelLive) { _ringStage = stage; _ringShown = -1f; _starSwapReady = false; }
                else if (stage != _ringStage) want = Mathf.Max(want, Mathf.Max(0f, _ringShown));
                else if (LevelRules.Goals.Count > 0 && LevelRules.AllGoalsDone()) want = 1f;
                else want = Mathf.Max(want, Mathf.Max(0f, _ringShown));
            }
            if (PORTRAIT_FRAME)
            {   // no ring to animate: track the goal directly so the star fires the moment the objective is achieved
                _ringShown = want;
                if (_ringShown >= 0.999f && !_ringFullFx) { _ringFullFx = true; StarCelebrate(); }
                else if (_ringShown < 0.99f) _ringFullFx = false;
                return;
            }
            bool growing = _ringShown >= 0f && want - _ringShown > 0.003f;
            if (_ringShown < 0f || want < _ringShown - 0.5f) _ringShown = want;            // level start / reset: snap
            else
            {
                float next = Mathf.Lerp(_ringShown, want, 1f - Mathf.Exp(-RING_EASE * Time.unscaledDeltaTime));
                float maxStep = RING_MAX_SPEED * Time.unscaledDeltaTime;
                // THE FINAL STRETCH ARRIVES (2026-10-30 Spencer: "the star animation ... should fire exactly when the status bar
                // reached full. right now it is delayed"): the exponential ease crawls through its last few percent - the bar
                // LOOKED full a second or two before it hit 1 and fired the star, by then the bonus was over. Heading for full, it
                // never drops below RING_FINISH_SPEED, so it lands crisply and the star goes off on the frame it fills.
                if (want >= 0.999f) next = Mathf.Max(next, Mathf.MoveTowards(_ringShown, want, RING_FINISH_SPEED * Time.unscaledDeltaTime));
                _ringShown = Mathf.Clamp(next, _ringShown - maxStep, _ringShown + maxStep);
            }
            if (Mathf.Abs(_ringShown - want) < 0.001f) _ringShown = want;
            _artFill.fillAmount = _ringShown;
            bool on = _ringShown > 0.002f;
            PlaceCap(_artCapA, 180f, on);                                                     // start, hidden behind the star
            PlaceCap(_artCapB, 180f - _ringShown * 360f, on && _ringShown < 0.999f);         // moving end
            RingGrowFx(growing && on, 180f - _ringShown * 360f);
            if (_ringShown >= 0.999f && !_ringFullFx)
            {
                _ringFullFx = true;
                _artRing.DOKill(true); _artRing.DOPunchScale(Vector3.one * 0.06f, 0.45f, 6, 0.6f).SetUpdate(true);
                StarCelebrate();
            }
            else if (_ringShown < 0.99f) _ringFullFx = false;
        }
        /// <summary>Where angle a (deg CCW from 12) sits on the ring's band: normalised position in the ring box (y up) + band width
        /// as a fraction of the box.</summary>
        private Vector2 RingPoint(float a, out float wNorm)
        {
            a = Mathf.Repeat(a, 360f);
            int i0 = Mathf.FloorToInt(a) % 360, i1 = (i0 + 1) % 360; float f = a - Mathf.Floor(a);
            float rin = Mathf.Lerp(_art.bandInPx[i0], _art.bandInPx[i1], f), rout = Mathf.Lerp(_art.bandOutPx[i0], _art.bandOutPx[i1], f);
            float rmid = (rin + rout) * 0.5f, B = _art.ringBoxPx, th = a * Mathf.Deg2Rad;
            wNorm = (rout - rin) / B;
            return new Vector2((_art.ringCentrePx[0] - rmid * Mathf.Sin(th)) / B, 1f - (_art.ringCentrePx[1] - rmid * Mathf.Cos(th)) / B);
        }
        private void RingGrowFx(bool growing, float a)
        {
            if (!RING_FX || _addCore == null) return;
            float dt = Time.unscaledDeltaTime;
            // swell in, settle out (no blink): smoothstep of an eased envelope
            _ringGlowA = Mathf.MoveTowards(_ringGlowA, growing ? 1f : 0f, dt * (growing ? 2.6f : 1.3f));
            float env = _ringGlowA * _ringGlowA * (3f - 2f * _ringGlowA);
            float amt = _artFill.fillAmount;
            _addCore.fillAmount = _addHalo.fillAmount = amt;
            _addCore.color = new Color(1f, 1f, 1f, 0.55f * env * RING_GLOW_MAX);
            _addHalo.color = new Color(1f, 1f, 1f, 0.75f * env * RING_GLOW_MAX);
            if (_artFillLit != null) _artFillLit.color = new Color(1f, 1f, 1f, 0f);        // v2 lit copy off
            if (_artCapLitB != null && _artCapLitB.gameObject.activeSelf) _artCapLitB.gameObject.SetActive(false);
            // the moving cap glows with the tube: an additive copy of the cap sprite, same rect + rotation as the cap (no spill)
            bool tipOn = env > 0.01f && _artCapB != null && _artCapB.gameObject.activeSelf;
            foreach (var (gl, alpha) in new[] { (_addTip, 0.55f), (_addTipHalo, 0.75f) })   // SAME alphas as the tube's core / halo
            {
                if (gl == null) continue;
                if (gl.gameObject.activeSelf != tipOn) gl.gameObject.SetActive(tipOn);
                if (!tipOn) continue;
                var src = _artCapB.rectTransform; var rt = gl.rectTransform;
                rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localEulerAngles = src.localEulerAngles;
                gl.color = new Color(1f, 1f, 1f, alpha * env * RING_GLOW_MAX);
            }
            // SHEEN: runs from the star (start) to the tip, repeating while it grows; one last pass as it settles
            if (_sheenT < 0f && env > 0.3f && Time.unscaledTime >= _sheenNext && amt > 0.04f) _sheenT = 0f;
            bool sheenOn = _sheenT >= 0f;
            if (_addSheen.gameObject.activeSelf != sheenOn) _addSheen.gameObject.SetActive(sheenOn);
            if (sheenOn)
            {
                _sheenT += dt / RING_SHEEN_TIME;
                float k = Mathf.Clamp01(_sheenT); float e = k * k * (3f - 2f * k);
                const float SHEEN_HALF = 19f / 360f;                                        // half the sheen's angular width (+ margin)
                float span = amt - 2f * SHEEN_HALF;
                if (span <= 0f) { _sheenT = -1f; _addSheen.gameObject.SetActive(false); return; }   // too short a fill for a sheen
                float prog = SHEEN_HALF + e * span;                                          // the sheen stays wholly INSIDE the filled arc
                float sa = 180f - prog * 360f;                                              // CCW-from-top angle of the sheen centre
                _addSheen.rectTransform.localEulerAngles = new Vector3(0f, 0f, sa);
                float edge = Mathf.Sin(Mathf.Clamp01(e) * Mathf.PI);                       // fades in from the star, out before the tip
                _addSheen.color = new Color(1f, 1f, 1f, 0.9f * edge * Mathf.Max(env, 0.35f));
                if (_sheenT >= 1f) { _sheenT = -1f; _sheenNext = Time.unscaledTime + RING_SHEEN_GAP; }
            }
        }
        /// <summary>Put a rounded cap on the ring at angle a (degrees COUNTER-clockwise from 12 o'clock), sized + placed on the
        /// ring's MEASURED band at that angle (make_ring.band_at), its 'up' pointing outward.</summary>
        private void PlaceCap(Image cap, float a, bool show)
        {
            if (cap == null) return;
            if (cap.gameObject.activeSelf != show) cap.gameObject.SetActive(show);
            if (!show) return;
            a = Mathf.Repeat(a, 360f);
            int i0 = Mathf.FloorToInt(a) % 360, i1 = (i0 + 1) % 360; float f = a - Mathf.Floor(a);
            float rin = Mathf.Lerp(_art.bandInPx[i0], _art.bandInPx[i1], f), rout = Mathf.Lerp(_art.bandOutPx[i0], _art.bandOutPx[i1], f);
            float rmid = (rin + rout) * 0.5f, w = rout - rin, B = _art.ringBoxPx;
            float th = a * Mathf.Deg2Rad;
            float px = _art.ringCentrePx[0] - rmid * Mathf.Sin(th), py = _art.ringCentrePx[1] - rmid * Mathf.Cos(th);   // crop px, y down
            float capPx = Mathf.Ceil(_art.capWidthPx) + 4f;                                    // the cap sprite's canvas (make_caps)
            float half = 0.5f * capPx * (w / _art.capWidthPx) / B;
            var rt = cap.rectTransform; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchorMin = new Vector2(px / B - half, 1f - py / B - half); rt.anchorMax = new Vector2(px / B + half, 1f - py / B + half);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localEulerAngles = new Vector3(0f, 0f, a);
        }
        public static float MOVES_NUM_INSET_X = 0.17f, MOVES_NUM_INSET_Y = 0.15f;   // margins inside the MOVES box (0 = fill it)
        private void RefreshMockupHud()
        {
            RefreshArtRing();
            if (_mkChrome != null)
            {
                bool show = _movesPanel != null && _movesPanel.activeSelf;   // same rule as the in-run GOAL/MOVES panels
                foreach (var g in _mkChrome) if (g != null && g.activeSelf != show) g.SetActive(show);
            }
            // MOVES number centred in its box unless the old rising-row "rise in N" line under it actually has text
            // (EnsureRiseSubText squeezes the number into the top 74% for it — always empty on the full board).
            if (_topOutNumText != null)
            {
                bool sub = _riseSubText != null && _riseSubText.gameObject.activeInHierarchy && !string.IsNullOrEmpty(_riseSubText.text);
                var nrt = _topOutNumText.rectTransform;
                // 2026-10-22 Spencer: "make the moves value a bit smaller" — it auto-fits, so it shrinks by giving it margins.
                var wantMinV = new Vector2(MOVES_NUM_INSET_X, sub ? 0.26f : MOVES_NUM_INSET_Y);
                var wantMaxV = new Vector2(1f - MOVES_NUM_INSET_X, 1f - MOVES_NUM_INSET_Y);
                if (nrt.anchorMin != wantMinV || nrt.anchorMax != wantMaxV)
                { nrt.anchorMin = wantMinV; nrt.anchorMax = wantMaxV; nrt.offsetMin = nrt.offsetMax = Vector2.zero; }
            }
            if (_mkStarNum == null || SurvivalManager.Instance == null) return;
            string lv = LevelMapPanel.DisplayNum(SurvivalManager.Instance.CurrentStageIndex).ToString();
            // 10-31 Spencer: "the level number on the star shouldnt change until the animation fires". The stage index ticks over the
            // moment the level is passed; the star keeps the OLD number while the ring still belongs to the old level, and switches
            // at the peak of StarCelebrate's pop (_starSwapReady). Empty (first show) always writes.
            bool held = _mkStarNum.text.Length > 0 && SurvivalManager.Instance.CurrentStageIndex != _ringStage && !_starSwapReady;
            if (_mkStarNum.text != lv && !held) _mkStarNum.text = lv;
        }

        private void BuildResetButton(Transform plateTransform)
        {
            // Reset button removed — menu button handles returning to menu
        }

        private void BuildMenuButton(Transform plateTransform)
        {
            // 2026-06-01: menu button suppressed per Spencer's screenshot —
            // settings access moved to the BoosterHUDSlot cog (bottom row).
            // Kept as a no-op so any other call sites that bootstrap the HUD
            // don't blow up on a missing build.
            return;
#pragma warning disable CS0162 // unreachable code — intentional, see comment above
            // Small pause/menu icon tucked into top-left corner (not overlapping scores)
            GameObject btnGO = new GameObject("MenuButton");
            btnGO.transform.SetParent(plateTransform, false);

            RectTransform rt = btnGO.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.01f, 0.30f);
            rt.anchorMax = new Vector2(0.07f, 0.70f);
            rt.pivot     = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(2f, 0f);
            rt.offsetMax = new Vector2(0f, 0f);

            Image img = btnGO.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.08f);

            Button btn    = btnGO.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor      = new Color(1f, 1f, 1f, 0.08f);
            cb.highlightedColor = new Color(1f, 1f, 1f, 0.15f);
            cb.pressedColor     = new Color(1f, 1f, 1f, 0.04f);
            cb.fadeDuration     = 0.08f;
            btn.colors          = cb;
            btn.onClick.AddListener(OnMenuClicked);

            // Simple "X" label
            GameObject labelGO = new GameObject("Label");
            labelGO.transform.SetParent(btnGO.transform, false);

            RectTransform lrt = labelGO.AddComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            Text t = labelGO.AddComponent<Text>();
            t.font = GameFont.GetUI();
            t.text = "≡";
            t.fontSize = 20;
            t.fontStyle = FontStyle.Bold;
            t.color = new Color(0.85f, 0.85f, 0.92f, 0.6f);
            t.alignment = TextAnchor.MiddleCenter;
#pragma warning restore CS0162
        }

        private void BuildWordFoundOverlay(Transform canvasTransform)
        {
            // Small banner just below HUD bar — does NOT block the board
            _wordFoundOverlay = new GameObject("WordFoundOverlay");
            _wordFoundOverlay.transform.SetParent(canvasTransform, false);

            RectTransform rt = _wordFoundOverlay.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.1f, 0.88f);
            rt.anchorMax = new Vector2(0.9f, 0.95f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = _wordFoundOverlay.AddComponent<Image>();
            var cfgBg = UIConfig.Instance;
            bg.color = cfgBg != null ? cfgBg.hudWordFoundBgColor : new Color(0.04f, 0.04f, 0.06f, 0.75f);

            GameObject textGO = new GameObject("WordFoundText");
            textGO.transform.SetParent(_wordFoundOverlay.transform, false);

            RectTransform trt = textGO.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f,  2f);
            trt.offsetMax = new Vector2(-8f, -2f);

            _wordFoundText = textGO.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset uiFont = GameFont.GetUITMP();
            if (uiFont != null) _wordFoundText.font = uiFont;
            _wordFoundText.text      = "";
            var cfgWf = UIConfig.Instance;
            _wordFoundText.fontSize  = cfgWf != null ? cfgWf.hudWordFoundFontSize : 30;
            _wordFoundText.fontStyle = FontStyles.Normal;
            _wordFoundText.color     = WORD_POPUP_P1;
            _wordFoundText.alignment = TextAlignmentOptions.Center;
            _wordFoundText.enableWordWrapping = false;
            _wordFoundText.overflowMode = TextOverflowModes.Overflow;
            TMPHelper.ApplyEffects(_wordFoundText, WORD_POPUP_P1, TMPHelper.TextTier.HUD);

            _wordFoundOverlay.SetActive(false);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Score
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>Updates the P1 score with animated count-up.</summary>
        public void SetPlayerScore(int pts)
        {
            // ScoreHudMode: drive the number in the repurposed TARGET panel, with the same
            // count-up + pop the old score readout used — the climb is the reward. 2026-09-08.
            if (ScoreHudMode && _scorePanelNum != null)
            {
                // ── ONE CONTINUOUS ROLL (2026-09-09 Spencer) ─────────────────────────
                // "abruptly counting up too fast... stilted and robotic."
                // Because it WAS five separate animations: every landing letter stopped
                // the previous count-up and started its own. Five little starts and stops
                // in a third of a second reads as a machine ticking, and no duration
                // tuning fixes that — the structure is wrong.
                // How this is actually done: ONE roll that chases a MOVING TARGET. An
                // impact does not start an animation, it just raises the target. The
                // number keeps rolling, accelerates when a lot lands at once, and eases
                // out as it catches up — so it settles a beat AFTER the last thud instead
                // of finishing early or trailing forever.
                _scoreTarget = pts;
                if (pts < _scoreShown)          // reset / new run — no roll, just land
                {
                    _scoreShown = pts;
                    if (!_rewardMode) _scorePanelNum.text = ScoreLabel(pts);
                    _scorePanelNum.rectTransform.localScale = Vector3.one;
                }
                else if (_scoreCountUp == null)
                    _scoreCountUp = StartCoroutine(ScoreChase());
            }
            if (_playerScoreNum == null) return;
            int current = 0;
            int.TryParse(_playerScoreNum.text, out current);
            if (pts != current && pts > current)
            {
                if (_playerCountUp != null) StopCoroutine(_playerCountUp);
                _playerCountUp = StartCoroutine(CountUpScore(_playerScoreNum, current, pts, true));
                AnimateScorePop(_playerScoreNum.rectTransform);
            }
            else
            {
                _playerScoreNum.text = pts.ToString();
            }
        }

        /// <summary>Updates the AI score with animated count-up.</summary>
        /// <summary>Update the AI label to show rival name + record.</summary>
        public void SetRivalName(string name, Color accentColor)
        {
            if (_aiScoreText == null) return;
            _aiScoreText.text = name.ToUpper();
            _aiScoreText.color = accentColor;
        }

        public void SetAIScore(int pts)
        {
            if (_aiScoreNum == null) return;
            int current = 0;
            int.TryParse(_aiScoreNum.text, out current);
            if (pts != current && pts > current)
            {
                if (_aiCountUp != null) StopCoroutine(_aiCountUp);
                _aiCountUp = StartCoroutine(CountUpScore(_aiScoreNum, current, pts, false));
                AnimateScorePop(_aiScoreNum.rectTransform);
            }
            else
            {
                _aiScoreNum.text = pts.ToString();
            }
        }

        /// <summary>Hide AI score display (Survival mode — no opponent).</summary>
        public void HideAIScore()
        {
            if (_aiScoreText != null) _aiScoreText.gameObject.SetActive(false);
            if (_aiScoreNum  != null) _aiScoreNum.gameObject.SetActive(false);
        }

        private Tween _objectivePopTween; // explicit handle to the completion pop so it can be reliably killed

        /// <summary>Completion "pop" for the target-icon holder (icon + badge as one rigid group) — the original
        /// WildCardPop scale + ROTATION ta-da, restored. Interruption-safe: we keep the sequence HANDLE (a plain
        /// transform.DOKill() can't kill a DOTween Sequence — that's what let an interrupted pop freeze the icon
        /// diagonal), kill it on level start, and OnKill snaps rotation back to identity. 2026-07-10 Spencer.</summary>
        private void PopObjectiveIconHolder()
        {
            if (_objectiveIconHolder == null) return;
            var t = _objectiveIconHolder.transform;
            _objectivePopTween?.Kill();            // kill any in-flight pop (its OnKill resets rotation)
            t.DOKill();
            t.localRotation = Quaternion.identity;
            t.localScale    = Vector3.one;
            _objectivePopTween = UIAnimations.WildCardPop(t, Vector3.one);
            _objectivePopTween?.OnKill(() =>
            {
                if (_objectiveIconHolder != null) _objectiveIconHolder.transform.localRotation = Quaternion.identity;
            });
        }

        /// <summary>MVP P1: update coin counter display with a small pop animation.
        /// Wired automatically via CoinWallet.OnBalanceChanged.
        ///
        /// Uses DOPunchScale (NOT the player/AI score's coroutine-based punch) so
        /// the animation is interruption-safe — DOPunchScale auto-restores scale
        /// to its start value on Kill, and SetUpdate(true) runs on unscaled time
        /// so a modal opening / time-scale shenanigans can't leave the counter
        /// stuck mid-punch.</summary>
        public void SetCoins(int balance)
        {
            if (_coinCounterText == null) return;
            // Bullet only when there's no icon sprite — otherwise the Image below stands in for it.
            bool hasIcon = _coinIconRT != null && _coinIconRT.gameObject.activeSelf;
            _coinCounterText.text = hasIcon ? balance.ToString() : $"● {balance}";
            if (hasIcon)
            {
                // Park the icon just left of the number. Text is right-aligned, so its left edge
                // moves as digits are added — measure and follow it rather than using a fixed x.
                _coinCounterText.ForceMeshUpdate();
                float textW = _coinCounterText.textBounds.size.x;
                _coinIconRT.anchoredPosition = new Vector2(-(textW + UIConfig.CoinHudSize * 0.35f), 0f);
            }
            var rt = _coinCounterText.rectTransform;
            rt.DOKill();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.DOPunchScale(Vector3.one * 0.25f, 0.30f, 1, 0.5f).SetUpdate(true);
        }

        /// <summary>Hide coin counter (e.g. modes that need the AI slot back).</summary>
        public void HideCoins()
        {
            if (_coinCounterText != null) _coinCounterText.gameObject.SetActive(false);
        }

        /// <summary>Show coin counter (Survival default).</summary>
        public void ShowCoins()
        {
            if (_coinCounterText != null) _coinCounterText.gameObject.SetActive(true);
        }

        /// <summary>Show AI score display (returning from Survival to Classic).</summary>
        public void ShowAIScore()
        {
            if (_aiScoreText != null) _aiScoreText.gameObject.SetActive(true);
            if (_aiScoreNum  != null) _aiScoreNum.gameObject.SetActive(true);
        }

        /// <summary>Hide "YOU" label (Survival — solo, no need for player label).</summary>
        public void HidePlayerLabel()
        {
            if (_playerScoreText != null) _playerScoreText.gameObject.SetActive(false);
        }

        /// <summary>Show "YOU" label (returning from Survival to Classic).</summary>
        public void ShowPlayerLabel()
        {
            if (_playerScoreText != null) _playerScoreText.gameObject.SetActive(true);
        }

        // ── Visual score tick (used by ScoringDisplay to count up per-tile) ─────
        // Tick accumulator tracks points added during the current scoring animation.
        // Display value = ScoreManager (authoritative) + accumulator (visual preview).
        private int _tickAccumPlayer = 0;
        private int _tickAccumAI = 0;

        /// <summary>
        /// Visually tick the score up by delta points. Does not touch ScoreManager.
        /// The real score is applied later by CompleteDropBookkeeping.
        /// </summary>
        public void TickScore(bool isPlayer, int delta)
        {
            // No-op: tick counting removed to prevent score flicker.
            // HUD totals update immediately via SetPlayerScore/SetAIScore.
            // The ScoringDisplay popup shows the per-word breakdown instead.
        }

        // 🚨 ONE HANDLE PER TRANSFORM, NOT ONE FOR THE WHOLE HUD. 2026-09-24 Spencer: "why is
        // the rise in number trapped in its animation" — the RISE IN counter was stuck at 2.2x
        // scale and white, overflowing its pill.
        //
        // CAUSE: this used to be a single `_scorePopCoroutine` shared by all SIX callers (player
        // score, AI score, objective text, RISE IN counter, stage label, stage progress plate).
        // Starting any pop did StopCoroutine on whatever was running — so a pop on one element
        // killed another element's coroutine mid-flight. The DOScale(2.2f) tween had already
        // fired and is owned by DOTween, not the coroutine, so the scale-up completed; the
        // coroutine that would have scaled it back never got to run. Lines 3655-3656 call it
        // twice in a row on a stage change, which guarantees the first one is orphaned.
        //
        // Keyed per transform, an element only ever cancels its OWN pop.
        private readonly Dictionary<Transform, Coroutine> _scorePops
            = new Dictionary<Transform, Coroutine>();
        /// <summary>Resting colour, captured BEFORE the first flash so an interrupted pop that
        /// left the text white cannot be mistaken for its rest state.</summary>
        private readonly Dictionary<Transform, Color> _scorePopRest
            = new Dictionary<Transform, Color>();

        /// <summary>RTT-style score pop — exact RTT values with coroutine jitter.</summary>
        private void AnimateScorePop(Transform t)
        {
            if (t == null) return;
            Coroutine running;
            bool wasRunning = _scorePops.TryGetValue(t, out running) && running != null;
            var popTmp = t.GetComponent<TextMeshProUGUI>();
            if (popTmp != null && !wasRunning) _scorePopRest[t] = popTmp.color;
            if (wasRunning) StopCoroutine(running);
            _scorePops[t] = StartCoroutine(ScorePopCoroutine(t));
        }

        private IEnumerator ScorePopCoroutine(Transform t)
        {
            t.DOKill();
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.identity;

            // Flash text color to bright white
            TextMeshProUGUI tmp = t.GetComponent<TextMeshProUGUI>();
            // _scorePanelNum is neither the player nor the AI readout; without its own case
            // it was being restored to AI_COLOR at the end of the pop. 2026-09-08.
            // Rest colour captured by AnimateScorePop. The old fallback chain restored ANY
            // unlisted element to AI_COLOR — which silently recoloured the RISE IN counter, the
            // stage label and the objective text every time they popped.
            Color origColor;
            if (!_scorePopRest.TryGetValue(t, out origColor))
                origColor = (tmp == _scorePanelNum)  ? new Color(0.16f, 0.16f, 0.28f, 1f)
                          : (tmp == _playerScoreNum) ? PLAYER_COLOR : AI_COLOR;
            if (tmp != null) tmp.color = Color.white;

            // Scale PUNCH — big overshoot then elastic settle
            t.DOScale(2.2f, 0.12f).SetEase(Ease.OutBack, 3f);

            // Jitter rotation per-frame during the pop (0.6s total)
            float jitterElapsed = 0f;
            float jitterDur = 0.6f;
            float scaleUpDur = 0.12f;
            float settleDur = 0.35f;
            bool settleStarted = false;

            while (jitterElapsed < jitterDur && t != null)
            {
                jitterElapsed += Time.deltaTime;
                float decay = 1f - (jitterElapsed / jitterDur);

                // Random rotation each frame (±15° decaying)
                float rot = Random.Range(-15f, 15f) * decay;
                t.localRotation = Quaternion.Euler(0f, 0f, rot);

                // Trigger settle scale after scale-up completes
                if (!settleStarted && jitterElapsed >= scaleUpDur)
                {
                    settleStarted = true;
                    t.DOScale(1f, settleDur).SetEase(Ease.OutElastic, 0.5f, 0.3f);
                }

                yield return null;
            }

            if (t == null) yield break;

            // Clean rotation
            t.localRotation = Quaternion.identity;

            // Final settle beat: 1.0 → 1.3 → 1.0
            t.DOScale(1.3f, 0.08f).SetEase(Ease.OutQuad);
            yield return new WaitForSeconds(0.08f);
            if (t != null) t.DOScale(1f, 0.15f).SetEase(Ease.OutBack, 2f);
            yield return new WaitForSeconds(0.15f);

            // Ensure clean state
            if (t != null)
            {
                t.localScale = Vector3.one;
                t.localRotation = Quaternion.identity;
            }

            // Fade color back (0.3s)
            if (tmp != null)
            {
                float fadeElapsed = 0f;
                Color fromColor = tmp.color;
                while (fadeElapsed < 0.3f && tmp != null)
                {
                    fadeElapsed += Time.deltaTime;
                    tmp.color = Color.Lerp(fromColor, origColor, Mathf.Clamp01(fadeElapsed / 0.3f));
                    yield return null;
                }
                if (tmp != null) tmp.color = origColor;
            }

            _scorePops.Remove(t);
        }

        /// <summary>Sync display scores to actual ScoreManager values.</summary>
        public void SyncDisplayScores()
        {
            _tickAccumPlayer = 0;
            _tickAccumAI = 0;
            if (ScoreManager.Instance != null)
            {
                SetPlayerScore(ScoreManager.Instance.PlayerScore);
                SetAIScore(ScoreManager.Instance.AIScore);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Turn Countdown (used by TurnCountdown.cs)
        // ═══════════════════════════════════════════════════════════════════════════

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Turn Counter
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Updates turn display as "Turn used/max".
        /// Color shifts amber at ≤40% remaining, red at ≤20% remaining.
        /// </summary>
        public void SetTurnCounter(int current, int max)
        {
            if (_turnCounterText == null) return;

            _turnCounterText.text = $"Turn {current}/{max}";

            int remaining = max - current;
            float ratio   = max > 0 ? (float)remaining / max : 1f;

            if (ratio <= 0.20f)
                _turnCounterText.color = TURN_DANGER;
            else if (ratio <= 0.40f)
                _turnCounterText.color = TURN_WARN;
            else
                _turnCounterText.color = TURN_COLOR;
        }

        /// <summary>
        /// Alternative setter used by GameVisualBridge: remaining turns + max.
        /// Converts to "Turn used/max" format internally.
        /// </summary>
        public void SetTurnsRemaining(int remaining, int max)
        {
            // TurnCountdown manages the _turnCounterText label directly
            if (TurnCountdown.Instance != null)
                TurnCountdown.Instance.UpdateTurnsLeft(remaining, max);
        }

        /// <summary>
        /// Direct text/color setter for turn countdown label. Used by TurnCountdown.
        /// Punches scale on critical announcements (LAST TURN, SUDDEN DEATH).
        /// </summary>
        public void SetTurnCountdownText(string text, Color color)
        {
            if (_turnCounterText == null) return;
            _turnCounterText.text = text;
            _turnCounterText.color = color;

            // Punch on dramatic announcements
            if (text.Contains("LAST") || text.Contains("SUDDEN"))
            {
                var rt = _turnCounterText.rectTransform;
                rt.DOKill();
                rt.localScale = Vector3.one * 1.5f;
                rt.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2f);
            }
        }

        /// <summary>
        /// Returns the world-space position of the player score counter.
        /// Used by flying score text to know where to fly to.
        /// </summary>
        public Vector3 GetPlayerScoreWorldPos()
        {
            if (_playerScoreNum == null || _canvas == null) return Vector3.up * 4f;
            return _playerScoreNum.rectTransform.position;
        }

        public Vector3 GetAIScoreWorldPos()
        {
            if (_aiScoreNum == null || _canvas == null) return Vector3.up * 4f;
            return _aiScoreNum.rectTransform.position;
        }

        // ── HiddenWord fly-up ────────────────────────────────────────────────────
        /// <summary>Screen-space position of the i-th blank slot in the Target panel's hidden-word row.
        /// The row's slots ("R0".."Rn") are the direct children of the objective icon GO. Falls back to
        /// the player-score corner. 2026-06-17 Spencer.</summary>
        public Vector3 GetHiddenSlotScreenPos(int slotIndex)
        {
            if (_objectiveIconGO != null)
            {
                // Find by NAME (the row also has glow children that shift indices). 2026-06-17 Spencer.
                var slot = _objectiveIconGO.transform.Find($"R{slotIndex}");
                if (slot is RectTransform rt) return rt.position; // overlay → RectTransform.position is screen px
            }
            return GetPlayerScoreWorldPos();
        }

        /// <summary>HiddenWord polish: a matched letter pops (wild-style), then arcs up to its blank slot
        /// in the Target panel trailing sparkles and lands with a pop. Cosmetic — the rock→letter reveal is
        /// driven separately by the objective. Modeled on BonusPopup's score-fly. 2026-06-17 Spencer.</summary>
        /// <summary>Screen-space centre of the objective ICON (for escort tiles flying up to it).</summary>
        public Vector3 GetObjectiveIconScreenPos()
        {
            if (_objectiveIconHolder != null) return _objectiveIconHolder.transform.position;
            return GetPlayerScoreWorldPos();
        }

        // HiddenWord: a matched letter flies up and lands in its blank slot (reveal + pop on arrival).
        public void FlyHiddenLetterToSlot(Vector3 startWorld, char letter, int slotIndex, System.Action onLand = null, float startDelay = 0f)
        {
            if (!isActiveAndEnabled || UIAnimations.ReducedMotion || Camera.main == null) { onLand?.Invoke(); return; }
            Vector3 target = GetHiddenSlotScreenPos(slotIndex);
            System.Action onArrive = () =>
            {
                onLand?.Invoke();
                GameAudio.Instance?.PlayLine2();
                var slotT = _objectiveIconGO != null ? _objectiveIconGO.transform.Find($"R{slotIndex}") : null;
                if (slotT != null)
                {
                    BringTargetChainToFront();
                    slotT.SetAsLastSibling();
                    UIAnimations.WildCardPop(slotT, Vector3.one);
                    if (slotT is RectTransform srt && _objectiveIconGO.transform is RectTransform holderRT)
                    {
                        SpawnSlotGlow(holderRT, srt.anchoredPosition, srt.sizeDelta.x);
                        SpawnSlotSparkleBurst(holderRT, srt.anchoredPosition);
                    }
                }
            };
            StartCoroutine(FlyTileCoroutine(startWorld, Tile.PrimedSprite, new Color(1.7f, 0.7f, 1.5f, 1f),
                new Color(1.9f, 0.45f, 1.6f, 1f), letter, target, onArrive, startDelay));
        }

        // HeroWord: a collected escort tile flies up and lands ON the Target icon (same animation as the
        // HiddenWord letters — pops the icon + sparkle burst on arrival). 2026-06-17 Spencer.
        // Count of letter/escort tiles currently flying up to the objective target. The StageClear modal waits for
        // this to hit 0 before firing "Well Done!", so the celebration never cuts off the words reaching the goal.
        // 2026-07-14 Spencer.
        private static int _flyToTargetInFlight = 0;
        public static bool HasFlyingToTarget => _flyToTargetInFlight > 0;

        public void FlyEscortToTarget(Vector3 startWorld, System.Action onLand = null, float startDelay = 0f)
        {
            if (!isActiveAndEnabled || UIAnimations.ReducedMotion || Camera.main == null) { onLand?.Invoke(); return; }
            Vector3 target = GetObjectiveIconScreenPos();
            _flyToTargetInFlight++;
            System.Action onArrive = () =>
            {
                _flyToTargetInFlight = Mathf.Max(0, _flyToTargetInFlight - 1);
                onLand?.Invoke();
                GameAudio.Instance?.PlayLine2();
                if (_objectiveIconGO != null)
                {
                    BringTargetChainToFront();
                    _objectiveIconGO.transform.SetAsLastSibling();
            if (_objectiveBadge != null) _objectiveBadge.transform.SetAsLastSibling(); // keep the count number + checkmark ABOVE the popped icon. 2026-07-10 Spencer
                    if (_objectiveIconHolder != null) PopObjectiveIconHolder(); // pop the whole holder (icon + badge) as ONE rigid group so the count stays pinned in its corner. 2026-07-10 // badge (count + check) pops WITH the icon so they read as one. 2026-07-10
                    if (_objectiveIconHolder != null && _objectiveIconHolder.transform is RectTransform hrt)
                        SpawnSlotSparkleBurst(hrt, Vector2.zero); // icon sits at the holder centre
                }
            };
            // Fly the CHICKEN sprite up (white tint) with a GOLD glow (not orange). 2026-06-19 Spencer.
            StartCoroutine(FlyTileCoroutine(startWorld, Tile.ChickenSprite ?? Tile.NormalSprite, Color.white,
                new Color(1.7f, 1.3f, 0.3f, 1f), '\0', target, onArrive, startDelay));
        }

        // LongWord ("explode N words") polish: a qualifying exploded word's letters fly up to the
        // objective ICON — same routine + look as the HeroWord escorts / HiddenWord letters — landing
        // with a pop + chime, so a goal-satisfying explosion gets the same "collected!" travel. Flies to
        // the icon (there are no letter slots on these levels). 2026-07-06 Spencer.
        // COMBO COLOUR ESCALATION fly-up ramp (2026-07-27 Spencer). The letters that pop + float off screen
        // ramp in hue by their word's detonation order (comboStep). Indexed by (comboStep-1); comboStep 0 =
        // the trigger word (no ramp — keeps the default look). HDR so it blooms; the VARYING channel is kept
        // <1 (cool hues keep red<1, warm hues keep blue<1) so the hue survives the mobile Color32 clamp. Tune here.
        // The TRIGGER word keeps the original magenta (default look). Only the CHAINED words ramp, starting
        // ABOVE magenta so the first chain word already reads as escalated. comboStep 1 → index 0.
        private static readonly Color[] s_comboFlyRamp = new Color[]
        {
            new Color(2.00f, 0.50f, 0.70f, 1f), // step 1 — hot pink
            new Color(0.95f, 0.40f, 1.55f, 1f), // step 2 — violet (blue pulled down so the glow matches the purple tile)
            new Color(0.65f, 0.45f, 1.95f, 1f), // step 3 — blue-violet
            new Color(0.45f, 0.50f, 2.20f, 1f), // step 4+ — deep blue-violet
        };

        // comboStep: the flying letter's word position in the detonation order (0 = trigger, 1,2,3… = chained
        // words). >= 1 ramps the fly-up tile + glow hue via s_comboFlyRamp; 0 keeps the default magenta. 2026-07-27.
        // ── FLY-UP COLOUR (2026-09-08, Spencer) ─────────────────────────────────────
        // THE THIRD colour ramp. WordDropFX had two (the detonation repaint and the face
        // tint); this one coloured the LETTERS THAT FLY to the objective, so the letters
        // still escalated pink→violet→blue-violet per chain step even after those were off.
        // "take a look at the change of colours going on per letter."
        // COMBO_FLY_RAMP=false: every flying letter carries the colour its tile was ARMED
        // in — magenta, or GOLD for a high-value word, which is the one distinction that
        // means something in the palette. Flip true to restore the ramp + cascade green.
        public static bool COMBO_FLY_RAMP = false;

        /// <summary>Do exploded letters fly up to the HUD? OFF as of 2026-09-10 (Spencer wants to
        /// see the game without it — it used to be limited to one game mode).
        ///
        /// Turning it off is SAFE for scoring: every letter pays its share of the blast in its
        /// landing callback, and the reduced-motion path below already fires that callback
        /// immediately instead. So the points still arrive, just at once rather than over the
        /// flight. Flip to true to bring the flight back.</summary>
        public static bool FLY_LETTERS_ENABLED = false;

        /// <summary>Multiplier on the HDR gold glow for a flying gold letter — higher = more bloom.</summary>
        public static float GOLD_FLY_GLOW_BOOST = 1.5f;
        /// <summary>Gold fly-up size at the end of the flight (1 = tile size) and at the moment of landing.</summary>
        public static float GOLD_FLY_END_SCALE  = 1.0f;
        public static float GOLD_FLY_SUCK_SCALE = 0.75f;

        public void FlyLetterToTarget(Vector3 startWorld, char letter, bool popIcon = true, System.Action onLand = null, float startDelay = 0f, bool cascadeGreen = false, float popPeak = 1.28f, int sortBase = 200, int comboStep = 0, Color? armedColor = null, bool toMoves = false, bool collect = false)
        {
            if (collect)
            {
                // COLLECT flight: violet tile + violet HDR glow, full size, into the collect icon.
                var flyTarget = CollectFlightTarget;
                if (!isActiveAndEnabled || Camera.main == null || flyTarget == null || !flyTarget.gameObject.activeInHierarchy) { OnCollectLanded(); return; }
                bool duck = LevelRules.HasDuckGoal && Tile.DuckSprite != null;
                if (duck && OwlNests.ON && OwlNests.STAY_IN_NEST) { OnCollectLanded(); return; }   // 11-24: the owl drops into its nest and stays - no flight to the goal box, the count just ticks
                bool gem = !duck && LevelRules.HasGemGoal && Tile.GemSprite != null;
                Color acc = gem ? Tile.GEM_ACCENT : Tile.CollectAccent;
                Color vg = new Color(acc.r * 2f + 0.2f, acc.g * 2f + 0.2f, acc.b * 2.2f + 0.2f, 1f);   // HDR glow in the collect colour
                bool gemFx = gem && GEM_GLOW_FX;
                if (gemFx) vg = GEM_GLOW_HDR;
                StartCoroutine(FlyTileCoroutine(startWorld, duck ? Tile.DuckSprite : gem ? Tile.GemSprite : Tile.CollectFaceSprite, (gem || duck) ? Color.white : Tile.CollectFaceTint, vg, letter,
                    flyTarget.position, OnCollectLanded, startDelay, popPeak, sortBase, GOLD_FLY_END_SCALE, GOLD_FLY_SUCK_SCALE,
                    duck ? DUCK_FLY_DUR : gemFx ? GEM_FLY_DUR : -1f, gemFx: gemFx));
                return;
            }
            // Gold-only fly-up (HandManager.FLY_UP_GOLD_ONLY) is its own permission: both callers already pass
            // ONLY gold tiles in that mode, so the master switch Spencer turned off on 2026-09-10 (all letters)
            // stays off for everything else. 2026-10-20: without this the gold J in JURY "landed" the same
            // frame it launched — the switch skipped the flight and paid instantly.
            if (!FLY_LETTERS_ENABLED && !HandManager.GoldFlyUpActive) { onLand?.Invoke(); return; }
            if (!isActiveAndEnabled || UIAnimations.ReducedMotion || Camera.main == null) { onLand?.Invoke(); return; }
            if (!COMBO_FLY_RAMP) { cascadeGreen = false; comboStep = 0; }
            Vector3 target = toMoves && _topOutNumText != null ? _topOutNumText.rectTransform.position : GetObjectiveIconScreenPos();
            _flyToTargetInFlight++;
            System.Action onArrive = () =>
            {
                _flyToTargetInFlight = Mathf.Max(0, _flyToTargetInFlight - 1);
                onLand?.Invoke();
                if (toMoves) { PlayMovesGained(1); return; }   // gold letter -> MOVES box celebration, not the score icon
                GameAudio.Instance?.PlayLine2();
                // Pop the shared icon only ONCE per word — the caller passes popIcon=true for the LAST letter.
                // Popping per letter stacks overlapping DOPunchRotation tweens that interrupt each other and can
                // leave the icon frozen mid-rotation (the documented HUD target-icon bug). 2026-07-06 Spencer.
                if (popIcon && _objectiveIconGO != null)
                {
                    BringTargetChainToFront();
                    _objectiveIconGO.transform.SetAsLastSibling();
            if (_objectiveBadge != null) _objectiveBadge.transform.SetAsLastSibling(); // keep the count number + checkmark ABOVE the popped icon. 2026-07-10 Spencer
                    if (_objectiveIconHolder != null) PopObjectiveIconHolder(); // pop the whole holder (icon + badge) as ONE rigid group so the count stays pinned in its corner. 2026-07-10 // badge (count + check) pops WITH the icon so they read as one. 2026-07-10
                    if (_objectiveIconHolder != null && _objectiveIconHolder.transform is RectTransform hrt)
                        SpawnSlotSparkleBurst(hrt, Vector2.zero); // icon sits at the holder centre
                }
            };
            // CASCADE fly-ups use the scored-GREEN look; the opening (regular) detonation keeps the original
            // HiddenWord-style PINK. cascadeGreen is set by the caller from the detonation's chain depth
            // (>0 = a post-gravity cascade word). 2026-07-06 Spencer.
            // GOLD LETTER FLY-UP: authored gold face, white tint (the art carries the colour), and an HDR gold
            // glow on the ADDITIVE glow material. The flying tile is a WORLD-SPACE sprite, so this gets real
            // URP bloom, not the fake overlay-UI kind. 2026-10-20 Spencer: "the letter was green. i need it to
            // be gold and glow with an additive effect". It was green because it inherited the ARMED colour.
            if (HandManager.GoldFlyUpActive)
            {
                Color g = Tile.PRIMED_GOLD_GLOW * GOLD_FLY_GLOW_BOOST; g.a = 1f;
                // FULL SIZE the whole way. The shared flight shrinks to 50% then collapses to 16% on landing (a
                // coin-into-counter "suck"), which on a gold REWARD read as the letter shrinking away. 2026-10-20
                // Spencer: "when the letter flies up to the top it is usually smaller too".
                StartCoroutine(FlyTileCoroutine(startWorld, Tile.GoldPrimedSprite, Color.white, g,
                    letter, target, onArrive, startDelay, popPeak, sortBase, GOLD_FLY_END_SCALE, GOLD_FLY_SUCK_SCALE));
                return;
            }
            if (cascadeGreen)
                StartCoroutine(FlyTileCoroutine(startWorld, Tile.NormalSprite, Tile.SCORED_TINT,
                    Tile.SCORED_GLOW_HDR, letter, target, onArrive, startDelay, popPeak, sortBase));
            else if (comboStep >= 1)
            {
                // COMBO COLOUR ESCALATION: this letter's word ramps in hue by its detonation order, so the
                // letters that float off screen escalate pink→magenta→violet as the combo unrolls. The glow
                // (the halo behind the letter) takes the ramp colour; the tile face is a lighter sibling of it.
                Color glow = s_comboFlyRamp[Mathf.Min(comboStep - 1, s_comboFlyRamp.Length - 1)];
                Color tile = new Color(glow.r * 0.92f, Mathf.Min(glow.g + 0.25f, 1f), glow.b * 0.95f, 1f);
                StartCoroutine(FlyTileCoroutine(startWorld, Tile.PrimedSprite, tile, glow, letter, target, onArrive, startDelay, popPeak, sortBase));
            }
            else
            {
                // Glow = the colour this tile was armed in; face = a lighter sibling of it so the
                // letter still reads against its own halo. Falls back to the original magenta pair
                // when the caller has no tile to ask (older call sites).
                // A tile that scored but never held a permanent primed glow still returns
                // Tile._primedGlowColor's INITIAL value (0.812,0.812,0.863) — pale, grey and
                // LDR, so it renders as a colourless haze that cannot bloom. Only trust the
                // supplied colour if it is actually an HDR glow colour. 2026-09-08.
                Color fallback = new Color(1.9f, 0.45f, 1.6f, 1f);
                bool armedOK = armedColor.HasValue && Mathf.Max(armedColor.Value.r,
                                   Mathf.Max(armedColor.Value.g, armedColor.Value.b)) > 1.05f;
                Color glow = armedOK ? armedColor.Value : fallback;
                Color face = armedOK
                    ? new Color(glow.r * 0.92f, Mathf.Min(glow.g + 0.25f, 1f), glow.b * 0.95f, 1f)
                    : new Color(1.7f, 0.7f, 1.5f, 1f);
                StartCoroutine(FlyTileCoroutine(startWorld, Tile.PrimedSprite, face, glow,
                    letter, target, onArrive, startDelay, popPeak, sortBase));
            }
        }

        /// <summary>UI renders by hierarchy order, so bring the whole Target chain to the front before a
        /// landing pop, or it draws under the panel frame / neighbouring panels.</summary>
        private void BringTargetChainToFront()
        {
            if (_objectivePanel != null) _objectivePanel.transform.SetAsLastSibling();
            if (_objectiveIconHolder != null)
            {
                if (_objectiveIconHolder.transform.parent != null) _objectiveIconHolder.transform.parent.SetAsLastSibling();
                _objectiveIconHolder.transform.SetAsLastSibling();
            }
            if (_objectiveIconGO != null) _objectiveIconGO.transform.SetAsLastSibling();
            // Badge (the count number) LAST so it draws on TOP of the icon — bringing the icon to front
            // above was hiding the number behind the coin. 2026-06-18 Spencer.
            if (_objectiveBadge != null) _objectiveBadge.transform.SetAsLastSibling();
        }

        // ── REWARD COIN COLLECT (vault levels) — Royal Match style ────────────────────────────────
        // A cracked chest spits a handful of coins that SCATTER ballistically, then GATHER up to the
        // REWARD counter with a sparkle trail; the displayed total ticks up as each coin lands. The
        // currency is already banked (VaultObjective.RewardCoins) — these coins drive _displayedReward.
        // 2026-06-18 Spencer.
        private Sprite _coinSpriteCache; private bool _coinSpriteTried;
        /// <summary>TREASURE (2026-10-27): the coin sprite + where treasure coins land (the REWARD coin in reward mode, else the
        /// score panel), in screen space, and a little punch on landing.</summary>
        public Sprite TreasureCoinSprite => GetCoinSprite();
        public Vector2 TreasureCoinTargetScreen()
        {
            if (_rewardMode && _rewardCoinIcon != null && _rewardCoinIcon.gameObject.activeInHierarchy) return _rewardCoinIcon.rectTransform.position;
            if (_scorePanelNum != null) return _scorePanelNum.rectTransform.position;
            return GetObjectiveIconScreenPos();
        }
        public void TreasureCoinLanded()
        {
            var t = (_rewardMode && _rewardCoinIcon != null) ? (Transform)_rewardCoinIcon.transform : (_scorePanelNum != null ? _scorePanelNum.transform : null);
            if (t != null) { t.DOKill(true); t.localScale = Vector3.one; t.DOPunchScale(Vector3.one * 0.18f, 0.16f, 6, 0.6f).SetUpdate(true); }
            GameAudio.Instance?.PlayCoinLand();
        }

        private Sprite GetCoinSprite()
        {
            if (_coinSpriteTried) return _coinSpriteCache;
            _coinSpriteTried = true;
            // 2026-07-29: 3D crown coin first, original as fallback.
            foreach (string path in new[] { "Tiles/coin3d_icon", "Tiles/Icon_ImageIcon_Coin" })
            {
                _coinSpriteCache = Resources.Load<Sprite>(path);
                if (_coinSpriteCache != null) break;
                var tex = Resources.Load<Texture2D>(path);
                if (tex != null)
                {
                    _coinSpriteCache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    break;
                }
            }
            return _coinSpriteCache;
        }

        // VFX_Coin_rotation is a 4×4 flipbook of a gold coin doing a full 3D spin. Slice it into 16
        // ordered frames (PPU 200 so a 128px frame ≈ the old 64px coin size, preserving COIN_SCALE).
        // Cached. Returns null if the sheet can't be loaded → caller falls back to a rotated flat sprite.
        private Sprite[] _coinFramesCache; private bool _coinFramesTried;
        private Sprite[] GetCoinFrames()
        {
            if (_coinFramesTried) return _coinFramesCache;
            _coinFramesTried = true;
            // 2026-07-29: prefer the 3D crown coin (8×4 / 32 frames of a full 360°), same sheet
            // the level-map cascade uses, so chest rewards and map rewards are the same object.
            // Frames are 128px in both sheets, so PPU 200 still gives the original coin size.
            // TO REVERT: delete Resources/Coins/coin3d_spin.png — falls back with no code change.
            int COLS = 8, ROWS = 4;
            var tex = Resources.Load<Texture2D>("Coins/coin3d_spin");
            if (tex == null)
            {
                COLS = 4; ROWS = 4;
                tex = Resources.Load<Texture2D>("Coins/VFX_Coin_rotation");
            }
            if (tex == null) return null;
            if (COLS == 8 && tex.width != 1024 && tex.width % 128 == 0) COLS = tex.width / 128;   // 11-03: the thick crown coin sheet is 6x4 (24 frames) of 128 px
            int fw = tex.width / COLS, fh = tex.height / ROWS;
            var frames = new Sprite[COLS * ROWS];
            int idx = 0;
            for (int r = 0; r < ROWS; r++)           // r=0 = TOP row → reading order = spin sequence
                for (int c = 0; c < COLS; c++)
                {
                    int px = c * fw, py = (ROWS - 1 - r) * fh; // texture origin is bottom-left
                    frames[idx++] = Sprite.Create(tex, new Rect(px, py, fw, fh), new Vector2(0.5f, 0.5f), 200f);
                }
            _coinFramesCache = frames;
            return frames;
        }

        // ONE shared trail material for ALL reward coins — building `new Material()` per coin was a real
        // GC/perf hit (and leaked until GC). Built once from the sprite shader. 2026-06-18 Spencer.
        private Material _coinTrailMat;
        private Material GetCoinTrailMat(Material spriteMat)
        {
            if (_coinTrailMat == null && spriteMat != null)
                _coinTrailMat = new Material(spriteMat.shader) { mainTexture = GetGlowSprite().texture };
            return _coinTrailMat;
        }

        // Additive + HDR gold material for the per-coin glow halo (so it blooms — "glow coming off the coins").
        private Material _coinGlowMat;
        private Material GetCoinGlowMat()
        {
            if (_coinGlowMat == null)
            {
                var sh = Shader.Find("WordDrop/AdditiveSprite") ?? Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
                _coinGlowMat = new Material(sh);
                _coinGlowMat.SetColor("_Color", new Color(1.1f, 0.85f, 0.3f)); // gentle gold (toned way down)
            }
            return _coinGlowMat;
        }

        // Coin-trail material that BLOOMS: ADDITIVE shader + an HDR _Color tint (a TrailRenderer's gradient
        // bakes to clamped [0,1] vertex colours, so the only way past the bloom threshold is the material
        // tint). Coin-specific so the HiddenWord/escort trails (GetCoinTrailMat) are untouched. 2026-06-18.
        private Material _coinTrailMatHDR;
        private Material GetCoinTrailMatHDR()
        {
            if (_coinTrailMatHDR == null)
            {
                var sh = Shader.Find("WordDrop/AdditiveSprite") ?? Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
                _coinTrailMatHDR = new Material(sh);
                var trailTex = Resources.Load<Texture2D>("Particles/VFX_Trail_1"); // tapered comet streak
                _coinTrailMatHDR.mainTexture = trailTex != null ? trailTex : GetGlowSprite().texture;
                _coinTrailMatHDR.SetColor("_Color", new Color(2.8f, 2.2f, 0.9f)); // HDR gold → blooms hard
            }
            return _coinTrailMatHDR;
        }

        /// <summary>Spit a handful of reward coins out of a cracked chest at <paramref name="worldStart"/>.
        /// They scatter then fly to the REWARD counter, ticking <paramref name="coinValue"/> onto the
        /// displayed total as they land (split across the visual coins). tier scales the coin count.</summary>
        public void SpawnRewardCoinBurst(Vector3 worldStart, int coinValue, int tier)
        {
            if (coinValue <= 0) return;
            if (!isActiveAndEnabled || UIAnimations.ReducedMotion || Camera.main == null)
            {
                _displayedReward += coinValue; RefreshObjectiveBadgeNumber(); // no anim → snap the display
                return;
            }
            int coins = tier >= 5 ? 9 : (tier > 0 ? 7 : 5);       // a handful, NOT the full value (trimmed for perf)
            coins = Mathf.Clamp(coins, 1, coinValue);
            int per = coinValue / coins, remainder = coinValue - per * coins;
            for (int i = 0; i < coins; i++)
            {
                int share = per + (i == coins - 1 ? remainder : 0); // last coin carries the remainder
                StartCoroutine(RewardCoinCoroutine(worldStart, share, i));
            }
        }

        private System.Collections.IEnumerator RewardCoinCoroutine(Vector3 worldStart, int share, int index)
        {
            var cam = Camera.main; if (cam == null) { OnRewardCoinLanded(share); yield break; }
            var go = new GameObject("RewardCoin");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 205;
            // Prefer the VFX_Coin_rotation FLIPBOOK (a real 3D coin spin) over a flat sprite we rotate.
            Sprite[] frames = GetCoinFrames();
            bool flip = frames != null && frames.Length > 0;
            if (flip) sr.sprite = frames[0];
            else { var sp = GetCoinSprite(); sr.sprite = sp; if (sp == null) sr.color = new Color(1f, 0.82f, 0.2f); }
            // Tint AFTER the if/else so it applies on both paths — and only when a real sprite
            // loaded, so it can't overwrite the flat-colour fallback above. 2026-07-30.
            var rewardHsv = UIConfig.CoinIconMaterial;
            if (rewardHsv != null && sr.sprite != null) sr.sharedMaterial = rewardHsv;
            // Match the flying coin's ON-SCREEN size to the HUD coin icon. A constant can't express
            // that: these are world-space sprites while the icon is UI, so the relationship depends
            // on the camera's orthographic size and the screen height. Measuring the icon's actual
            // RectTransform also survives any canvas scaling. Derived from the sprite's own bounds
            // so it's right for both the spin frames (128px @ PPU 200) and the fallback icon sprite
            // (640px @ PPU 100), which differ by 10x in world size. 2026-07-30.
            float COIN_SCALE = COIN_SCALE_FALLBACK;
            if (cam.orthographic && sr.sprite != null)
            {
                float iconPx = (_coinIconRT != null)
                             ? _coinIconRT.rect.height * _coinIconRT.lossyScale.y   // real screen px
                             : UIConfig.CoinHudSize;
                float pxPerWorld = Screen.height / (2f * cam.orthographicSize);
                float spriteWorld = sr.sprite.bounds.size.y;                        // world units at scale 1
                if (pxPerWorld > 1e-4f && spriteWorld > 1e-4f)
                    COIN_SCALE = (iconPx / pxPerWorld) / spriteWorld;
            }
            // Playback rate was tuned against a 16-frame sheet. The 3D sheet has 32, so scale
            // FPS by the frame count to keep the SAME revolutions-per-second — otherwise
            // swapping the art silently halves the spin speed.
            float SPIN_FPS = 16f * (flip ? frames.Length / 16f : 1f);
            float spinT = 0f;
            go.transform.position = worldStart;
            // 11-18 (Spencer: "can we have the same big chunky coins in the menu screen when the coins float to the top?"): in a level the
            // flying coin was sized to the small HUD coin icon (36 design px); on the menu it is sized to the big coin pill (60).
            // The in-level coin now FLIES at the menu coin's size and settles to the icon's size over the last stretch, so it
            // still lands on the icon cleanly.
            float iconScale = COIN_SCALE;
            if (CHUNKY_LEVEL_COINS) COIN_SCALE *= Mathf.Max(1f, UIConfig.CoinPillSize / Mathf.Max(1f, UIConfig.CoinHudSize));
            go.transform.localScale = Vector3.one * (COIN_SCALE * 0.5f); // start at HALF size → pops to full as it shoots out
            const float POP_DUR = 0.14f; // how fast the coin grows to full size on launch

            SpriteRenderer coinGlowSR = null; // per-coin glow halo removed (was too much) 2026-06-18 Spencer

            // ── Phase 1: explosion DEBRIS — burst outward (some up, some out) and FALL under gravity,
            //    so the coins read as part of the blast before they gather up. ──
            Vector2 dir = UnityEngine.Random.insideUnitCircle;
            if (dir.sqrMagnitude < 0.02f) dir = Vector2.up;
            dir.Normalize();
            float speed = UnityEngine.Random.Range(2.2f, 4.2f);
            // Burst OUT with only a small upward pop, so gravity quickly wins and the coins FREE-FALL
            // downward with the debris for a beat before the suck-up. 2026-06-18 Spencer.
            Vector3 vel = new Vector3(dir.x * speed, dir.y * speed * 0.7f + UnityEngine.Random.Range(0.4f, 1.8f), 0f);
            const float GRAV = -16f;        // gravity for a readable downward fall (not so heavy it snaps back)
            float scatterDur = UnityEngine.Random.Range(0.45f, 0.62f), st = 0f; // FREE-FALL BEAT before the gather
            Vector3 pos = worldStart;
            while (st < scatterDur && go != null)
            {
                st += Time.deltaTime;
                vel.y += GRAV * Time.deltaTime;
                pos += vel * Time.deltaTime;
                go.transform.position = pos;
                // POP OUT: scale tiny → full with a slight overshoot, like shooting out of the chest.
                if (st < POP_DUR + 0.05f)
                {
                    float pk = Mathf.Clamp01(st / POP_DUR);
                    float ob = 1f + 2.7f * Mathf.Pow(pk - 1f, 3f) + 1.7f * Mathf.Pow(pk - 1f, 2f); // OutBack overshoot
                    go.transform.localScale = Vector3.one * (COIN_SCALE * Mathf.Lerp(0.5f, 1f, ob));
                }
                spinT += Time.deltaTime;
                if (flip) sr.sprite = frames[Mathf.FloorToInt(spinT * SPIN_FPS) % frames.Length];
                else go.transform.Rotate(0f, 0f, 420f * Time.deltaTime);
                yield return null;
            }
            yield return WaitCache.Get(index * 0.02f); // slight gather stagger

            // ── Phase 2: GATHER — curved arc UP to the reward counter, accelerating in ──
            Vector2 targetScreen = (_rewardMode && _rewardCoinIcon != null && _rewardCoinIcon.gameObject.activeInHierarchy)
                ? (Vector2)_rewardCoinIcon.rectTransform.position : GetObjectiveIconScreenPos();   // bonus coins land ON the coin icon
            float camDist = Mathf.Abs(cam.transform.position.z);
            Vector3 from = go != null ? go.transform.position : worldStart;
            Vector3 targetWorld = cam.ScreenToWorldPoint(new Vector3(targetScreen.x, targetScreen.y, camDist));
            targetWorld.z = from.z;
            Vector3 control = Vector3.Lerp(from, targetWorld, 0.5f) + new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), 1.0f, 0f);

            // Trail on its OWN child object (not the coin) so at the end it can be DETACHED and left to
            // fade out, instead of being destroyed with the coin (which chopped it into a hard edge).
            GameObject trailGO = null; TrailRenderer trail = null;
            if (go != null)
            {
                trailGO = new GameObject("CoinTrail");
                trailGO.transform.SetParent(go.transform, false);
                trail = trailGO.AddComponent<TrailRenderer>();
                trail.time = 0.16f; trail.startWidth = COIN_SCALE * 0.5f; trail.endWidth = 0f;
                trail.minVertexDistance = 0.02f; trail.numCapVertices = 4; trail.autodestruct = false;
                trail.sortingOrder = 204; trail.emitting = true;
                var tm = GetCoinTrailMatHDR(); // additive + HDR gold → the trail glows/blooms
                if (tm != null) trail.sharedMaterial = tm;
                var tg = new Gradient();
                tg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.8f, 0.3f), 1f) },
                           new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = tg;
            }

            float flyDur = UnityEngine.Random.Range(0.50f, 0.62f), e = 0f, trailT = 0f; // gather, slower upward travel (Spencer 2026-06-19)
            while (e < flyDur && go != null)
            {
                e += Time.deltaTime;
                float p = Mathf.Clamp01(e / flyDur);
                float ec = p * p * p, u = 1f - ec;           // ease-IN cubic = magnet "suck"
                Vector3 cp = (u * u) * from + (2f * u * ec) * control + (ec * ec) * targetWorld;
                go.transform.position = cp;
                if (CHUNKY_LEVEL_COINS) go.transform.localScale = Vector3.one * Mathf.Lerp(COIN_SCALE, iconScale, Mathf.InverseLerp(CHUNKY_SETTLE_FROM, 1f, p));
                spinT += Time.deltaTime;
                if (flip) sr.sprite = frames[Mathf.FloorToInt(spinT * SPIN_FPS * 1.4f) % frames.Length]; // spin faster while gathering
                else go.transform.Rotate(0f, 0f, 560f * Time.deltaTime);

                float marginPx = 0.05f * Screen.height; // small → trail runs up near the counter (last bit is hidden
                                                        // by the HUD bar), not cut off way down at the board top
                float distBelow = targetScreen.y - cam.WorldToScreenPoint(cp).y;
                if (distBelow < marginPx) // fade the COIN before it ducks under the overlay HUD (trail keeps
                {                          // emitting — the HUD bar occludes its top; it fades out on detach)
                    float fade = Mathf.Clamp01(distBelow / marginPx);
                    var c = sr.color; sr.color = new Color(c.r, c.g, c.b, fade);
                    if (coinGlowSR != null) coinGlowSR.color = new Color(1f, 1f, 1f, 0.4f * fade);
                }
                else
                {
                    trailT += Time.deltaTime;
                    if (trailT >= 0.06f) { trailT = 0f; SpawnTrailSpark(cp, GetFlareStarSprite(), 0.11f, 0.24f, 0.14f); } // bigger flare sparkles
                }
                yield return null;
            }
            // Detach the trail and let it fade out on its own (autodestruct after its points expire) — NOT
            // destroyed with the coin, which left a hard chopped edge. 2026-06-18 Spencer.
            if (trailGO != null && trail != null)
            {
                trailGO.transform.SetParent(null, true); // keep its world-space points
                trail.emitting = false;
                trail.autodestruct = true;               // self-destroys once empty (~trail.time)
            }
            if (go != null) Destroy(go);
            OnRewardCoinLanded(share);
        }

        // ── BONUS-BLAST REWARD MODE (2026-10-21 Spencer: coins burst out of exploding letters and collect in the score
        // panel, which switches to "REWARD" and counts the level's coins). Reuses the vault reward-coin flight. ──────────
        private bool _rewardMode;
        private int  _rewardShown;
        private Image _rewardCoinIcon;
        /// <summary>11-02: the in-level REWARD coin, when it's showing (Well Done coin flight target).</summary>
        public RectTransform RewardCoinRect => _rewardCoinIcon != null && _rewardCoinIcon.gameObject.activeInHierarchy ? _rewardCoinIcon.rectTransform : null;

        // ── COLLECT ICON (2026-10-21 Spencer: "there should be an icon of a purple E tile in the HUD that it flies up to and
        // glows when it hits much like our coin animation"). A violet tile with the letter, left of the count — the same slot
        // the reward coin uses. Collected letters fly into it (FlyCollectLetter); the count ticks on LANDING, like coins. ──
        private GameObject _collectIconGO; private TextMeshProUGUI _collectIconLetter; private char _collectIconFor = '\0';
        // ── GOAL PICTURES ON THE HUD (2026-10-22 Spencer: "instead of just having text could it have something that says Target
        // or Goals and then have the icon of the crate with the badge of how many you need to get then update the number as you
        // clear them"). Royal Match target panel: one picture per goal, a REMAINING-count badge on its corner that counts down,
        // the 3D check at zero. Same art as the level card (ObjectiveIconBuilder.BuildGoalIcon). The old text readout and the
        // single collect icon stand down while this is on; collect/gem/duck flights land in their own picture. ──
        public static bool GOAL_ICONS_HUD = true;
        public static bool REWARD_BADGE = true;
        public static float GOAL_PIC_TOP = 0.76f, GOAL_PIC_BOTTOM = 0.10f;   // goal/reward picture band inside the box, clear of the plaque
        /// <summary>2026-10-22 Spencer: "try ... switching the font to the nunito black just to see". true = Nunito Black
        /// (the tile font) on the goal + reward badges; false = Montserrat Black (the other HUD numbers).</summary>
        public static bool BADGE_FONT_NUNITO = true;
        private static TMP_FontAsset BadgeFont() => BADGE_FONT_NUNITO ? (GameFont.GetTMP() ?? GameFont.GetUITMP()) : GameFont.GetUITMP();
        public static float GOAL_COUNT_X = 0.88f, GOAL_COUNT_Y = 0.88f, GOAL_COUNT_H = 0.44f;   // of the goal icon (11-18; RK: 85% / 86.5% / 42-44%)
        public static float GoalCountCap => GOAL_COUNT_H / 1.16f;   // letter height without the 8% edge on each side
        private TextMeshProUGUI _rewardBadge; private int _rewardBadgeShown = -1;
        /// <summary>The outlined count badge on an icon's bottom-right corner (goal pictures + reward coin).</summary>
        private TextMeshProUGUI MakeCornerBadge(RectTransform onIcon, float wide = 1.7f)
        {
            var badge = new GameObject("Badge", typeof(RectTransform));
            badge.transform.SetParent(onIcon, false);
            var brt = (RectTransform)badge.transform;
            brt.anchorMin = new Vector2(0.62f, -0.12f); brt.anchorMax = new Vector2(0.62f + 0.6f * wide, 0.48f);
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            var num = badge.AddComponent<TextMeshProUGUI>();
            var f = BadgeFont(); if (f != null) num.font = f;
            num.alignment = wide > 1.01f ? TextAlignmentOptions.Left : TextAlignmentOptions.Center; num.raycastTarget = false;
            num.enableAutoSizing = true; num.fontSizeMin = 10f; num.fontSizeMax = 40f;
            num.fontStyle = FontStyles.Bold; num.color = Color.white;
            StyleBadgeNumber(num);
            num.enableWordWrapping = false;
            return num;
        }
        /// <summary>Badge number: white, a thicker dark outline, and a hard dark drop under it so it reads on the cream box
        /// (2026-10-22 Spencer: the "12" was faint — 0.22 outline alone on cream). One shared material for every badge.</summary>
        public static float BADGE_OUTLINE = 0.40f;   // 2026-10-22: 0.30 -> 0.40, "a bit thicker of a stroke" 
        private static Material s_badgeMat; private static TMP_FontAsset s_badgeMatFont;
        private static void StyleBadgeNumber(TextMeshProUGUI num)
        {
            // RM's target badges ("3", "24") are the SAME treatment as its moves number — cream face, navy stroke, lip —
            // not white. 2026-10-22 comparison. (BADGE_OUTLINE kept for reference; the shared RM material now drives it.)
            if (num == null) return;
            if (HUD_RECIPE_D) { ApplyRecipeCount(num, HUD_INK, D_STROKE, D_DROP); RkText.Firm(num); return; }   // 10-31 recipe D; 11-18 badge edge (RkText.FIRM_*)
            ApplyRMNumberStyle(num, RM_MOVES_TOP, RM_MOVES_BOTTOM);
        }
        // GOLD RUSH MULTIPLIER BADGE (2026-10-30, Spencer: "didnt notice the banners really"): a permanent x1/x2/x3/x4 on the
        // reward coin's top-left while the bonus level runs, punching big (+ a sound) each time it climbs - the climb is on
        // the thing the player is already watching (the coins landing) instead of a banner over the board.
        private TextMeshProUGUI _rushBadge; private int _rushShown = -1;
        public static float RUSH_BADGE_PUNCH = 1.9f;
        private void RefreshRushBadge()
        {
            bool want = _rewardMode && LevelRules.BonusLevelActive && !LevelRules.GOLD_RUSH_SAFES && _rewardCoinIcon != null && _rewardCoinIcon.gameObject.activeInHierarchy;
            if (!want) { if (_rushBadge != null && _rushBadge.gameObject.activeSelf) _rushBadge.gameObject.SetActive(false); _rushShown = -1; return; }
            if (_rushBadge == null)
            {
                _rushBadge = MakeCornerBadge(_rewardCoinIcon.rectTransform, 1f);
                _rushBadge.gameObject.name = "RushBadge";
                var r = _rushBadge.rectTransform; r.anchorMin = new Vector2(-0.55f, 0.50f); r.anchorMax = new Vector2(0.25f, 1.18f);
                r.offsetMin = r.offsetMax = Vector2.zero; _rushBadge.fontSizeMax = 52f;
            }
            if (!_rushBadge.gameObject.activeSelf) _rushBadge.gameObject.SetActive(true);
            int m = LevelRules.GoldRushMultNow();
            if (m == _rushShown) return;
            bool climbed = _rushShown > 0 && m > _rushShown;
            _rushShown = m;
            _rushBadge.text = "x" + m;
            if (climbed)
            {
                var t = _rushBadge.transform; t.DOKill(); t.localScale = Vector3.one * RUSH_BADGE_PUNCH; t.localRotation = Quaternion.Euler(0, 0, -14f);
                t.DOScale(1f, 0.45f).SetEase(Ease.OutBack, 2.6f).SetUpdate(true);
                t.DOLocalRotate(Vector3.zero, 0.45f).SetEase(Ease.OutElastic).SetUpdate(true);
                GameAudio.Instance?.PlayScorePowerup();
            }
        }
        private void RefreshRewardBadge()
        {
            if (!_rewardMode || _rewardBadge == null || !REWARD_BADGE || _rewardShown == _rewardBadgeShown) return;
            bool changed = _rewardBadgeShown >= 0 && _rewardShown > _rewardBadgeShown;
            _rewardBadgeShown = _rewardShown;
            _rewardBadge.text = _rewardShown.ToString("N0");
            if (changed)
            {
                var t = _rewardBadge.transform;
                t.DOKill(); t.localScale = Vector3.one * 1.3f;
                t.DOScale(1f, 0.22f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
            }
        }
        private class GoalIconEntry { public LevelRules.GoalType Type; public RectTransform Pic; public TextMeshProUGUI Num; public GameObject Check; public int Shown = -1; public float Base = 1f; }
        /// <summary>The goal picture's resting scale (GOAL_SCALE_1/2 fill the box). 10-31 Spencer: the goal "starts out too big and then
        /// adjusts" - every landing punch settled to 1.0, shrinking the picture after the first goal. Punches now settle here.</summary>
        private float PicBase(Transform t) { foreach (var e in _goalIcons) if (e.Pic == t) return e.Base; return 1f; }
        private readonly List<GoalIconEntry> _goalIcons = new List<GoalIconEntry>();
        private GameObject _goalIconsRoot; private string _goalIconsSig;
        private bool GoalsOnHud
        {
            get
            {
                var sm = SurvivalManager.Instance;
                return GOAL_ICONS_HUD && !_rewardMode && sm != null && SurvivalManager.FullBoardActive && LevelRules.Goals.Count > 0
                       && (LevelRules.GoalsActiveFor(sm.CurrentStageIndex) || SurvivalManager.AwaitingNextLevel);
            }
        }
        private bool GoalIconsShowing => _goalIconsRoot != null && _goalIconsRoot.activeSelf;
        /// <summary>Where a collect/gem/duck flight lands: its own goal picture, or the old collect icon.</summary>
        private Transform CollectFlightTarget
        {
            get
            {
                if (GoalIconsShowing)
                    foreach (var e in _goalIcons)
                        if (e.Type == LevelRules.GoalType.Collect || e.Type == LevelRules.GoalType.Gems || e.Type == LevelRules.GoalType.Ducks) return e.Pic;
                return _collectIconGO != null ? _collectIconGO.transform : null;
            }
        }
        private int GoalRemaining(LevelRules.LevelGoal g)
        {
            bool flies = g.Type == LevelRules.GoalType.Collect || g.Type == LevelRules.GoalType.Gems || g.Type == LevelRules.GoalType.Ducks;
            int done = flies ? Mathf.Max(0, LevelRules.GoalProgress(g) - CollectInFlight - LevelRules.CollectAwaitingFly)
                     : g.Type == LevelRules.GoalType.Theme ? Mathf.Max(0, LevelRules.GoalProgress(g) - LevelRules.ThemeAwaitingFly)
                     : g.Type == LevelRules.GoalType.Books ? Mathf.Max(0, LevelRules.GoalProgress(g) - BooksInFlight - LevelRules.BooksAwaitingFly)   // BOOKSHELF: ticks on landing
                     : LevelRules.GoalProgress(g);
            return Mathf.Max(0, g.Target - done);
        }
        private void RefreshGoalIcons(bool punch)
        {
            // Safety net: a theme word popped by a path that never launched its letters must not hold the badge forever.
            if (LevelRules.PendingThemeWords.Count > 0 && Time.unscaledTime - LevelRules.PendingThemeSince > 1.5f)
            {
                LevelRules.ThemeAwaitingFly = Mathf.Max(0, LevelRules.ThemeAwaitingFly - LevelRules.PendingThemeWords.Count);
                WDLog.Log($"[Theme] {LevelRules.PendingThemeWords.Count} word(s) never launched — counted without the flight");
                LevelRules.PendingThemeWords.Clear();
            }
            bool on = GoalsOnHud && _scorePanelNum != null;
            if (!on)
            {
                if (_goalIconsRoot != null && _goalIconsRoot.activeSelf) { WDLog.Log($"[GoalHud] goal pictures HIDDEN (reward={_rewardMode}, awaiting={SurvivalManager.AwaitingNextLevel})"); _goalIconsRoot.SetActive(false); if (_scorePanelNum != null && !_rewardMode) _scorePanelNum.text = ScoreLabel(0); }
                return;
            }
            string sig = LevelRules.GoalsStage.ToString();
            foreach (var g in LevelRules.Goals) sig += "|" + g.Type + g.Target + g.Letter;
            if (sig != _goalIconsSig || _goalIconsRoot == null) { BuildGoalIcons(); _goalIconsSig = sig; }
            if (!_goalIconsRoot.activeSelf) _goalIconsRoot.SetActive(true);
            if (!_rewardMode && _scorePanelNum.text.Length > 0) _scorePanelNum.text = "";   // converge: any earlier write is wiped
            for (int i = 0; i < _goalIcons.Count && i < LevelRules.Goals.Count; i++)
            {
                var e = _goalIcons[i];
                int left = GoalRemaining(LevelRules.Goals[i]);
                if (left == e.Shown) continue;
                bool changed = e.Shown >= 0;
                e.Shown = left;
                e.Num.text = left > 0 ? left.ToString() : "";
                if (e.Check != null) e.Check.SetActive(left <= 0);
                if (left <= 0)   // TEMP DIAG 2026-10-23 (Spencer: "no checkmark on the badge" twice) — strip once seen working
                {
                    var ck = e.Check; var crt = ck != null ? (RectTransform)ck.transform : null; var cimg = ck != null ? ck.GetComponent<Image>() : null;
                    WDLog.Log($"[GoalHud] goal {i} ({LevelRules.Goals[i].Type}) DONE -> check {(ck == null ? "MISSING" : "ON")} " +
                              $"activeInHierarchy={(ck != null && ck.activeInHierarchy)} sprite={(cimg != null && cimg.sprite != null ? cimg.sprite.name : "null")} " +
                              $"size={(crt != null ? crt.rect.size.ToString() : "-")} rootOn={_goalIconsRoot.activeSelf} reward={_rewardMode}");
                }
                if (changed || punch)
                {
                    var t = e.Num.transform.parent;
                    t.DOKill(); t.localScale = Vector3.one * 1.35f;
                    t.DOScale(1f, 0.25f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
                }
            }
        }
        private void BuildGoalIcons()
        {
            if (_goalIconsRoot != null) Destroy(_goalIconsRoot);
            _goalIcons.Clear();
            var parent = _scorePanelNum.rectTransform.parent;
            _goalIconsRoot = new GameObject("GoalIcons", typeof(RectTransform));
            _goalIconsRoot.transform.SetParent(parent, false);
            var rrt = (RectTransform)_goalIconsRoot.transform;
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
            int n = LevelRules.Goals.Count;
            for (int i = 0; i < n; i++)
            {
                var g = LevelRules.Goals[i];
                var slot = new GameObject("Goal_" + g.Type, typeof(RectTransform));
                slot.transform.SetParent(_goalIconsRoot.transform, false);
                var srt = (RectTransform)slot.transform;
                srt.anchorMin = new Vector2((float)i / n, 0f); srt.anchorMax = new Vector2((float)(i + 1) / n, 1f);
                srt.offsetMin = srt.offsetMax = Vector2.zero;

                var pic = new GameObject("Pic", typeof(RectTransform));
                pic.transform.SetParent(slot.transform, false);
                var prt = (RectTransform)pic.transform;
                // Stay BELOW the plaque: on the mockup HUD it hangs over the top ~18% of the box (2026-10-22 Spencer: the
                // crate was clipped at the top). GOAL_PIC_TOP is the picture's top edge as a fraction of the box height.
                prt.anchorMin = new Vector2(0.5f, MOCKUP_HUD ? GOAL_PIC_BOTTOM : 0.08f); prt.anchorMax = new Vector2(0.5f, MOCKUP_HUD ? GOAL_PIC_TOP : 0.92f);
                prt.pivot = new Vector2(0.5f, 0.5f);
                prt.offsetMin = prt.offsetMax = Vector2.zero;
                var fit = pic.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 1f;
                // FILL THE PANEL (2026-10-29, Spencer OK'd the composition mock): one goal floated small in the wide Goals box ->
                // scale the goal picture (and its count with it) by how many goals share the panel
                float picBase = ART_HUD ? (n == 1 ? GOAL_SCALE_1 : n == 2 ? GOAL_SCALE_2 : 1f) : 1f;
                pic.transform.localScale = Vector3.one * picBase;
                var info = new LevelRules.GoalIconInfo { Type = g.Type, Count = 0, Letter = g.Letter, Theme = g.Theme };
                var icon = ObjectiveIconBuilder.BuildGoalIcon(info, pic.transform, 40f);
                if (icon != null)
                {
                    var irt = (RectTransform)icon.transform;
                    irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = irt.offsetMax = Vector2.zero;
                }

                // badge: bare outlined number on the picture's bottom-right corner (the old TARGET badge style)
                var badge = new GameObject("Badge", typeof(RectTransform));
                badge.transform.SetParent(pic.transform, false);
                var brt = (RectTransform)badge.transform;
                // 11-18 (Spencer: "match the badge orientation and number size of the objectives badge ... our numbers are smaller and
                // not offset in the corner in the same way as the reference"). MEASURED on RK's HUD: the count's centre sits 85%
                // across and 86.5% down its icon and it is 42-44% of the icon's height (crate "9", ice "32"). Ours: 92% across,
                // 77% down, 40% tall. The box moves left 7% and down 9.5% of the icon; the new even 8% edge (RkText.Firm) brings the
                // height to ~43%. Was (0.62, -0.12) - (1.22, 0.48).
                // 11-18 ROUND 2 (Spencer: "badge offset on the number of goals left is still not right and it should match on the level
                // cards" - RK's count "overhangs to the side and down from the icon"). MEASURED after the first move: HUD 86% across /
                // 91% down / 38% tall (only 1% past the icon's side); level card 90% / 72% / 51%. One rule for HUD + cards now:
                // the count's centre at GOAL_COUNT_X across and GOAL_COUNT_Y down the icon, GOAL_COUNT_H of its height (edge
                // included) - so a single digit pokes ~6% past the side and ~10% below, like RK's.
                float half = 0.30f * GOAL_COUNT_H / 0.38f;
                brt.anchorMin = new Vector2(GOAL_COUNT_X - half, 1f - GOAL_COUNT_Y - half); brt.anchorMax = new Vector2(GOAL_COUNT_X + half, 1f - GOAL_COUNT_Y + half);
                brt.offsetMin = brt.offsetMax = Vector2.zero;
                var num = badge.AddComponent<TextMeshProUGUI>();
                var f = BadgeFont(); if (f != null) num.font = f;
                num.alignment = TextAlignmentOptions.Center; num.raycastTarget = false;
                num.enableAutoSizing = true; num.fontSizeMin = 10f; num.fontSizeMax = 40f * GOAL_COUNT_H / 0.38f;
                num.fontStyle = FontStyles.Bold; num.color = Color.white;
                StyleBadgeNumber(num);
                num.enableWordWrapping = false;

                var check = new GameObject("Check", typeof(RectTransform), typeof(Image));
                check.transform.SetParent(badge.transform, false);
                var crt = (RectTransform)check.transform;
                crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = crt.offsetMax = Vector2.zero;
                var cimg = check.GetComponent<Image>(); cimg.sprite = LoadCheckSprite(); cimg.preserveAspect = true; cimg.raycastTarget = false;
                check.SetActive(false);

                _goalIcons.Add(new GoalIconEntry { Type = g.Type, Pic = prt, Num = num, Check = check, Base = picBase });
            }
            WDLog.Log($"[GoalHud] built {n} goal picture(s)");
        }

        /// <summary>Fly one theme-word letter (a tile with its letter) into the theme goal picture. lastOfWord ticks the badge.</summary>
        public void FlyThemeLetter(Vector3 startWorld, char letter, bool lastOfWord, float startDelay)
        {
            Transform target = null;
            if (GoalIconsShowing) foreach (var e in _goalIcons) if (e.Type == LevelRules.GoalType.Theme) target = e.Pic;
            System.Action land = () =>
            {
                if (!lastOfWord) return;
                if (LevelRules.ThemeAwaitingFly > 0) LevelRules.ThemeAwaitingFly--;
                RefreshGoalIcons(punch: true);
                if (target != null)
                {
                    float tb = PicBase(target);
                    target.DOKill(); target.localScale = Vector3.one * 1.28f * tb;
                    target.DOScale(tb, 0.22f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
                    SpawnSlotSparkleBurst((RectTransform)target, Vector2.zero);
                }
                GameAudio.Instance?.PlayCoinLand();
            };
            if (target == null || !isActiveAndEnabled || Camera.main == null) { land(); return; }
            Color glow = new Color(2.2f, 1.7f, 0.6f, 1f);   // warm HDR trail, same family as the gem flights
            StartCoroutine(FlyTileCoroutine(startWorld, Tile.NormalSprite, Color.white, glow, letter, target.position, land,
                startDelay, 1.15f, 200, GOLD_FLY_END_SCALE, GOLD_FLY_SUCK_SCALE, -1f, Tile.LETTER_INK));   // board navy ink on the white tile
        }

        public static int CollectInFlight;   // launched but not landed — the panel shows Collected minus these
        private void SyncCollectIcon()
        {
            if (_scorePanelNum == null) return;
            char want = (!_rewardMode && SurvivalManager.FullBoardActive && !GOAL_ICONS_HUD) ? LevelRules.ActiveCollectLetter : '\0';
            if (want == '\0' && !_rewardMode && SurvivalManager.FullBoardActive && !GOAL_ICONS_HUD && LevelRules.HasGemGoal) want = '*';   // '*' = gem icon
            if (want == '\0' && !_rewardMode && SurvivalManager.FullBoardActive && !GOAL_ICONS_HUD && LevelRules.HasDuckGoal && Tile.DuckSprite != null) want = '^';   // '^' = duck icon
            if (want == _collectIconFor && (want == '\0' || _collectIconGO != null)) return;
            _collectIconFor = want;
            var nrt = _scorePanelNum.rectTransform;
            if (want != '\0' && _collectIconGO == null)
            {
                _collectIconGO = new GameObject("CollectIcon", typeof(RectTransform), typeof(Image));
                _collectIconGO.transform.SetParent(nrt.parent, false);
                var rt = (RectTransform)_collectIconGO.transform;
                rt.anchorMin = new Vector2(0.06f, 0.10f); rt.anchorMax = new Vector2(0.28f, 0.90f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var img = _collectIconGO.GetComponent<Image>();
                img.sprite = Tile.CollectFaceSprite; img.preserveAspect = true; img.raycastTarget = false; img.color = Tile.CollectFaceTint;
                var lgo = new GameObject("Letter", typeof(RectTransform));
                lgo.transform.SetParent(_collectIconGO.transform, false);
                var lrt = (RectTransform)lgo.transform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
                _collectIconLetter = lgo.AddComponent<TextMeshProUGUI>();
                var f = GameFont.GetTMP(); if (f != null) _collectIconLetter.font = f;
                _collectIconLetter.alignment = TextAlignmentOptions.Center;
                _collectIconLetter.enableAutoSizing = true; _collectIconLetter.fontSizeMin = 10; _collectIconLetter.fontSizeMax = 200;
                _collectIconLetter.color = new Color(0.15f, 0.15f, 0.25f, 1f); _collectIconLetter.raycastTarget = false;
            }
            bool on = want != '\0';
            if (_collectIconGO != null) _collectIconGO.SetActive(on);
            if (_collectIconLetter != null && on) _collectIconLetter.text = (want == '*' || want == '^') ? "" : want.ToString();
            if (_collectIconGO != null && on)
            {
                var img = _collectIconGO.GetComponent<Image>();
                img.sprite = want == '^' ? Tile.DuckSprite : want == '*' && Tile.GemSprite != null ? Tile.GemSprite : Tile.CollectFaceSprite;
                img.color  = (want == '*' || want == '^') ? Color.white : Tile.CollectFaceTint;
            }
            if (!_rewardMode)
            {
                nrt.anchorMin = new Vector2(on ? 0.28f : 0f, 0f); nrt.anchorMax = Vector2.one;
                nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            }
        }

        /// <summary>A collected target letter flies from the board into the collect icon (gold-letter flight, violet).</summary>
        // ONE SOUND PER GEM (2026-10-22 Spencer: "make sure it sounds off the same number of gems that hit the HUD"). Gems
        // popped together flew in parallel and landed in the same frame; the landing sound skips hits < 0.018s apart, so
        // five gems gave one ding. Launches are now queued COLLECT_LAND_SPACING apart, so every landing is heard.
        public static float COLLECT_LAND_SPACING = 0.09f;
        /// <summary>2026-10-22 Spencer: "the duck animation is glitched. it like went super fast". Every HUD flight is a fixed
        /// 0.34s; a duck always starts on the BOTTOM row — the longest trip on screen — so it crossed the whole screen in a third
        /// of a second. Ducks get their own, slower float up. Letters/gems keep 0.34.</summary>
        public static float DUCK_FLY_DUR = 0.8f;
        // GEM GLOW (2026-11-01, Spencer: "make the diamond pieces glow when you get them"). The gem flight already had a halo, but it
        // flashed for 0.13s then sat at 35-55% on a 0.34s flight - unseen. Now (coin-pop recipe, RM 50-100 ref): a bigger cyan
        // HDR halo that blooms at pickup with a sparkle burst, stays lit and pulses through a slightly longer flight, and sheds
        // cyan sparkles. Landing burst unchanged (already sparkles + coin-hit glow). GEM_GLOW_FX = false -> the old flight.
        public static bool  GEM_GLOW_FX = true;
        // 11-06: target-letter/gem pickup pop -> flight. The glow bloom (0.17 s, Spencer 11-01) is kept; only the settle and the
        // dead beat before take-off are trimmed. Was 0.16 / 0.05.
        public static float POP_SETTLE = 0.10f, POP_TO_FLY_GAP = 0f;
        public static float GEM_FLY_DUR = 0.40f,   /* 11-06: 0.5 -> 0.4 (L1-20 recording: gem pop -> count ~1.1 s; RM ~0.5 s) */ GEM_GLOW_HOLD = 0.9f, GEM_GLOW_SIZE = 1.35f;
        public static int   GEM_PICKUP_SPARKS = 10;
        // 11-16 ruby gems: halo + trail sparks follow the gem colour (were cyan 0.55,2.4,2.8 / 0.62,0.97,1).
        public static Color GEM_GLOW_HDR = Tile.GEM_GOLD ? new Color(2.8f, 2.0f, 0.45f, 1f) : Tile.GEM_MAGENTA ? new Color(2.6f, 0.6f, 2.6f, 1f) : Tile.GEM_RUBY ? new Color(2.8f, 0.5f, 0.7f, 1f) : new Color(0.55f, 2.4f, 2.8f, 1f);
        public static Color GEM_SPARK = Tile.GEM_GOLD ? new Color(1f, 0.93f, 0.62f, 1f) : Tile.GEM_MAGENTA ? new Color(1f, 0.72f, 1f, 1f) : Tile.GEM_RUBY ? new Color(1f, 0.66f, 0.72f, 1f) : new Color(0.62f, 0.97f, 1f, 1f);
        // ── BOOKSHELF (2026-11-03): a knocked-off book flies from its slot on the shelf into the Books goal picture; the badge ticks
        // when it LANDS (GoalRemaining subtracts BooksInFlight + LevelRules.BooksAwaitingFly). ──
        public static int BooksInFlight;
        private float _bookLaunchGate;
        private Transform BooksFlightTarget
        {
            get
            {
                if (GoalIconsShowing) foreach (var e in _goalIcons) if (e.Type == LevelRules.GoalType.Books) return e.Pic;
                return null;
            }
        }
        public void FlyBook(Vector3 startWorld, Sprite book)
        {
            if (LevelRules.BooksAwaitingFly > 0) LevelRules.BooksAwaitingFly--;
            BooksInFlight++;
            var target = BooksFlightTarget;
            if (!isActiveAndEnabled || Camera.main == null || target == null || !target.gameObject.activeInHierarchy || UIAnimations.ReducedMotion) { OnBookLanded(); return; }
            float now = Time.unscaledTime;
            float delay = Mathf.Max(0f, _bookLaunchGate - now);
            _bookLaunchGate = now + delay + COLLECT_LAND_SPACING;
            StartCoroutine(FlyTileCoroutine(startWorld, book, Color.white, new Color(2.2f, 1.6f, 0.7f, 1f), '\0', target.position, OnBookLanded,
                delay, 1.28f, 200, GOLD_FLY_END_SCALE, GOLD_FLY_SUCK_SCALE));
        }
        public static bool GOAL_MATCHLINE = true, GOAL_MATCHLINE_EVERY = false;
        private float _goalHitAt = -10f; private int _goalHitStep;
        private void GoalHitSound()
        {   // a run of goal items landing climbs a little in pitch (like the coin ramp), resets after a pause
            float now = Time.unscaledTime; _goalHitStep = now - _goalHitAt < 0.6f ? Mathf.Min(_goalHitStep + 1, 8) : 0; _goalHitAt = now;
            // 11-23 Spencer: SFX/matchline when a goal item hits the HUD (the plop was "just a faint noise"). First item of a run
            // only (GOAL_MATCHLINE_EVERY = false): the clip is 2.5 s and items land 0.09 s apart - the rest keep the small plop.
            if (GOAL_MATCHLINE && (GOAL_MATCHLINE_EVERY || _goalHitStep == 0) && GameAudio.Instance != null
                && GameAudio.Instance.PlayGoalMatchLine(Mathf.Pow(2f, _goalHitStep / 12f))) return;
            if (GameAudio.Instance != null && GameAudio.Instance.HasKit("goal_hit")) GameAudio.Instance.PlayKit("goal_hit", 1f, Mathf.Pow(2f, _goalHitStep / 12f));
            else GameAudio.Instance?.PlayCoinLand();
        }
        private void OnBookLanded()
        {
            BooksInFlight = Mathf.Max(0, BooksInFlight - 1);
            var landT = BooksFlightTarget;
            if (landT == null || !landT.gameObject.activeInHierarchy) { RefreshGoalIcons(punch: false); return; }
            RefreshGoalIcons(punch: true);
            var irt = (RectTransform)landT; float lb = PicBase(landT);
            irt.DOKill(); irt.localScale = Vector3.one * 1.28f * lb;
            irt.DOScale(lb, 0.22f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
            SpawnSlotSparkleBurst(irt, Vector2.zero);
            GoalHitSound();   // 11-07 Spencer: goal items played the COIN ting - their own sound now (Glass Surface Plop C3)
        }
        private float _collectLaunchGate;
        public void FlyCollectLetter(Vector3 startWorld, char letter)
        {
            if (LevelRules.CollectAwaitingFly > 0) LevelRules.CollectAwaitingFly--;
            CollectInFlight++;
            float now = Time.unscaledTime;
            float delay = Mathf.Max(0f, _collectLaunchGate - now);
            _collectLaunchGate = now + delay + COLLECT_LAND_SPACING;
            FlyLetterToTarget(startWorld, letter, popIcon: false, onLand: null, startDelay: delay, collect: true);
        }

        private void OnCollectLanded()
        {
            CollectInFlight = Mathf.Max(0, CollectInFlight - 1);
            if (_scorePanelNum != null && !_rewardMode) _scorePanelNum.text = ScoreLabel(0);
            var landT = CollectFlightTarget;
            if (landT == null || !landT.gameObject.activeInHierarchy) return;
            RefreshGoalIcons(punch: true);
            var irt = (RectTransform)landT; float lb = PicBase(landT);
            irt.DOKill(); irt.localScale = Vector3.one * 1.28f * lb;
            irt.DOScale(lb, 0.22f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
            SpawnSlotSparkleBurst(irt, Vector2.zero);
            var canvas = landT.GetComponentInParent<Canvas>();
            var map = LevelMapPanel.Instance;
            if (map != null && canvas != null) map.SpawnCoinHitFXOn(canvas.rootCanvas.transform, irt.position);   // the coin-hit glow
            GoalHitSound();   // 11-07 Spencer: goal items played the COIN ting - their own sound now (Glass Surface Plop C3)
        }
        /// <summary>Coin icon on the left of the panel in REWARD mode, number shifted right. 2026-10-21 Spencer: "could you have
        /// the coin icon though in the reward part of the hud?" Restored to the full-width SCORE layout on exit.</summary>
        private void SetRewardLayout(bool reward)
        {
            if (_scorePanelNum == null) return;
            var nrt = _scorePanelNum.rectTransform;
            if (reward && _rewardCoinIcon == null)
            {
                var go = new GameObject("RewardCoinIcon", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(nrt.parent, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0.04f, 0.08f); rt.anchorMax = new Vector2(0.30f, 0.92f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                _rewardCoinIcon = go.GetComponent<Image>();
                _rewardCoinIcon.sprite = GetCoinSprite();
                _rewardCoinIcon.preserveAspect = true;
                _rewardCoinIcon.raycastTarget = false;
                var mat = UIConfig.CoinIconMaterial;
                if (mat != null && _rewardCoinIcon.sprite != null) _rewardCoinIcon.material = mat;
            }
            if (_rewardCoinIcon != null) _rewardCoinIcon.gameObject.SetActive(reward);
            if (reward && _collectIconGO != null) { _collectIconGO.SetActive(false); _collectIconFor = '\0'; }
            // REWARD BADGE (2026-10-22 Spencer: "i love the number badge ... could you also do this for the coins when it
            // switches to reward"). Coin centred, total as the same outlined corner badge the goal pictures use; the
            // plain text readout stops drawing (its writers still run — the badge mirrors _rewardShown each frame).
            if (_rewardCoinIcon != null)
            {
                var crt = _rewardCoinIcon.rectTransform;
                if (REWARD_BADGE) { crt.anchorMin = new Vector2(0.5f, MOCKUP_HUD ? GOAL_PIC_BOTTOM : 0.06f); crt.anchorMax = new Vector2(0.5f, MOCKUP_HUD ? GOAL_PIC_TOP : 0.94f); crt.pivot = new Vector2(0.5f, 0.5f);
                                    var fit = _rewardCoinIcon.GetComponent<AspectRatioFitter>(); if (fit == null) fit = _rewardCoinIcon.gameObject.AddComponent<AspectRatioFitter>();   // no ?? on Unity objects (fake null)
                                    fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 1f; fit.enabled = true; }
                else { var fit = _rewardCoinIcon.GetComponent<AspectRatioFitter>(); if (fit != null) fit.enabled = false;
                       crt.anchorMin = new Vector2(0.04f, 0.08f); crt.anchorMax = new Vector2(0.30f, 0.92f); }
                crt.offsetMin = crt.offsetMax = Vector2.zero;
                if (REWARD_BADGE && _rewardBadge == null) _rewardBadge = MakeCornerBadge(crt);
                if (_rewardBadge != null) { _rewardBadge.gameObject.SetActive(reward && REWARD_BADGE); _rewardBadgeShown = -1; }
            }
            _scorePanelNum.enabled = !(reward && REWARD_BADGE && _rewardCoinIcon != null);
            nrt.anchorMin = new Vector2(reward && !REWARD_BADGE ? 0.30f : 0f, 0f);
            nrt.anchorMax = Vector2.one;
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;
        }

        public void EnterRewardMode(int startCoins)
        {
            if (_rewardMode)
            {   // already counting (BONUS LEVEL, 2026-10-23): the level-clear base coins ADD to what the words paid, not reset it
                _rewardShown += Mathf.Max(0, startCoins);
                if (_scorePanelNum != null) { _scorePanelNum.text = _rewardShown.ToString("N0"); AnimateScorePop(_scorePanelNum.rectTransform); }
                return;
            }
            if (_scoreCountUp != null) { StopCoroutine(_scoreCountUp); _scoreCountUp = null; }
            SetRewardLayout(true);
            _rewardMode = true;
            SetArtBarRewards(true);
            _rewardShown = Mathf.Max(0, startCoins);
            if (_objectivePanelLabel != null) _objectivePanelLabel.text = PanelLabel("REWARD");
            if (_scorePanelNum != null) { _scorePanelNum.text = _rewardShown.ToString("N0"); AnimateScorePop(_scorePanelNum.rectTransform); }
        }
        /// <summary>True from the bonus blast's start until reward mode ends: the REWARD readout is driven by the real payout
        /// (SetRewardTotal), and landing coins only punch it.</summary>
        public static bool RewardFromPayouts;
        /// <summary>11-20: the bonus blast has paid everything and snapped the readout - late coins must not add to it.</summary>
        public static bool RewardFinal;
        public int RewardShownForLog => _rewardShown;
        public static System.Func<int> RewardLiveTarget;   // set by the bonus blast: live paid-so-far total
        private int _rewardTarget, _bonusCoinsInFlight, _bonusValueInFlight;
        public void ExitRewardMode()
        {
            RewardFromPayouts = false; RewardFinal = false; RewardLiveTarget = null; _rewardTarget = 0; _bonusCoinsInFlight = 0; _bonusValueInFlight = 0;
            if (!_rewardMode) return;
            _rewardMode = false;
            SetRewardLayout(false);
            SetArtBarRewards(false);
        }
        /// <summary>Snap the REWARD readout to the true total (coins in flight may round differently).</summary>
        public void SetRewardTotal(int total)
        {
            if (!_rewardMode) return;
            if (RewardFromPayouts) { _rewardTarget = Mathf.Max(_rewardTarget, total); return; }   // 10-31: target only - coins count it up
            _rewardShown = total; _rewardTarget = total;
            if (_scorePanelNum != null) _scorePanelNum.text = _rewardShown.ToString("N0");
        }
        /// <summary>Coins burst out of tiles a bonus special destroyed and fly into the REWARD panel. The cells arrive in
        /// sweep order (nearest the special first) and launch staggered, so they STREAM like the rocket's path instead
        /// of all leaving on one frame. Visual coins are capped (BONUS_COIN_VISUAL_CAP); their shares still add up to
        /// <paramref name="totalValue"/>.</summary>
        public bool RewardMode => _rewardMode;   // 12-02: the end-of-level reward counter is up (SpawnBonusCoins only flies coins then)
        public void SpawnBonusCoins(List<Vector3> worldStarts, int totalValue) => SpawnBonusCoins(worldStarts, totalValue, null);
        /// <param name="startDelays">11-07: per-start delay (s) - each coin waits until its tile breaks. One call per special keeps the
        /// original stream (cap + stagger), so the coin-landing sound keeps its rhythm.</param>
        public void SpawnBonusCoins(List<Vector3> worldStarts, int totalValue, List<float> startDelays)
        {
            if (!_rewardMode || worldStarts == null || worldStarts.Count == 0 || totalValue <= 0) return;
            if (!isActiveAndEnabled || UIAnimations.ReducedMotion || Camera.main == null) { _rewardShown += totalValue; SetRewardTotal(_rewardShown); return; }
            int n = Mathf.Min(worldStarts.Count, BONUS_COIN_VISUAL_CAP);
            _bonusCoinsInFlight += n; _bonusValueInFlight += totalValue;
            int per = totalValue / n, rem = totalValue - per * n;
            var map = LevelMapPanel.Instance;
            var hudCanvas = (_rewardCoinIcon != null && _rewardCoinIcon.canvas != null) ? _rewardCoinIcon.canvas.rootCanvas : null;
            for (int i = 0; i < n; i++)
            {
                int src = (int)((float)i / n * worldStarts.Count);
                int share = per + (i == n - 1 ? rem : 0);
                if (map != null && hudCanvas != null && hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    // The HOME-SCREEN coin flight (2026-10-21 Spencer), on the HUD canvas, into the REWARD coin icon.
                    Vector3 screen = Camera.main.WorldToScreenPoint(worldStarts[src]);
                    var hudRoot = hudCanvas.transform;
                    var fly = map.CoinFlyRoutine(hudRoot, screen, _rewardCoinIcon.rectTransform, share, i,
                        (s, p) => { OnRewardCoinLanded(s); map.SpawnCoinHitFXOn(hudRoot, _rewardCoinIcon != null ? _rewardCoinIcon.rectTransform.position : p); },
                        sizeMul: BONUS_COIN_SIZE);
                    float wait = startDelays != null && src < startDelays.Count ? startDelays[src] : 0f;
                    if (wait > 0f) StartCoroutine(StartAfter(wait, fly)); else StartCoroutine(fly);
                }
                else StartCoroutine(DelayedRewardCoin(worldStarts[src], share, i, i * 0.035f));   // fallback: the old world-space coin
            }
        }
        // 11-16 (calmer finale, pre-TestFlight): was 14 coins per special at 1x - several rockets put ~70 coins in the air.
        // Fewer, bigger coins; their shares still add up to the payout, so the REWARD total is unchanged.
        public static int   BONUS_COIN_VISUAL_CAP = 6;
        public static float BONUS_COIN_SIZE = 1.35f;
        private System.Collections.IEnumerator StartAfter(float wait, System.Collections.IEnumerator routine)
        {
            yield return new WaitForSecondsRealtime(wait);
            yield return StartCoroutine(routine);
        }
        /// <summary>TREASURE (2026-10-27, Spencer: "copy the exact animation we already have for the bonus where the coins fly up"):
        /// the bonus blast's coin flight (LevelMapPanel.CoinFlyRoutine - spinning 3D coin, shadow, pop + fan + stream) from the
        /// opened treasure into the REWARD coin, or the score panel when the HUD isn't in reward mode.</summary>
        public static int TREASURE_COIN_VISUALS = 8;
        public void SpawnTreasureCoins(Vector3 worldStart, int totalValue)
        {
            if (totalValue <= 0 || !isActiveAndEnabled || UIAnimations.ReducedMotion || Camera.main == null) return;
            RectTransform target = (_rewardMode && _rewardCoinIcon != null && _rewardCoinIcon.gameObject.activeInHierarchy) ? _rewardCoinIcon.rectTransform
                                 : (_scorePanelNum != null ? _scorePanelNum.rectTransform : null);
            var map = LevelMapPanel.Instance;
            var hudCanvas = target != null && target.GetComponentInParent<Canvas>() != null ? target.GetComponentInParent<Canvas>().rootCanvas : null;
            if (map == null || target == null || hudCanvas == null || hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
            int n = Mathf.Clamp(totalValue, 1, TREASURE_COIN_VISUALS), per = totalValue / n, rem = totalValue - per * n;
            Vector3 screen = Camera.main.WorldToScreenPoint(worldStart);
            var hudRoot = hudCanvas.transform;
            for (int i = 0; i < n; i++)
            {
                int share = per + (i == n - 1 ? rem : 0);
                StartCoroutine(map.CoinFlyRoutine(hudRoot, screen, target, share, i,
                    (sh, p) => { TreasureCoinLanded(); map.SpawnCoinHitFXOn(hudRoot, target != null ? target.position : p); }));
            }
        }
        private System.Collections.IEnumerator DelayedRewardCoin(Vector3 at, int share, int index, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            yield return RewardCoinCoroutine(at, share, index);
        }

        private void OnRewardCoinLanded(int share)
        {
            if (_rewardMode)
            {
                _bonusCoinsInFlight = Mathf.Max(0, _bonusCoinsInFlight - 1); _bonusValueInFlight = Mathf.Max(0, _bonusValueInFlight - share);
                // 11-20 (Spencer: "the number it said in the hud doesnt match how many i got"): on a fast-forwarded bonus the blast
                // ends (and the readout is snapped to the paid total) while coins are still in the air - they fly in real time -
                // and each late landing then added its share ON TOP of the final total. Once the total is final, coins only punch.
                if (!RewardFinal) _rewardShown += share;   // counts up as each coin hits; any payout the coins didn't carry is topped up once none are in flight
                if (_scorePanelNum != null)
                {
                    _scorePanelNum.text = _rewardShown.ToString("N0");
                    _scorePanelNum.color = new Color(1f, 0.85f, 0.3f);
                    _scorePanelNum.DOKill();
                    _scorePanelNum.DOColor(new Color(0.16f, 0.16f, 0.28f, 1f), 0.35f).SetUpdate(true);
                    _scorePanelNum.rectTransform.DOKill();
                    _scorePanelNum.rectTransform.localScale = Vector3.one * 1.22f;
                    _scorePanelNum.rectTransform.DOScale(1f, 0.22f).SetEase(Ease.OutBack, 2f).SetUpdate(true);
                }
                if (_rewardCoinIcon != null)
                {
                    var irt = _rewardCoinIcon.rectTransform;
                    irt.DOKill(); irt.localScale = Vector3.one * 1.25f;
                    irt.DOScale(1f, 0.22f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
                    SpawnSlotSparkleBurst(irt, Vector2.zero);
                }
                else if (_objectiveIconHolder != null && _objectiveIconHolder.transform is RectTransform rrt) SpawnSlotSparkleBurst(rrt, Vector2.zero);
                GameAudio.Instance?.PlayCoinLand();
                return;
            }
            var vault = ObjectiveManager.Instance?.Active as VaultObjective;
            int cap = vault != null ? vault.RewardCoins : int.MaxValue;
            _displayedReward = Mathf.Min(_displayedReward + share, cap);
            RefreshObjectiveBadgeNumber();
            if (_objectiveIconGO != null) { BringTargetChainToFront(); if (_objectiveIconHolder != null) PopObjectiveIconHolder(); } // pop the whole holder (icon + badge) as one rigid group so the count stays pinned in its corner. 2026-07-10
            if (_objectiveIconHolder != null && _objectiveIconHolder.transform is RectTransform hrt)
                SpawnSlotSparkleBurst(hrt, Vector2.zero);
            GameAudio.Instance?.PlayCoinLand(); // pitch-ramp + round-robin Coins2/3/4 + throttle
        }

        private void RefreshObjectiveBadgeNumber()
        {
            if (_objectiveBadgeText == null) return;
            if (!_objectiveBadgeText.gameObject.activeSelf) _objectiveBadgeText.gameObject.SetActive(true);
            _objectiveBadgeText.text = _displayedReward.ToString();
        }

        /// <summary>Generic "tile flies up to a HUD target" flight — wild pop + glow + sparkle trail, curved
        /// ease-in flight, dissolves at the HUD, then onArrive() does the landing (reveal/pop/collect).
        /// Shared by the HiddenWord letters and the HeroWord escorts. 2026-06-17 Spencer.</summary>
        // ── Fly-up landing tunables (2026-07-29) ────────────────────────────────
        /// <summary>End scale of a flying tile as a fraction of its base size. Was a hardcoded
        /// 0.5, which left it half-size when it vanished. Near-zero reads as "sucked in".</summary>
        private const float FLY_END_SCALE  = 0.50f;
        /// <summary>Exponent on the approach fade. 1.0 = the old linear dissolve (visibly gone
        /// far too early); lower holds opacity longer and drops it sharply at the end.</summary>
        private const float FLY_FADE_CURVE = 0.55f;
        /// <summary>Height of the terminal "land" window as a fraction of screen height.
        /// The tile flies at full opacity until this close to the target, then collapses and
        /// fades INSIDE this window so it reads as vanishing ON the icon.
        /// Was 0.14 — a third of a phone screen spent dissolving, hence "gone before it lands".
        /// Careful going much below 0.05: a world sprite cannot draw over the Overlay HUD, so
        /// if it's still visible when it reaches the HUD panel it will clip against it.</summary>
        private const float FLY_FADE_MARGIN = 0.055f;
        /// <summary>Extra scale multiplier applied across the landing window — the "suck in".
        /// Final size at the target = FLY_END_SCALE * FLY_SUCK_SCALE.</summary>
        private const float FLY_SUCK_SCALE  = 0.16f;

        private System.Collections.IEnumerator FlyTileCoroutine(Vector3 startWorld, Sprite sprite, Color tileColor,
            Color glowColor, char letter, Vector3 targetScreen, System.Action onArrive, float startDelay, float popPeak = 1.28f, int sortBase = 200,
            float endScale = FLY_END_SCALE, float suckScale = FLY_SUCK_SCALE, float flyDurOverride = -1f, Color? letterColor = null, bool gemFx = false)
        {
            var cam = Camera.main;
            if (cam == null) { onArrive?.Invoke(); yield break; }

            float cell = GridManager.Instance != null ? GridManager.Instance.CellSize : 0.8f;
            float baseScale = cell * (154f / 172f); // 2026-06-24: synced with TILE_DISPLAY_RATIO (158→154)

            var go = new GameObject("TileFly");
            go.transform.position = startWorld;
            go.transform.localScale = Vector3.one * baseScale * 0.2f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : Tile.NormalSprite;
            sr.color = tileColor; // HDR so it blooms
            sr.sortingOrder = sortBase + 2; // per-flight sorting band (sortBase) so a letter never bleeds onto a neighbour tile

            var glowSR = new GameObject("Glow").AddComponent<SpriteRenderer>();
            glowSR.transform.SetParent(go.transform, false);
            glowSR.sprite = GetFlyGlowSprite();
            if (s_flyGlowMat == null)
            {
                Shader gsh = Shader.Find("WordDrop/AdditiveSprite")
                          ?? Resources.Load<Shader>("Shaders/AdditiveSprite");
                if (gsh != null) s_flyGlowMat = new Material(gsh) { name = "FlyGlowAdditive" };
            }
            if (s_flyGlowMat != null)
            {
                glowSR.sharedMaterial = s_flyGlowMat;
                if (s_flyGlowMPB == null) s_flyGlowMPB = new MaterialPropertyBlock();
                glowSR.GetPropertyBlock(s_flyGlowMPB);
                // HDR rgb via _Color (sr.color would clamp to Color32 on mobile);
                // alpha stays 1 here so the vertex alpha below is the only fader.
                s_flyGlowMPB.SetColor("_Color", new Color(glowColor.r, glowColor.g, glowColor.b, 1f));
                glowSR.SetPropertyBlock(s_flyGlowMPB);
                glowSR.color = new Color(1f, 1f, 1f, 0.75f);   // vertex alpha — DOFade drives this
            }
            else glowSR.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0.75f);
            glowSR.sortingOrder = sortBase + 1;
            glowSR.transform.localScale = Vector3.one * FLY_GLOW_SCALE * (gemFx ? GEM_GLOW_SIZE : 1f);

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.startWidth = baseScale * 0.95f;
            trail.endWidth = 0f;
            trail.numCapVertices = 4;
            trail.minVertexDistance = 0.02f;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.sortingOrder = sortBase;
            var ftMat = GetCoinTrailMat(sr.sharedMaterial); // shared trail material — was new Material() per flight
            if (ftMat != null) trail.sharedMaterial = ftMat;
            var tgrad = new Gradient();
            tgrad.SetKeys( // neutral white→light streak so it suits any tile colour
                new[] { new GradientColorKey(new Color(1f, 0.92f, 1f), 0f), new GradientColorKey(new Color(0.7f, 0.85f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = tgrad;

            TextMeshPro tmp = null;
            if (letter != '\0')
            {
                var letterGO = new GameObject("L");
                letterGO.transform.SetParent(go.transform, false);
                letterGO.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                tmp = letterGO.AddComponent<TextMeshPro>();
                var f = GameFont.GetTMP(); if (f != null) tmp.font = f;
                tmp.text = char.ToUpperInvariant(letter).ToString();
                tmp.fontSize = 7f;
                tmp.enableWordWrapping = false;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = letterColor ?? Color.white;   // theme flights ride a WHITE tile — white ink made them read blank (2026-10-23)
                var tmpR = tmp.GetComponent<MeshRenderer>(); if (tmpR != null) tmpR.sortingOrder = sortBase + 3;
            }

            // ── Phase 1: WILD POP — overshoot + glow flash + wobble, elastic settle ──
            GameParticles.Instance?.PlayShimmerBurst(startWorld, 10);
            var pop = DOTween.Sequence();
            pop.Append(go.transform.DOScale(baseScale * popPeak, 0.17f).SetEase(Ease.OutBack, 4f)); // popPeak ramps per word on a chain (glow is a child → scales with it)
            pop.Join(glowSR.DOFade(0.95f, 0.13f));
            pop.Join(go.transform.DOPunchRotation(new Vector3(0f, 0f, 13f), 0.34f, 6, 0.7f));
            pop.Append(go.transform.DOScale(baseScale, POP_SETTLE).SetEase(Ease.OutElastic, 0.6f, 0.4f));   // 11-06: 0.16 -> POP_SETTLE
            pop.Join(glowSR.DOFade(gemFx ? GEM_GLOW_HOLD : 0.35f, 0.22f));
            if (gemFx)
            {   // pickup flash: the halo blooms out past its size and settles back
                var gt = glowSR.transform; float gs = gt.localScale.x;
                gt.localScale = Vector3.one * gs * 0.6f;
                pop.Insert(0f, gt.DOScale(gs * 1.45f, 0.17f).SetEase(Ease.OutQuad));
                pop.Insert(0.17f, gt.DOScale(gs, 0.25f).SetEase(Ease.InOutSine));
                for (int k = 0; k < GEM_PICKUP_SPARKS; k++)
                    SpawnTrailSpark(startWorld, GetFlareStarSprite(), 0.10f, 0.26f, cell * 0.55f, k % 3 == 0 ? Color.white : GEM_SPARK);
            }
            yield return pop.WaitForCompletion();
            if (POP_TO_FLY_GAP > 0f) yield return WaitCache.Get(POP_TO_FLY_GAP);   // 11-06: was a fixed 0.05
            if (startDelay > 0f) yield return WaitCache.Get(startDelay); // stagger AFTER the pop → group pops together, lands one-by-one

            // ── Phase 2: curved flight UP, ACCELERATING into the target (coin-collect "suck-in") ──
            float camDist = Mathf.Abs(cam.transform.position.z);
            Vector3 targetWorld = cam.ScreenToWorldPoint(new Vector3(targetScreen.x, targetScreen.y, camDist));
            targetWorld.z = go.transform.position.z;

            Vector3 from = go.transform.position;
            Vector3 control = Vector3.Lerp(from, targetWorld, 0.5f)
                              + new Vector3(UnityEngine.Random.Range(-1.3f, 1.3f), 1.2f, 0f);

            if (glowSR != null) glowSR.DOFade(gemFx ? GEM_GLOW_HOLD : 0.55f, 0.12f);
            float glowBase = glowSR != null ? glowSR.transform.localScale.x : 1f;
            if (trail != null) { trail.Clear(); trail.emitting = true; }
            float flyDur = flyDurOverride > 0f ? flyDurOverride : 0.34f, elapsed = 0f, trailT = 0f; // was 0.5 — snappier float-up (letters + escorts). 2026-06-18 Spencer.
            while (elapsed < flyDur && go != null)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / flyDur);
                float e = p * p * p;
                float u = 1f - e;
                Vector3 pos = (u * u) * from + (2f * u * e) * control + (e * e) * targetWorld;
                go.transform.position = pos;
                // How close are we to the target? Needed BEFORE scale, because the landing
                // collapse is driven off the same window as the fade — they have to happen
                // together or the tile shrinks somewhere other than where it vanishes.
                float marginPx = FLY_FADE_MARGIN * Screen.height;
                float distBelowTargetPx = targetScreen.y - cam.WorldToScreenPoint(pos).y;
                bool nearHud = distBelowTargetPx < marginPx;
                // 1 at the edge of the landing window → 0 exactly on the target
                float land = nearHud ? Mathf.Clamp01(distBelowTargetPx / marginPx) : 1f;

                // Normal flight scale, then the terminal "suck in" collapse across the
                // landing window only. Previously the shrink was spread over the ENTIRE
                // flight, so the tile was already tiny long before it arrived.
                float flightScale = Mathf.Lerp(baseScale, baseScale * endScale, e);
                go.transform.localScale = Vector3.one * flightScale * Mathf.Lerp(suckScale, 1f, land);

                if (nearHud)
                {
                    // pow<1 holds it near-opaque across most of the (now short) landing
                    // window and drops off sharply right at the end, so the disappearance
                    // happens ON the icon rather than on the way to it.
                    float fade = Mathf.Pow(land, FLY_FADE_CURVE);
                    var cc = sr.color; sr.color = new Color(cc.r, cc.g, cc.b, fade);
                    if (tmp != null) tmp.color = new Color(1f, 1f, 1f, fade);
                    if (glowSR != null) { var gc = glowSR.color; glowSR.color = new Color(gc.r, gc.g, gc.b, (gemFx ? GEM_GLOW_HOLD : 0.55f) * fade); }
                    if (trail != null) trail.emitting = false;
                }

                if (gemFx && glowSR != null) glowSR.transform.localScale = Vector3.one * glowBase * (1f + 0.12f * Mathf.Sin(elapsed * 18f));   // gentle pulse
                trailT += Time.deltaTime;
                if (trailT >= 0.012f && !nearHud)
                {
                    trailT = 0f;
                    if (gemFx)
                    {   // cyan sparkles shed along the path (the coin pop's emitted sparkles, in the gem colour)
                        SpawnTrailSpark(pos, GetFlareStarSprite(), 0.08f, 0.20f, 0.22f, GEM_SPARK);
                        SpawnTrailSpark(pos, GetFlareStarSprite(), 0.05f, 0.12f, 0.30f, GEM_SPARK);
                    }
                    SpawnTrailSpark(pos, GetFlareStarSprite(), 0.10f, 0.22f, 0.16f);
                    SpawnTrailSpark(pos, GetFlareStarSprite(), 0.05f, 0.11f, 0.22f);
                    SpawnTrailSpark(pos, GetFlareStarSprite(), 0.03f, 0.08f, 0.26f);
                    SpawnTrailSpark(pos, GetPoint1Sprite(),    0.04f, 0.13f, 0.22f);
                }
                yield return null;
            }

            if (go != null) { GameParticles.Instance?.PlayShimmerBurst(targetWorld, 12); Destroy(go); }
            onArrive?.Invoke();
        }

        private Coroutine _playerCountUp;
        private Coroutine _aiCountUp;

        /// <summary>Punch the score counter (visual only — score update handled by SetPlayerScore).</summary>
        public void PunchPlayerScore(int addPoints = 0)
        {
            if (_playerScoreNum == null) return;
            _playerScoreNum.rectTransform.DOKill();
            _playerScoreNum.rectTransform.localScale = Vector3.one;
            _playerScoreNum.rectTransform.localRotation = Quaternion.identity;
            AnimateScorePop(_playerScoreNum.rectTransform);
        }

        public void PunchAIScore(int addPoints = 0)
        {
            if (_aiScoreNum == null) return;
            _aiScoreNum.rectTransform.DOKill();
            _aiScoreNum.rectTransform.localScale = Vector3.one;
            _aiScoreNum.rectTransform.localRotation = Quaternion.identity;
            AnimateScorePop(_aiScoreNum.rectTransform);
        }

        private IEnumerator CountUpScore(TextMeshProUGUI label, int from, int to, bool isPlayer, float durationOverride = 0f)
        {
            int delta = to - from;
            // ── MAGNITUDE (2026-09-09 Spencer) ──────────────────────────────────────
            // Research on Balatro's scoring: the feedback channels stack MULTIPLICATIVELY,
            // the same way the scoring does — number, punch, pitch and shake all escalate
            // together, and no single channel carries it. Previously every score used one
            // fixed 1.15x punch and the same pitch sweep, so a 27x five-word web landed
            // exactly like a 2x single word. mag drives all of them from one place.
            float mag = Mathf.Clamp01(delta / 600f);          // 0 = trivial, 1 = huge
            float punchPeak = Mathf.Lerp(1.10f, 1.55f, mag);  // was a flat 1.15
            float pitchTop  = Mathf.Lerp(1.25f, 1.90f, mag);  // was a flat 1.40 ceiling
            float duration = durationOverride > 0f
                ? durationOverride                                        // per-impact: must fit the landing gap
                : Mathf.Clamp(delta * 0.03f, 0.15f, 0.85f);               // standalone: longer for big scores
            float elapsed = 0f;
            int lastDisplay = from;
            float tickInterval = 0.04f;
            float lastTickTime = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // OutExpo easing: fast start, slow end — feels like Balatro chip counting
                float eased = 1f - Mathf.Pow(2f, -10f * t);
                int display = Mathf.RoundToInt(Mathf.Lerp(from, to, eased));

                if (display != lastDisplay)
                {
                    label.text = display.ToString();

                    // Scale punch on each tick — peak scales with the size of the score
                    label.transform.localScale = Vector3.one * punchPeak;

                    if (elapsed - lastTickTime >= tickInterval)
                    {
                        float pitch = Mathf.Lerp(0.9f, pitchTop, t);
                        if (SCORE_TICK_SOUND) GameAudio.Instance?.PlayScoreTick(pitch);   // 11-07: this count-up ticked too (log: ~500 ticks a run)
                        lastTickTime = elapsed;
                    }
                    lastDisplay = display;
                }
                else
                {
                    // Settle scale back toward 1
                    label.transform.localScale = Vector3.Lerp(label.transform.localScale, Vector3.one, Time.deltaTime * 12f);
                }
                yield return null;
            }
            label.text = to.ToString();
            label.transform.localScale = Vector3.one;
            // NOTE: the slam is deliberately NOT fired here. This coroutine now runs once
            // per LANDING LETTER, so putting the shake here fired it five times in a third
            // of a second on a five-letter word — five overlapping shakes fighting over the
            // board transform, which is what "freezing and firing at weird times" was.
            // The slam is one event: PlayScoreSlam, called on the final impact. 2026-09-09.

            // Clear the handle belonging to THIS label. Keyed on the label, not on
            // isPlayer — the score-panel readout passes isPlayer:true and would otherwise
            // null out the player count-up's handle instead of its own. 2026-09-08.
            if (label == _scorePanelNum)      _scoreCountUp  = null;
            else if (isPlayer)                _playerCountUp = null;
            else                              _aiCountUp     = null;
        }

        /// <summary>
        /// Forces any running count-up animations to finish immediately.
        /// Call before showing game-over screen to prevent stale HUD values.
        /// </summary>
        public void ForceFinishCountUp()
        {
            if (_playerCountUp != null)
            {
                StopCoroutine(_playerCountUp);
                _playerCountUp = null;
            }
            if (_aiCountUp != null)
            {
                StopCoroutine(_aiCountUp);
                _aiCountUp = null;
            }
            // Snap both labels to authoritative ScoreManager values
            if (ScoreManager.Instance != null)
            {
                if (_playerScoreNum != null)
                    _playerScoreNum.text = ScoreManager.Instance.PlayerScore.ToString();
                if (_aiScoreNum != null)
                    _aiScoreNum.text = ScoreManager.Instance.AIScore.ToString();
            }
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Swap Counter
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Shows remaining swaps for the current active player.
        /// Called by GameVisualBridge.HandleTurnEnd() and HandleSwapUsed().
        /// </summary>
        public void ShowSwapCount(int remaining)
        {
            if (_swapCounterText == null) return;

            _swapCounterText.text = $"SWAP x{remaining}";

            // Dim the text when no swaps remain
            var cfgSw = UIConfig.Instance;
            _swapCounterText.color = remaining > 0
                ? (cfgSw != null ? cfgSw.hudSwapColor : SWAP_COLOR)
                : (cfgSw != null ? cfgSw.hudSwapDimColor : new Color(0.38f, 0.38f, 0.42f, 0.60f));
        }

        /// <summary>
        /// Sets swap count for a specific player index.
        /// Overload required by GameVisualBridge.HandleTurnEnd().
        /// Only updates display (doesn't filter by player — always shows current).
        /// </summary>
        public void SetSwapsRemaining(int player, int count)
        {
            ShowSwapCount(count);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Rewrite Counter
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Shows remaining rewrites for the current active player.
        /// </summary>
        public void ShowRewriteCount(int remaining)
        {
            if (_rewriteCounterText == null) return;

            _rewriteCounterText.text = $"EDIT x{remaining}";

            // Dim the text when no rewrites remain
            var cfgRw = UIConfig.Instance;
            _rewriteCounterText.color = remaining > 0
                ? (cfgRw != null ? cfgRw.hudSwapColor : SWAP_COLOR)
                : (cfgRw != null ? cfgRw.hudSwapDimColor : new Color(0.38f, 0.38f, 0.42f, 0.60f));
        }

        /// <summary>
        /// Sets rewrite count for a specific player index.
        /// </summary>
        public void SetRewritesRemaining(int player, int count)
        {
            ShowRewriteCount(count);
        }

        /// <summary>
        /// Phase 11d — brief scale + color pulse on the edit counter when a
        /// refund lands. Separate from the text update so the number changes
        /// first (done by ShowRewriteCount) and the animation draws the eye to
        /// the increment. Killed + restarted on repeat calls so back-to-back
        /// refunds each register visually.
        /// </summary>
        public void PulseRewriteCounter()
        {
            if (_rewriteCounterText == null) return;
            var tr = _rewriteCounterText.rectTransform;
            tr.DOKill();
            tr.localScale = Vector3.one;
            Sequence seq = DOTween.Sequence();
            seq.Append(tr.DOScale(1.35f, 0.12f).SetEase(Ease.OutBack));
            seq.Append(tr.DOScale(1.00f, 0.18f).SetEase(Ease.InOutQuad));
            seq.SetTarget(tr);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Word Found Overlay
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Briefly shows a word-scored popup in the center of the screen.
        /// isPlayer=true → green text, isPlayer=false → orange text.
        /// Auto-fades after ~1.4 seconds.
        /// </summary>
        public void ShowWordFound(string word, int pts, bool isPlayer)
        {
            if (_wordFoundOverlay == null) return;

            if (_wordFoundCoroutine != null)
                StopCoroutine(_wordFoundCoroutine);

            _wordFoundText.text  = $"+{pts}  {word}!";
            _wordFoundText.color = isPlayer ? WORD_POPUP_P1 : WORD_POPUP_AI;

            Image bg = _wordFoundOverlay.GetComponent<Image>();
            if (bg != null) bg.color = new Color(0.04f, 0.04f, 0.06f, 0.84f);

            var cfgDur = UIConfig.Instance;
            _wordFoundOverlay.SetActive(true);
            _wordFoundCoroutine = StartCoroutine(FadeOutWordFound(cfgDur != null ? cfgDur.hudWordFoundDuration : 1.4f));
        }

        private IEnumerator FadeOutWordFound(float totalDuration)
        {
            float holdTime = totalDuration * 0.55f;
            float fadeTime = totalDuration * 0.45f;

            yield return new WaitForSeconds(holdTime);

            if (_wordFoundText == null || _wordFoundOverlay == null)
            {
                _wordFoundCoroutine = null;
                yield break;
            }

            Image bg        = _wordFoundOverlay.GetComponent<Image>();
            Color textStart = _wordFoundText.color;
            Color bgStart   = bg != null ? bg.color : Color.clear;

            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fadeTime);

                Color tc = textStart;
                tc.a = Mathf.Lerp(1f, 0f, t);
                _wordFoundText.color = tc;

                if (bg != null)
                {
                    Color bc = bgStart;
                    bc.a = Mathf.Lerp(bgStart.a, 0f, t);
                    bg.color = bc;
                }

                yield return null;
            }

            _wordFoundOverlay.SetActive(false);
            _wordFoundCoroutine = null;
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // BUTTON CALLBACKS
        // ═══════════════════════════════════════════════════════════════════════════

        private void OnResetClicked()
        {
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.CurrentState != GameState.Playing) return;

            AnalyticsManager.ButtonTap("reset");
            GameManager.Instance.RequestReset();
        }

        private void OnMenuClicked()
        {
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.CurrentState != GameState.Playing) return;

            // Safety: restore timeScale in case hitstop was active
            WordDropFX.EnsureTimeScaleRestored();

            // Stop any in-flight coroutines
            if (HandManager.Instance != null)
            {
                HandManager.Instance.StopAllCoroutines();
                HandManager.Instance.SetInteractable(false);
            }

            AnalyticsManager.ButtonTap("menu");
            GameManager.Instance.TransitionTo(GameState.Menu);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // LEGACY STUBS — kept so old callers compile without changes
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>Legacy stub — round display removed.</summary>
        public void SetRound(int current, int max) { }

        /// <summary>Legacy stub — routes to SetPlayerScore for backward compat.</summary>
        /// <summary>Finish the count-up NOW. The chase animates toward the target at a fixed
        /// rate, so a big final payout was still climbing when the Well Done screen replaced it
        /// — the player never saw their real total. Called on stage clear. 2026-09-10 Spencer.</summary>
        public void SnapScoreToTarget()
        {
            _scoreShown = _scoreTarget;
            if (_scorePanelNum != null && !_rewardMode) _scorePanelNum.text = ScoreLabel(Mathf.RoundToInt(_scoreShown));
        }

        public void SetScore(int score)
        {
            WDLog.Log($"[ScoreLag] t={Time.unscaledTime:F2} HUD SetScore({score})");
            SetPlayerScore(score);
        }

        /// <summary>Legacy stub — target word blanks removed.</summary>
        public void ResetTargetDisplay(string targetWord) { }

        /// <summary>Legacy stub — target word blanks removed.</summary>
        public void UpdateTargetDisplay() { }

        /// <summary>Legacy stub — target word blanks removed.</summary>
        public void RevealAllTargetLetters() { }

        /// <summary>Legacy stub — combo pill removed.</summary>
        public void SetCombo(int combo, float multiplier) { }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Blitz Mode
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Toggle blitz mode display: hides AI score/label, uses timer instead of turn counter.
        /// </summary>
        public void SetBlitzMode(bool blitz)
        {
            _isBlitzMode = blitz;

            if (_aiScoreText != null)
                _aiScoreText.gameObject.SetActive(!blitz);
            if (_aiScoreNum != null)
                _aiScoreNum.gameObject.SetActive(!blitz);
        }

        /// <summary>
        /// Configures HUD for Daily Drop mode: hides AI score, shows "DAILY DROP" label.
        /// </summary>
        public void SetDailyMode(bool daily)
        {
            if (daily)
            {
                // Hide AI score number, repurpose AI label for "DAILY"
                if (_aiScoreNum != null)  _aiScoreNum.gameObject.SetActive(false);
                if (_aiScoreText != null)
                {
                    _aiScoreText.gameObject.SetActive(true);
                    _aiScoreText.text = "DAILY";
                }

                // Keep P1 label as-is so score displays correctly
                if (_playerScoreText != null) _playerScoreText.text = "P1:";
            }
            else if (!_isBlitzMode)
            {
                // Restore AI elements (unless blitz mode is active)
                if (_aiScoreText != null)
                {
                    _aiScoreText.gameObject.SetActive(true);
                    _aiScoreText.text = "AI";
                }
                if (_aiScoreNum != null) _aiScoreNum.gameObject.SetActive(true);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // LIVE CONFIG — update existing elements without rebuilding
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Called by UIConfigEditor when values change during Play mode.
        /// Updates colors, font sizes, and text on existing UI elements.
        /// </summary>
        public void ApplyLiveConfig()
        {
            var cfg = UIConfig.Instance;
            if (cfg == null) return;

            // Bar background
            Transform barT = transform.GetComponentInChildren<Canvas>()?.transform.Find("HUDBar");
            if (barT != null)
            {
                Image barImg = barT.GetComponent<Image>();
                if (barImg != null) barImg.color = cfg.hudBarBgColor;
            }

            // Player score colors
            if (_playerScoreText != null)
            {
                _playerScoreText.color = PLAYER_COLOR;
                _playerScoreText.fontSize = cfg.hudPlayerLabelFontSize;
            }
            if (_playerScoreNum != null)
            {
                _playerScoreNum.color = PLAYER_COLOR;
                _playerScoreNum.fontSize = cfg.hudPlayerNumFontSize;
            }

            // AI score colors
            if (_aiScoreText != null)
            {
                _aiScoreText.color = AI_COLOR;
                _aiScoreText.fontSize = cfg.hudAILabelFontSize;
            }
            if (_aiScoreNum != null)
            {
                _aiScoreNum.color = AI_COLOR;
                _aiScoreNum.fontSize = cfg.hudAINumFontSize;
            }

            // Swap/rewrite counters
            if (_swapCounterText != null)
            {
                _swapCounterText.color = cfg.hudSwapColor;
                _swapCounterText.fontSize = cfg.hudSwapFontSize;
            }
            if (_rewriteCounterText != null)
            {
                _rewriteCounterText.color = cfg.hudSwapColor;
                _rewriteCounterText.fontSize = cfg.hudSwapFontSize;
            }

            // Turn counter
            if (_turnCounterText != null)
                _turnCounterText.fontSize = cfg.hudTurnFontSize;
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // TOP-OUT DANGER INDICATOR (Survival)
        // ═══════════════════════════════════════════════════════════════════════════

        // REWARD ODOMETER (10-31, Spencer: during the bonus the numbers "stick on one number and then change immediately to
        // another"): coins land in up to 14 big shares and the total is snapped at the end, so the readout jumped. _rewardShown
        // stays the TRUE total; the text now ROLLS to it (eased, never slower than REWARD_ROLL_MIN per second), so it climbs
        // continuously. Any direct text write in reward mode is simply overtaken by the roll.
        public static float REWARD_ROLL_RATE = 6f, REWARD_ROLL_MIN = 40f;
        private float _rewardRoll = -1f;
        private void TickRewardRoll()
        {
            if (!_rewardMode || _scorePanelNum == null) { _rewardRoll = -1f; return; }
            // 10-31 v2 (Spencer: "it always adds an extra 10 at the very end"): rockets overlap, so coins were never ALL landed until
            // the end and the chain/word extras piled up there. Now the extra the flying coins don't carry is added as soon as it is
            // paid: the readout is held at (paid total - value still in the air), and each landing coin adds the rest.
            if (RewardFromPayouts && _rewardTarget - _bonusValueInFlight > _rewardShown) _rewardShown = _rewardTarget - _bonusValueInFlight;
            if (_rewardRoll < 0f) _rewardRoll = _rewardShown;
            float gap = _rewardShown - _rewardRoll, dt = Time.unscaledDeltaTime;
            if (Mathf.Abs(gap) > 0.001f)
                _rewardRoll = Mathf.MoveTowards(_rewardRoll, _rewardShown, Mathf.Max(REWARD_ROLL_MIN * dt, Mathf.Abs(gap) * (1f - Mathf.Exp(-REWARD_ROLL_RATE * dt))));
            string txt = Mathf.RoundToInt(_rewardRoll).ToString("N0");
            if (_scorePanelNum.text != txt) _scorePanelNum.text = txt;
        }

        private void Update()
        {
            TickRewardRoll();
            RefreshTopOutDanger();
            RefreshGoalIcons(punch: false);
            RefreshRewardBadge();
            RefreshRushBadge();
            RefreshMockupHud();

            // Royal Match panels (2026-06-15 Spencer): Target (driven by SetObjective) + Level + Moves
            // show during a Survival run. Level number = the run goal (highest level reached). Coins are
            // force-hidden in survival — they'd sit on top of the Moves panel.
            bool survival = SurvivalManager.IsSurvivalMode && SurvivalManager.Instance != null;
            // 2026-06-24 Spencer: LEVEL box REMOVED (Royal-Match style — no in-play level box). The level
            // still shows on the intro modal ("LEVEL N") and the stage-clear modal ("LEVEL N CLEARED").
            if (_levelPanel != null && _levelPanel.activeSelf) _levelPanel.SetActive(false);
            if (_movesPanel != null && _movesPanel.activeSelf != survival) _movesPanel.SetActive(survival);
            if (survival)
            {
                if (_levelNumText != null)
                {
                    string lv = SurvivalManager.Instance.CurrentStageIndex.ToString();
                    if (_levelNumText.text != lv) _levelNumText.text = lv;
                }
                if (_coinCounterText != null && _coinCounterText.gameObject.activeSelf)
                    _coinCounterText.gameObject.SetActive(false);
            }
        }

        /// <summary>Kill any in-flight WildCardPop and snap the counter back to rest scale/rotation.
        /// The pop (scale + DOPunchRotation) leaves the transform mid-state if interrupted by a
        /// level transition; without this the counter starts the next level stuck big + rotated.
        /// 2026-06-09 Spencer.</summary>
        private void ResetTopOutNumTransform()
        {
            if (_topOutNumText == null) return;
            _topOutNumText.transform.DOKill();
            _topOutNumText.transform.localScale    = MovesRestScale;   // 11-03: the RK moves number rests bigger
            _topOutNumText.transform.localRotation = Quaternion.identity;
        }

        private void RefreshTopOutDanger()
        {
            // The rise countdown owns this label in a score run — see RefreshStageBar.
            if (_riseCountdownOwnsLabel) return;
            if (_topOutNumText == null) return;

            bool survival = SurvivalManager.IsSurvivalMode && SurvivalManager.Instance != null;   // NOT gated on full board — this also draws MOVES LEFT (2026-10-21 regression)
            if (!survival)
            {
                if (_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(false);
                ResetTopOutNumTransform();
                _topOutDisplay = int.MaxValue; _topOutLastStrict = -1; // re-seed clamp for next run
                HideTopOutBubble();
                return;
            }

            var sm = SurvivalManager.Instance;
            // Topped out (CONTINUE modal up, or forced game over) → you're out of turns:
            // FORCE "0" instead of letting the post-overflow turnsSinceRise=0 reset
            // recompute it to "2" (Spencer's repro). The CONTINUE modal is the real
            // top-out signal — IsGameOver only fires after the continue cap.
            bool toppedOut = sm.IsGameOver
                || (ContinueModal.Instance != null && ContinueModal.Instance.IsShowing);
            if (toppedOut)
            {
                ResetTopOutNumTransform(); // clear any mid-flight pop so "0" isn't stuck big/rotated
                _topOutNumText.text = "0";
                _topOutLastShown = 0;
                _topOutDisplay = int.MaxValue; _topOutLastStrict = -1; // reset clamp for the next run
                if (!_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(true);
                HideTopOutBubble();
                return;
            }
            // Non-death overlay (stage-clear transition) → hide so it doesn't flash a
            // mid-shift value; reappears when play resumes.
            if (sm.IsOverlayPaused && !SettingsV2.IsOpen)   // 11-17: the settings flyout pauses too, but the HUD stays in view - keep the number
            {
                if (_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(false);
                ResetTopOutNumTransform();
                _topOutDisplay = int.MaxValue; _topOutLastStrict = -1; // re-seed on resume
                HideTopOutBubble();
                return;
            }

            // BONUS BLAST countdown wins over everything below (2026-10-21 Spencer: "shouldnt the move counter count down as
            // each rocket is placed?"). It only showed via the stage-budget branch, which the clear can leave unset — then
            // the box fell through to another number. Explicit, unconditional, first.
            if (MovesDisplayOverride >= 0)
            {
                if (!_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(true);
                if (MovesDisplayOverride != _topOutLastShown)
                {
                    bool down = MovesDisplayOverride < _topOutLastShown;
                    _topOutLastShown = MovesDisplayOverride;
                    _topOutNumText.text = MovesDisplayOverride.ToString();
                    // A small TICK as each rocket leaves (2026-10-22 Spencer: "can you make it not scale up so huge?"). It used
                    // AnimateScorePop — a 2.2x swell + 0.6s jitter built for score moments — once per rocket every 0.2s.
                    if (down)
                    {
                        var nt = _topOutNumText.rectTransform;
                        nt.DOKill(); nt.localScale = MovesRestScale; nt.localRotation = Quaternion.identity;   // 11-03: was Vector3.one - the bonus countdown shrank the bigger RK moves number
                        nt.DOPunchScale(MovesRestScale * BONUS_MOVES_TICK, 0.16f, 1, 0.5f).SetUpdate(true);
                    }
                }
                if (_movesPanelLabel != null && _movesPanelLabel.text != PanelLabel("MOVES")) _movesPanelLabel.text = PanelLabel("MOVES");
                HideTopOutBubble();
                return;
            }

            // Blast-limit prototype: the counter shows BLASTS LEFT. Same widget, third repurpose.
            // The label is set in RefreshStageBar ("BLASTS"). 2026-10-20.
            if (SurvivalManager.BlastMode)
            {
                int left = sm.BlastsRemaining;
                if (!_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(true);
                if (left != _topOutLastShown) { _topOutLastShown = left; _topOutNumText.text = left.ToString(); }
                _topOutNumText.color = left <= 1 ? MovesRed : MovesBase;
                if (left <= 1) ShowTopOutBubble(); else HideTopOutBubble();
                return;
            }

            // Vault levels: rises are OFF — the counter shows MOVES LEFT (the move cap) instead of
            // the rise countdown. Same widget, repurposed. 2026-06-09.
            if (sm.IsMoveCapLevel)
            {
                // Monotonic DOWN: never let it jump back UP. When the level ends out-of-moves,
                // _currentStageMovesUsed resets to 0 → VaultMovesRemaining momentarily reads the full cap;
                // clamping stops that "flash back to 8" so it stays at 0 until the overlay hides it.
                // _topOutDisplay is re-seeded to int.MaxValue on overlay-pause / top-out, so a FRESH vault
                // level still shows the full cap. 2026-06-19 Spencer.
                _topOutDisplay = Mathf.Min(_topOutDisplay, sm.VaultMovesRemaining);
                int left = _topOutDisplay;
                if (!_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(true);
                if (left != _topOutLastShown)
                {
                    _topOutLastShown = left;
                    _topOutNumText.text = left.ToString();
                }
                if (left <= TOPOUT_DANGER_THRESHOLD) ShowTopOutBubble();
                else HideTopOutBubble();
                return;
            }

            // Authored/tutorial levels run on a fixed MOVE BUDGET with rises OFF — show budget-remaining
            // (ticks down per move) instead of the meaningless rise/top-out countdown. 2026-06-25 Spencer.
            if (sm.UsesStageMoveBudget)
            {
                int remainingShown = MovesDisplayOverride >= 0 ? MovesDisplayOverride : sm.CurrentStageMovesRemaining;
                _topOutDisplay = Mathf.Min(_topOutDisplay, remainingShown);
                int left = _topOutDisplay;
                if (!_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(true);
                if (left != _topOutLastShown) { _topOutLastShown = left; _topOutNumText.text = left.ToString(); }
                if (SurvivalManager.MoveLimitMode)
                    _topOutNumText.color = Color.Lerp(_topOutNumText.color, left <= 3 ? MovesRed : MovesBase, Time.unscaledDeltaTime * 6f);
                if (left <= TOPOUT_DANGER_THRESHOLD) ShowTopOutBubble();
                else HideTopOutBubble();
                return;
            }

            // Monotonic clamp: the raw value can jump UP mid-cadence (the rise-schedule
            // resets the turn counter before the board actually changes). The player should
            // only ever see it tick DOWN — UNLESS they genuinely clear space, which raises
            // the headroom (strictRises). So allow an increase only when strictRises grows.
            int raw    = sm.GetMovesUntilTopOut();
            int strict = (RulesEngine.Instance != null) ? RulesEngine.Instance.GetRisesUntilTopOut() + 1 : raw;
            if (strict > _topOutLastStrict) _topOutDisplay = raw;             // cleared / fresh board → allow up
            else                            _topOutDisplay = Mathf.Min(_topOutDisplay, raw); // else monotonic down
            _topOutLastStrict = strict;
            int moves = _topOutDisplay;

            if (!_topOutNumText.gameObject.activeSelf) _topOutNumText.gameObject.SetActive(true);
            if (moves != _topOutLastShown)
            {
                // 2026-06-08 Spencer: when the count ticks UP (you cleared space → bought
                // turns), celebrate it with the wild card's scale-up + wiggle pop.
                bool wentUp = _topOutLastShown != int.MinValue && moves > _topOutLastShown;
                _topOutLastShown = moves;
                _topOutNumText.text = moves.ToString();
                if (wentUp) UIAnimations.WildCardPop(_topOutNumText.transform, MovesRestScale);
            }

            if (moves <= TOPOUT_DANGER_THRESHOLD) ShowTopOutBubble();
            else HideTopOutBubble();
        }

        private void ShowTopOutBubble()
        {
            if (!MOVES_LOW_WARNING) { HideTopOutBubble(); return; }
            if (_topOutBubble == null) return;
            if (!_topOutBubble.gameObject.activeSelf) _topOutBubble.gameObject.SetActive(true);
            if (_topOutBubbleLoop == null) _topOutBubbleLoop = StartCoroutine(TopOutBubbleLoop());
        }

        private void HideTopOutBubble()
        {
            if (_topOutBubbleLoop != null) { StopCoroutine(_topOutBubbleLoop); _topOutBubbleLoop = null; }
            if (_topOutBubble != null && _topOutBubble.gameObject.activeSelf)
                _topOutBubble.gameObject.SetActive(false);
        }

        /// <summary>Mirrors the tier-1 pop bubble: a white bubble expanding small→big
        /// while fading, on a continuous loop. Period tightens as danger rises (fewer
        /// moves → faster pulse). Unscaled time so it animates through pauses.</summary>
        private IEnumerator TopOutBubbleLoop()
        {
            var rt = _topOutBubble.rectTransform;
            while (true)
            {
                int moves = (SurvivalManager.IsSurvivalMode && SurvivalManager.Instance != null)
                    ? (SurvivalManager.Instance.IsMoveCapLevel
                        ? SurvivalManager.Instance.VaultMovesRemaining
                        : SurvivalManager.Instance.UsesStageMoveBudget
                            ? SurvivalManager.Instance.CurrentStageMovesRemaining
                            : SurvivalManager.Instance.GetMovesUntilTopOut())
                    : TOPOUT_DANGER_THRESHOLD;
                float period = moves <= 1 ? 0.55f : (moves <= 2 ? 0.75f : 0.95f);
                float t = 0f;
                while (t < period)
                {
                    t += Time.unscaledDeltaTime;
                    float n = Mathf.Clamp01(t / period);
                    float s = Mathf.Lerp(0.45f, 1.2f, n);
                    rt.localScale = new Vector3(s, s, 1f);
                    var c = _topOutBubble.color;
                    c.a = Mathf.Lerp(0.85f, 0f, n); // peak bumped for white-on-cream visibility
                    _topOutBubble.color = c;
                    yield return null;
                }
            }
        }

        private Sprite LoadBubbleSprite()
        {
            if (_bubbleSpriteCache != null) return _bubbleSpriteCache;
            // Circle04 (soft white circle) — copied into Resources/Particles. Try as Sprite first, then
            // as a raw Texture2D, then fall back to a generated white circle. 2026-06-15 Spencer.
            _bubbleSpriteCache = Resources.Load<Sprite>("Particles/Circle04");
            if (_bubbleSpriteCache == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Particles/Circle04");
                if (tex != null)
                    _bubbleSpriteCache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (_bubbleSpriteCache == null)
                _bubbleSpriteCache = TileRenderer.CreateSolidRoundedRect(64, 64, 32, Color.white);
            return _bubbleSpriteCache;
        }

        private Material _glowAddMat;
        /// <summary>Additive material so UI glows ADD light (read as a glow) instead of smudging a magenta
        /// haze over the panel. 2026-06-17 Spencer.</summary>
        private Material GlowAdditiveMat()
        {
            if (_glowAddMat != null) return _glowAddMat;
            var sh = Shader.Find("Legacy Shaders/Particles/Additive")
                  ?? Shader.Find("Mobile/Particles/Additive")
                  ?? Shader.Find("Particles/Additive")
                  ?? Shader.Find("Sprites/Default");
            _glowAddMat = new Material(sh);
            return _glowAddMat;
        }

        private Sprite _glowSpriteCache;
        /// <summary>A SOFT radial glow sprite, generated procedurally (no soft-glow asset exists in
        /// Resources — only hard circles). White with a smooth alpha falloff so a tint + bloom reads as a
        /// real glow, not a hard disc. 2026-06-17 Spencer.</summary>
        private Sprite GetGlowSprite()
        {
            if (_glowSpriteCache != null) return _glowSpriteCache;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = 1f - d; a = a * a * (3f - 2f * a); // smoothstep → soft but WIDE glow
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px); tex.Apply();
            _glowSpriteCache = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _glowSpriteCache;
        }

        // 2026-09-08 Spencer: "the radius of the glow is a bit too much... too loud".
        // Was 3.3 → 2.9 → 2.35. Tune here; it is the only place the fly-up glow size lives.
        private const float FLY_GLOW_SCALE = 2.35f;
        private static Material s_flyGlowMat;
        private static MaterialPropertyBlock s_flyGlowMPB;
        private Sprite _flyGlowSpriteCache;

        /// <summary>Glow behind a flying letter. The shared GetGlowSprite() is 64px of pure
        /// smoothstep — a WIDE even haze with no hot core, and at 2.9x scale it upsamples
        /// roughly 7x, so it reads fuzzy and cloudy. A glow looks like emitted light when a
        /// TIGHT bright core hugs the silhouette and a faint halo spreads past it; one broad
        /// gradient always reads as fog. Two tiers at 256px. 2026-09-08.</summary>
        private Sprite GetFlyGlowSprite()
        {
            if (_flyGlowSpriteCache != null) return _flyGlowSpriteCache;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float r = size * 0.5f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                    float d  = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float t  = 1f - d;
                    float core = Mathf.Pow(t, 6f);          // tight — dies just outside the tile
                    float halo = Mathf.Pow(t, 2.2f) * 0.32f; // wide, faint
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo));
                }
            tex.SetPixels(px); tex.Apply();
            // PPU scales WITH the resolution (256/400 = 0.64 world units, same as the old
            // 64px @ 100). Raising the texture without raising PPU made the glow 4x too big.
            _flyGlowSpriteCache = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 400f);
            return _flyGlowSpriteCache;
        }

        private Sprite _flareStarCache, _point1Cache;
        private Sprite LoadParticleSprite(string resPath, ref Sprite cache)
        {
            if (cache != null) return cache;
            cache = Resources.Load<Sprite>(resPath);
            if (cache == null)
            {
                var tex = Resources.Load<Texture2D>(resPath);
                if (tex != null) cache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (cache == null) cache = GetGlowSprite(); // fallback
            return cache;
        }
        private Sprite GetFlareStarSprite() => LoadParticleSprite("Particles/flare_star", ref _flareStarCache);
        private Sprite GetPoint1Sprite()    => LoadParticleSprite("Particles/point1",     ref _point1Cache);

        // POOLED trail sparks. The fly-up emits ~4 sparks every 0.012s, so creating+Destroying a fresh
        // GameObject per spark churned ~150+ objects per letter flight → GC spikes / frame hitches during
        // reveals. The pool reuses a small set of spark renderers (grows once to the peak concurrent count,
        // then never instantiates or destroys again). Same visual density, no churn. 2026-06-18 Spencer.
        private readonly System.Collections.Generic.Queue<SpriteRenderer> _sparkPool = new System.Collections.Generic.Queue<SpriteRenderer>();
        private Transform _sparkPoolRoot;

        private SpriteRenderer GetPooledSpark()
        {
            if (_sparkPool.Count > 0)
            {
                var r = _sparkPool.Dequeue();
                if (r != null) { r.gameObject.SetActive(true); return r; }
            }
            if (_sparkPoolRoot == null) _sparkPoolRoot = new GameObject("TrailSparkPool").transform;
            var go = new GameObject("TrailSpark");
            go.transform.SetParent(_sparkPoolRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 201;
            return sr;
        }

        private void ReturnSpark(SpriteRenderer sr)
        {
            if (sr == null) return;
            sr.DOKill();
            sr.transform.DOKill();
            sr.gameObject.SetActive(false);
            _sparkPool.Enqueue(sr);
        }

        /// <summary>Spawns one WHITE spark near <paramref name="pos"/> that twinkles, drifts a little, and
        /// fades — emitted along the fly-up path for a Candy-Crush-style sparkle trail. Pooled. 2026-06-17 Spencer.</summary>
        private void SpawnTrailSpark(Vector3 pos, Sprite sprite, float minSz, float maxSz, float spread, Color? tint = null)
        {
            var sr = GetPooledSpark();
            var t = sr.transform;
            sr.DOKill(); t.DOKill();
            Vector2 off = UnityEngine.Random.insideUnitCircle * spread;
            t.position = pos + new Vector3(off.x, off.y, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            sr.sprite = sprite;
            sr.color = tint ?? Color.white; // white sparks (gem flights: cyan)
            float sz = UnityEngine.Random.Range(minSz, maxSz);
            t.localScale = Vector3.one * sz;
            float life = UnityEngine.Random.Range(0.35f, 0.6f);
            sr.DOFade(0f, life).SetEase(Ease.InQuad);
            t.DOScale(sz * 0.2f, life).SetEase(Ease.InQuad);
            t.DOMove(t.position + new Vector3(off.x * 0.5f, -0.15f, 0f), life).SetEase(Ease.OutQuad) // slight fall
              .OnComplete(() => ReturnSpark(sr));
        }

        /// <summary>UI version of the "word primed" sparkle burst (GameParticles.PlayPrimed), fired ON the
        /// Target slot when a flown letter lands. Built as UI star Images so it renders OVER the overlay HUD
        /// (world particles would be hidden behind it). Gold-white stars bursting outward + fading.
        /// 2026-06-17 Spencer.</summary>
        private void SpawnSlotSparkleBurst(RectTransform parent, Vector2 center)
        {
            if (parent == null) return;
            StartCoroutine(SlotSparkleBurstCoroutine(parent, center));
        }

        private System.Collections.IEnumerator SlotSparkleBurstCoroutine(RectTransform parent, Vector2 center)
        {
            const int n = 9;
            var rts = new RectTransform[n]; var imgs = new Image[n];
            var dirs = new Vector2[n]; var dists = new float[n]; var lifes = new float[n]; var spins = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (parent == null) yield break;
                var go = new GameObject("SlotSpark", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                float sz = UnityEngine.Random.Range(14f, 32f); // bigger
                rt.sizeDelta = new Vector2(sz, sz);
                rt.anchoredPosition = center;
                rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                var img = go.GetComponent<Image>();
                img.sprite = GetFlareStarSprite();
                img.color = new Color(1f, 0.95f, 0.7f, 1f); // warm gold-white, like the prime sparkle
                img.raycastTarget = false;
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                rts[i] = rt; imgs[i] = img;
                dirs[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                dists[i] = UnityEngine.Random.Range(26f, 58f);
                lifes[i] = UnityEngine.Random.Range(0.35f, 0.55f);
                spins[i] = UnityEngine.Random.Range(-120f, 120f);
            }
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                for (int i = 0; i < n; i++)
                {
                    if (rts[i] == null) continue;
                    float p = Mathf.Clamp01(t / lifes[i]);
                    float ease = 1f - (1f - p) * (1f - p);
                    rts[i].anchoredPosition = center + dirs[i] * dists[i] * ease;
                    rts[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, p);
                    rts[i].localRotation = Quaternion.Euler(0f, 0f, rts[i].localRotation.eulerAngles.z + spins[i] * Time.deltaTime);
                    var c = imgs[i].color; c.a = 1f - p; imgs[i].color = c;
                    if (p >= 1f) { Destroy(rts[i].gameObject); rts[i] = null; }
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) if (rts[i] != null) Destroy(rts[i].gameObject);
        }

        /// <summary>A soft magenta glow that blooms behind the slot for the brief landing pop, then fades —
        /// so the tile lights up like a freshly-primed tile when its letter arrives. 2026-06-17 Spencer.</summary>
        private void SpawnSlotGlow(RectTransform parent, Vector2 center, float slotSize)
        {
            if (parent == null) return;
            var go = new GameObject("SlotGlow", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.SetAsFirstSibling(); // behind the slot tiles
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = center;
            rt.sizeDelta = Vector2.one * slotSize * 2.5f;
            var img = go.GetComponent<Image>();
            img.sprite = GetGlowSprite();
            img.material = GlowAdditiveMat();             // ADD light → glow, not a smudge
            img.color = new Color(0.95f, 0.4f, 0.85f, 0f); // magenta, fades in/out over the pop
            img.raycastTarget = false;
            StartCoroutine(SlotGlowCoroutine(go, img, rt));
        }

        private System.Collections.IEnumerator SlotGlowCoroutine(GameObject go, Image img, RectTransform rt)
        {
            float t = 0f; const float dur = 0.5f;
            while (t < dur && go != null)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / dur);
                float a = p < 0.22f ? Mathf.Lerp(0f, 0.95f, p / 0.22f) : Mathf.Lerp(0.95f, 0f, (p - 0.22f) / 0.78f);
                var c = img.color; c.a = a; img.color = c;
                rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.2f, p);
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // OBJECTIVE READOUT
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>Builds one Royal-Match-style HUD panel: a navy rounded frame with a gold header
        /// label on top and a cream inner content box below (the caller fills <paramref name="inner"/>).
        /// Stays within the bar height so the rising board never overlaps it. 2026-06-15 Spencer.</summary>
        private GameObject BuildHudPanel(Transform parent, string name, float xMin, float xMax, string label, out RectTransform inner)
        {
            var frameGO = new GameObject(name, typeof(RectTransform), typeof(Image));
            frameGO.transform.SetParent(parent, false);
            var frRT = frameGO.GetComponent<RectTransform>();
            frRT.anchorMin = new Vector2(xMin, 0.05f);
            frRT.anchorMax = new Vector2(xMax, 0.97f);
            frRT.offsetMin = Vector2.zero; frRT.offsetMax = Vector2.zero;
            var frImg = frameGO.GetComponent<Image>();
            frImg.sprite = TileRenderer.CreateSolidRoundedRect(120, 120, 20, Color.white);
            frImg.type   = Image.Type.Sliced; // 9-slice → crisp, un-stretched corners at any panel size
            frImg.color  = new Color(0.93f, 0.45f, 0.62f, 1f); // 2026-06-24: candy PINK frame/header — matches the modal headers (LevelIntro HEADER_BG), was navy
            frImg.raycastTarget = false;

            var lbl = MakeLabel(frameGO.transform, name + "Label",
                anchorMin: new Vector2(0.04f, 0.58f), anchorMax: new Vector2(0.96f, 0.96f),
                pivot: new Vector2(0.5f, 0.5f), offMin: Vector2.zero, offMax: Vector2.zero,
                text: label, size: 12, style: FontStyle.Bold,
                color: Color.white, align: TextAnchor.MiddleCenter); // 2026-06-24: white label on the pink header (was gold)
            lbl.enableAutoSizing = true; lbl.fontSizeMin = 7f; lbl.fontSizeMax = 13f;

            var innerGO = new GameObject(name + "Inner", typeof(RectTransform), typeof(Image));
            innerGO.transform.SetParent(frameGO.transform, false);
            inner = innerGO.GetComponent<RectTransform>();
            inner.anchorMin = new Vector2(0.06f, 0.05f); inner.anchorMax = new Vector2(0.94f, 0.55f);
            inner.offsetMin = Vector2.zero; inner.offsetMax = Vector2.zero;
            var inImg = innerGO.GetComponent<Image>();
            inImg.sprite = TileRenderer.CreateSolidRoundedRect(100, 100, 16, Color.white);
            inImg.type   = Image.Type.Sliced; // 9-slice → crisp corners
            inImg.color  = new Color(0.99f, 0.95f, 0.86f, 1f); // cream interior — matches the modal cards (CARD_BG)
            inImg.raycastTarget = false;

            return frameGO;
        }

        /// <summary>Toggle the endless-mode score progress bar (BG+fill+stage label). Hidden in
        /// objective mode — the objective readout owns that center slot. 2026-06-15.</summary>
        /// <summary>Announce a granted run buff. Reuses the objective text slot, which is
        /// already styled, positioned and idle in a score run — a temporary readout so the
        /// MECHANIC can be judged before any screen is designed for it. 2026-09-09.</summary>
        public void FlashBuffGranted(string title, string desc)
        {
            if (_objectiveText == null) return;
            StopCoroutine(nameof(BuffFlashRoutine));
            _buffFlashText = $"{title} — {desc}";
            StartCoroutine(nameof(BuffFlashRoutine));
        }
        private string _buffFlashText;
        private IEnumerator BuffFlashRoutine()
        {
            _objectiveText.text = _buffFlashText;
            _objectiveText.color = new Color(1f, 0.86f, 0.35f);
            _objectiveText.gameObject.SetActive(true);
            AnimateScorePop(_objectiveText.rectTransform);
            yield return new WaitForSecondsRealtime(3.2f);
            _objectiveText.gameObject.SetActive(false);
            _objectiveText.color = Color.white;
        }

        private void SetStageBarVisible(bool visible)
        {
            // Fill is a child of the BG, so toggling the BG hides/shows it too.
            if (_stageProgressBG != null && _stageProgressBG.activeSelf != visible)
                _stageProgressBG.SetActive(visible);
            if (_stageLabelText != null && _stageLabelText.gameObject.activeSelf != visible)
                _stageLabelText.gameObject.SetActive(visible);
            if (_stageTargetText != null && _stageTargetText.gameObject.activeSelf != visible)
                _stageTargetText.gameObject.SetActive(visible);
        }

        /// <summary>Show/refresh the level objective (title + progress). Null hides it.
        /// Called by ObjectiveManager whenever the active objective changes or progresses.</summary>
        public void SetObjective(Objective obj)
        {
            if (obj == null)
            {
                if (_objectiveText != null && _objectiveText.gameObject.activeSelf) _objectiveText.gameObject.SetActive(false);
                if (_objectivePanel != null) _objectivePanel.SetActive(false);
                ResetObjectiveTextTransform();
                HideObjectiveCheck();
                SetStageBarVisible(true); // endless / no-objective: restore the score progress bar
                return;
            }
            SetStageBarVisible(false);

            if (obj.Icon != Objective.HudIcon.None)
            {
                // Icon + COUNT-DOWN badge (Royal Match Target panel). Text fallback hidden.
                if (_objectiveText != null && _objectiveText.gameObject.activeSelf) _objectiveText.gameObject.SetActive(false);
                if (_objectivePanel != null && !_objectivePanel.activeSelf) _objectivePanel.SetActive(true);
                // Vault (reward) levels retitle the panel "REWARD"; everything else stays "TARGET".
                if (_objectivePanelLabel != null)
                {
                    string want = _rewardMode ? "REWARD"
                                : ScoreHudMode ? (LevelRules.Goals.Count > 0 && SurvivalManager.FullBoardActive ? LevelRules.GoalsHudTitle() : "SCORE")
                                : obj.Icon == Objective.HudIcon.Vault ? "REWARD" : "TARGET";
                    want = PanelLabel(want);
                    if (_objectivePanelLabel.text != want) _objectivePanelLabel.text = want;
                }
                if (ScoreHudMode)
                {
                    // Score replaces the target readout. The icon HOLDER stays in the
                    // hierarchy (the fly-up asks it for a screen position) but its visuals
                    // are hidden, so letters still fly to this panel — into the score.
                    // ...UNLESS the completion checkmark is playing. This runs from
                    // ObjectiveManager.Update EVERY FRAME, so it was switching the badge — and
                    // the checkmark inside it — back off one frame after the celebration turned
                    // it on. The tick was rendering for a single frame every time. 2026-09-10.
                    bool checkShowing = _objectiveCheck != null && _objectiveCheck.gameObject.activeSelf;
                    if (_objectiveBadge != null && !checkShowing) _objectiveBadge.SetActive(false);
                    if (_objectiveIconGO != null) _objectiveIconGO.SetActive(false);
                    if (_scorePanelNum   != null && !_scorePanelNum.gameObject.activeSelf)
                        _scorePanelNum.gameObject.SetActive(true);
                    return;   // skip the icon/badge refresh entirely
                }
                EnsureObjectiveIcon(obj);
                UpdateObjectiveBadge(obj);
            }
            else
            {
                // Text fallback for an objective with no icon.
                if (_objectivePanel != null) _objectivePanel.SetActive(false);
                if (_objectiveText != null)
                {
                    if (!_objectiveText.gameObject.activeSelf) _objectiveText.gameObject.SetActive(true);
                    _objectiveText.text  = $"{obj.Title}   {obj.ProgressText}";
                    _objectiveText.color = obj.IsComplete ? new Color(0.4f, 1f, 0.45f) : Color.white;
                    if (!obj.IsComplete) { ResetObjectiveTextTransform(); HideObjectiveCheck(); }
                }
            }
        }

        /// <summary>Rebuild the target icon only when its TYPE changes (cheap; no per-frame churn).</summary>
        private void EnsureObjectiveIcon(Objective obj)
        {
            if (_objectiveIconHolder == null || (obj.Icon == _shownObjectiveIcon && obj.IconWord == _shownIconWord)) return;
            if (_objectiveIconGO != null) Destroy(_objectiveIconGO);
            // Build WITHOUT the builder's own badge — the HUD owns the badge so it can tick the count
            // down and host the completion check.
            // Vault levels show the COIN (reward) in the HUD Target panel — the intro modal keeps the
            // treasure chest. 2026-06-18 Spencer.
            _objectiveIconGO = obj.Icon == Objective.HudIcon.Vault
                // 2026-07-30: coin sized to match the level-map HUD pill (50) instead of the
                // generic 32 the other objective icons use — it was noticeably smaller than the
                // same coin elsewhere.
                ? ObjectiveIconBuilder.BuildRewardCoinIcon(_objectiveIconHolder.transform, UIConfig.CoinRewardSize)
                : ObjectiveIconBuilder.Build(obj.Icon, _objectiveIconHolder.transform, 32f, 0, obj.IconWord);
            if (_objectiveBadge != null)
            {
                _objectiveBadge.transform.SetAsLastSibling(); // keep badge/check on top of the icon
                var bRT = (RectTransform)_objectiveBadge.transform;
                // HiddenWord's row overflows the small icon holder, so the badge/check (the completion
                // check rides the badge) would sit under the row's CENTRE. Park it on the LAST slot's
                // bottom-right corner instead — where a normal icon's badge sits. 2026-06-17 Spencer.
                if (obj.Icon == Objective.HudIcon.HiddenWord && !string.IsNullOrEmpty(obj.IconWord)
                    && _objectiveIconGO.transform.Find($"R{obj.IconWord.Length - 1}") is RectTransform lastSlot)
                {
                    float half = lastSlot.sizeDelta.x * 0.5f;
                    _objectiveBadge.transform.position = lastSlot.position + new Vector3(half + 3f, -(half + 2f), 0f);
                }
                else
                {
                    // Default: the icon holder's bottom-right corner.
                    bRT.anchorMin = bRT.anchorMax = new Vector2(1f, 0f);
                    bRT.anchoredPosition = new Vector2(3f, -2f);
                }
            }
            _shownObjectiveIcon = obj.Icon;
            _shownIconWord = obj.IconWord;
        }

        /// <summary>Badge shows RemainingCount, ticking DOWN as the player progresses. On completion
        /// the number hides and the check drops onto the badge in its place. 2026-06-15 Spencer.</summary>
        private void UpdateObjectiveBadge(Objective obj)
        {
            if (_objectiveBadgeText == null) return;
            // HiddenWord shows its progress IN the rock row (rocks → letters), so it needs no count badge.
            if (obj.Icon == Objective.HudIcon.HiddenWord)
            {
                if (_objectiveBadgeText.gameObject.activeSelf) _objectiveBadgeText.gameObject.SetActive(false);
                return;
            }
            // Vault (REWARD) levels: the badge is a COIN TOTAL that ticks up as coins LAND. The true
            // total (vault.RewardCoins) is banked immediately; _displayedReward animates toward it.
            if (obj is VaultObjective vault)
            {
                HideObjectiveCheck();
                if (!_objectiveBadgeText.gameObject.activeSelf) _objectiveBadgeText.gameObject.SetActive(true);
                if (_displayedReward > vault.RewardCoins) _displayedReward = vault.RewardCoins; // new level → reset
                string cs = _displayedReward.ToString();
                if (_objectiveBadgeText.text != cs) _objectiveBadgeText.text = cs;
                return;
            }
            if (obj.IsComplete)
            {
                if (_objectiveBadgeText.gameObject.activeSelf) _objectiveBadgeText.gameObject.SetActive(false);
            }
            else
            {
                HideObjectiveCheck();
                if (!_objectiveBadgeText.gameObject.activeSelf) _objectiveBadgeText.gameObject.SetActive(true);
                string s = obj.RemainingCount.ToString();
                if (_objectiveBadgeText.text != s) _objectiveBadgeText.text = s;
            }
        }

        private void ResetObjectiveTextTransform()
        {
            if (_objectiveText == null) return;
            _objectiveText.transform.DOKill();
            _objectiveText.transform.localScale    = Vector3.one;
            _objectiveText.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Celebrate completion — pop the target icon, then drop the check onto the badge,
        /// replacing the number ("lowers on the badge and replaces the number"). 2026-06-15 Spencer.</summary>
        public void FlashObjectiveComplete()
        {
            if (_objectiveIconHolder != null && _objectiveIconHolder.activeInHierarchy)
                PopObjectiveIconHolder();
            if (_objectiveBadgeText != null) _objectiveBadgeText.gameObject.SetActive(false);
            // Goal pictures already turn their own badge into the check at 0 (2026-10-22 Spencer: "remove the check mark in
            // the bottom corner ... we already have one on the badge of the icon which looks better"). The panel-corner check
            // stays for the old objective HUD only.
            if (!GoalIconsShowing) ShowObjectiveCheck();
            PlayObjectiveCelebration();
            if (_objectiveText != null && _objectiveText.gameObject.activeSelf)
            {
                _objectiveText.color = new Color(0.4f, 1f, 0.45f);
                UIAnimations.WildCardPop(_objectiveText.transform, Vector3.one);
            }
        }

        // ── Objective-complete CELEBRATION ─────────────────────────────────────────────────────────
        // The SAME spark burst the wild tile plays on spawn (HandManager.PlayWildSparkBurst): vfx_sparks_2,
        // rainbow hue by angle, pop → drift OUTWARD → fade. NO gravity (that "sucked them back in" — the
        // confetti's bug). Small + UI-space (children of the HUD) so it renders over the overlay. 2026-06-15.
        private static Sprite[] _objSparkSprites;

        private void PlayObjectiveCelebration()
        {
            if (_objectiveIconHolder == null || UIAnimations.ReducedMotion) return;
            SpawnStarFlash(); // extra layer: a big star scaling up behind the icon

            if (_objSparkSprites == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Particles/vfx_sparks_2");
                if (tex == null) { var sheet = Resources.Load<Sprite>("Particles/vfx_sparks_2"); if (sheet != null) tex = sheet.texture; }
                if (tex == null) return;
                int hw = tex.width / 2, hh = tex.height / 2;
                _objSparkSprites = new Sprite[4]
                {
                    Sprite.Create(tex, new Rect(0,  hh, hw, hh), new Vector2(0.5f, 0.5f), 100f),
                    Sprite.Create(tex, new Rect(hw, hh, hw, hh), new Vector2(0.5f, 0.5f), 100f),
                    Sprite.Create(tex, new Rect(0,  0,  hw, hh), new Vector2(0.5f, 0.5f), 100f),
                    Sprite.Create(tex, new Rect(hw, 0,  hw, hh), new Vector2(0.5f, 0.5f), 100f),
                };
            }

            const int count = 7;
            for (int i = 0; i < count; i++)
            {
                var spr = _objSparkSprites[UnityEngine.Random.Range(0, _objSparkSprites.Length)];
                var go = new GameObject("ObjSpark", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_objectiveIconHolder.transform, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector2 dirOut = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 startPos = dirOut * UnityEngine.Random.Range(5f, 12f); // small ring around the icon
                rt.anchoredPosition = startPos;
                rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));

                var img = go.GetComponent<Image>();
                img.sprite = spr;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = new Color(1f, 1f, 1f, 0f); // white (Spencer), fade in

                float peak = UnityEngine.Random.Range(7f, 12f); // SMALL (was too big)
                rt.sizeDelta = new Vector2(peak, peak);
                rt.localScale = Vector3.one * 0.25f;

                Vector2 drift = dirOut * UnityEngine.Random.Range(8f, 14f); // drift purely OUTWARD, decelerating — never back
                var capture = go;
                var seq = DOTween.Sequence();
                seq.Append(rt.DOScale(1f, 0.14f).SetEase(Ease.OutBack, 2f));             // pop in
                seq.Join(img.DOFade(1f, 0.08f));                                          // fade in
                seq.Join(rt.DOAnchorPos(startPos + drift, 0.40f).SetEase(Ease.OutCubic)); // drift out, no overshoot
                seq.Join(rt.DOLocalRotate(new Vector3(0f, 0f, UnityEngine.Random.Range(-40f, 40f)), 0.40f, RotateMode.LocalAxisAdd));
                seq.Insert(0.15f, img.DOFade(0f, 0.25f));                                 // fade out
                seq.Insert(0.15f, rt.DOScale(0.5f, 0.25f).SetEase(Ease.InQuad));          // shrink as it fades
                seq.OnComplete(() => { if (capture != null) Destroy(capture); });
            }
        }

        /// <summary>A single big star (Star01) scaling up + fading BEHIND the Target icon — an extra
        /// "pop" layer under the confetti. 2026-06-15 Spencer.</summary>
        private void SpawnStarFlash()
        {
            if (_objectiveIconHolder == null) return;
            Sprite star = LoadStarSprite();
            if (star == null) return;

            var go = new GameObject("ObjStarFlash", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_objectiveIconHolder.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(40f, 40f);
            rt.localScale = Vector3.one * 0.6f;              // start near icon-size so it's not fully hidden
            rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-12f, 12f));
            var img = go.GetComponent<Image>();
            img.sprite = star;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 1f);           // bright white — pops on the navy frame behind/around the icon
            rt.SetAsFirstSibling();                          // render BEHIND the icon

            var seq = DOTween.Sequence();
            seq.Append(rt.DOScale(3.0f, 0.55f).SetEase(Ease.OutCubic)); // grow well past the icon onto the navy
            seq.Join(img.DOFade(0f, 0.55f).SetEase(Ease.OutQuad));
            seq.Join(rt.DOLocalRotate(new Vector3(0f, 0f, 30f), 0.55f, RotateMode.LocalAxisAdd));
            seq.OnComplete(() => { if (go != null) Destroy(go); });
        }

        private Sprite _starSpriteCache;
        private Sprite LoadStarSprite()
        {
            if (_starSpriteCache != null) return _starSpriteCache;
            _starSpriteCache = Resources.Load<Sprite>("Particles/Star01");
            if (_starSpriteCache == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Particles/Star01");
                if (tex != null)
                    _starSpriteCache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (_starSpriteCache == null)
            {
                // Star01 not imported yet → fall back to the soft circle so SOMETHING flashes behind the
                // icon (better than nothing). 2026-06-15 Spencer.
                Debug.LogWarning("[HUD] Star01 sprite failed to load (Resources/Particles/Star01) — using a circle fallback for the objective star flash.");
                _starSpriteCache = LoadBubbleSprite();
            }
            return _starSpriteCache;
        }

        /// <summary>Quick pop on the target — fired each time progress ticks so the counter reacts.</summary>
        public void PulseObjective()
        {
            Transform t = (_objectiveIconHolder != null && _objectiveIconHolder.activeInHierarchy)
                ? _objectiveIconHolder.transform
                : (_objectiveText != null ? _objectiveText.transform : null);
            if (t == null) return;
            t.DOKill();
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * 0.28f, 0.30f, 6, 0.8f);
        }

        /// <summary>Drop the green check onto the badge (replacing the number). Check is a child of
        /// the badge (fixed position), so this is just the same big→small pop as always.</summary>
        /// <summary>Put the check badge where it belongs for the current HUD mode.
        ///
        /// 2026-09-11 Spencer: "it needs to be in the bottom corner of the score like where the
        /// badges used to be positioned on the target icons." The badge is parented to the 34x34
        /// TARGET-ICON holder, so in SCORE mode — where there is no target icon — it was floating
        /// in the middle of the panel instead of clamping to a corner. In score mode it reparents
        /// to the PANEL and hangs off its bottom-right corner.</summary>
        private void PositionObjectiveBadge()
        {
            if (_objectiveBadge == null) return;
            var rt = _objectiveBadge.GetComponent<RectTransform>();
            if (rt == null) return;

            if (ScoreHudMode && _objectivePanelInner != null)
            {
                if (rt.parent != _objectivePanelInner) rt.SetParent(_objectivePanelInner, false);
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);   // panel's bottom-right
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(-4f, 4f);          // hang ON the corner
            }
            else if (_objectiveIconHolder != null)
            {
                var holder = _objectiveIconHolder.transform as RectTransform;
                if (holder != null && rt.parent != holder) rt.SetParent(holder, false);
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);   // icon's bottom-right
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(10f, -8f);
            }
        }

        /// <summary>FX-menu hook: play the checkmark pop on demand and clear it again, so the
        /// badge art/position can be judged without finishing a level. 2026-09-11 Spencer.</summary>
        public void DebugFlashObjectiveCheck(float holdSeconds = 2.5f)
        {
            StopCoroutine(nameof(DebugCheckRoutine));
            StartCoroutine(DebugCheckRoutine(holdSeconds));
        }

        private System.Collections.IEnumerator DebugCheckRoutine(float hold)
        {
            // The check lives inside the objective badge, which is hidden in score mode — make
            // sure both are visible or the pop fires into an inactive parent and you see nothing.
            if (_objectiveBadge != null) _objectiveBadge.SetActive(true);
            ShowObjectiveCheck();
            WDLog.Log("[FXTest] objective check flashed");
            yield return new WaitForSecondsRealtime(hold);
            HideObjectiveCheck();
        }

        private void ShowObjectiveCheck()
        {
            if (_objectiveCheck == null) return;
            // THE PARENT. The check lives under ObjectiveBadge, and ScoreHudMode switches that
            // badge OFF (the panel shows the score, not an objective icon). Activating the check
            // inside an inactive parent renders nothing — which is why this "fired" three times
            // and was never once visible. Wake the branch, and keep the count text hidden so
            // only the tick shows. 2026-09-10 Spencer.
            if (_objectiveBadge != null && !_objectiveBadge.activeSelf) _objectiveBadge.SetActive(true);
            if (ScoreHudMode && _objectiveBadgeText != null) _objectiveBadgeText.gameObject.SetActive(false);
            PositionObjectiveBadge();   // corner depends on HUD mode — see the method
            _objectiveCheck.gameObject.SetActive(true);
            _objectiveCheck.color = Color.white;   // 3D art carries its own colour — see above
            var t = _objectiveCheck.transform;
            t.DOKill();
            t.localScale = Vector3.one * 2.2f;                  // start BIG
            t.DOScale(Vector3.one, 0.45f).SetEase(Ease.OutBack); // settle to small with a pop
        }

        private void HideObjectiveCheck()
        {
            if (ScoreHudMode && _objectiveBadge != null && _objectiveBadge.activeSelf)
                _objectiveBadge.SetActive(false);   // back to a clean score panel
            if (_objectiveCheck == null) return;
            _objectiveCheck.transform.DOKill();
            if (_objectiveCheck.gameObject.activeSelf) _objectiveCheck.gameObject.SetActive(false);
        }

        private Sprite LoadCheckSprite()
        {
            if (_checkSpriteCache != null) return _checkSpriteCache;
            // 2026-09-11 (Spencer): use the 3D rendered check from the casual icon pack
            // (AssetsCrafters "1chek", copied to Resources/UI). It matches the rendered style of
            // the booster icons; the old flat Tiles/icon_check stays as the fallback.
            _checkSpriteCache = Resources.Load<Sprite>("UI/icon_check_3d");
            if (_checkSpriteCache == null) _checkSpriteCache = Resources.Load<Sprite>("Tiles/icon_check");
            if (_checkSpriteCache == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Tiles/icon_check");
                if (tex != null)
                    _checkSpriteCache = Sprite.Create(
                        tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return _checkSpriteCache;
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // HELPERS
        // ═══════════════════════════════════════════════════════════════════════════

        private TextMeshProUGUI MakeLabel(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 offMin, Vector2 offMax,
            string text, int size, FontStyle style,
            Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot     = pivot;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;

            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset uiFont = GameFont.GetUITMP();
            if (uiFont != null) t.font = uiFont;
            // NOTE: do NOT set t.outlineWidth here — doing so spawns a per-text material INSTANCE that
            // ignores the shared-material cleanup in GameFont.GetUITMP (the _WeightBold=0 faux-bold fix).
            // Leaving it unset means every label shares the one cleaned material. 2026-06-15 Spencer.
            t.text     = text;
            t.fontSize = size;
            // 2026-06-15 Spencer: NEVER faux-bold — Cartoon's _WeightBold=0.75 over-dilates the already
            // heavy glyphs into a melty/garbled mess at HUD sizes. The font is bold by design; render
            // its native weight. (Was: Bold when style==Bold.)
            t.fontStyle = FontStyles.Normal;
            t.color    = color;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;

            switch (align)
            {
                case TextAnchor.MiddleLeft:   t.alignment = TextAlignmentOptions.MidlineLeft; break;
                case TextAnchor.MiddleRight:  t.alignment = TextAlignmentOptions.MidlineRight; break;
                case TextAnchor.MiddleCenter: t.alignment = TextAlignmentOptions.Center; break;
                default:                      t.alignment = TextAlignmentOptions.Center; break;
            }

            TMPHelper.ApplyEffects(t, color, TMPHelper.TextTier.HUD);
            return t;
        }

        private static Sprite _resetIconSprite;

        private static Sprite CreateResetIconSprite()
        {
            if (_resetIconSprite != null) return _resetIconSprite;

            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];

            float cx = size / 2f;
            float cy = size / 2f;
            float outerR = size * 0.42f;
            float innerR = size * 0.28f;
            float gapAngleStart = -0.4f; // radians — gap at top-right
            float gapAngleEnd = 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);

                    // Ring shape with gap
                    bool inRing = dist >= innerR && dist <= outerR;
                    bool inGap = angle > gapAngleStart && angle < gapAngleEnd;

                    if (inRing && !inGap)
                        pixels[y * size + x] = Color.white;
                    else
                        pixels[y * size + x] = Color.clear;

                    // Arrow head at the gap start (pointing clockwise)
                    float arrowCx = cx + Mathf.Cos(gapAngleStart) * (innerR + outerR) * 0.5f;
                    float arrowCy = cy + Mathf.Sin(gapAngleStart) * (innerR + outerR) * 0.5f;
                    float adx = x - arrowCx;
                    float ady = y - arrowCy;

                    // Triangle arrow pointing downward-right
                    float rotAngle = gapAngleStart + 1.2f;
                    float rx = adx * Mathf.Cos(rotAngle) + ady * Mathf.Sin(rotAngle);
                    float ry = -adx * Mathf.Sin(rotAngle) + ady * Mathf.Cos(rotAngle);

                    float arrowSize = size * 0.15f;
                    float ny = ry / arrowSize;
                    float halfW = (1f - Mathf.Clamp01(ny)) * 0.5f;
                    float nxNorm = rx / arrowSize;

                    if (ny >= -0.2f && ny <= 1f && Mathf.Abs(nxNorm) < halfW)
                        pixels[y * size + x] = Color.white;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _resetIconSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _resetIconSprite;
        }

        // ═══════════════════════════════════════════════════════════════════════════
        // PUBLIC API — Survival Mode HUD
        // ═══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Called every frame by SurvivalManager.Update() to refresh the HUD.
        /// Shows elapsed time and next auto-drop countdown in the turn counter area.
        /// </summary>
        public void UpdateSurvivalHUD(SurvivalManager sm)
        {
            SyncCollectIcon();
            // Safety: a counted letter whose tile never played a hide (no flight launched) must not hold the count down forever.
            if (LevelRules.BooksAwaitingFly > 0 && Time.unscaledTime - LevelRules.BooksAwaitingSince > 2.5f) LevelRules.BooksAwaitingFly = 0;   // BOOKSHELF: a book whose flight never launched
            if (LevelRules.CollectAwaitingFly > 0 && Time.unscaledTime - LevelRules.CollectAwaitingSince > 2.5f)
            { LevelRules.CollectAwaitingFly = 0; if (_scorePanelNum != null && !_rewardMode) _scorePanelNum.text = ScoreLabel(0); }
            if (sm == null || _turnCounterText == null) return;

            int   stage          = sm.GetCurrentStage();
            int   stageScore     = sm.CurrentStageScore;
            int   stageTarget    = sm.CurrentStageTarget;
            float riseSecondsLeft = sm.RisingRowSecondsRemaining;

            // 2026-05-28: stage progress is now a fill bar (more visceral than
            // numbers). Fill driven by changing anchorMax.x on the fill RT —
            // no Image.fillAmount/Mask voodoo. anchorMax.x=0 → empty pill;
            // =1 → full pill. Both ends stay rounded since fill uses the same
            // pill sprite as the BG.
            // ── RISE COUNTDOWN (2026-09-09 Spencer) ──────────────────────────────────
            // The MOVES panel showed a fact about the past. The number the player actually
            // needs is how many moves are left before the board rises — that is the only
            // pressure in the game, and it was invisible, so the cash-out-or-push decision
            // was being made blind. Red on the last move.
            // ONE writer for this label. RefreshTopOutDanger already owned _topOutNumText
            // (it writes the estimated moves-until-top-out); adding a second writer made the
            // two alternate every frame — Spencer saw it flick 8 -> 1 -> 8. Same mistake as
            // the score count-up fighting the score pop. The rise countdown WINS in a score
            // run because it is the actionable number; the top-out estimate is suppressed.
            int untilRise = sm.MovesUntilRise;
            // MOVE LIMIT: the big number is MOVES LEFT (RefreshTopOutDanger's stage-budget branch owns it);
            // the rise countdown drops to a small sub-line underneath. 2026-10-20.
            if (SurvivalManager.MoveLimitMode)
            {
                EnsureRiseSubText();
                if (_riseSubText != null)
                {
                    string verb = SurvivalManager.RAIN_MODE ? "rain" : "rise";   // regular rises are rows unless RAIN_MODE
                    string sub = MovesDisplayOverride >= 0 ? "" : untilRise >= 0 ? (untilRise <= 1 ? $"{verb} next move" : $"{verb} in {untilRise}") : "";   // no "rise in" during the bonus
                    if (_riseSubText.text != sub) _riseSubText.text = sub;
                    _riseSubText.color = untilRise >= 0 && untilRise <= 1 ? new Color(1f, 0.55f, 0.45f) : new Color(1f, 1f, 1f, 0.85f);
                }
                untilRise = -1;   // stand the big rise countdown down below
            }
            else if (_riseSubText != null && _riseSubText.text != "") _riseSubText.text = "";
            _riseCountdownOwnsLabel = untilRise >= 0;
            if (_topOutNumText != null && untilRise >= 0)
            {
                _topOutNumText.text = untilRise.ToString();
                bool urgent = untilRise <= 1;
                _topOutNumText.color = urgent ? MovesRed : MovesBase;
                if (urgent && !_riseWarned) { _riseWarned = true; AnimateScorePop(_topOutNumText.rectTransform); }
                if (!urgent) _riseWarned = false;
                // The pulsing bubble behind the number — the existing top-out indicator,
                // repointed. It was driven by RefreshTopOutDanger, which now stands down in a
                // score run, so it would otherwise never appear. Firing it one move before a
                // RISE puts the warning where the pressure actually is. 2026-09-09 Spencer.
                if (urgent) ShowTopOutBubble(); else HideTopOutBubble();
            }
            if (_movesPanelLabel != null)
            {
                string want = PanelLabel(SurvivalManager.BlastMode ? "BLASTS" : untilRise >= 0 ? "RISE IN" : "MOVES");
                if (_movesPanelLabel.text != want) _movesPanelLabel.text = want;
            }

            if (_stageLabelText != null) _stageLabelText.text = $"L{stage}";
            if (_stageTargetText != null)
                _stageTargetText.text = stageTarget > 0
                    ? $"{stageScore:N0} / {stageTarget:N0}" : "";
            // A cleared stage is the run's milestone moment — the staircase step that turns
            // an endless flat line into something with shape. Mark it loudly ONCE.
            if (stage != _lastStageSeen)
            {
                if (_lastStageSeen >= 0 && stage > _lastStageSeen)
                {
                    GameAudio.Instance?.PlayMultiPopRelease();
                    GridManager.Instance?.ShakeBoard(0.13f, 0.26f);
                    if (_stageLabelText != null) AnimateScorePop(_stageLabelText.rectTransform);
                    if (_stageProgressBG != null) AnimateScorePop(_stageProgressBG.transform);
                }
                _lastStageSeen = stage;
            }
            if (_stageProgressFillRT != null)
            {
                float fill = stageTarget > 0 ? (float)stageScore / stageTarget : 0f;
                fill = Mathf.Clamp01(fill);
                Vector2 am = _stageProgressFillRT.anchorMax;
                am.x = fill;
                _stageProgressFillRT.anchorMax = am;
            }

            // Color logic — purely rise-timer driven now that move-budget
            // stage-fail has been removed. Pressure comes from rising rows.
            //   cleared this stage          → green (safe, victory lap)
            //   rise imminent (≤2s)         → red
            //   rise soon (≤5s)             → amber
            //   otherwise                   → survival cyan
            // Color drives both the progress bar fill and the stage label.
            Color stageColor;
            bool cleared = sm.IsCurrentStageCleared;
            if (cleared)            stageColor = new Color(0.4f, 1f, 0.5f, 1f);    // green
            else if (riseSecondsLeft <= 2f) stageColor = TURN_DANGER;               // red
            else if (riseSecondsLeft <= 5f) stageColor = TURN_WARN;                 // amber
            else                    stageColor = new Color(0.40f, 0.90f, 0.95f, 1f); // cyan

            if (_stageLabelText    != null) _stageLabelText.color    = stageColor;
            if (_stageProgressFill != null) _stageProgressFill.color = stageColor;
        }

        internal static Font GetFont()
        {
            Font f = GameFont.GetUI();
            if (f != null) return f;
            f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }
    }
}
