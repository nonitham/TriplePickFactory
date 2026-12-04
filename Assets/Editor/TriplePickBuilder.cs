using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TriplePick.EditorTools
{
    /// <summary>
    /// Builds the Triple Pick Factory UI as normal scene objects (Canvas, HUD, Board, Tray, Boosters, Overlay)
    /// and wires them into a TriplePickGame component. After building, everything is editable by hand.
    /// </summary>
    public static class TriplePickBuilder
    {
        const string CanvasName = "TriplePickCanvas";
        const string GameName = "TriplePickGame";
        const float RoundBorder = 32f;

        // layout (canvas units, reference 600 x 1000)
        const float ColW = 576f, Pad = 12f, HudH = 64f, BoostH = 114f, BottomPad = 12f, TrayH = 100f;
        const int SlotCount = 6;

        class Palette
        {
            public Color board, boardDot, boardEdge, tray, trayEdge, slot, slotShadow, ink, muted, pink, green, chip, overlay;
            public Color gold, goldEdge, goldIcon, title, titleShadow, pill, pillEdge, pillMuted, label, badge;
        }

        static Font font;
        static Sprite rounded, circle, dot, yellowButton, purpleButton;

        [MenuItem("Tools/Triple Pick Factory/Build Scene UI (Light)", false, 0)]
        static void BuildLight() { Build(false); }

        [MenuItem("Tools/Triple Pick Factory/Build Scene UI (Dark)", false, 1)]
        static void BuildDark() { Build(true); }

        /// Replaces every plain Shadow in the open scene with a BlurShadow, keeping its settings,
        /// its place in the component list and any references to it. Outlines are left alone.
        [MenuItem("Tools/Triple Pick Factory/Upgrade Shadows to Blur Shadow", false, 21)]
        static void UpgradeShadows()
        {
#if UNITY_2023_1_OR_NEWER
            var all = Object.FindObjectsByType<Shadow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var games = Object.FindObjectsByType<TriplePickGame>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            var all = Resources.FindObjectsOfTypeAll<Shadow>().Where(s => s.gameObject.scene.IsValid()).ToArray();
            var games = Resources.FindObjectsOfTypeAll<TriplePickGame>().Where(s => s.gameObject.scene.IsValid()).ToArray();
#endif
            int group = Undo.GetCurrentGroup();
            int count = 0;
            foreach (var old in all)
            {
                if (old == null || old.GetType() != typeof(Shadow)) continue;
                var go = old.gameObject;
                var comps = go.GetComponents<Component>();
                int index = System.Array.IndexOf(comps, old);

                var nu = Undo.AddComponent<BlurShadow>(go);
                nu.effectColor = old.effectColor;
                nu.effectDistance = old.effectDistance;
                nu.useGraphicAlpha = old.useGraphicAlpha;
                nu.enabled = old.enabled;
                // move the new component up to where the old one was
                int steps = go.GetComponents<Component>().Length - 1 - index;
                for (int i = 0; i < steps; i++) UnityEditorInternal.ComponentUtility.MoveComponentUp(nu);

                foreach (var g in games)
                    if (g.trayShadow == old) { Undo.RecordObject(g, "Upgrade Shadows"); g.trayShadow = nu; }

                Undo.DestroyObjectImmediate(old);
                count++;
            }
            Undo.CollapseUndoOperations(group);
            if (count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("Triple Pick Factory: replaced " + count + " Shadow component(s) with Blur Shadow.");
        }

        [MenuItem("Tools/Triple Pick Factory/Fix Sprite Import Settings", false, 20)]
        static void FixImports() { ConfigureTextures(Root()); Debug.Log("Triple Pick Factory: sprite import settings applied."); }

        // ------------------------------------------------------------------ assets
        static string Root()
        {
            foreach (var g in AssetDatabase.FindAssets("TriplePickBuilder t:MonoScript"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == "TriplePickBuilder")
                    return Path.GetDirectoryName(Path.GetDirectoryName(p)).Replace('\\', '/');
            }
            return "Assets/TriplePick";
        }

        static void ConfigureTextures(string root)
        {
            var folder = root + "/Art";
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                var name = Path.GetFileNameWithoutExtension(path);

                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100f;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.filterMode = FilterMode.Bilinear;
                ti.wrapMode = name == "dot" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (name == "rounded" || name == "rounded_square") ti.spriteBorder = new Vector4(RoundBorder, RoundBorder, RoundBorder, RoundBorder);
                else if (!name.StartsWith("Square Rounded Gradient")) ti.spriteBorder = Vector4.zero; // hand-set 9-slice borders are kept

                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);

                ti.SaveAndReimport();
            }
        }

        static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogWarning("Triple Pick Factory: missing sprite " + path);
            return s;
        }

        static Palette MakePalette(bool dark)
        {
            // Purple "candy" theme: purple board, lavender tray, yellow buttons.
            var p = new Palette
            {
                pink = Hex("#ff4f8b"), green = Hex("#2fbf71"),
                board = Hex("#4333ad"), boardDot = Hex("#4838b3"), boardEdge = Hex("#5a4bcc"),
                tray = Hex("#bdb3f5"), trayEdge = Hex("#8c7fdc"),
                slot = Hex("#3a2ca3"), slotShadow = Hex("#21176f"),
                ink = Hex("#2a1f6e"), muted = Hex("#5a4f9a"), chip = Color.white,
                overlay = new Color(20 / 255f, 12 / 255f, 60 / 255f, .6f),
                gold = Hex("#ffc21c"), goldEdge = Hex("#e08a00"), goldIcon = Hex("#c66f00"),
                title = Color.white, titleShadow = Hex("#22176e"),
                pill = Hex("#2c2083"), pillEdge = Hex("#5444c4"), pillMuted = Hex("#b9b0f0"),
                label = Hex("#3b2aa8"), badge = Hex("#e8344f")
            };
            if (dark)
            {
                p.board = Hex("#2c2178"); p.boardDot = Hex("#32277f"); p.boardEdge = Hex("#41349a");
                p.tray = Hex("#7d71c9"); p.trayEdge = Hex("#54489e");
                p.slot = Hex("#251a6c"); p.slotShadow = Hex("#150e47");
                p.pill = Hex("#1b1358"); p.pillEdge = Hex("#3a2d93");
                p.overlay = new Color(0, 0, 0, .65f);
            }
            return p;
        }

        static Color Hex(string h)
        {
            Color c;
            ColorUtility.TryParseHtmlString(h, out c);
            return c;
        }

        // ------------------------------------------------------------------ build
        static void Build(bool dark)
        {
            string root = Root();
            ConfigureTextures(root);

            // 128px rounded square, 32px corner radius, 9-sliced with a 32px border
            rounded = LoadSprite(root + "/Art/Shapes/rounded_square.png");
            circle = LoadSprite(root + "/Art/Shapes/circle.png");
            dot = LoadSprite(root + "/Art/Shapes/dot.png");
            yellowButton = LoadSprite(root + "/Art/Shapes/Square Rounded Gradient-1.png");
            purpleButton = LoadSprite(root + "/Art/Shapes/Square Rounded Gradient-Purple.png");
            var bg = LoadSprite(root + "/Art/Shapes/bg_purple.png");
            font = AssetDatabase.LoadAssetAtPath<Font>(root + "/Art/Fonts/TriplePickFont.ttf");
            if (font == null)
            {
#if UNITY_2022_2_OR_NEWER
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            }
            if (rounded == null || circle == null)
            {
                EditorUtility.DisplayDialog("Triple Pick Factory",
                    "Couldn't find the shape sprites in " + root + "/Art/Shapes. Make sure the whole TriplePick folder was copied into Assets.", "OK");
                return;
            }

            var itemSprites = AssetDatabase.FindAssets("t:Texture2D", new[] { root + "/Art/Items" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s != null).ToArray();

            var oldCanvas = GameObject.Find(CanvasName);
            var oldGame = GameObject.Find(GameName);
            if (oldCanvas != null || oldGame != null)
            {
                if (!EditorUtility.DisplayDialog("Triple Pick Factory",
                        "This scene already has the Triple Pick UI. Replace it? (Your manual edits to it will be lost.)", "Replace", "Cancel"))
                    return;
                if (oldCanvas != null) Undo.DestroyObjectImmediate(oldCanvas);
                if (oldGame != null) Undo.DestroyObjectImmediate(oldGame);
            }

            var P = MakePalette(dark);

            // ---- Canvas
            var cgo = new GameObject(CanvasName, typeof(RectTransform));
            cgo.layer = 5;
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(600, 1000);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;
            cgo.AddComponent<GraphicRaycaster>();
            var croot = (RectTransform)cgo.transform;

            var bgImg = Img("Background", croot, dark ? new Color(.6f, .6f, .65f) : Color.white, -1, bg);
            Stretch(bgImg.rectTransform);
            bgImg.raycastTarget = false;

            var safe = Stretch(NewRect("SafeArea", croot));
            safe.gameObject.AddComponent<SafeArea>();

            var col = NewRect("Column", safe);
            col.anchorMin = new Vector2(.5f, 0f);
            col.anchorMax = new Vector2(.5f, 1f);
            col.pivot = new Vector2(.5f, .5f);
            col.sizeDelta = new Vector2(ColW, 0f);
            col.anchoredPosition = Vector2.zero;

            float trayY = BottomPad + BoostH + 16f;

            // ---- HUD
            var hud = NewRect("HUD", col);
            hud.anchorMin = new Vector2(0f, 1f); hud.anchorMax = new Vector2(1f, 1f); hud.pivot = new Vector2(.5f, 1f);
            hud.sizeDelta = new Vector2(-Pad * 2f, HudH);
            hud.anchoredPosition = new Vector2(0f, -Pad);
            // left: yellow square settings button (no action wired yet)
            var rb = Skin(Img("SettingsButton", hud, P.gold, 16f), yellowButton);
            AddShadow(rb.gameObject, P.goldEdge, 5f);
            var rbrt = rb.rectTransform;
            rbrt.anchorMin = rbrt.anchorMax = rbrt.pivot = new Vector2(0f, .5f);
            rbrt.sizeDelta = new Vector2(56f, 56f);
            rbrt.anchoredPosition = new Vector2(0f, 2f);
            rb.gameObject.AddComponent<Button>();
            var rIcon = Icon("Icon", rb.transform, LoadSprite(root + "/Art/UI/glyph_settings.png"), 34f);
            var rOutline = (BlurShadow)AddShadow(rIcon.gameObject, Color.black, 2f);
            rOutline.drawShadow = false;
            rOutline.outline = true;
            rOutline.outlineColor = Hex("#a1620a"); // same as the booster icons

            // centre: big "Level 1" title
            var levelText = Txt("LevelTitle", hud, "Level 1", 40, P.title);
            AddShadow(levelText.gameObject, P.titleShadow, 3f);
            var ltrt = levelText.rectTransform;
            ltrt.anchorMin = ltrt.anchorMax = ltrt.pivot = new Vector2(.5f, .5f);
            ltrt.sizeDelta = new Vector2(260f, HudH);
            ltrt.anchoredPosition = Vector2.zero;

            // right: dark score pill
            var pill = Img("ScorePill", hud, P.pill, 26f);
            var pillOutline = pill.gameObject.AddComponent<Outline>();
            pillOutline.effectColor = P.pillEdge;
            pillOutline.effectDistance = new Vector2(2f, -2f);
            var prt = pill.rectTransform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(1f, .5f);
            prt.sizeDelta = new Vector2(132f, 50f);
            prt.anchoredPosition = new Vector2(0f, 2f);
            var scoreText = Txt("Text", pill.transform, "0 pts", 28, P.title);
            Stretch(scoreText.rectTransform);

            // ---- Board
            var boardImg = Img("Board", col, P.board, 26f);
            var board = Stretch(boardImg.rectTransform, Pad, trayY + TrayH + 14f, Pad, Pad + HudH + 10f);
            var boardOutline = boardImg.gameObject.AddComponent<Outline>();
            boardOutline.effectColor = P.boardEdge;
            boardOutline.effectDistance = new Vector2(2f, -2f);
            boardImg.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            var dots = Img("Dots", board, P.boardDot, -1, dot);
            dots.type = Image.Type.Tiled;
            dots.pixelsPerUnitMultiplier = .5f;
            dots.raycastTarget = false;
            Stretch(dots.rectTransform);

            var itemsRoot = Stretch(NewRect("ItemsRoot", board));
            var banners = Stretch(NewRect("Banners", board));
            var bannerT = Txt("BannerTemplate", banners, "Level 1", 44, Color.white);
            AddShadow(bannerT.gameObject, P.pink, 3f);
            AddShadow(bannerT.gameObject, new Color(0, 0, 0, .35f), 6f);
            var brt = bannerT.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(.5f, .6f);
            brt.sizeDelta = new Vector2(400f, 60f);
            brt.anchoredPosition = Vector2.zero;
            bannerT.gameObject.SetActive(false);

            // ---- Tray
            var trayWrap = NewRect("TrayWrap", col);
            trayWrap.anchorMin = new Vector2(0f, 0f); trayWrap.anchorMax = new Vector2(1f, 0f); trayWrap.pivot = new Vector2(.5f, 0f);
            trayWrap.sizeDelta = new Vector2(-Pad * 2f, TrayH);
            trayWrap.anchoredPosition = new Vector2(0f, trayY);

            var trayImg = Img("Tray", trayWrap, P.tray, 24f);
            var trayShadow = AddShadow(trayImg.gameObject, P.trayEdge, 7f);
            var tray = Stretch(trayImg.rectTransform);
            var th = trayImg.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.padding = new RectOffset(12, 12, 11, 11);
            th.spacing = 7f;
            th.childAlignment = TextAnchor.MiddleCenter;
            th.childControlWidth = th.childControlHeight = true;
            th.childForceExpandWidth = th.childForceExpandHeight = true;

            var slots = new TraySlot[SlotCount];
            for (int i = 0; i < slots.Length; i++)
            {
                // dark inset well: darker base shows as a lip along the top
                var baseImg = Img("Slot" + (i + 1), tray, P.slotShadow, 14f);
                var face = Img("Face", baseImg.transform, P.slot, 14f);
                face.raycastTarget = false;
                Stretch(face.rectTransform, 0f, 0f, 0f, 5f);
                var icon = Img("Icon", baseImg.transform, Color.white, -1, itemSprites.Length > 0 ? itemSprites[i % itemSprites.Length] : null);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                AddShadow(icon.gameObject, new Color(0, 0, 0, .25f), 3f);
                var irt = icon.rectTransform;
                irt.anchorMin = new Vector2(.11f, .11f); irt.anchorMax = new Vector2(.89f, .89f);
                irt.offsetMin = irt.offsetMax = Vector2.zero;
                var ts = baseImg.gameObject.AddComponent<TraySlot>();
                ts.icon = icon;
                slots[i] = ts;
            }

            // ---- Boosters
            var boosters = NewRect("Boosters", col);
            boosters.anchorMin = new Vector2(0f, 0f); boosters.anchorMax = new Vector2(1f, 0f); boosters.pivot = new Vector2(.5f, 0f);
            boosters.sizeDelta = new Vector2(-Pad * 2f, BoostH);
            boosters.anchoredPosition = new Vector2(0f, BottomPad);
            Row(boosters.gameObject, 58f, TextAnchor.UpperCenter, new RectOffset(0, 0, 6, 0));
            var undoB = Booster(boosters, LoadSprite(root + "/Art/UI/glyph_undo.png"), "Undo", "3", P);
            var shuffleB = Booster(boosters, LoadSprite(root + "/Art/UI/glyph_shuffle.png"), "Shuffle", "2", P);
            var hintB = Booster(boosters, LoadSprite(root + "/Art/UI/glyph_hint.png"), "Hint", "3", P);

            // ---- FX layer + templates
            var fx = Stretch(NewRect("FX", croot));
            var flyer = Img("FlyerTemplate", fx, Color.white, -1, itemSprites.Length > 0 ? itemSprites[0] : null);
            flyer.preserveAspect = true;
            flyer.raycastTarget = false;
            flyer.rectTransform.sizeDelta = new Vector2(80f, 80f);
            flyer.gameObject.SetActive(false);

            var spark = Img("SparkTemplate", fx, Color.white, -1, circle);
            spark.raycastTarget = false;
            spark.rectTransform.sizeDelta = new Vector2(9f, 9f);
            spark.gameObject.SetActive(false);

            var plus = Txt("PlusTemplate", fx, "+30", 28, Color.white);
            AddShadow(plus.gameObject, P.pink, 2f);
            AddShadow(plus.gameObject, new Color(0, 0, 0, .3f), 4f);
            plus.rectTransform.sizeDelta = new Vector2(200f, 40f);
            plus.gameObject.SetActive(false);

            // ---- Overlay
            var overlay = BuildOverlay(croot, P, LoadSprite(root + "/Art/UI/factory.png"));

            // ---- Group every SafeArea element: empty parent named after it (position and size only)
            //      > "<Name> Image" (visuals, Button and scripts, stretched to fill the parent).
            // The booster row is laid out once, then its layout group is switched off:
            // the empty parents carry no LayoutElement, so a live layout would collapse them.
            LayoutRebuilder.ForceRebuildLayoutImmediate(boosters);
            boosters.GetComponent<HorizontalLayoutGroup>().enabled = false;
            WrapInGroup(rb.transform, "Image");
            WrapInGroup(levelText.transform, "Text");
            WrapInGroup(pill.transform, "Image");
            WrapInGroup(boardImg.transform, "Image");
            trayWrap.name = "Tray"; // already an empty parent
            trayImg.name = "Tray Image";
            foreach (var s in slots) WrapInGroup(s.transform, "Image");
            WrapInGroup(undoB.transform, "Image");
            WrapInGroup(shuffleB.transform, "Image");
            WrapInGroup(hintB.transform, "Image");

            // ---- Item prefab
            var itemPrefab = GetOrCreateItemPrefab(root, itemSprites.Length > 0 ? itemSprites[0] : null);

            // ---- Game object
            var ggo = new GameObject(GameName);
            var game = ggo.AddComponent<TriplePickGame>();
            game.itemPrefab = itemPrefab;
            game.itemSprites = itemSprites;
            game.levelText = levelText;
            game.leftText = null; // the reference HUD has no "items left" counter
            game.scoreText = scoreText;
            game.restartButton = null; // the top-left button is Settings now; it doesn't restart the level
            game.smallLabelColor = P.pillMuted;
            game.smallLabelSize = 18;
            game.itemsRoot = itemsRoot;
            game.bannerTemplate = bannerT;
            game.slots = slots;
            game.trayShakeTarget = tray;
            game.trayImage = trayImg;
            game.trayShadow = trayShadow;
            game.undoButton = undoB;
            game.shuffleButton = shuffleB;
            game.hintButton = hintB;
            game.fxRoot = fx;
            game.flyerTemplate = flyer;
            game.sparkTemplate = spark;
            game.plusTemplate = plus;
            game.overlay = overlay;
            game.introIcon = LoadSprite(root + "/Art/UI/factory.png");
            game.winIcon = LoadSprite(root + "/Art/UI/trophy.png");
            game.loseIcon = LoadSprite(root + "/Art/UI/box.png");

            // ---- EventSystem
#if UNITY_2023_1_OR_NEWER
            bool hasES = Object.FindFirstObjectByType<EventSystem>() != null;
#else
            bool hasES = Object.FindObjectOfType<EventSystem>() != null;
#endif
            if (!hasES)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
                Undo.RegisterCreatedObjectUndo(es, "Build Triple Pick UI");
            }

            Undo.RegisterCreatedObjectUndo(cgo, "Build Triple Pick UI");
            Undo.RegisterCreatedObjectUndo(ggo, "Build Triple Pick UI");
            EditorSceneManager.MarkSceneDirty(ggo.scene);
            Selection.activeGameObject = ggo;
            Debug.Log("Triple Pick Factory: UI built. Edit anything under '" + CanvasName + "'. The Overlay is disabled while editing; enable it to restyle the pop-up.");
        }

        static OverlayPanel BuildOverlay(RectTransform parent, Palette P, Sprite introIcon)
        {
            var ov = Img("Overlay", parent, P.overlay);
            var ovRT = Stretch(ov.rectTransform);
            var panel = ov.gameObject.AddComponent<OverlayPanel>();

            var card = Img("Card", ovRT, P.chip, 28f);
            AddShadow(card.gameObject, new Color(0, 0, 0, .2f), 10f);
            var cardRT = card.rectTransform;
            cardRT.anchorMin = cardRT.anchorMax = cardRT.pivot = new Vector2(.5f, .5f);
            cardRT.sizeDelta = new Vector2(360f, 300f);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(26, 26, 28, 26);
            v.spacing = 8f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var icon = Icon("Icon", cardRT, introIcon, 64f);
            icon.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

            var title = Txt("Title", cardRT, "Triple Pick Factory", 32, P.ink);
            var body = Txt("Body", cardRT, "Tap items on the board to move them into the slots below.", 19, P.muted);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            NewRect("Gap", cardRT).gameObject.AddComponent<LayoutElement>().preferredHeight = 8f;

            var buttons = NewRect("Buttons", cardRT);
            var bv = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            bv.spacing = 12f;
            bv.childControlWidth = bv.childControlHeight = true;
            bv.childForceExpandWidth = true;
            bv.childForceExpandHeight = false;

            var primary = CardButton("PrimaryButtonTemplate", buttons, "Start", P.green, Hex("#1e8a50"), Color.white);
            var alt = CardButton("AltButtonTemplate", buttons, "Retry level", P.gold, P.goldEdge, Hex("#3b2a00"));
            Skin(alt.GetComponent<Image>(), yellowButton);
            primary.gameObject.SetActive(false);
            alt.gameObject.SetActive(false);

            panel.card = cardRT;
            panel.cardGroup = group;
            panel.icon = icon;
            panel.title = title;
            panel.body = body;
            panel.buttonsRoot = buttons;
            panel.primaryButtonTemplate = primary;
            panel.altButtonTemplate = alt;

            ov.gameObject.SetActive(false);
            return panel;
        }

        static Button CardButton(string name, Transform parent, string label, Color color, Color shadow, Color textColor)
        {
            var img = Img(name, parent, color, 16f);
            AddShadow(img.gameObject, shadow, 5f);
            img.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            var t = Txt("Label", img.transform, label, 22, textColor);
            Stretch(t.rectTransform);
            return img.gameObject.AddComponent<Button>();
        }

        static ItemView GetOrCreateItemPrefab(string root, Sprite sample)
        {
            var folder = root + "/Prefabs";
            var path = folder + "/Item.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ItemView>(path);
            if (existing != null) return existing; // keep the user's edits

            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(root, "Prefabs");

            var go = new GameObject("Item", typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(80f, 80f);
            go.AddComponent<Hitbox>();

            var vgo = new GameObject("Visual", typeof(RectTransform));
            vgo.layer = 5;
            var vrt = (RectTransform)vgo.transform;
            vrt.SetParent(rt, false);
            vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(.5f, .5f);
            vrt.sizeDelta = new Vector2(74f, 74f);
            var img = vgo.AddComponent<Image>();
            img.sprite = sample;
            img.preserveAspect = true;
            img.raycastTarget = false;

            var view = go.AddComponent<ItemView>();
            view.visual = vrt;
            view.icon = img;

            var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved.GetComponent<ItemView>();
        }

        // ------------------------------------------------------------------ factories
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static RectTransform Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(.5f, .5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        static Image Img(string name, Transform parent, Color color, float radius = -1f, Sprite sprite = null)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            if (sprite != null) img.sprite = sprite;
            else if (radius > 0f)
            {
                img.sprite = rounded;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = RoundBorder / radius;
            }
            return img;
        }

        // Puts an empty parent (same name, same position/size/anchors) above an element and
        // stretches the element inside it, renamed "<Name> <suffix>". Components stay on the element.
        static RectTransform WrapInGroup(Transform element, string suffix)
        {
            var src = (RectTransform)element;
            var group = NewRect(element.name, element.parent);
            group.SetSiblingIndex(element.GetSiblingIndex());
            group.gameObject.layer = element.gameObject.layer;
            group.anchorMin = src.anchorMin; group.anchorMax = src.anchorMax; group.pivot = src.pivot;
            group.sizeDelta = src.sizeDelta; group.anchoredPosition = src.anchoredPosition;
            group.localScale = src.localScale; group.localRotation = src.localRotation;

            src.SetParent(group, false);
            src.anchorMin = Vector2.zero; src.anchorMax = Vector2.one;
            src.sizeDelta = Vector2.zero; src.anchoredPosition = Vector2.zero;
            src.localScale = Vector3.one; src.localRotation = Quaternion.identity;
            element.name = group.name + " " + suffix;
            return group;
        }

        // Swaps a rounded panel to a pre-coloured button sprite (keeps its slicing and corner scale).
        static Image Skin(Image img, Sprite sprite)
        {
            if (sprite == null) return img; // missing art: keep the flat tinted panel
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            return img;
        }

        static Image Icon(string name, Transform parent, Sprite sprite, float size)
        {
            var img = Img(name, parent, Color.white, -1, sprite);
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        static Text Txt(string name, Transform parent, string text, int size, Color color)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static Shadow AddShadow(GameObject go, Color color, float down)
        {
            var s = go.AddComponent<BlurShadow>(); // a Shadow with an extra Blur setting (0 = hard)
            s.effectColor = color;
            s.effectDistance = new Vector2(0f, -down);
            return s;
        }

        static HorizontalLayoutGroup Row(GameObject go, float spacing, TextAnchor align, RectOffset padding)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            if (padding != null) h.padding = padding;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            return h;
        }

        // Yellow square tile with a white glyph, a purple name pill across the bottom edge and a red count badge.
        static BoosterButton Booster(Transform parent, Sprite icon, string label, string count, Palette P)
        {
            const float tile = 84f;
            var img = Skin(Img(label + "Button", parent, P.gold, 20f), yellowButton);
            AddShadow(img.gameObject, P.goldEdge, 6f);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = tile;

            if (icon != null)
            {
                var ic = Icon("Icon", img.transform, icon, 46f);
                ic.rectTransform.anchoredPosition = new Vector2(0f, 8f);
                AddShadow(ic.gameObject, P.goldIcon, 2f);
            }

            var pill = Skin(Img("LabelPill", img.transform, P.label, 16f), purpleButton);
            pill.raycastTarget = false;
            var plrt = pill.rectTransform;
            plrt.anchorMin = plrt.anchorMax = new Vector2(.5f, 0f);
            plrt.pivot = new Vector2(.5f, .5f);
            plrt.sizeDelta = new Vector2(98f, 32f);
            plrt.anchoredPosition = new Vector2(0f, -9f);
            var lt = Txt("Label", plrt, label, 20, Color.white);
            Stretch(lt.rectTransform);

            var ring = Img("Badge", img.transform, Color.white, -1, circle);
            ring.raycastTarget = false;
            var brt = ring.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(.5f, .5f);
            brt.anchoredPosition = new Vector2(-4f, -2f);
            brt.sizeDelta = new Vector2(36f, 36f);
            var dotImg = Img("Fill", brt, P.badge, -1, circle);
            dotImg.raycastTarget = false;
            Stretch(dotImg.rectTransform, 3f, 3f, 3f, 3f);
            var n = Txt("Count", brt, count, 18, Color.white);
            Stretch(n.rectTransform);

            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.pressedColor = new Color(.85f, .85f, .85f);
            colors.disabledColor = Color.white;
            btn.colors = colors;

            var bb = img.gameObject.AddComponent<BoosterButton>();
            bb.button = btn;
            bb.group = img.gameObject.AddComponent<CanvasGroup>();
            bb.count = n;
            return bb;
        }
    }
}
