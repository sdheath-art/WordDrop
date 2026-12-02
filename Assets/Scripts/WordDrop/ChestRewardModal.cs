using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WordDrop
{
    /// <summary>
    /// TREASURE CHEST REWARD (2026-11-27, Spencer: "the opening of a chest would be a big event ... much like in vampire survivors
    /// where it random rolls and you get your pick of 3 rewards"; "the chance of something really good dropping should be less and
    /// coins should drop more often"). PLAIN first version: when a chest has been opened and the board has settled, three reward
    /// cards are rolled from a weighted table and the player picks ONE. Card 1 is always coins; the other two come from the table
    /// (coins are the heaviest entries, the big rewards the lightest). No dismiss on an outside tap - a pick is required.
    /// </summary>
    public class ChestRewardModal : MonoBehaviour
    {
        private static bool s_open;
        public static bool Open { get => s_open; private set { s_open = value; WDInput.Blocked = value; } }   // the board is frozen while the event is up
        public static bool ENABLED = true;
        private static ChestRewardModal s_inst;

        private enum Kind { Coins, PowerUps, Moves, Booster }
        private struct Reward { public Kind kind; public int amount; public int tier; public float weight; public string title; public string sub; public string id; public string icon; }
        // tier: 0 common, 1 rare, 2 epic. Weights are relative.
        private static readonly Reward[] TABLE =
        {
            new Reward { kind = Kind.Coins,    amount = 20,  tier = 0, weight = 34f, title = "20 COINS",     sub = "Common" },
            new Reward { kind = Kind.Coins,    amount = 40,  tier = 0, weight = 22f, title = "40 COINS",     sub = "Common" },
            // 11-30 (Spencer: "shouldnt the powerup bonuses be saved for later" - yes): a power-up reward goes into the PRE-LEVEL stock (the
            // Select Boosters row on the level card: PreBoosters rocket / bomb / royal orb, id = its index) - it is no longer dropped on
            // the board. One at a time, and the better ones rarer: the shop sells these.
            new Reward { kind = Kind.PowerUps, amount = 1,   tier = 0, weight = 12f, title = "1 ROCKET",     sub = "Common", id = "0", icon = "special_rocket" },
            new Reward { kind = Kind.Moves,    amount = 2,   tier = 0, weight = 12f, title = "+2 MOVES",     sub = "Common" },
            new Reward { kind = Kind.Coins,    amount = 100, tier = 1, weight = 7f,  title = "100 COINS",    sub = "RARE" },
            new Reward { kind = Kind.Moves,    amount = 5,   tier = 1, weight = 5f,  title = "+5 MOVES",     sub = "RARE" },
            new Reward { kind = Kind.PowerUps, amount = 1,   tier = 1, weight = 4f,  title = "1 BOMB",       sub = "RARE", id = "1", icon = "special_bomb" },
            new Reward { kind = Kind.PowerUps, amount = 1,   tier = 2, weight = 1f,  title = "1 ROYAL ORB",  sub = "EPIC", id = "2", icon = "special_disco" },
            // 11-27 (Spencer: "booster bonuses should be included as well"): one charge of an in-level booster - rare, they are what the shop sells
            new Reward { kind = Kind.Booster,  amount = 1,   tier = 1, weight = 3f,  title = "HAMMER",       sub = "RARE", id = BoosterManager.ID_MALLET,        icon = "1hammer" },
            new Reward { kind = Kind.Booster,  amount = 1,   tier = 1, weight = 3f,  title = "MAGIC GLOVE",  sub = "RARE", id = BoosterManager.ID_FREE_SWAP,     icon = "2glove" },
            new Reward { kind = Kind.Booster,  amount = 1,   tier = 1, weight = 2.5f, title = "AXE",         sub = "RARE", id = BoosterManager.ID_AXE,           icon = "1axe" },
            new Reward { kind = Kind.Booster,  amount = 1,   tier = 1, weight = 2.5f, title = "SPYGLASS",    sub = "RARE", id = BoosterManager.ID_SPYGLASS,      icon = "2spyglass" },
            new Reward { kind = Kind.Booster,  amount = 1,   tier = 2, weight = 1.2f, title = "LIGHTNING",   sub = "EPIC", id = BoosterManager.ID_BRAMBLE_SWEEP, icon = "1goldlightning" },
            new Reward { kind = Kind.Moves,    amount = 10,  tier = 2, weight = 1.2f, title = "+10 MOVES",   sub = "EPIC" },
            new Reward { kind = Kind.Coins,    amount = 300, tier = 2, weight = 0.8f, title = "300 COINS",   sub = "EPIC" },
        };
        private static readonly Color[] TIER_BG = { new Color(0.25f, 0.55f, 0.85f, 1f), new Color(0.62f, 0.32f, 0.86f, 1f), new Color(0.95f, 0.66f, 0.12f, 1f) };

        // ── THE EVENT (11-27, after Spencer's Vampire Survivors recording: "i want it to be an event not just like a panel"). The board
        // dims, the chest lands big and shakes, a tap bursts it open, three beams of light fan up with reward icons racing along them
        // like slot reels, and each beam stops in turn on one reward (a bigger burst for rare / epic). The three landed rewards are
        // the pick. A tap during the spin lands everything at once. All unscaled time. ──
        public static float SPIN_FIRST = 1.9f, SPIN_GAP = 0.7f, BEAM_LEN = 1250f, BEAM_W = 250f /* 12-02 Spencer picked "widest" from the in-game captures (was 150) */, BEAM_ANGLE = 18f, LAND_AT = 455f;   // beams run off the top of the screen; rewards land LAND_AT up them
        private Canvas _canvas; private RectTransform _root; private float _settled;
        public static float TITLE_STROKE = 0.30f, DIM = 0.93f, TOP_SHADE = 0.75f;   // title outline width; how dark the board goes; extra darkness behind the title (fades out below it)
        public static int TEST_KIND = -1;         // TEMPORARY test hook (BotRemote set=): force every card to one reward kind
        public static bool TIER_TAGS = false;    // 11-27 Spencer: "maybe just remove the epic and rare writing altogether" - the glow's colour and size carry the tier
        public static float STRETCH = 0.82f;     // 11-27 Spencer: "stretch just a hair less" - scales the straining chest's squash, stretch and hop (1 = as first built)
        public static bool CHEST_GLOW = true;    // 11-27: the chest glows again - with the REWARD glow (soft blob + tightened rays), which Spencer liked ("should we add this glow on the chest as well ... starts to glow when ... the screen dims")
        private float _glowTarget, _glowBoost;    // steady brightness for the stage; extra from each straining heave
        private RawImage _chest, _front, _seam, _seamRays; private RectTransform _coins, _glowLayer, _numLayer; private TMPro.TextMeshProUGUI _title, _hint; private Button _openBtn;
        // 12-02 (Spencer: "the rays cut off inside the middle of the chest rather than looking like they are coming from inside the chest ...
        // just being cut off on the art in the wrong place"): MOUTH_Y was 0.272 - the beams began on the LID's lining, above the hinge. It
        // is now inside the lower box (art row ~292 of 512), and the front is a shaped picture (lip + padlock, tools/make_chest_glow_art.py)
        // instead of a straight cut at the hinge, so beams, coins and the inner glow all rise from behind the lip.
        private const float CHEST = 250f, MOUTH_Y = 0.253f;
        // 12-02 (Spencer: "one thing that bugs me is the rays which are spiky and sticking out too much"): the ray burst is smaller
        // than its halo (it was 0.95 on the rewards, 1.07 behind the chest) and fainter, so the spikes stay inside the soft glow.
        public static float RAYS_SIZE = 0.80f, RAYS_ALPHA = 0.90f;   // then he picked mock A (Screenshots/rays_MOCK.png): the SOFT ray picture, UI/Chest/glow_rays_soft (tools/make_soft_rays.py) - broad shafts, tips faded early
        public static bool BEAM_SOFT_EDGE = false;   // 12-02 Spencer saw the soft-edged beams: "naw go back to the laser look" - off. true = the diffused version
        public static float BEAM_SOFT = 1.6f, BEAM_CORE = 0.70f;   // how gradually a hot beam fades to its edge (higher = softer, thinner-looking) and how strong its white core is
        public static bool BEAM_HOT = true;   // the three beams: glow recipe (deep body, lighter band, white-hot core, additive) or the old flat bars
        public static bool SHOCK_RAYS = false; public static float SHOCK_MAX = 2.8f;   // the burst as the lid opens: rays or a plain soft puff, and how far the puff swells (x 300 units)
        public static float REWARD_GLOW_SIZE = 0.80f;   // 12-02 Spencer: the reward glows "scaled a bit smaller so its not so loud" - mock A (Screenshots/reward_glow_size_MOCK.png). 1 = the old size
        public static float HOT_RING = 0.86f, HOT_HEART = 0.66f;   // the reward glow's lighter ring and white heart, as shares of the halo's size
        public static float COIN_LIFT = 6f;   // the coin fountain starts this far above the beams' origin (units; the chest is 250 tall)
        private RectTransform _coinsBack; private const float COIN_CLEAR = 40f;   // a coin this far above its start is clear of the lip and the padlock
        private RectTransform _inner; private CanvasGroup _innerCg; private RawImage _sheet; private readonly RawImage[] _flame = new RawImage[3]; private readonly List<RawImage> _twinkle = new List<RawImage>();
        private readonly RectTransform[] _beam = new RectTransform[3]; private readonly List<RectTransform>[] _reel = { new List<RectTransform>(), new List<RectTransform>(), new List<RectTransform>() };
        private readonly GameObject[] _landed = new GameObject[3];
        private Reward[] _rolled; private bool _spinning, _skip; private int _stage;   // 0 closed, 1 spinning, 2 pick
        private static Texture2D s_shadeTex; private static Texture2D s_beamTex, s_beamSoftTex, s_burstTex, s_discTex; private static Texture2D[] s_icons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (s_inst != null) return;
            var go = new GameObject("ChestRewardModal"); DontDestroyOnLoad(go); s_inst = go.AddComponent<ChestRewardModal>();
        }

        private void Update()
        {
            if (Open || !ENABLED) return;
            if (RulesEngine.ChestsPending <= 0) { _settled = 0f; return; }
            var sm = SurvivalManager.Instance; var hm = HandManager.Instance;
            // 11-30 (Spencer, watching a level whose last move opened the chest: "that seems like a bug ... it didnt open the chest"):
            // a chest opened by the WINNING move used to be forfeit. Now the event still runs and the win show waits for it
            // (HandManager's bonus sequence). Only a level that is really gone drops it.
            if (sm == null || hm == null || !SurvivalManager.FullBoardActive) { RulesEngine.ChestsPending = 0; ClearHover(); return; }
            if (hm.IsResolvingChain) { _settled = 0f; return; }
            _settled += Time.unscaledDeltaTime;
            if (_settled < 0.7f) return;   // let the fall finish before the board dims
            _settled = 0f; RulesEngine.ChestsPending--; Show();
        }

        // ── ON THE BOARD (11-27 Spencer: "when you destroy a treasure chest on the board it needs to be a little bit more fantastic than
        // just disappearing or like every other piece"). The chest does not break: it LEAPS off its square - a flash, a ring of
        // light, gold sparks and a burst of coins - and hangs there glowing, bobbing and rattling above the board while the letters
        // settle underneath. Then that same chest flies up to centre stage and the event begins.
        private static GameObject s_hover; private Vector2 _home;
        public static float WAIT_SCALE = 0.86f, HOVER_SCALE = 2.6f;   // the waiting chest's size (1 = its size on the spot); the board chest's hover size in cells
        public static void ClearHover() { if (s_hover != null) { Destroy(s_hover); s_hover = null; } }
        // 12-01 (Spencer: "i open the chest but the chest changed colour back to blue. i think it should stay the colour it is"): a
        // word-length chest is silver (5) or red (6+) on the board; the chest that leaps off the board and opens keeps that colour.
        public static int LockSkin;   // 0 = the blue chest, 5 = silver, 6+ = red (set when a board chest opens)
        private static string SkinName(string baseName) => LockSkin >= 6 ? baseName + "_red" : LockSkin >= 5 ? baseName + "_silver" : baseName;
        private static Texture2D ChestTex(string baseName) => Resources.Load<Texture2D>(SkinName(baseName)) ?? Resources.Load<Texture2D>(baseName);
        public static void BoardChestOpened(Vector3 world, float cell, int lockLen = 0)
        {
            if (s_inst == null) Boot();
            if (s_hover != null) Destroy(s_hover);
            LockSkin = lockLen;
            var tex = ChestTex("Blockers/chest"); if (tex == null) return;
            s_hover = new GameObject("ChestHover"); s_hover.transform.position = world + new Vector3(0f, 0f, -3f);
            var sr = s_hover.AddComponent<SpriteRenderer>(); sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width); sr.sortingOrder = 300;   // 11-27 Spencer: above EVERYTHING on the board - the word pop-ups are 100, the flying coins / stars 201-205
            LoadArt();
            // 11-27 (Spencer: "there is another glow on the chest when it first explodes on the board, can you replace this to the same
            // glow"): the reward glow here too - the additive soft blob with the tightened rays (UI/Chest/glow_rays), gold, behind the
            // chest. The old gold bubble-pop burst (WordDropFX.PlayChestCoinBurst) and the hard starburst ring are gone.
            var add = Shader.Find("WordDrop/AdditiveSprite") ?? Shader.Find("Sprites/Default"); var addMat = add != null ? new Material(add) : null;
            var ring = new GameObject("Glow"); ring.transform.SetParent(s_hover.transform, false); ring.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            var rt2 = Resources.Load<Texture2D>("UI/Chest/glow_rays_soft") ?? Resources.Load<Texture2D>("UI/Chest/glow_rays") ?? s_burstTex;   // 12-02: the soft shafts here too
            var rr = ring.AddComponent<SpriteRenderer>(); rr.sprite = Sprite.Create(rt2, new Rect(0, 0, rt2.width, rt2.height), new Vector2(0.5f, 0.5f), rt2.width); rr.sortingOrder = 299; rr.color = new Color(1f, 0.88f, 0.5f, 0f);
            var softGO = new GameObject("Soft"); softGO.transform.SetParent(ring.transform, false);
            var ss = softGO.AddComponent<SpriteRenderer>(); ss.sprite = ProgressComet.GlowSprite; ss.sortingOrder = 298; ss.color = new Color(1f, 0.85f, 0.45f, 0f);
            if (ss.sprite != null) softGO.transform.localScale = Vector3.one * (0.95f / Mathf.Max(0.01f, ss.sprite.bounds.size.x));   // as wide as the rays
            if (addMat != null) { rr.sharedMaterial = addMat; ss.sharedMaterial = addMat; }
            WordDropFX.Instance?.PlayScreenFlash(1);
            GridManager.Instance?.ShakeBoard(0.2f, 0.28f); HapticsManager.Strong();
            GameAudio.Instance?.PlayCrateBreak(); GameAudio.Instance?.PlayCoinLand();
            s_inst.StartCoroutine(s_inst.Hover(s_hover.transform, rr, cell));
        }
        private System.Collections.IEnumerator Hover(Transform tr, SpriteRenderer ring, float cell)
        {
            Vector3 home = tr.position; float t = 0f;
            while (tr != null)
            {
                t += Time.unscaledDeltaTime;
                float pop = t < 0.28f ? Mathf.LerpUnclamped(1f, HOVER_SCALE, 1f - Mathf.Pow(1f - t / 0.28f, 3f)) + Mathf.Sin(t / 0.28f * Mathf.PI) * 0.5f : HOVER_SCALE + Mathf.Sin(t * 5f) * 0.08f;
                float lift = Mathf.Min(1f, t / 0.28f) * cell * 0.75f + Mathf.Sin(t * 3.2f) * cell * 0.09f;
                tr.position = home + new Vector3(0f, lift, 0f); tr.localScale = Vector3.one * cell * pop;
                tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 26f) * 4f * Mathf.Clamp01(Mathf.Sin(t * 2.4f)));
                if (ring != null)
                {   // blooms out of nothing with the chest (a flare on the hit), then breathes behind it
                    float rk = Mathf.Clamp01(t / 0.4f), bloom = 1f - (1f - rk) * (1f - rk), flare = Mathf.Sin(rk * Mathf.PI) * 0.5f;
                    ring.transform.localScale = Vector3.one * (bloom * 2.5f + flare + Mathf.Sin(t * 2.6f) * 0.06f * rk); ring.transform.localRotation = Quaternion.Euler(0f, 0f, t * 16f);
                    float al = Mathf.Clamp01(bloom * 0.7f + flare * 0.6f); ring.color = new Color(1f, 0.88f, 0.5f, al);
                    var so = ring.transform.childCount > 0 ? ring.transform.GetChild(0).GetComponent<SpriteRenderer>() : null; if (so != null) so.color = new Color(1f, 0.85f, 0.45f, al * 0.8f);
                }
                yield return null;
            }
        }

        /// <summary>FX Test Menu: play the event now, wherever the game is. forceTier 1 / 2 = the middle card is a rare / an epic.</summary>
        public static void DebugOpen(int forceTier)
        {
            if (s_inst == null) Boot();
            if (Open) return;
            s_inst._forceTier = forceTier; s_inst.Show();
        }
        private int _forceTier = -1;

        private static Reward Roll(System.Predicate<Reward> ok)
        {
            float total = 0f; foreach (var r in TABLE) if (ok(r)) total += r.weight;
            float pick = Random.value * total;
            foreach (var r in TABLE) { if (!ok(r)) continue; pick -= r.weight; if (pick <= 0f) return r; }
            return TABLE[0];
        }

        private static Texture2D Tex(int w, int h, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels(px); t.Apply(); return t;
        }
        private static void LoadArt()
        {
            if (s_beamTex != null) return;
            s_beamTex = Tex(64, 256, (u, v) => { float w = Mathf.Lerp(0.22f, 1f, Mathf.Pow(v, 0.55f)), e = 1f - Mathf.Abs(u - 0.5f) * 2f / w; return new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e) * 1.5f) * Mathf.Lerp(1f, 0.55f, v)); });   // a cone: narrow at the chest's mouth, widening upward
            // 12-02 (Spencer on the hot beams: "less like hard lasers and more diffused to a softer edge gradually"): the same cone, but its
            // brightness falls away smoothly from the centre line all the way to the edge (no flat-topped bar), for BEAM_HOT's three layers.
            s_beamSoftTex = Tex(64, 256, (u, v) => { float w = Mathf.Lerp(0.22f, 1f, Mathf.Pow(v, 0.55f)), e = Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2f / w); return new Color(1f, 1f, 1f, Mathf.Pow(e, BEAM_SOFT) * e * (3f - 2f * e) * Mathf.Lerp(1f, 0.55f, v)); });
            s_burstTex = Tex(128, 128, (u, v) =>
            {
                float dx = u - 0.5f, dy = v - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f, ang = Mathf.Atan2(dy, dx);
                float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 6f), core = Mathf.Clamp01(1f - r * 1.9f);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(core * 1.2f + ray * Mathf.Clamp01(1f - r) * 0.8f));
            });
            s_discTex = Tex(96, 96, (u, v) => { float dx = u - 0.5f, dy = v - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f; return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 14f)); });
            s_icons = new[] { Resources.Load<Texture2D>("Tiles/coin3d_icon"), Resources.Load<Texture2D>("Specials/special_rocket"), Resources.Load<Texture2D>("UI/Chest/moves"), Resources.Load<Texture2D>("Specials/special_bomb"),
                              Resources.Load<Texture2D>("Boosters/1hammer"), Resources.Load<Texture2D>("Boosters/2glove"), Resources.Load<Texture2D>("Boosters/1axe"), Resources.Load<Texture2D>("Boosters/1goldlightning") };
        }
        private static Texture2D IconFor(Reward r) => r.kind == Kind.Booster ? Resources.Load<Texture2D>("Boosters/" + r.icon) : r.kind == Kind.Coins ? s_icons[0] : r.kind == Kind.PowerUps ? Resources.Load<Texture2D>("Specials/" + r.icon) : null;

        private RectTransform Node(string name, Transform parent, Vector2 anchor, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero; return rt;
        }
        private RawImage Pic(string name, Transform parent, Vector2 anchor, Vector2 size, Texture tex, Color c, Vector2? pivot = null)
        {
            var rt = Node(name, parent, anchor, size, pivot ?? new Vector2(0.5f, 0.5f)); var ri = rt.gameObject.AddComponent<RawImage>(); ri.texture = tex; ri.color = c; ri.raycastTarget = false; return ri;
        }
        // 11-27 (Spencer: "for the lettering you arent using the fonts that match our game"): the game's own text. hero = the gold
        // "Spellbound!" title recipe (StageClearModal.ApplyHeroStyle); otherwise the HUD's cream letters with the purple outline and drop.
        private TMPro.TextMeshProUGUI Txt(string name, Transform parent, Vector2 anchor, Vector2 size, string s, int fs, Color c, bool hero = false)
        {
            var rt = Node(name, parent, anchor, size, new Vector2(0.5f, 0.5f)); var t = rt.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            t.text = s; t.fontSize = fs; t.alignment = TMPro.TextAlignmentOptions.Center; t.raycastTarget = false; t.enableWordWrapping = false; t.overflowMode = TMPro.TextOverflowModes.Overflow;
            if (hero) StageClearModal.ApplyHeroStyle(t);   // 11-27: the gold 'Spellbound!' recipe again - my cream + thick gold outline came out blobby ("it looked better before. change it back")
            else HUDManager.ApplyRecipeCount(t, new Color32(0x1E, 0x0A, 0x52, 0xFF), 0.19f, -0.9f);
            t.fontSize = fs;   // the recipes may resize - keep ours
            if (!hero && c != Color.white) { t.enableVertexGradient = false; t.color = c; }
            return t;
        }

        private void Show()
        {
            LoadArt();
            _rolled = new Reward[3];
            _rolled[0] = Roll(r => r.kind == Kind.Coins);                                              // coins are always on offer
            _rolled[1] = _forceTier > 0 ? Roll(r => r.tier == _forceTier) : Roll(r => r.title != _rolled[0].title); _forceTier = -1;
            _rolled[2] = Roll(r => r.title != _rolled[0].title && r.title != _rolled[1].title && !(r.kind == _rolled[1].kind && r.kind == _rolled[0].kind));
            if (TEST_KIND >= 0)   // test only: every card is this kind (0 coins, 1 power-ups, 2 moves, 3 booster)
            {
                var pool = new List<Reward>(); foreach (var r in TABLE) if ((int)r.kind == TEST_KIND) pool.Add(r);
                for (int i = 0; i < 3 && pool.Count > 0; i++) _rolled[i] = pool[(i + Random.Range(0, pool.Count)) % pool.Count];
            }
            WDLog.Log($"[Chest] rolled: {_rolled[0].title} | {_rolled[1].title} | {_rolled[2].title}");
            Build(); Open = true; _stage = 0; _skip = false; _home = Vector2.zero;
            _canvas.gameObject.SetActive(true);
            _glowTarget = 0.6f; _glowBoost = 0f; StartCoroutine(Arrive()); StartCoroutine(ChestGlowLoop());
        }

        private void Build()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
            for (int i = 0; i < 3; i++) { _reel[i].Clear(); _landed[i] = null; }
            _numLayer = null;
            var canvasGO = new GameObject("ChestRewardCanvas"); canvasGO.transform.SetParent(transform, false);
            _canvas = canvasGO.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 150;
            var scaler = canvasGO.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(540f, 960f); scaler.matchWidthOrHeight = 0.5f;
            canvasGO.AddComponent<GraphicRaycaster>();
            _root = canvasGO.GetComponent<RectTransform>();
            var dim = Node("Dim", _root, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)); dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
            var dImg = dim.gameObject.AddComponent<Image>(); dImg.color = new Color(0.03f, 0.02f, 0.09f, DIM); dImg.raycastTarget = true;   // swallows taps: a pick is required
            var skip = dim.gameObject.AddComponent<Button>(); skip.transition = Selectable.Transition.None; skip.onClick.AddListener(() => { if (_stage == 1) _skip = true; });
            // a dark band down from the top, behind the title, so the HUD (owl, Goals, Moves) cannot show through the lettering
            if (s_shadeTex == null) s_shadeTex = Tex(4, 64, (u, v) => new Color(0.02f, 0.01f, 0.06f, Mathf.SmoothStep(0f, 1f, v)));
            var shade = Pic("TopShade", _root, new Vector2(0.5f, 1f), new Vector2(0f, 330f), s_shadeTex, new Color(1f, 1f, 1f, TOP_SHADE), new Vector2(0.5f, 1f));
            shade.rectTransform.anchorMin = new Vector2(0f, 1f); shade.rectTransform.anchorMax = new Vector2(1f, 1f); shade.rectTransform.sizeDelta = new Vector2(0f, 330f);
            var origin = new Vector2(0.5f, MOUTH_Y);   // the open chest's mouth
            // the chest's glow: the same two layers as a reward's (additive soft blob + the tightened ray burst), gold, behind the chest.
            // One coroutine (ChestGlowLoop) keeps it under the chest wherever it goes and eases it to the stage's brightness.
            var glow = Pic("Glow", _root, new Vector2(0.5f, 0.27f), new Vector2(560f * RAYS_SIZE, 560f * RAYS_SIZE), Resources.Load<Texture2D>("UI/Chest/glow_rays_soft") ?? Resources.Load<Texture2D>("UI/Chest/glow_rays") ?? s_burstTex, new Color(1f, 0.88f, 0.5f, 0f)); glow.name = "ChestGlow";
            {
                var soft = ProgressComet.AddFx(glow.rectTransform, ProgressComet.GlowSprite, new Color(1f, 0.85f, 0.45f, 0f), 560f); soft.name = "Soft"; soft.raycastTarget = false;
                soft.rectTransform.anchorMin = soft.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); soft.rectTransform.anchoredPosition = Vector2.zero;
                if (soft.material != null) glow.material = soft.material;
                // 12-02 (Spencer: "add the same effect to the glow on the chest before exploding as well"): the reward glow's lighter
                // ring and white-hot heart, behind the closed chest too. ChestGlowLoop drives their brightness with the rest.
                for (int g = 0; g < 2; g++)
                {
                    var hot = ProgressComet.AddFx(glow.rectTransform, ProgressComet.GlowSprite, Color.clear, 560f * (g == 0 ? HOT_RING : HOT_HEART)); hot.name = g == 0 ? "Ring" : "Heart"; hot.raycastTarget = false;
                    hot.rectTransform.anchorMin = hot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); hot.rectTransform.anchoredPosition = Vector2.zero;
                }
            }
            _chest = Pic("Chest", _root, new Vector2(0.5f, 0.27f), new Vector2(CHEST, CHEST), ChestTex("Blockers/chest"), Color.white);
            // 12-02 (Spencer: "keep the same colour idea of the 3 rays exploding out of the chest but change the look of them to match our
            // scene ... the hot center glow on them"): the beams were flat see-through bars with a faint pale stripe. BEAM_HOT = the
            // glow recipe: a deep purple / indigo body, a lighter band inside it and a white-hot core, all blended as LIGHT (additive).
            // false = the old flat beams.
            Color[] beamCol = BEAM_HOT ? new[] { new Color(0.62f, 0.20f, 1f, 0.80f), new Color(0.30f, 0.26f, 1f, 0.80f), new Color(0.62f, 0.20f, 1f, 0.80f) }
                                       : new[] { new Color(0.78f, 0.36f, 1f, 0.75f), new Color(0.45f, 0.42f, 1f, 0.75f), new Color(0.78f, 0.36f, 1f, 0.75f) };
            Color[] beamMid = { new Color(0.88f, 0.60f, 1f, 0.60f), new Color(0.62f, 0.64f, 1f, 0.60f), new Color(0.88f, 0.60f, 1f, 0.60f) };
            Material beamAdd = null; if (BEAM_HOT) { var bp = ProgressComet.AddFx(_root, ProgressComet.GlowSprite, Color.clear, 4f); beamAdd = bp.material; Destroy(bp.gameObject); }
            for (int i = 0; i < 3; i++)
            {
                bool softEdge = BEAM_HOT && BEAM_SOFT_EDGE && s_beamSoftTex != null; var bt = softEdge ? s_beamSoftTex : s_beamTex;
                var ri = Pic("Beam" + i, _root, origin, new Vector2(BEAM_W, 0f), bt, beamCol[i], new Vector2(0.5f, 0f));
                _beam[i] = ri.rectTransform; _beam[i].localRotation = Quaternion.Euler(0f, 0f, (1 - i) * BEAM_ANGLE);
                if (BEAM_HOT)
                {
                    var mid = Pic("Mid", _beam[i], new Vector2(0.5f, 0f), Vector2.zero, bt, beamMid[i]); mid.rectTransform.anchorMin = new Vector2(softEdge ? 0.14f : 0.20f, 0f); mid.rectTransform.anchorMax = new Vector2(softEdge ? 0.86f : 0.80f, 1f); mid.rectTransform.offsetMin = mid.rectTransform.offsetMax = Vector2.zero;
                    if (beamAdd != null) { ri.material = beamAdd; mid.material = beamAdd; }
                }
                var core = Pic("Core", _beam[i], new Vector2(0.5f, 0f), Vector2.zero, bt, BEAM_HOT ? new Color(1f, 0.98f, 0.92f, softEdge ? BEAM_CORE : 0.95f) : new Color(1f, 0.97f, 0.9f, 0.5f)); core.rectTransform.anchorMin = new Vector2(softEdge ? 0.26f : BEAM_HOT ? 0.37f : 0.32f, 0f); core.rectTransform.anchorMax = new Vector2(softEdge ? 0.74f : BEAM_HOT ? 0.63f : 0.68f, 1f); core.rectTransform.offsetMin = core.rectTransform.offsetMax = Vector2.zero;
                if (BEAM_HOT && beamAdd != null) core.material = beamAdd;
                for (int k = 0; k < 9; k++) { var ic = Pic("Reel", _beam[i], new Vector2(0.5f, 0f), new Vector2(92f, 92f), s_icons[0], Color.white); ic.gameObject.SetActive(false); _reel[i].Add(ic.rectTransform); }
            }
            // the FRONT of the open chest again, over the beams, so the light comes out of its mouth and not through its box
            // 12-02 (Spencer's screenshot: coins "still spawning on top of the top notch of the lock"): the coin layer is drawn over the
            // chest's front, so a newborn coin covered the padlock however high it started. Coins are now BORN in this layer, behind
            // the front, and move to the front layer once they have risen clear of the lip (StepCoins) - they come out of the chest.
            _coinsBack = Node("CoinsBack", _root, new Vector2(0.5f, MOUTH_Y), Vector2.zero, new Vector2(0.5f, 0.5f)); _coinsBack.anchoredPosition = new Vector2(0f, COIN_LIFT);
            _front = Pic("ChestFront", _root, new Vector2(0.5f, 0.27f), new Vector2(CHEST, CHEST), ChestTex("Blockers/chest_open_front"), Color.white);
            _front.gameObject.SetActive(false);
            // the lid-seam light: children of the closed chest so they squash and hop with it. Seam = a wide, very thin soft line at the
            // lid's edge (about 55% up the closed-chest art); rays = the upper half of the soft ray texture, fanning up from the crack.
            {
                Material add = null; var probe = ProgressComet.AddFx(_root, ProgressComet.GlowSprite, Color.clear, 4f); add = probe.material; Destroy(probe.gameObject);
                var glowTex = ProgressComet.GlowSprite != null ? (Texture)ProgressComet.GlowSprite.texture : s_burstTex;
                _seamRays = Pic("SeamRays", _chest.transform, new Vector2(0.5f, 0.56f), new Vector2(CHEST * 1.05f, CHEST * 0.55f), Resources.Load<Texture2D>("Particles/vfx_thin_rays") ?? s_burstTex, new Color(1f, 0.9f, 0.55f, 0f), new Vector2(0.5f, 0f));
                _seamRays.uvRect = new Rect(0f, 0.5f, 1f, 0.5f);
                _seam = Pic("Seam", _chest.transform, new Vector2(0.5f, 0.56f), new Vector2(CHEST * 0.80f, 16f), glowTex, new Color(1f, 0.96f, 0.72f, 0f));
                if (add != null) { _seam.material = add; _seamRays.material = add; }
            }
            // 12-02 THE GLOW INSIDE (Spencer's Royal Match recording, mock Screenshots/chest_glow_MOCK.png approved): the lid's lining lit
            // orange, licks of gold flickering up off a white-hot sheet in the mouth, a few twinkles. Children of the chest (they pop
            // with it), drawn before the beams and the front. All art is baked 1:1 over chest_open (tools/make_chest_glow_art.py).
            {
                var probe = ProgressComet.AddFx(_root, ProgressComet.GlowSprite, Color.clear, 4f); var add = probe.material; Destroy(probe.gameObject);
                var full = new Vector2(CHEST, CHEST); var mid = new Vector2(0.5f, 0.5f);
                _inner = Node("InnerGlow", _chest.transform, mid, full, mid); _innerCg = _inner.gameObject.AddComponent<CanvasGroup>(); _innerCg.alpha = 0f; _innerCg.blocksRaycasts = false; _innerCg.interactable = false;
                Pic("Lid", _inner, mid, full, Resources.Load<Texture2D>("UI/Chest/inner_lid"), Color.white);
                const float PIV = 0.43f;   // the mouth's height in the art: the licks stretch up from there
                for (int k = 0; k < 3; k++)
                {
                    _flame[k] = Pic("Flame" + k, _inner, mid, full, Resources.Load<Texture2D>("UI/Chest/inner_flame_" + "abc"[k]), Color.white, new Vector2(0.5f, PIV));
                    _flame[k].rectTransform.anchoredPosition = new Vector2(0f, (PIV - 0.5f) * CHEST); if (add != null) _flame[k].material = add;
                }
                _sheet = Pic("Sheet", _inner, mid, full, Resources.Load<Texture2D>("UI/Chest/inner_sheet"), Color.white); if (add != null) _sheet.material = add;
                _twinkle.Clear(); var starTex = Resources.Load<Texture2D>("Particles/flare_star");
                float[] tw = { -113f, 18f, -105f, 57f, 111f, -2f, 115f, 52f, -117f, -36f, 119f, -51f, -59f, 88f, 73f, 93f, -59f, 13f, 29f, 22f, 68f, 8f, -15f, 30f };
                for (int k = 0; k + 1 < tw.Length && starTex != null; k += 2)
                {
                    var st = Pic("Twinkle", _inner, mid, Vector2.one * (k < 16 ? 26f : 17f), starTex, new Color(1f, 0.87f, 0.55f, 0f)); st.rectTransform.anchoredPosition = new Vector2(tw[k], tw[k + 1]);
                    if (add != null) st.material = add; _twinkle.Add(st);
                }
                _inner.gameObject.SetActive(false);
            }
            _coins = Node("Coins", _root, new Vector2(0.5f, MOUTH_Y), Vector2.zero, new Vector2(0.5f, 0.5f)); _coins.anchoredPosition = new Vector2(0f, COIN_LIFT);   // 12-02 Spencer: "the point of coin particle vfx needs to be raised by just a hair"
            // 11-27 (Spencer: the title, then "same with the words rare or epic", were fading under the glow): EVERY reward's glow lives in
            // this one layer, drawn before any reward - so no glow can ever cover a neighbour's icon, number or Rare / Epic tag.
            _glowLayer = Node("RewardGlows", _root, new Vector2(0.5f, MOUTH_Y), Vector2.zero, new Vector2(0.5f, 0.5f));
            _title = Txt("Title", _root, new Vector2(0.5f, 0.90f), new Vector2(500f, 70f), "", 66, Color.white, true);   // 11-27 Spencer: "remove the Treasure title" - the title only appears for the pick
            _hint = Txt("Hint", _root, new Vector2(0.5f, 0.115f), new Vector2(500f, 44f), "Tap to Open", 36, Color.white);
            var ob = Node("BtnClaimOpen", _root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.5f, 0.5f)); ob.anchorMin = Vector2.zero; ob.anchorMax = Vector2.one; ob.offsetMin = ob.offsetMax = Vector2.zero;   // tap anywhere   // "Claim": the visible test bot presses it
            var obi = ob.gameObject.AddComponent<Image>(); obi.color = new Color(1f, 1f, 1f, 0f);
            _openBtn = ob.gameObject.AddComponent<Button>(); _openBtn.transition = Selectable.Transition.None; _openBtn.onClick.AddListener(() => { if (_stage == 0) StartCoroutine(Spin()); });
        }

        private System.Collections.IEnumerator Arrive()
        {
            var rt = _chest.rectTransform; float t = 0f; GameAudio.Instance?.PlayCoinLand();
            // 11-27 (Spencer: "instead of coming out and shaking could it come out, shake and land on the spot when you open it"): the
            // chest WAITS where it came out of the board - big, straining - and the tap sends it to its spot; the landing opens it.
            rt.localScale = Vector3.zero; yield return null; Canvas.ForceUpdateCanvases();   // the new canvas has its real size from here on
            float halfW = _root.rect.width * 0.5f, H = _root.rect.height; float s0 = 0.3f;
            _home = new Vector2(0f, H * 0.22f);                                                  // no board chest (test menu): above the spot
            if (s_hover != null && Camera.main != null)
            {
                Vector3 sp = Camera.main.WorldToScreenPoint(s_hover.transform.position), sp2 = Camera.main.WorldToScreenPoint(s_hover.transform.position + Vector3.right * s_hover.transform.localScale.x);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out var local))
                {
                    _home = new Vector2(local.x, local.y + (0.5f - 0.27f) * H);               // the chest's anchor sits 27% up the screen
                    s0 = Mathf.Clamp(Mathf.Abs(sp2.x - sp.x) / Mathf.Max(1f, CHEST * _canvas.scaleFactor), 0.15f, 1f);
                }
                Destroy(s_hover); s_hover = null;
            }
            float m = CHEST * WAIT_SCALE * 0.5f + 8f;
            _home = new Vector2(Mathf.Clamp(_home.x, -halfW + m, halfW - m), Mathf.Clamp(_home.y, -0.27f * H + m + 70f, 0.73f * H - m - 40f));
            Vector2 start = rt.anchoredPosition = _home; 
            while (t < 0.32f) { t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / 0.32f), e = 1f - Mathf.Pow(1f - k, 3f); rt.anchoredPosition = _home; rt.localScale = Vector3.one * (Mathf.Lerp(s0, WAIT_SCALE, e) + Mathf.Sin(k * Mathf.PI) * 0.14f); yield return null; }
            // STRAINING TO OPEN (11-27 Spencer: "an animation of the chest tweening with squash animation like it is trying to get open and
            // burst"). A loop: it squashes down, springs up tall with a hop and a rattle, lands with a wobble - and each try is a little
            // harder, with light leaking out behind it. Squash is from the base (the chest's feet stay on the ground).
            var glow = _root.Find("ChestGlow").GetComponent<RawImage>(); float c0 = 0f; int tries = 0;
            while (_stage == 0 && Open)
            {
                c0 += Time.unscaledDeltaTime; const float CYCLE = 1.05f; float u = c0 / CYCLE;
                if (u >= 1f) { c0 = 0f; u = 0f; tries++; }
                float power = Mathf.Min(1f + tries * 0.12f, 1.6f) * STRETCH, sx = 1f, sy = 1f, hop = 0f, rot = 0f;
                if (u < 0.30f) { float k = Mathf.SmoothStep(0f, 1f, u / 0.30f); sx = 1f + 0.13f * k * power; sy = 1f - 0.15f * k * power; rot = Mathf.Sin(u * 150f) * 1.2f * k; }                     // squash down, trembling
                else if (u < 0.44f) { float k = (u - 0.30f) / 0.14f, e = 1f - (1f - k) * (1f - k); sx = Mathf.Lerp(1f + 0.13f * power, 1f - 0.10f * power, e); sy = Mathf.Lerp(1f - 0.15f * power, 1f + 0.17f * power, e); hop = 26f * power * e; rot = Mathf.Sin(u * 260f) * 4f; }   // spring up
                else if (u < 0.60f) { float k = (u - 0.44f) / 0.16f; sx = Mathf.Lerp(1f - 0.10f * power, 1.06f, k); sy = Mathf.Lerp(1f + 0.17f * power, 0.94f, k); hop = 26f * power * (1f - k * k); rot = Mathf.Sin(u * 260f) * 4f * (1f - k); }   // drop back
                else { float k = (u - 0.60f) / 0.40f, w2 = Mathf.Sin(k * Mathf.PI * 3f) * (1f - k); sx = 1f + 0.06f * w2; sy = 1f - 0.06f * w2; }                                                 // settle wobble
                rt.localScale = new Vector3(sx, sy, 1f) * WAIT_SCALE; rt.localRotation = Quaternion.Euler(0f, 0f, rot);
                rt.anchoredPosition = _home + new Vector2(0f, (hop + (sy - 1f) * CHEST * 0.5f) * WAIT_SCALE);
                // 11-27 (Spencer: "the glow just looks like fuzz on the chest when its struggling to open"): no cloud behind the chest while
                // it is shut. The light is INSIDE it: on each spring a thin bright line flares along the lid's seam, with a few rays
                // spraying up from the crack and a couple of sparks - gone again as it lands.
                float leak = u >= 0.30f && u < 0.60f ? Mathf.Sin((u - 0.30f) / 0.30f * Mathf.PI) : 0f;
                _glowBoost = leak * 0.35f * power;   // each heave flares the glow
                if (false && _seam != null)
                {
                    _seam.color = new Color(1f, 0.96f, 0.72f, Mathf.Clamp01(leak * 1.1f * power)); _seam.rectTransform.localScale = new Vector3(0.75f + 0.35f * leak, 0.6f + 1.0f * leak * power, 1f);
                    _seamRays.color = new Color(1f, 0.9f, 0.55f, Mathf.Clamp01(leak * 0.6f * power)); _seamRays.rectTransform.localScale = new Vector3(1f, 0.5f + 0.9f * leak * power, 1f);
                }
                if (_hint != null) _hint.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.05f);
                yield return null;
            }
        }

        private Vector2 BeamTip(int i)
        {
            float a = (1 - i) * BEAM_ANGLE * Mathf.Deg2Rad;   // the beam's local +Y, rotated about Z
            return new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * LAND_AT;
        }

        private System.Collections.IEnumerator Spin()
        {
            _stage = 1; _openBtn.gameObject.SetActive(false); _hint.gameObject.SetActive(false);
            {   // the leap to its spot and the landing
                var lrt = _chest.rectTransform; Vector2 from = lrt.anchoredPosition; float lt = 0f; const float LD = 0.36f; float arc = Mathf.Max(90f, from.magnitude * 0.22f);
                while (lt < LD)
                {
                    lt += Time.unscaledDeltaTime; float k = Mathf.Clamp01(lt / LD), e = k * k;   // accelerates into the ground
                    lrt.anchoredPosition = Vector2.Lerp(from, Vector2.zero, e) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * arc);
                    lrt.localScale = Vector3.one * Mathf.Lerp(WAIT_SCALE, 1f, e); lrt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 2f) * 10f * (1f - k));
                    yield return null;
                }
                lrt.anchoredPosition = Vector2.zero; lrt.localRotation = Quaternion.identity; lrt.localScale = new Vector3(1.28f, 0.70f, 1f);   // the impact squash
                lrt.anchoredPosition = new Vector2(0f, -CHEST * 0.15f);
                GridManager.Instance?.ShakeBoard(0.3f, 0.3f); yield return null; yield return null;
                lrt.anchoredPosition = Vector2.zero; _skip = false;
            }
            var open = ChestTex("Blockers/chest_open"); if (open != null) { _chest.texture = open; _front.gameObject.SetActive(true); if (_inner != null) { _inner.gameObject.SetActive(true); StartCoroutine(InnerGlowLoop()); } }
            if (_seam != null) { _seam.gameObject.SetActive(false); _seamRays.gameObject.SetActive(false); }
            var coinList = new List<RectTransform>(); var coinVel = new List<Vector2>(); var coinFrame = new List<float>(); float coinAcc = 0f;
            var crt = _chest.rectTransform; crt.localRotation = Quaternion.identity; crt.anchoredPosition = Vector2.zero;
            _glowTarget = 0f; _glowBoost = 0f;   // 11-27 Spencer: "you can turn the glow off the chest when it cracks open" - it fades out as the beams take over
            GameAudio.Instance?.PlayCrateBreak(); HapticsManager.Strong();
            // THE OPENING HIT (11-27 Spencer: "there needs to be an immediate response, maybe the screen whites out or something to show
            // something amazing has happened"): on the tap the whole screen goes white and clears in a third of a second, a ring of light
            // blasts out from the chest, and the board behind gets a knock.
            var flash = Node("Flash", _root, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)); flash.anchorMin = Vector2.zero; flash.anchorMax = Vector2.one; flash.offsetMin = flash.offsetMax = Vector2.zero;
            var flashImg = flash.gameObject.AddComponent<Image>(); flashImg.color = Color.white; flashImg.raycastTarget = false;
            // 12-02 (Spencer, after the soft rays went on the rewards: "would you be able to do the same with the ray effect during the chest
            // explosion when it scales out?"): the burst that races out as the lid opens was the hard procedural starburst - now the
            // same soft shafts, additive, in the chest's orange-gold.
            // Then: "adding the same effect on when the explosion happens though didnt help". His recording shows why: this burst grows to
            // 6.5x - wider than the screen - so ANY ray picture becomes pale shafts washing over the whole board. SHOCK_RAYS false (the
            // default now) = no rays at all: a soft puff of orange-gold light that swells to SHOCK_MAX and is gone. true = the soft shafts.
            var softRays = SHOCK_RAYS ? Resources.Load<Texture2D>("UI/Chest/glow_rays_soft") : (ProgressComet.GlowSprite != null ? ProgressComet.GlowSprite.texture : null);
            var ring = Pic("Shock", _root, new Vector2(0.5f, MOUTH_Y), new Vector2(300f, 300f), softRays != null ? softRays : s_burstTex, new Color(1f, 0.95f, 0.75f, 1f));
            if (softRays != null) { var pr = ProgressComet.AddFx(_root, ProgressComet.GlowSprite, Color.clear, 4f); if (pr.material != null) ring.material = pr.material; Destroy(pr.gameObject); }
            Color shockCol = softRays != null ? new Color(1f, 0.72f, 0.22f, 1f) : new Color(1f, 0.95f, 0.75f, 1f);
            ring.transform.SetSiblingIndex(_chest.transform.GetSiblingIndex());   // behind the chest
            GridManager.Instance?.ShakeBoard(0.3f, 0.35f); WordDropFX.Instance?.PlayScreenFlash(2);
            float t = 0f; var done = new bool[3]; var phase = new float[3]; float speed = 1500f;
            for (int i = 0; i < 3; i++) for (int k = 0; k < _reel[i].Count; k++) { _reel[i][k].gameObject.SetActive(true); SetReelIcon(_reel[i][k]); }
            while (true)
            {
                float dt = Time.unscaledDeltaTime; t += dt;
                if (flashImg != null) { float fa = 1f - Mathf.Clamp01((t - 0.06f) / 0.34f); flashImg.color = new Color(1f, 1f, 1f, fa * fa); if (fa <= 0f) { Destroy(flash.gameObject); flashImg = null; } }
                if (ring != null) { float rk = Mathf.Clamp01(t / 0.55f); ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, SHOCK_RAYS ? 6.5f : SHOCK_MAX, 1f - Mathf.Pow(1f - rk, 2f)); ring.color = new Color(shockCol.r, shockCol.g, shockCol.b, 1f - rk); ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 90f); if (rk >= 1f) { Destroy(ring.gameObject); ring = null; } }
                float grow = Mathf.Clamp01((t - 0.05f) / 0.22f); float pop = 1f + Mathf.Sin(Mathf.Clamp01(t / 0.34f) * Mathf.PI) * 0.38f; crt.localScale = Vector3.one * pop; _front.rectTransform.localScale = crt.localScale;
                // COINS (11-27 Spencer: "the coin animation is just flat, you could add the rotation to the coins that we already have ... and they
                // should all drop off and clear by the time you choose"): the game's own spinning-coin sheet (Coins/coin3d_spin, 6 x 4 frames),
                // each coin on its own frame; the fountain stops before the last beam lands and what is in the air falls away.
                bool emit = !_skip && t < SPIN_FIRST + 2f * SPIN_GAP - 0.75f;
                coinAcc += dt; while (emit && coinAcc > 0.03f && coinList.Count < 70) { coinAcc -= 0.03f; SpawnCoin(coinList, coinVel, coinFrame); }
                StepCoins(coinList, coinVel, coinFrame, dt, emit);
                bool all = true;
                for (int i = 0; i < 3; i++)
                {
                    _beam[i].sizeDelta = new Vector2(BEAM_W * (done[i] ? 0.8f : 1f + Mathf.Sin(t * 14f + i) * 0.08f), BEAM_LEN * grow);
                    if (done[i]) continue;
                    all = false; phase[i] += speed * dt;
                    for (int k = 0; k < _reel[i].Count; k++)
                    {
                        float span = BEAM_LEN, y = (phase[i] + k * span / _reel[i].Count) % span; var rr = _reel[i][k];
                        if (y < speed * dt * 1.5f) SetReelIcon(rr);
                        rr.anchoredPosition = new Vector2(0f, y); rr.localRotation = Quaternion.Inverse(_beam[i].localRotation);
                        float s = Mathf.Lerp(0.45f, 1.15f, Mathf.Clamp01(y / 700f)); rr.localScale = new Vector3(s, s, 1f); rr.gameObject.SetActive(y < BEAM_LEN * grow);
                    }
                    if (_skip || t >= SPIN_FIRST + i * SPIN_GAP) { done[i] = true; Land(i); }
                }
                if (all) break;
                yield return null;
            }
            // let the last coins fall off the screen before the choice (they drop faster now)
            // 11-27 (Spencer: "shut off the lazer looking rays from the chest once the 3 icons are displayed" - "yes please"): as the last
            // coins fall away the beams narrow and fade out (0.35 s), so the pick is a calm beat - three lit rewards on a dark screen.
            float drain = 0f; const float BEAM_OUT = 0.35f;
            var beamImg = new RawImage[3][]; var beamA = new float[3][]; var beamW = new float[3];
            for (int i = 0; i < 3; i++) { beamImg[i] = _beam[i].GetComponentsInChildren<RawImage>(true); beamA[i] = new float[beamImg[i].Length]; for (int k = 0; k < beamImg[i].Length; k++) beamA[i][k] = beamImg[i][k].color.a; beamW[i] = _beam[i].sizeDelta.x; }
            while ((coinList.Count > 0 && drain < 1.2f) || drain < BEAM_OUT)
            {
                float dt2 = Time.unscaledDeltaTime; drain += dt2; StepCoins(coinList, coinVel, coinFrame, dt2 * 1.6f, false);
                float k2 = Mathf.Clamp01(drain / BEAM_OUT), e2 = 1f - k2 * k2;
                for (int i = 0; i < 3; i++)
                {
                    _beam[i].sizeDelta = new Vector2(beamW[i] * Mathf.Lerp(0.25f, 1f, e2), _beam[i].sizeDelta.y);
                    for (int k = 0; k < beamImg[i].Length; k++) { var c = beamImg[i][k].color; c.a = beamA[i][k] * e2; beamImg[i][k].color = c; }
                }
                yield return null;
            }
            for (int i = 0; i < 3; i++) _beam[i].gameObject.SetActive(false);
            foreach (var c in coinList) if (c != null) Destroy(c.gameObject);
            _stage = 2; _title.text = "Pick One!";
            _glowTarget = 0f; _glowBoost = 0f;   // no chest glow at the pick
            StartCoroutine(ArchTitle());
            _title.transform.SetAsLastSibling();   // 11-27 Spencer: on top of the beams and the rewards' glow (it was drawn under them and washed out)
        }

        // 11-27 (Spencer: "could we give the pick one title a little bit of an arch?"): each letter is lifted along a shallow curve and
        // tilted to follow it, highest in the middle. Re-applied every frame while the title is up (TextMeshPro rebuilds its mesh).
        public static float ARCH_HEIGHT = 20f, ARCH_TILT = 9f;
        private System.Collections.IEnumerator ArchTitle()
        {
            while (Open && _title != null)
            {
                _title.ForceMeshUpdate(); var info = _title.textInfo; int n = info.characterCount;
                if (n > 1)
                {
                    float x0 = info.characterInfo[0].bottomLeft.x, x1 = info.characterInfo[n - 1].topRight.x, half = Mathf.Max(1f, (x1 - x0) * 0.5f), mid = (x0 + x1) * 0.5f;
                    for (int i = 0; i < n; i++)
                    {
                        var ch = info.characterInfo[i]; if (!ch.isVisible) continue;
                        var verts = info.meshInfo[ch.materialReferenceIndex].vertices; int vi = ch.vertexIndex;
                        Vector3 c = (verts[vi] + verts[vi + 2]) * 0.5f; float u = Mathf.Clamp((c.x - mid) / half, -1f, 1f);
                        var m = Matrix4x4.TRS(new Vector3(0f, (1f - u * u) * ARCH_HEIGHT - ARCH_HEIGHT * 0.5f, 0f), Quaternion.Euler(0f, 0f, -u * ARCH_TILT), Vector3.one);
                        for (int k = 0; k < 4; k++) verts[vi + k] = m.MultiplyPoint3x4(verts[vi + k] - c) + c;
                    }
                    for (int mi = 0; mi < info.meshInfo.Length; mi++) { info.meshInfo[mi].mesh.vertices = info.meshInfo[mi].vertices; _title.UpdateGeometry(info.meshInfo[mi].mesh, mi); }
                }
                yield return null;
            }
        }

        /// <summary>12-02: the light inside the open chest. The three sets of licks each breathe on their own beat (never all dark at
        /// once) and stretch a little as they brighten - that flicker is most of the effect; the sheet pulses; the twinkles blink.</summary>
        private System.Collections.IEnumerator InnerGlowLoop()
        {
            float t = 0f;
            while (_inner != null && Open)
            {
                t += Time.unscaledDeltaTime; _innerCg.alpha = Mathf.Clamp01(t / 0.18f);
                for (int k = 0; k < 3; k++)
                {
                    if (_flame[k] == null) continue;
                    float w = 0.5f + 0.5f * Mathf.Sin(t * (8.5f + k * 2.7f) + k * 2.1f);
                    _flame[k].color = new Color(1f, 1f, 1f, 0.30f + 0.70f * w); _flame[k].rectTransform.localScale = new Vector3(1f, 0.85f + 0.35f * w, 1f);
                }
                if (_sheet != null) _sheet.color = new Color(1f, 1f, 1f, 0.88f + 0.12f * Mathf.Sin(t * 5.2f));
                for (int k = 0; k < _twinkle.Count; k++)
                {
                    var st = _twinkle[k]; if (st == null) continue;
                    float b = Mathf.Max(0f, Mathf.Sin(t * (1.9f + (k % 5) * 0.37f) + k * 1.7f)); b *= b;
                    st.color = new Color(1f, 0.87f, 0.55f, b); st.rectTransform.localScale = Vector3.one * (0.5f + 0.6f * b); st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 20f + k * 31f);
                }
                yield return null;
            }
        }
        private System.Collections.IEnumerator ChestGlowLoop()
        {
            var tf = _root.Find("ChestGlow"); if (tf == null) yield break;
            var glow = tf.GetComponent<RawImage>(); var soft = tf.Find("Soft") != null ? tf.Find("Soft").GetComponent<Image>() : null; float a = 0f, boost = 0f;
            var ring = tf.Find("Ring") != null ? tf.Find("Ring").GetComponent<Image>() : null; var heart = tf.Find("Heart") != null ? tf.Find("Heart").GetComponent<Image>() : null;
            while (Open && glow != null && _chest != null)
            {
                float dt = Time.unscaledDeltaTime, w = Time.unscaledTime;
                float tgt = CHEST_GLOW ? _glowTarget : 0f;
                a = Mathf.MoveTowards(a, tgt, dt * (tgt < a ? 12f : 1.6f));   // eases IN as the screen dims; goes OUT inside the white-out (under 0.1 s), so it is gone when the white clears
                if (tgt <= 0f) boost = 0f;
                boost = Mathf.Lerp(boost, CHEST_GLOW ? _glowBoost : 0f, 1f - Mathf.Exp(-dt * 14f));
                float v = Mathf.Clamp01(a + boost), size = Mathf.Max(0.2f, Mathf.Abs(_chest.rectTransform.localScale.y));
                glow.rectTransform.anchoredPosition = _chest.rectTransform.anchoredPosition;
                glow.rectTransform.localScale = Vector3.one * size * (0.92f + 0.10f * boost + Mathf.Sin(w * 2.6f) * 0.03f);
                glow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, w * 16f);
                glow.color = new Color(1f, 0.69f, 0.16f, v * RAYS_ALPHA);
                if (ring != null) ring.color = new Color(1f, 0.81f, 0.27f, v * 0.85f); if (heart != null) heart.color = new Color(1f, 0.99f, 0.90f, v);
                if (soft != null) { soft.color = new Color(1f, 0.50f, 0.04f, v * 0.95f); soft.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -w * 16f); }
                yield return null;
            }
        }

        private static Texture2D s_coinSheet; private const int COIN_COLS = 6, COIN_ROWS = 4;
        private void SpawnCoin(List<RectTransform> list, List<Vector2> vel, List<float> frame)
        {
            if (s_coinSheet == null) s_coinSheet = Resources.Load<Texture2D>("Coins/coin3d_spin");
            float size = Random.Range(40f, 58f);
            var c = Pic("Coin", _coinsBack != null ? _coinsBack : _coins, new Vector2(0.5f, 0.5f), new Vector2(size, size), s_coinSheet != null ? s_coinSheet : s_icons[0], Color.white);
            list.Add(c.rectTransform); vel.Add(new Vector2(Random.Range(-360f, 360f), Random.Range(560f, 1050f))); frame.Add(Random.Range(0f, COIN_COLS * COIN_ROWS));
        }
        private void StepCoins(List<RectTransform> list, List<Vector2> vel, List<float> frame, float dt, bool recycle)
        {
            for (int c = list.Count - 1; c >= 0; c--)
            {
                var rt = list[c]; if (rt == null) { list.RemoveAt(c); vel.RemoveAt(c); frame.RemoveAt(c); continue; }
                var v = vel[c]; v.y -= 1900f * dt; vel[c] = v; rt.anchoredPosition += v * dt;
                if (rt.parent == _coinsBack && (rt.anchoredPosition.y > COIN_CLEAR || v.y <= 0f)) rt.SetParent(_coins, false);   // out of the chest: in front of it from here on
                frame[c] = (frame[c] + 26f * dt) % (COIN_COLS * COIN_ROWS);   // the spin
                if (s_coinSheet != null) { int f = (int)frame[c], col = f % COIN_COLS, row = f / COIN_COLS; rt.GetComponent<RawImage>().uvRect = new Rect(col / (float)COIN_COLS, 1f - (row + 1) / (float)COIN_ROWS, 1f / COIN_COLS, 1f / COIN_ROWS); }
                if (rt.anchoredPosition.y < -430f)
                {
                    if (recycle) { if (_coinsBack != null) rt.SetParent(_coinsBack, false); rt.anchoredPosition = Vector2.zero; vel[c] = new Vector2(Random.Range(-360f, 360f), Random.Range(560f, 1050f)); }
                    else { Destroy(rt.gameObject); list.RemoveAt(c); vel.RemoveAt(c); frame.RemoveAt(c); }
                }
            }
        }

        private static Texture2D s_capTex;
        /// <summary>A solid pill (two half-discs and a bar) - the tier ribbon's plate.</summary>
        private void Pill(RectTransform parent, Vector2 anchor, Vector2 size, Color c)
        {
            float r = size.y;
            Pic("PillL", parent, anchor, new Vector2(r, r), s_discTex, c).rectTransform.anchoredPosition = new Vector2(-(size.x - r) * 0.5f, 0f);
            Pic("PillR", parent, anchor, new Vector2(r, r), s_discTex, c).rectTransform.anchoredPosition = new Vector2((size.x - r) * 0.5f, 0f);
            if (s_capTex == null) s_capTex = Tex(4, 4, (u, v) => Color.white);
            Pic("PillM", parent, anchor, new Vector2(size.x - r, r * 0.93f), s_capTex, c);
        }
        private static string TitleCase(string s) => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());
        private void SetReelIcon(RectTransform rr)
        {
            var ri = rr.GetComponent<RawImage>(); int pick = Random.Range(0, 4);
            pick = Random.Range(0, 8); ri.texture = s_icons[pick] ?? s_icons[0]; ri.color = Color.white;   // coin, rocket, moves, bomb or a booster
        }

        private void Land(int i)
        {
            foreach (var rr in _reel[i]) rr.gameObject.SetActive(false);
            var r = _rolled[i]; Color tc = TIER_BG[r.tier]; string[] names = { "BtnClaimA", "BtnClaimB", "BtnClaimC" };
            var node = Node(names[i], _root, new Vector2(0.5f, MOUTH_Y), new Vector2(176f, 250f), new Vector2(0.5f, 0.5f)); node.anchoredPosition = BeamTip(i) + new Vector2(0f, i == 1 ? 70f : 0f);
            var hit = node.gameObject.AddComponent<Image>(); hit.color = new Color(1f, 1f, 1f, 0f);
            int idx = i; var btn = node.gameObject.AddComponent<Button>(); btn.transition = Selectable.Transition.None; btn.onClick.AddListener(() => { if (_stage == 2) Pick(idx); });
            // 11-27 (Spencer: "instead of the white circles could you use the gold rimmed circles that the boosters use coloured
            // differently and ... the number hangs like a badge below the icon"): the booster bar's gold-rimmed button as the plate
            // (UI/Chest/slot_common blue / slot_rare purple / slot_epic orange), the reward's icon on it, and its AMOUNT on a red badge
            // hanging off the bottom of the rim - the same layout as the booster counts. No text label.
            // 11-27 (Spencer, with a Royal Match card-pack screenshot: "make the glow around the objects more like the glow we are using for
            // the boosters so it matches the look of our game"): the booster reveal card's glow - ProgressComet's soft ADDITIVE warm-gold
            // halo (MechanicSplash uses it behind a new power-up), with the game's soft ray texture (Particles/vfx_rays) turning slowly
            // inside it. Gold for every tier; rare / epic are bigger and brighter (the plate carries the tier colour).
            float burst = (r.tier == 0 ? 330f : r.tier == 1 ? 400f : 470f) * REWARD_GLOW_SIZE;
            // 12-02 (Spencer, after the chest's inner glow went in: "is it possible for the glow around the icons during the pick one to match
            // the colours of the inner glow look on the chest with the hotter center and colour" -> mock Screenshots/reward_glow_MOCK.png,
            // then "take the same idea with cyan and the other colour"): every tier is now a deep-coloured body with a lighter ring and
            // a WHITE-HOT heart behind the icon, like the chest's mouth. Common = the lid's orange, rare = cyan, epic = a hotter red-orange.
            Color gBody = r.tier == 0 ? new Color(1f, 0.50f, 0.04f, 0.95f) : r.tier == 1 ? new Color(0.08f, 0.70f, 1f, 0.95f) : new Color(1f, 0.30f, 0.05f, 1f);
            Color gRing = r.tier == 0 ? new Color(1f, 0.81f, 0.27f, 0.85f) : r.tier == 1 ? new Color(0.55f, 0.97f, 1f, 0.85f) : new Color(1f, 0.70f, 0.20f, 0.9f);
            Color gRays = r.tier == 0 ? new Color(1f, 0.69f, 0.16f, 1f) : r.tier == 1 ? new Color(0.45f, 0.93f, 1f, 1f) : new Color(1f, 0.56f, 0.12f, 1f);
            var halo = ProgressComet.AddFx(_glowLayer, ProgressComet.GlowSprite, gBody, burst);   // rare = CYAN (11-27 Spencer: "maybe try cyan?") - violet vanished into the violet beams
            halo.raycastTarget = false; halo.rectTransform.anchorMin = halo.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); halo.rectTransform.anchoredPosition = node.anchoredPosition + new Vector2(0f, 15f); halo.rectTransform.sizeDelta = new Vector2(burst, burst);
            for (int g = 0; g < 2; g++)   // the ring, then the heart: children of the halo, so they grow and breathe with it (LandPop)
            {
                var hot = ProgressComet.AddFx(halo.rectTransform, ProgressComet.GlowSprite, g == 0 ? gRing : new Color(1f, 0.99f, 0.90f, 1f), burst * (g == 0 ? HOT_RING : HOT_HEART)); hot.name = g == 0 ? "Ring" : "Heart"; hot.raycastTarget = false;
                hot.rectTransform.anchorMin = hot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); hot.rectTransform.anchoredPosition = Vector2.zero;
            }
            var b = Pic("Rays", _glowLayer, new Vector2(0.5f, 0.5f), new Vector2(burst * RAYS_SIZE, burst * RAYS_SIZE), Resources.Load<Texture2D>("UI/Chest/glow_rays_soft") ?? Resources.Load<Texture2D>("UI/Chest/glow_rays") ?? Resources.Load<Texture2D>("Particles/vfx_rays") ?? s_burstTex,   // 11-27 Spencer picked "12 tightened": vfx_rays_2 with a radial falloff baked in (UI/Chest/glow_rays)
                new Color(gRays.r, gRays.g, gRays.b, RAYS_ALPHA));
            b.rectTransform.anchoredPosition = node.anchoredPosition + new Vector2(0f, 15f);
            if (halo.material != null) b.material = halo.material;   // the same additive material
            // 11-27 (Spencer, with a Royal Match reward screenshot: "by the badges with the number on the icon i mean this kind of idea";
            // "we probably dont even need the circles at all"): NO plate, no badge. The reward's own icon, large, on the glow, with its
            // amount in the game's chunky cream number overlapping the icon's lower-right corner. Rare / epic show in the glow (bigger,
            // brighter, tinted) and a small tag underneath.
            var icon = r.kind == Kind.Moves ? Resources.Load<Texture2D>("UI/Chest/moves") : IconFor(r);   // 11-27 Spencer's swap-tiles art = the Moves icon
            // 11-27 (Spencer's screenshot: "the bomb is much bigger than the other icons"; the hammer's "1" floated away from it): every
            // icon is sized by its ART, not its canvas - the art's larger side is always ICON_ART px - and the number sits on the art's
            // own lower-right corner. Fractions measured from the files (content width, height as a share of the canvas).
            float cw = 0.92f, ch = 0.93f, fudge = 1f;
            if (icon != null)
            {
                string n = icon.name;
                if (n == "moves") { cw = 0.94f; ch = 0.94f; }
                else if (n == "special_disco") { cw = 0.80f; ch = 0.84f; }
                else if (n == "special_rocket") { cw = 0.59f; ch = 0.86f; } else if (n == "special_bomb") { cw = 0.92f; ch = 0.94f; fudge = 0.88f; }   // the bomb drew ~14% large on his screen
                else if (n == "1hammer") { cw = 0.75f; ch = 0.98f; } else if (n == "2glove") { cw = 0.88f; ch = 0.98f; } else if (n == "1axe") { cw = 0.86f; ch = 0.91f; }
                else if (n == "2spyglass") { cw = 0.92f; ch = 0.83f; } else if (n == "1goldlightning") { cw = 0.72f; ch = 0.98f; }
            }
            const float ICON_ART = 136f; float isz = ICON_ART / Mathf.Max(cw, ch) * fudge;
            if (icon != null) Pic("Icon", node, new Vector2(0.5f, 0.56f), new Vector2(isz, isz), icon, Color.white);
            else Txt("Moves", node, new Vector2(0.5f, 0.60f), new Vector2(170f, 50f), "Moves", 38, Color.white);
            // 11-27 (Spencer's screenshot: the "100" was hidden behind the next reward's icon - "these numbers should be higher in sorting
            // order than the icons"): every number lives in one layer drawn after ALL the rewards (and the title after that).
            if (_numLayer == null) _numLayer = Node("RewardNumbers", _root, new Vector2(0.5f, MOUTH_Y), Vector2.zero, new Vector2(0.5f, 0.5f));
            _numLayer.SetAsLastSibling();
            var cnt = Txt("Count", _numLayer, new Vector2(0.5f, 0.5f), new Vector2(140f, 60f), (r.kind == Kind.Moves ? "+" : "") + r.amount, r.amount >= 100 ? 44 : 52, Color.white);
            cnt.rectTransform.anchoredPosition = node.anchoredPosition + new Vector2(0f, 15f) + (icon != null ? new Vector2(isz * cw * 0.5f - 14f, -isz * ch * 0.5f + 20f) : new Vector2(0f, -44f));
            if (TIER_TAGS && r.tier > 0)
            {   // 11-27 (Spencer, from his screenshot: "you cant really see the rare and epic tags cause of the colours. they dont stand out"):
                // a solid ribbon - a pill with a dark rim and a strong fill (rare = deep violet, epic = hot orange) and white lettering,
                // tucked close under the icon - so it reads on any glow or beam.
                // 11-27 Spencer: "use the same art pill box we use for the tutorial blurbs ... just with the center coloured different" -
                // UI/Chest/tag_rare / tag_epic = UI/Panel/tut_bubble with its cream face recoloured (violet / orange), gold rim kept.
                Pic("TagPlate", node, new Vector2(0.5f, 0.02f), new Vector2(150f, 75f), Resources.Load<Texture2D>(r.tier == 1 ? "UI/Chest/tag_rare" : "UI/Chest/tag_epic"), Color.white);
                var tg = Txt("Tier", node, new Vector2(0.5f, 0.026f), new Vector2(120f, 30f), r.tier == 1 ? "RARE" : "EPIC", 20, Color.white);   // 11-27: below the icon with a clear gap (it was cutting off the booster art) tg.characterSpacing = 4f;
            }
            _landed[i] = node.gameObject; StartCoroutine(LandPop(node, b.rectTransform, halo.rectTransform, cnt.rectTransform, r.tier));
            if (_title != null) _title.transform.SetAsLastSibling();   // the title stays above every landed reward
            GameAudio.Instance?.PlayCoinLand(); if (r.tier > 0) { HapticsManager.Medium(); if (r.tier == 2) WordDropFX.Instance?.PlayScreenFlash(2); }
        }

        // 11-27 (Spencer: the halo "does not look like it scales up with the icons out of nowhere"): everything grows from NOTHING
        // together - the glow blooms first and a touch bigger (so the light seems to throw the icon out), the icon follows with a
        // springy overshoot, the number pops in last. Then the idle: rays turn slowly, the glow breathes, the icon pulses at the pick.
        private System.Collections.IEnumerator LandPop(RectTransform node, RectTransform burst, RectTransform halo, RectTransform num, int tier)
        {
            float t = 0f; const float D = 0.42f; float over = 0.22f + 0.08f * tier;
            float Spring(float k) => k <= 0f ? 0f : k >= 1f ? 1f : 1f + over * Mathf.Sin(k * Mathf.PI) * (1f - k) * 2.2f - Mathf.Pow(1f - k, 3f);   // 0 -> overshoot -> 1
            node.localScale = Vector3.zero; if (burst != null) burst.localScale = Vector3.zero; if (halo != null) halo.localScale = Vector3.zero; if (num != null) num.localScale = Vector3.zero;
            while (t < D && node != null)
            {
                t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / D);
                float g = Spring(Mathf.Clamp01(k / 0.75f)) * (1f + 0.25f * Mathf.Sin(Mathf.Clamp01(k / 0.75f) * Mathf.PI));   // the glow: first, and it swells past its size
                if (halo != null) halo.localScale = Vector3.one * g; if (burst != null) { burst.localScale = Vector3.one * g; burst.localRotation = Quaternion.Euler(0f, 0f, k * 60f); }
                node.localScale = Vector3.one * Spring(Mathf.Clamp01((k - 0.12f) / 0.88f));
                if (num != null) num.localScale = Vector3.one * Spring(Mathf.Clamp01((k - 0.40f) / 0.60f));
                yield return null;
            }
            if (num != null) num.localScale = Vector3.one;
            while (node != null && Open)
            {
                float w = Time.unscaledTime;
                if (burst != null) { burst.localRotation = Quaternion.Euler(0f, 0f, w * (14f + tier * 8f)); burst.localScale = Vector3.one * (1f + Mathf.Sin(w * 3f) * 0.05f); }
                if (halo != null) halo.localScale = Vector3.one * (1f + Mathf.Sin(w * 2.2f) * 0.04f);
                node.localScale = Vector3.one * (1f + (_stage == 2 ? Mathf.Sin(w * 4f) * 0.04f : 0f));
                yield return null;
            }
        }

        // ── THE CLAIM (11-27 Spencer: "when you click one of the items for your reward can it fly and hit whatever you added with some
        // kind of particle animation when it hits wherever it is in the HUD and then update the number to show what you have won?").
        // The event fades away and the picked reward FLIES to where it belongs: moves -> the MOVES box, a booster -> its slot in the
        // booster bar, power-ups -> the board squares they land on, coins -> a coin purse that drops in under the HUD (a level has
        // no coin counter on screen). On landing: a burst of sparkles and a ring, the target jolts, a "+N" floats up and the number
        // changes there and then. The board stays frozen until it is over (about 1.3 s).
        private const float PURSE_Y = 245f;   // the coin purse hangs this far below the top of the screen: clear of the HUD bar (178 sat on the Goals box)
        private void Pick(int i)
        {
            if (!Open || _stage != 2) return;
            _stage = 3; var r = _rolled[i];
            WDLog.Log($"[Chest] picked {r.title}");
            StopAllCoroutines(); s_purseBusy = false; { var stray = transform.Find("CoinPurseCanvas"); if (stray != null) Destroy(stray.gameObject); }   // 12-02: a coin purse cut off by the chest event
            StartCoroutine(Claim(r, i));
        }

        private static Vector2 ScreenOf(RectTransform rt)
        {
            var cv = rt.GetComponentInParent<Canvas>(); cv = cv != null ? cv.rootCanvas : null;
            Camera cam = cv == null || cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : (cv.worldCamera != null ? cv.worldCamera : Camera.main);
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }
        private static Vector2 ToLocal(RectTransform root, Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var l); return l; }

        private System.Collections.IEnumerator Claim(Reward r, int i)
        {
            var node = _landed[i] != null ? _landed[i].GetComponent<RectTransform>() : null;
            Vector2 startScreen = node != null ? RectTransformUtility.WorldToScreenPoint(null, node.TransformPoint(new Vector3(0f, 15f, 0f))) : new Vector2(Screen.width * 0.5f, Screen.height * 0.6f);
            // a canvas of its own, above the event, so the flight survives the event fading out
            var cgo = new GameObject("ChestFlyCanvas"); cgo.transform.SetParent(transform, false);
            var cv = cgo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 151;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(540f, 960f); sc.matchWidthOrHeight = 0.5f;
            var fr = cgo.GetComponent<RectTransform>();
            yield return null; Canvas.ForceUpdateCanvases();
            if (node != null) node.gameObject.SetActive(false);
            var cg = _root.gameObject.GetComponent<CanvasGroup>(); if (cg == null) cg = _root.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = true;   // still swallows taps while it fades

            // ── where it goes, and what happens there ──
            var targets = new List<Vector2>(); RectTransform jolt = null; System.Action<int, int> onLand = null; string plus = "+" + r.amount;
            Texture2D icon = r.kind == Kind.Moves ? Resources.Load<Texture2D>("UI/Chest/moves") : IconFor(r);
            RectTransform purse = null; TMPro.TextMeshProUGUI purseNum = null; int coinsShown = 0; float purseY = PURSE_Y; Vector2? plusAt = null;
            switch (r.kind)
            {
                case Kind.Moves:
                {
                    var mp = HUDManager.Instance != null ? HUDManager.Instance.MovesPanelRT : null; jolt = mp;
                    targets.Add(mp != null ? ToLocal(fr, ScreenOf(mp)) : new Vector2(fr.rect.width * 0.36f, fr.rect.height * 0.42f));
                    onLand = (k, n) => { SurvivalManager.Instance?.GrantBonusMoves(r.amount, "chest"); HUDManager.Instance?.PlayMovesGained(r.amount); };   // the readout only counts down unless told a gain landed (the gold-letter path)
                    break;
                }
                case Kind.Booster:
                {
                    var slot = BoosterHUDSlot.Instance != null ? BoosterHUDSlot.Instance.SlotRect(r.id) : null; jolt = slot;
                    targets.Add(slot != null ? ToLocal(fr, ScreenOf(slot)) : new Vector2(0f, -fr.rect.height * 0.44f));
                    onLand = (k, n) => BoosterManager.Instance?.AddCharges(r.id, r.amount);
                    break;
                }
                case Kind.PowerUps:   // into the pre-level stock: a plate drops in with that power-up and how many you hold, and counts up
                {
                    int pi = int.TryParse(r.id, out int pv) ? pv : 0, had = PreBoosters.Count(pi);
                    PreBoosters.Add(pi, r.amount);
                    // 12-02 (Spencer picked a bomb: "a panel with coin total came down and it hit that" -> "a clearer plate", mock
                    // Screenshots/bomb_plate_MOCK.png approved): a BIG power-up overlapping the plate's left end, the count as "x2", and
                    // a caption pill hanging clear below. Centred on the plate's purple FACE, not its picture: tag_rare.png (512x256)
                    // shows x 74-436 with the face centred at y 120 (the lip + shadow push it 8 px above the middle); the bomb's body is
                    // rows 120-458 of 515 (the fuse sits above), so its picture goes 5 units low to centre the body.
                    purseY = PURSE_Y - 14f;
                    purse = Node("Stock", fr, new Vector2(0.5f, 1f), new Vector2(250f, 112f), new Vector2(0.5f, 0.5f)); purse.anchoredPosition = new Vector2(0f, 90f);
                    {   // the caption pill: gold rim, purple fill, 7 units clear of the plate's shadow
                        var rim = Node("Caption", purse, new Vector2(0.5f, 0.5f), new Vector2(200f, 34f), new Vector2(0.5f, 0.5f)); rim.anchoredPosition = new Vector2(0f, -59f);
                        var ri = rim.gameObject.AddComponent<Image>(); ri.sprite = MenuUI.GetRoundedRectSprite(17); ri.type = Image.Type.Sliced; ri.color = new Color32(0xF6, 0xBE, 0x3C, 0xFF); ri.raycastTarget = false;
                        var fill = Node("Fill", rim, new Vector2(0.5f, 0.5f), new Vector2(195f, 29f), new Vector2(0.5f, 0.5f));
                        var fi = fill.gameObject.AddComponent<Image>(); fi.sprite = MenuUI.GetRoundedRectSprite(14); fi.type = Image.Type.Sliced; fi.color = new Color32(0x3A, 0x20, 0x80, 0xFF); fi.raycastTarget = false;
                        Txt("Line", rim, new Vector2(0.5f, 0.5f), new Vector2(196f, 30f), "Saved for your next level", 15, Color.white);
                    }
                    Pic("Plate", purse, new Vector2(0.5f, 0.5f), new Vector2(250f, 112f), Resources.Load<Texture2D>("UI/Chest/tag_rare"), Color.white);
                    bool bombArt = r.icon == "special_bomb";
                    // 12-02 (seen in his recording: the rocket sat small on the plate - only the bomb's art had been measured). Each icon is
                    // sized by its ART: the rocket's picture is a slim 298 x 436 of 512, the orb's 409 x 425, the bomb's 470 x 481 of 515.
                    float isz2 = r.icon == "special_rocket" ? 117f : r.icon == "special_disco" ? 96f : 84f;
                    Pic("Icon", purse, new Vector2(0.5f, 0.5f), new Vector2(isz2, isz2), icon, Color.white).rectTransform.anchoredPosition = new Vector2(-60.6f, bombArt ? 8.6f : 3.5f);
                    plusAt = new Vector2(122f, fr.rect.height * 0.5f - purseY - 30f);   // the "+1" rises beside the plate's right end, clear of the owl ring (it was over the icon, at the left end)
                    purseNum = Txt("Total", purse, new Vector2(0.5f, 0.5f), new Vector2(110f, 56f), "\u00D7" + had, 44, Color.white); purseNum.rectTransform.anchoredPosition = new Vector2(29.8f, 3.5f);
                    jolt = purse; targets.Add(new Vector2(-60.6f, fr.rect.height * 0.5f - purseY + 3.5f));
                    onLand = (k, n) => { if (purseNum != null) purseNum.text = "\u00D7" + (had + r.amount); };
                    break;
                }
                default:   // coins: a purse drops in just under the HUD and counts up as they land
                {
                    coinsShown = CoinWallet.Balance;
                    CoinWallet.Add(r.amount); SurvivalManager.PendingBonusCoins += r.amount; LevelMapPanel.Instance?.AddPendingCoinReward(r.amount);
                    purse = Node("Purse", fr, new Vector2(0.5f, 1f), new Vector2(230f, 115f), new Vector2(0.5f, 0.5f)); purse.anchoredPosition = new Vector2(0f, 90f);
                    Pic("Plate", purse, new Vector2(0.5f, 0.5f), new Vector2(230f, 115f), Resources.Load<Texture2D>("UI/Chest/tag_rare"), Color.white);
                    Pic("Coin", purse, new Vector2(0.27f, 0.5f), new Vector2(56f, 56f), s_icons[0], Color.white);
                    purseNum = Txt("Total", purse, new Vector2(0.60f, 0.5f), new Vector2(120f, 44f), coinsShown.ToString("N0"), 30, Color.white);
                    jolt = purse; int flyers = 6;
                    for (int k = 0; k < flyers; k++) targets.Add(new Vector2(-34f, fr.rect.height * 0.5f - PURSE_Y));   // the purse's coin, once it has dropped in
                    int from = coinsShown, to = coinsShown + r.amount;
                    onLand = (k, n) => { if (purseNum != null) purseNum.text = Mathf.RoundToInt(Mathf.Lerp(from, to, (k + 1f) / n)).ToString("N0"); };
                    break;
                }
            }

            // ── the event fades out (the HUD and the board come back), the purse drops in, the reward flies ──
            Vector2 start = ToLocal(fr, startScreen); int nFly = targets.Count, landed = 0; float isz = 130f;
            for (int k = 0; k < nFly; k++)
            {
                var img = Pic("Fly" + k, fr, new Vector2(0.5f, 0.5f), new Vector2(isz, isz), icon != null ? icon : s_icons[0], Color.white);
                img.rectTransform.anchoredPosition = start; if (k > 0) img.color = new Color(1f, 1f, 1f, 0f);
                int kk = k; StartCoroutine(Fly(fr, img, start, targets[k], 0.08f + k * (r.kind == Kind.Coins ? 0.07f : 0.12f), r.tier, () =>
                {
                    landed++; onLand?.Invoke(kk, nFly);
                    if (jolt != null) StartCoroutine(Jolt(jolt));
                    if (plus != null && kk == nFly - 1) StartCoroutine(FloatText(fr, plusAt ?? (targets[kk] + new Vector2(0f, 34f)), plus));
                    GameAudio.Instance?.PlayCoinLand(); if (kk == 0) HapticsManager.Medium();
                }));
            }
            float t = 0f;
            while (t < 0.3f) { t += Time.unscaledDeltaTime; float k2 = Mathf.Clamp01(t / 0.3f); cg.alpha = 1f - k2; if (purse != null) purse.anchoredPosition = new Vector2(0f, Mathf.Lerp(90f, -purseY, 1f - Mathf.Pow(1f - k2, 3f))); yield return null; }
            cg.alpha = 0f;
            float guard = 0f; while (landed < nFly && guard < 3f) { guard += Time.unscaledDeltaTime; yield return null; }
            float hold = 0f; while (hold < 0.55f) { hold += Time.unscaledDeltaTime; yield return null; }
            if (purse != null) { t = 0f; while (t < 0.25f) { t += Time.unscaledDeltaTime; float k2 = Mathf.Clamp01(t / 0.25f); purse.anchoredPosition = new Vector2(0f, Mathf.Lerp(-purseY, 90f, k2 * k2)); yield return null; } }
            Open = false; cg.alpha = 1f; _canvas.gameObject.SetActive(false); Destroy(cgo);
        }

        // 12-02 THE COIN PURSE, OUTSIDE THE CHEST (Spencer on the smashed piggy bank: "maybe that pill shaped bar should come to accept
        // the coins just like after the treasure chest ... rather than it just landing on the HUD. at least then it matches our
        // convention"): the same plate the chest's coin prize uses drops in under the HUD, the coins fly from the board into it, the
        // total counts up, it lifts away. The caller has ALREADY paid the coins; `total` is the balance to finish on.
        private static bool s_purseBusy;
        public static void CoinPurse(Vector3 world, int amount)
        {
            if (amount <= 0 || Camera.main == null) return;
            if (s_inst == null) Boot();
            if (s_inst == null || Open) return;   // the chest event owns the screen - the coins are paid either way
            s_inst.StartCoroutine(s_inst.PurseRoutine(Camera.main.WorldToScreenPoint(world), amount, CoinWallet.Balance));
        }
        private System.Collections.IEnumerator PurseRoutine(Vector2 fromScreen, int amount, int total)
        {
            float waited = 0f; while (s_purseBusy && waited < 4f) { waited += Time.unscaledDeltaTime; yield return null; }   // two pigs at once: one purse after the other
            s_purseBusy = true; LoadArt();
            var cgo = new GameObject("CoinPurseCanvas"); cgo.transform.SetParent(transform, false);
            var cv = cgo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 149;   // under the chest event (150)
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(540f, 960f); sc.matchWidthOrHeight = 0.5f;
            var fr = cgo.GetComponent<RectTransform>();
            yield return null; Canvas.ForceUpdateCanvases();
            int from = total - amount;
            var purse = Node("Purse", fr, new Vector2(0.5f, 1f), new Vector2(230f, 115f), new Vector2(0.5f, 0.5f)); purse.anchoredPosition = new Vector2(0f, 90f);
            Pic("Plate", purse, new Vector2(0.5f, 0.5f), new Vector2(230f, 115f), Resources.Load<Texture2D>("UI/Chest/tag_rare"), Color.white);
            Pic("Coin", purse, new Vector2(0.27f, 0.5f), new Vector2(56f, 56f), s_icons[0], Color.white);
            var num = Txt("Total", purse, new Vector2(0.60f, 0.5f), new Vector2(120f, 44f), from.ToString("N0"), 30, Color.white);
            Vector2 start = ToLocal(fr, fromScreen), target = new Vector2(-34f, fr.rect.height * 0.5f - PURSE_Y);
            int flyers = Mathf.Clamp(amount / 2, 3, 6), landed = 0;
            for (int k = 0; k < flyers; k++)
            {
                var img = Pic("Fly" + k, fr, new Vector2(0.5f, 0.5f), new Vector2(74f, 74f), s_icons[0], Color.white);
                img.rectTransform.anchoredPosition = start + new Vector2(Random.Range(-22f, 22f), Random.Range(-14f, 14f)); img.color = new Color(1f, 1f, 1f, 0f);
                int kk = k; Vector2 st = img.rectTransform.anchoredPosition;
                StartCoroutine(Fly(fr, img, st, target, 0.22f + k * 0.07f, 0, () =>
                {
                    landed++; if (num != null) num.text = Mathf.RoundToInt(Mathf.Lerp(from, total, landed / (float)flyers)).ToString("N0");
                    if (purse != null) StartCoroutine(Jolt(purse));
                    if (kk == flyers - 1) StartCoroutine(FloatText(fr, target + new Vector2(0f, 34f), "+" + amount));
                    GameAudio.Instance?.PlayCoinLand();
                }));
            }
            float t = 0f;
            while (t < 0.3f) { t += Time.unscaledDeltaTime; float k2 = Mathf.Clamp01(t / 0.3f); if (purse != null) purse.anchoredPosition = new Vector2(0f, Mathf.Lerp(90f, -PURSE_Y, 1f - Mathf.Pow(1f - k2, 3f))); yield return null; }
            float guard = 0f; while (landed < flyers && guard < 3f) { guard += Time.unscaledDeltaTime; yield return null; }
            float hold = 0f; while (hold < 0.7f) { hold += Time.unscaledDeltaTime; yield return null; }
            t = 0f; while (t < 0.25f) { t += Time.unscaledDeltaTime; float k2 = Mathf.Clamp01(t / 0.25f); if (purse != null) purse.anchoredPosition = new Vector2(0f, Mathf.Lerp(-PURSE_Y, 90f, k2 * k2)); yield return null; }
            Destroy(cgo); s_purseBusy = false;
        }

        private System.Collections.IEnumerator Fly(RectTransform layer, RawImage img, Vector2 from, Vector2 to, float delay, int tier, System.Action land)
        {
            var rt = img.rectTransform; float d = 0f; while (d < delay) { d += Time.unscaledDeltaTime; yield return null; }
            img.color = Color.white;
            Vector2 dir = to - from; Vector2 side = new Vector2(-dir.y, dir.x).normalized * Mathf.Min(170f, dir.magnitude * 0.35f) * (from.x <= to.x ? 1f : -1f); Vector2 ctrl = (from + to) * 0.5f + side;
            const float D = 0.5f; float t = 0f; float trail = 0f;
            while (t < D)
            {
                t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / D), e = k * k * (3f - 2f * k), u = 1f - e;
                rt.anchoredPosition = u * u * from + 2f * u * e * ctrl + e * e * to;
                float s = Mathf.Lerp(1f, 0.5f, e) + Mathf.Sin(k * Mathf.PI) * 0.22f; rt.localScale = new Vector3(s, s, 1f); rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI) * -18f);
                trail += Time.unscaledDeltaTime; if (trail > 0.035f) { trail = 0f; ProgressComet.Sparkle(layer, rt.position, 22f, new Color(1f, 0.9f, 0.55f, 0.9f), new Vector3(Random.Range(-30f, 30f), Random.Range(-30f, 30f), 0f), 0.35f); }
                yield return null;
            }
            Vector3 at = rt.position; Destroy(img.gameObject);
            // the hit: a ring that snaps out and a spray of sparkles
            Color col = tier == 1 ? new Color(0.55f, 0.95f, 1f, 1f) : tier == 2 ? new Color(1f, 0.7f, 0.3f, 1f) : new Color(1f, 0.88f, 0.5f, 1f);
            for (int n = 0; n < 14; n++) { float a = n / 14f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f), sp = Random.Range(140f, 300f) * layer.lossyScale.x; ProgressComet.Sparkle(layer, at, Random.Range(22f, 40f), n % 3 == 0 ? Color.white : col, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * sp, Random.Range(0.4f, 0.65f)); }
            var ring = Pic("HitRing", layer, new Vector2(0.5f, 0.5f), new Vector2(120f, 120f), Resources.Load<Texture2D>("UI/Chest/glow_rays") ?? s_burstTex, col); ring.rectTransform.position = at;
            { var probe = ProgressComet.AddFx(layer, ProgressComet.GlowSprite, Color.clear, 4f); if (probe.material != null) ring.material = probe.material; Destroy(probe.gameObject); }
            land?.Invoke();
            float h = 0f; while (h < 0.32f && ring != null) { h += Time.unscaledDeltaTime; float k = Mathf.Clamp01(h / 0.32f); ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 2.6f, 1f - (1f - k) * (1f - k)); ring.color = new Color(col.r, col.g, col.b, 1f - k); yield return null; }
            if (ring != null) Destroy(ring.gameObject);
        }

        private System.Collections.IEnumerator Jolt(RectTransform rt)
        {
            if (rt == null) yield break; Vector3 b = Vector3.one; float t = 0f;   // HUD pieces rest at scale 1
            while (t < 0.3f && rt != null) { t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / 0.3f); rt.localScale = b * (1f + Mathf.Sin(k * Mathf.PI * 3f) * 0.16f * (1f - k)); yield return null; }
            if (rt != null) rt.localScale = b;
        }

        private System.Collections.IEnumerator FloatText(RectTransform layer, Vector2 at, string s)
        {
            var tx = Txt("Plus", layer, new Vector2(0.5f, 0.5f), new Vector2(160f, 50f), s, 40, Color.white); tx.rectTransform.anchoredPosition = at; float t = 0f;
            while (t < 0.8f && tx != null) { t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / 0.8f); tx.rectTransform.anchoredPosition = at + new Vector2(0f, 60f * (1f - (1f - k) * (1f - k))); tx.rectTransform.localScale = Vector3.one * (k < 0.2f ? Mathf.Lerp(0.4f, 1.15f, k / 0.2f) : 1.15f - 0.15f * k); tx.alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f; yield return null; }
            if (tx != null) Destroy(tx.gameObject);
        }

    }
}
