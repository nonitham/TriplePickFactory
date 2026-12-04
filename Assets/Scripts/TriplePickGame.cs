using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>
    /// Triple Pick Factory game logic. All UI lives in the scene and is assigned in the Inspector.
    /// Use Tools → Triple Pick Factory → Build Scene UI to create a ready-wired layout, then edit it freely.
    /// </summary>
    public class TriplePickGame : MonoBehaviour
    {
        [Header("Items")]
        [Tooltip("Prefab with an ItemView component. Spawned into Items Root.")]
        public ItemView itemPrefab;
        [Tooltip("Item pictures. Each level picks random types from this list.")]
        public Sprite[] itemSprites;

        [Header("HUD")]
        public Text levelText;
        public Text leftText;
        public Text scoreText;
        public Button restartButton;
        [Tooltip("Colour of the small 'left' / 'pts' labels.")]
        public Color smallLabelColor = new Color32(0x3f, 0x55, 0x74, 0xff);
        public int smallLabelSize = 16;

        [Header("Board")]
        [Tooltip("Items are placed inside this rect (top-left origin). Usually a stretched child of the board.")]
        public RectTransform itemsRoot;
        [Tooltip("Inactive Text used as a template for 'Level 2' and 'Combo' banners.")]
        public Text bannerTemplate;
        public float minItemSize = 42f;
        public float maxItemSize = 92f;

        [Header("Tray")]
        [Tooltip("Slots, left to right. The number of slots here is the tray size.")]
        public TraySlot[] slots;
        [Tooltip("Moved left/right when the tray shakes.")]
        public RectTransform trayShakeTarget;
        public Image trayImage;
        public Shadow trayShadow;
        public Color trayWarnColor = new Color32(0xff, 0x8a, 0x5c, 0xff);
        public Color trayWarnShadowColor = new Color32(0xc4, 0x51, 0x2a, 0xff);

        [Header("Boosters")]
        public BoosterButton undoButton;
        public BoosterButton shuffleButton;
        public BoosterButton hintButton;

        [Header("Effects")]
        [Tooltip("Full-screen rect above the board and tray. Flyers, sparks and +points go here.")]
        public RectTransform fxRoot;
        [Tooltip("Inactive Image template for the item flying to the tray.")]
        public Image flyerTemplate;
        [Tooltip("Inactive Image template for match sparks.")]
        public Image sparkTemplate;
        [Tooltip("Inactive Text template for '+30' score pops.")]
        public Text plusTemplate;
        public Color[] sparkColors =
        {
            new Color32(0xff, 0x4f, 0x8b, 0xff), new Color32(0xff, 0xc8, 0x3d, 0xff),
            new Color32(0x2f, 0xbf, 0x71, 0xff), new Color32(0x4f, 0xb3, 0xff, 0xff), Color.white
        };

        [Header("Overlay")]
        public OverlayPanel overlay;
        public Sprite introIcon;
        public Sprite winIcon;
        public Sprite loseIcon;

        [Header("Rules")]
        public int startUndo = 3;
        public int startShuffle = 2;
        public int startHint = 3;
        public float comboWindowSeconds = 4.5f;
        public float flySeconds = 0.38f;

        const string BestKey = "tpf-best";

        // ------------------------------------------------------------------ state
        class Item
        {
            public int id, type, z;
            public float fx, fy, rot;
            public ItemView view;
        }

        class SlotEntry
        {
            public int id, type;
            public float fx, fy, rot;
            public bool arriving, pending, justLanded;
        }

        class State
        {
            public int level, score, levelStartScore;
            public List<Item> items = new List<Item>();
            public List<SlotEntry> slots = new List<SlotEntry>();
            public List<int> history = new List<int>();
            public int undo, shuffle, hint, combo, zTop, total;
            public float lastMatch = -999f, size;
            public bool over;
        }

        State S;
        int nextId = 1;
        int best;
        int MaxSlots { get { return slots.Length; } }
        Color trayNormal, trayShadowNormal;
        Vector2 trayRestPos, bannerRestPos;
        Vector2 lastBoardSize;
        readonly List<GameObject> transient = new List<GameObject>();

        // ================================================================== lifecycle
        void Awake()
        {
            best = PlayerPrefs.GetInt(BestKey, 0);
            if (!Validate()) { enabled = false; return; }
            if (trayImage != null) trayNormal = trayImage.color;
            if (trayShadow != null) trayShadowNormal = trayShadow.effectColor;
            if (trayShakeTarget != null) trayRestPos = trayShakeTarget.anchoredPosition;
            if (bannerTemplate != null) { bannerRestPos = bannerTemplate.rectTransform.anchoredPosition; bannerTemplate.gameObject.SetActive(false); }
            if (flyerTemplate != null) flyerTemplate.gameObject.SetActive(false);
            if (sparkTemplate != null) sparkTemplate.gameObject.SetActive(false);
            if (plusTemplate != null) plusTemplate.gameObject.SetActive(false);
            foreach (var s in slots) if (s != null && s.icon != null) s.icon.enabled = false;

            if (restartButton != null) restartButton.onClick.AddListener(() => { if (S != null) StartLevel(S.level, S.levelStartScore); });
            if (undoButton != null) undoButton.button.onClick.AddListener(() => { if (S != null && !S.over) DoUndo(); });
            if (shuffleButton != null) shuffleButton.button.onClick.AddListener(DoShuffle);
            if (hintButton != null) hintButton.button.onClick.AddListener(DoHint);
        }

        void Start()
        {
            Canvas.ForceUpdateCanvases();
            overlay.Show(introIcon, "Triple Pick Factory",
                "Tap items on the board to move them into the " + MaxSlots + " slots below. Three of a kind clear away and score points. Clear the whole board to win, and keep the tray from filling up.",
                new[] { new OverlayPanel.Choice("Start", false, () => StartLevel(1, 0)) });
        }

        void Update()
        {
            var sz = itemsRoot.rect.size;
            if ((sz - lastBoardSize).sqrMagnitude > 0.5f)
            {
                lastBoardSize = sz;
                Layout(false);
            }
        }

        bool Validate()
        {
            var missing = new List<string>();
            if (itemPrefab == null) missing.Add("Item Prefab");
            if (itemSprites == null || itemSprites.Count(s => s != null) < 3) missing.Add("Item Sprites (need 3+)");
            if (itemsRoot == null) missing.Add("Items Root");
            if (slots == null || slots.Length < 3 || slots.Any(s => s == null || s.icon == null)) missing.Add("Slots (3+, each with an icon)");
            if (fxRoot == null) missing.Add("Fx Root");
            if (flyerTemplate == null) missing.Add("Flyer Template");
            if (overlay == null) missing.Add("Overlay");
            if (missing.Count > 0)
            {
                Debug.LogError("TriplePickGame: please assign " + string.Join(", ", missing.ToArray()) +
                               ". Tip: Tools → Triple Pick Factory → Build Scene UI wires everything.", this);
                return false;
            }
            itemSprites = itemSprites.Where(s => s != null).ToArray();
            return true;
        }

        // ================================================================== game flow
        void StartLevel(int level, int score)
        {
            StopAllCoroutines();
            foreach (var go in transient) if (go != null) Destroy(go);
            transient.Clear();
            foreach (var v in itemsRoot.GetComponentsInChildren<ItemView>(true)) Destroy(v.gameObject);
            if (trayShakeTarget != null) trayShakeTarget.anchoredPosition = trayRestPos;

            int types = Mathf.Min(4 + level, itemSprites.Length);
            int sets = level < 3 ? 1 : level < 6 ? 2 : 3;
            var chosen = Shuffle(Enumerable.Range(0, itemSprites.Length).ToList()).Take(types).ToList();
            var list = new List<Item>();
            foreach (var t in chosen)
                for (int i = 0; i < sets * 3; i++) list.Add(new Item { id = nextId++, type = t });
            Shuffle(list);
            for (int i = 0; i < list.Count; i++) list[i].z = i + 1;

            S = new State
            {
                level = level, score = score, levelStartScore = score, items = list,
                undo = startUndo, shuffle = startShuffle, hint = startHint,
                zTop = list.Count, total = list.Count
            };

            Canvas.ForceUpdateCanvases();
            PlaceAll(list);
            for (int i = 0; i < list.Count; i++) MakeItemView(list[i], i * 0.014f);
            Layout(false);
            foreach (var sv in slots) { sv.shownId = -1; sv.mode = null; sv.co = null; }
            RenderTray();
            Hud();
            overlay.Hide();
            Banner("Level " + level);
        }

        float ItemSize(int count)
        {
            var r = itemsRoot.rect;
            float s = Mathf.Sqrt((r.width * r.height) / Mathf.Max(count, 1)) * 1.05f;
            return Mathf.Clamp(s, minItemSize, maxItemSize);
        }

        // Spread items out (best of 7 random spots), overlapping naturally when dense
        void PlaceAll(List<Item> list)
        {
            var r = itemsRoot.rect;
            float W = r.width > 0 ? r.width : 300f, H = r.height > 0 ? r.height : 400f;
            float size = ItemSize(list.Count);
            float px = Mathf.Min(.45f, size * .5f / W), py = Mathf.Min(.45f, size * .5f / H);
            var placed = new List<Item>();
            foreach (var it in list)
            {
                float bx = .5f, by = .5f, bestD = -1f;
                for (int k = 0; k < 7; k++)
                {
                    float fx = UnityEngine.Random.Range(px, 1f - px), fy = UnityEngine.Random.Range(py, 1f - py);
                    float d = float.PositiveInfinity;
                    foreach (var p in placed) d = Mathf.Min(d, Hypot((p.fx - fx) * W, (p.fy - fy) * H));
                    if (d > bestD) { bestD = d; bx = fx; by = fy; }
                }
                it.fx = bx; it.fy = by;
                it.rot = Mathf.Round(UnityEngine.Random.Range(-90f, 90f));
                placed.Add(it);
            }
        }

        void MakeItemView(Item it, float delay)
        {
            var v = Instantiate(itemPrefab, itemsRoot);
            v.gameObject.SetActive(true);
            var rt = v.Rect;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); // positions are measured from the top-left
            rt.pivot = new Vector2(.5f, .5f);
            v.SetSprite(itemSprites[it.type]);
            v.Clicked = () => Pick(it);
            it.view = v;
            v.PlayEnter(delay);
        }

        void Layout(bool animate)
        {
            if (S == null) return;
            var r = itemsRoot.rect;
            float W = r.width, H = r.height;
            float size = ItemSize(Mathf.Max(S.total, 9));
            S.size = size;
            // UI draw/raycast order follows hierarchy order, so sort siblings by z
            foreach (var it in S.items.OrderBy(i => i.z))
            {
                it.view.Rect.SetAsLastSibling();
                it.view.Place(new Vector2(it.fx * W, -it.fy * H), it.rot, size, animate);
            }
            Shade();
        }

        // Dim items whose middle is covered by something on top
        void Shade()
        {
            var r = itemsRoot.rect;
            float W = r.width, H = r.height, rad = S.size * .42f;
            foreach (var a in S.items)
            {
                bool covered = false;
                foreach (var b in S.items)
                    if (b.z > a.z && Hypot((a.fx - b.fx) * W, (a.fy - b.fy) * H) < rad) { covered = true; break; }
                a.view.SetShaded(covered);
            }
        }

        void Pick(Item it)
        {
            if (S == null || S.over) return;
            if (S.slots.Count >= MaxSlots) { Shake(); return; }
            int idx = S.items.IndexOf(it);
            if (idx < 0) return;

            Vector3 fromWorld = it.view.visual.position;
            float fromSize = it.view.visual.rect.width * it.view.visual.localScale.x;
            S.items.RemoveAt(idx);
            Destroy(it.view.gameObject);

            // Insert next to items of the same type
            int ins = -1;
            for (int i = S.slots.Count - 1; i >= 0; i--)
                if (S.slots[i].type == it.type) { ins = i + 1; break; }
            if (ins < 0) ins = S.slots.Count;
            var entry = new SlotEntry { id = it.id, type = it.type, fx = it.fx, fy = it.fy, rot = it.rot, arriving = true };
            S.slots.Insert(ins, entry);
            S.history.Add(it.id);
            RenderTray(); Hud(); Shade();

            StartCoroutine(Fly(fromWorld, fromSize, slots[ins].icon.rectTransform, it.type, it.rot, () =>
            {
                entry.arriving = false;
                entry.justLanded = true;
                RenderTray();
                Resolve();
            }));
        }

        IEnumerator Fly(Vector3 fromWorld, float fromSize, RectTransform target, int type, float rot, Action done)
        {
            var f = Spawn(flyerTemplate, fxRoot);
            var rt = f.rectTransform;
            f.sprite = itemSprites[type];
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            Vector2 to = ToFx(target.TransformPoint(target.rect.center));
            Vector2 from = ToFx(fromWorld);
            float toSize = target.rect.width;
            rt.sizeDelta = new Vector2(toSize, toSize);
            Vector2 d = from - to;
            float sc = fromSize / Mathf.Max(toSize, 1f);
            Vector2 p0 = to + d, p1 = to + d * .45f + new Vector2(0f, 50f), p2 = to;
            float r0 = -rot, r1 = -rot * .3f;
            float s0 = sc, s1 = Mathf.Max(sc, 1f) * 1.2f;

            yield return Kit.Tween(flySeconds, p =>
            {
                float e = Kit.Bezier(.3f, .7f, .3f, 1f, p);
                Vector2 pos; float rr, ss;
                if (e < .45f)
                {
                    float q = e / .45f;
                    pos = Vector2.Lerp(p0, p1, q); rr = Mathf.Lerp(r0, r1, q); ss = Mathf.Lerp(s0, s1, q);
                }
                else
                {
                    float q = (e - .45f) / .55f;
                    pos = Vector2.Lerp(p1, p2, q); rr = Mathf.Lerp(r1, 0f, q); ss = Mathf.Lerp(s1, 1f, q);
                }
                rt.anchoredPosition = pos;
                rt.localEulerAngles = new Vector3(0f, 0f, rr);
                rt.localScale = new Vector3(ss, ss, 1f);
            });
            Destroy(f.gameObject);
            done();
        }

        void Resolve()
        {
            // Find a type with 3 landed, non-pending copies
            var match = S.slots.Where(e => !e.arriving && !e.pending)
                               .GroupBy(e => e.type)
                               .Select(g => g.ToList())
                               .FirstOrDefault(g => g.Count >= 3);
            if (match != null)
            {
                var trio = match.Take(3).ToList();
                foreach (var e in trio) e.pending = true;
                int firstIdx = S.slots.IndexOf(trio[0]);
                int midIdx = S.slots.IndexOf(trio[1]);
                RenderTray();
                Sparks(slots[midIdx].Rect);
                StartCoroutine(Kit.Delay(.3f, () =>
                {
                    S.slots.RemoveAll(e => trio.Contains(e));
                    S.history.RemoveAll(id => trio.Any(e => e.id == id));
                    float now = Time.unscaledTime;
                    S.combo = (now - S.lastMatch < comboWindowSeconds) ? S.combo + 1 : 1;
                    S.lastMatch = now;
                    int pts = 30 * S.combo;
                    S.score += pts;
                    Plus(midIdx >= 0 ? midIdx : firstIdx, "+" + pts + (S.combo > 1 ? "  ×" + S.combo : ""));
                    RenderTray(); Hud();
                    Resolve();
                    CheckEnd();
                }));
                return;
            }
            CheckEnd();
        }

        void CheckEnd()
        {
            if (S.over) return;
            if (S.slots.Any(e => e.arriving || e.pending)) return;

            if (S.items.Count == 0 && S.slots.Count == 0)
            {
                S.over = true;
                int bonus = 50 * S.level + 20 * (S.undo + S.shuffle + S.hint);
                S.score += bonus;
                SaveBest();
                Hud();
                int lvl = S.level, sc = S.score;
                StartCoroutine(Kit.Delay(.35f, () => overlay.Show(winIcon, "Board cleared!",
                    "Level " + lvl + " done. Bonus +" + bonus + " for speed and unused boosters. Score: " + sc + "." + BestText(),
                    new[] { new OverlayPanel.Choice("Next level", false, () => StartLevel(lvl + 1, sc)) })));
            }
            else if (S.slots.Count >= MaxSlots)
            {
                S.over = true;
                SaveBest();
                Hud();
                Shake();
                var btns = new List<OverlayPanel.Choice>();
                if (S.undo > 0)
                    btns.Add(new OverlayPanel.Choice("Undo last pick (" + S.undo + " left)", false,
                        () => { overlay.Hide(); S.over = false; DoUndo(); }));
                btns.Add(new OverlayPanel.Choice("Retry level", S.undo > 0, () => StartLevel(S.level, S.levelStartScore)));
                StartCoroutine(Kit.Delay(.45f, () => overlay.Show(loseIcon, "Tray is full",
                    "All " + MaxSlots + " slots are taken and none make a set of 3. Undo a pick or try the level again." + BestText(),
                    btns.ToArray())));
            }
        }

        string BestText() { return best > 0 ? "  Best: " + best + "." : ""; }

        // ================================================================== boosters
        SlotEntry LastUndoable()
        {
            if (S == null) return null;
            for (int i = S.history.Count - 1; i >= 0; i--)
            {
                int id = S.history[i];
                var e = S.slots.Find(s => s.id == id);
                if (e != null && !e.arriving && !e.pending) return e;
            }
            return null;
        }

        void DoUndo()
        {
            var e = LastUndoable();
            if (e == null || S.undo <= 0) return;
            S.undo--;
            S.slots.Remove(e);
            S.history.RemoveAt(S.history.LastIndexOf(e.id));
            var it = new Item { id = e.id, type = e.type, fx = e.fx, fy = e.fy, rot = e.rot, z = ++S.zTop };
            S.items.Add(it);
            MakeItemView(it, 0f);
            Layout(false);
            RenderTray(); Hud();
        }

        void DoShuffle()
        {
            if (S == null || S.shuffle <= 0 || S.over || S.items.Count < 2) return;
            S.shuffle--;
            var zs = Shuffle(S.items.Select(i => i.z).ToList());
            for (int i = 0; i < S.items.Count; i++) S.items[i].z = zs[i];
            PlaceAll(S.items);
            Layout(true);
            Hud();
        }

        void DoHint()
        {
            if (S == null || S.hint <= 0 || S.over || S.items.Count == 0) return;
            // Prefer a type already in the tray; otherwise the most common type on the board
            var onBoard = S.items.GroupBy(i => i.type).ToDictionary(g => g.Key, g => g.ToList());
            var trayTypes = S.slots.Where(e => !e.pending).Select(e => e.type).ToList();
            Func<int, int> trayCount = t => trayTypes.Count(x => x == t);
            int target = onBoard.Keys
                .OrderByDescending(trayCount)
                .ThenByDescending(t => onBoard[t].Count)
                .First();
            S.hint--;
            int need = Mathf.Max(1, 3 - trayCount(target));
            foreach (var it in onBoard[target].OrderByDescending(i => i.z).Take(need)) it.view.PlayHint();
            Hud();
        }

        // ================================================================== rendering
        void Hud()
        {
            if (levelText != null) levelText.text = "Level " + S.level;
            if (leftText != null) leftText.text = S.items.Count + " " + Small("left");
            if (scoreText != null) scoreText.text = S.score + " " + Small("pts");
            if (undoButton != null) undoButton.Set(S.undo, S.undo > 0 && LastUndoable() != null);
            if (shuffleButton != null) shuffleButton.Set(S.shuffle, S.shuffle > 0 && S.items.Count >= 2 && !S.over);
            if (hintButton != null) hintButton.Set(S.hint, S.hint > 0 && S.items.Count > 0 && !S.over);
        }

        string Small(string s)
        {
            return "<size=" + smallLabelSize + "><color=#" + ColorUtility.ToHtmlStringRGBA(smallLabelColor) + ">" + s + "</color></size>";
        }

        void RenderTray()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                var sv = slots[i];
                var e = i < S.slots.Count ? S.slots[i] : null;
                if (e == null)
                {
                    StopSlot(sv);
                    sv.icon.enabled = false;
                    sv.shownId = -1;
                    sv.mode = null;
                    continue;
                }
                sv.icon.enabled = true;
                sv.icon.sprite = itemSprites[e.type];
                if (e.arriving)
                {
                    StopSlot(sv);
                    SetIconAlpha(sv, 0f);
                    sv.mode = "hidden";
                }
                else if (e.pending)
                {
                    if (!(sv.mode == "pop" && sv.shownId == e.id))
                    {
                        StopSlot(sv);
                        sv.mode = "pop";
                        sv.co = StartCoroutine(PopAnim(sv));
                    }
                }
                else if (e.justLanded)
                {
                    e.justLanded = false;
                    StopSlot(sv);
                    sv.mode = "land";
                    sv.co = StartCoroutine(LandAnim(sv));
                }
                else if (sv.shownId != e.id || sv.mode == "hidden" || sv.mode == "pop")
                {
                    StopSlot(sv);
                    sv.mode = null;
                }
                sv.shownId = e.id;
            }

            bool warn = S.slots.Count(e => !e.pending) >= MaxSlots - 1;
            if (trayImage != null) trayImage.color = warn ? trayWarnColor : trayNormal;
            if (trayShadow != null) trayShadow.effectColor = warn ? trayWarnShadowColor : trayShadowNormal;
        }

        void StopSlot(TraySlot sv)
        {
            if (sv.co != null) StopCoroutine(sv.co);
            sv.co = null;
            sv.icon.rectTransform.localScale = Vector3.one;
            SetIconAlpha(sv, 1f);
        }

        static void SetIconAlpha(TraySlot sv, float a)
        {
            var c = sv.icon.color; c.a = a; sv.icon.color = c;
        }

        IEnumerator PopAnim(TraySlot sv)
        {
            var rt = sv.icon.rectTransform;
            yield return Kit.Tween(.3f, p =>
            {
                float e = Kit.EaseIn(p);
                float s = e < .4f ? Mathf.Lerp(1f, 1.35f, e / .4f) : Mathf.Lerp(1.35f, 0f, (e - .4f) / .6f);
                rt.localScale = new Vector3(s, s, 1f);
                SetIconAlpha(sv, e < .4f ? 1f : 1f - (e - .4f) / .6f);
            });
            sv.co = null;
        }

        IEnumerator LandAnim(TraySlot sv)
        {
            var rt = sv.icon.rectTransform;
            yield return Kit.Tween(.2f, p =>
            {
                float e = Kit.EaseOut(p);
                float k = e < .5f ? e / .5f : 1f - (e - .5f) / .5f;
                rt.localScale = new Vector3(Mathf.Lerp(1f, 1.2f, k), Mathf.Lerp(1f, .85f, k), 1f);
            });
            rt.localScale = Vector3.one;
            sv.co = null;
            sv.mode = null;
        }

        void Shake()
        {
            if (trayShakeTarget == null) return;
            StartCoroutine(Kit.Tween(.4f, p =>
            {
                // keyframes: 20%,60% -> -6px ; 40%,80% -> +6px
                float[] t = { 0f, .2f, .4f, .6f, .8f, 1f };
                float[] x = { 0f, -6f, 6f, -6f, 6f, 0f };
                int i = 0;
                while (i < t.Length - 2 && p > t[i + 1]) i++;
                float q = Kit.EaseInOut((p - t[i]) / (t[i + 1] - t[i]));
                trayShakeTarget.anchoredPosition = trayRestPos + new Vector2(Mathf.Lerp(x[i], x[i + 1], q), 0f);
            }));
        }

        // ================================================================== effects
        T Spawn<T>(T template, Transform parent) where T : Component
        {
            var c = Instantiate(template, parent);
            c.gameObject.SetActive(true);
            transient.Add(c.gameObject);
            return c;
        }

        Vector2 ToFx(Vector3 world)
        {
            // position relative to the centre of fxRoot (where centre-anchored children sit)
            Vector2 local = fxRoot.InverseTransformPoint(world);
            return local - fxRoot.rect.center;
        }

        void Sparks(RectTransform slot)
        {
            if (sparkTemplate == null) return;
            Vector2 c = ToFx(slot.TransformPoint(slot.rect.center));
            for (int i = 0; i < 14; i++)
            {
                var s = Spawn(sparkTemplate, fxRoot);
                var rt = s.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
                rt.anchoredPosition = c;
                Color col = sparkColors.Length > 0 ? sparkColors[i % sparkColors.Length] : s.color;
                s.color = col;
                float a = Mathf.PI * 2f * i / 14f + UnityEngine.Random.Range(-.2f, .2f);
                float d = UnityEngine.Random.Range(40f, 90f);
                Vector2 end = c + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d + 20f);
                StartCoroutine(Kit.Tween(.6f, p =>
                {
                    float e = Kit.Bezier(.2f, .8f, .3f, 1f, p);
                    rt.anchoredPosition = Vector2.Lerp(c, end, e);
                    float sc = Mathf.Lerp(1f, .2f, e);
                    rt.localScale = new Vector3(sc, sc, 1f);
                    s.color = new Color(col.r, col.g, col.b, 1f - e);
                }, 0f, () => Destroy(s.gameObject)));
            }
        }

        void Plus(int slotIdx, string text)
        {
            if (S.combo >= 3) Banner("Combo ×" + S.combo + "!");
            if (plusTemplate == null) return;
            var slot = slots[Mathf.Clamp(slotIdx, 0, MaxSlots - 1)].Rect;
            Vector2 top = ToFx(slot.TransformPoint(new Vector2(slot.rect.center.x, slot.rect.yMax)));
            var t = Spawn(plusTemplate, fxRoot);
            t.text = text;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.anchoredPosition = top;
            Color baseCol = t.color;
            StartCoroutine(Kit.Tween(.9f, p =>
            {
                float e = Kit.EaseOut(p);
                rt.anchoredPosition = top + new Vector2(0f, 44f * e);
                t.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * (1f - e));
            }, 0f, () => Destroy(t.gameObject)));
        }

        void Banner(string text)
        {
            if (bannerTemplate == null) return;
            var t = Spawn(bannerTemplate, bannerTemplate.transform.parent);
            t.text = text;
            var rt = t.rectTransform;
            Color baseCol = t.color;
            StartCoroutine(Kit.Tween(1f, p =>
            {
                float a, s, y = 0f;
                if (p < .2f) { float q = Kit.EaseOut(p / .2f); a = q; s = Mathf.Lerp(.5f, 1.1f, q); }
                else
                {
                    float q = Kit.EaseOut((p - .2f) / .8f);
                    s = Mathf.Lerp(1.1f, 1f, q);
                    y = 18f * q;
                    a = p < .7f ? 1f : 1f - Kit.EaseOut((p - .7f) / .3f);
                }
                rt.localScale = new Vector3(s, s, 1f);
                rt.anchoredPosition = bannerRestPos + new Vector2(0f, y);
                t.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * a);
            }, 0f, () => Destroy(t.gameObject)));
        }

        // ================================================================== utils
        void SaveBest()
        {
            if (S.score > best)
            {
                best = S.score;
                PlayerPrefs.SetInt(BestKey, best);
                PlayerPrefs.Save();
            }
        }

        static float Hypot(float x, float y) { return Mathf.Sqrt(x * x + y * y); }

        static List<T0> Shuffle<T0>(List<T0> a)
        {
            for (int i = a.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var tmp = a[i]; a[i] = a[j]; a[j] = tmp;
            }
            return a;
        }
    }
}
