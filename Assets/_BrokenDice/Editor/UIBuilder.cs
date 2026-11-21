using BrokenDice.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// UI teması ve UI prefablarını oluşturan editör aracı.
    ///
    /// GÖRSEL EKLEME AKIŞI (sanatçı/tasarımcı için):
    /// 1) Görseli Assets/_BrokenDice/Art/UI klasörüne at, Texture Type = Sprite (2D and UI) yap.
    ///    Çerçeve/panel gibi esneyecek görsellerde Sprite Editor'dan kenar (border) ayarla.
    /// 2) Assets/_BrokenDice/Resources/UI/UITheme dosyasını seç.
    /// 3) İlgili satırda (örn. DiceInHand) Sprite alanına görseli sürükle. Çerçeveyse Sprite Type = Sliced.
    /// 4) Bitti. Oyundaki tüm kopyalar değişir; prefab ya da koda dokunmak gerekmez.
    /// Yerleşimi (boyut, konum) değiştirmek için Prefabs/UI altındaki prefabları düzenle.
    /// </summary>
    public static class UIBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        public const string ThemePath = Root + "/Resources/UI/UITheme.asset";
        internal const string UIPrefabDir = Root + "/Prefabs/UI";
        private const string ArtDir = Root + "/Art/UI";
        public const string HudPrefabPath = UIPrefabDir + "/GameHUD.prefab";
        private const string DiceIconPath = UIPrefabDir + "/DiceIcon.prefab";
        private const string DamageNumberPath = UIPrefabDir + "/DamageNumber.prefab";
        private const string EnemyBarPath = UIPrefabDir + "/EnemyHealthBar.prefab";
        private const string EliteLabelPath = UIPrefabDir + "/EliteLabel.prefab";
        internal const string BoonCardPath = UIPrefabDir + "/BoonCard.prefab";
        private const string BoonSlotPath = UIPrefabDir + "/BoonSlot.prefab";

        // ------------------------------------------------------------------ Menüler

        [MenuItem("Broken Dice/UI/Temayı Güncelle (eksik anahtarları ekle)", priority = 20)]
        public static void EnsureThemeMenu()
        {
            UITheme theme = EnsureTheme();
            Selection.activeObject = theme;
            Debug.Log("[Broken Dice] UI teması hazır: " + ThemePath);
        }

        [MenuItem("Broken Dice/UI/UI Prefablarını Yeniden Oluştur (üzerine yazar)", priority = 21)]
        public static void RebuildPrefabsMenu()
        {
            if (!CheckTextMeshPro()) return;
            if (!EditorUtility.DisplayDialog("UI prefabları yeniden oluşturulsun mu?",
                    "Prefabs/UI altındaki prefablarda elle yaptığın yerleşim değişiklikleri silinir. Tema dosyasındaki görseller korunur.",
                    "Yeniden oluştur", "Vazgeç")) return;

            BuildPrefabs(true);
            Debug.Log("[Broken Dice] UI prefabları yeniden oluşturuldu. Sahneyi güncellemek için Test Arenası'nı yeniden oluştur.");
        }

        /// <summary>TextMeshPro temel dosyaları yoksa kullanıcıyı yönlendirir.</summary>
        public static bool CheckTextMeshPro()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") != null) return true;

            EditorUtility.DisplayDialog("TextMeshPro dosyaları gerekli",
                "UI yazıları için TextMeshPro temel dosyaları gerekiyor.\n\nAçılacak pencerede 'Import TMP Essentials' butonuna bas, içe aktarma bitince menüyü tekrar çalıştır.",
                "Tamam");
            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources");
            return false;
        }

        // ------------------------------------------------------------------ Tema

        /// <summary>Tema dosyasını oluşturur ya da eksik anahtarları ekler. Atanmış görsellere dokunmaz.</summary>
        public static UITheme EnsureTheme()
        {
            EnsureFolder(Root + "/Resources/UI");
            EnsureFolder(ArtDir);

            UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            if (theme.FallbackSprite == null)
            {
                theme.FallbackSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            }

            Color gold = new Color(0.95f, 0.76f, 0.31f);

            // Görseller: gri kutu renkleri (sprite atanınca bu renkler kullanılmaz)
            theme.AddIfMissing(Img(UIImageKey.DiceInHand, gold, true));
            theme.AddIfMissing(Img(UIImageKey.DiceInAir, new Color(gold.r, gold.g, gold.b, 0.45f), true));
            theme.AddIfMissing(Img(UIImageKey.DiceCracked, new Color(0.72f, 0.27f, 0.2f), true));
            theme.AddIfMissing(Img(UIImageKey.DiceSlotEmpty, new Color(1f, 1f, 1f, 0.08f), true));
            theme.AddIfMissing(Img(UIImageKey.DiceCrackTimer, new Color(1f, 0.85f, 0.6f, 0.9f), false));
            theme.AddIfMissing(Img(UIImageKey.EnemyBarBack, new Color(0f, 0f, 0f, 0.65f), false));
            theme.AddIfMissing(Img(UIImageKey.EnemyBarFill, new Color(0.86f, 0.2f, 0.18f), false));
            theme.AddIfMissing(Img(UIImageKey.EnemyBarTrail, new Color(1f, 0.9f, 0.75f, 0.9f), false));
            theme.AddIfMissing(Img(UIImageKey.PanelBackground, new Color(0.05f, 0.045f, 0.06f, 0.72f), true));
            theme.AddIfMissing(Img(UIImageKey.DeathBackground, new Color(0.03f, 0.02f, 0.03f, 0.88f), false));
            theme.AddIfMissing(Img(UIImageKey.CurrencyIcon, gold, true));

            // Yazılar
            theme.AddIfMissing(Txt(UITextKey.DamageNormal, Color.white, 36f, FontStyles.Bold, 0.2f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.DamageCritical, new Color(1f, 0.78f, 0.22f), 54f, FontStyles.Bold, 0.25f, new Color(0.25f, 0.05f, 0f)));
            theme.AddIfMissing(Txt(UITextKey.DieResult, gold, 30f, FontStyles.Bold, 0.2f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.DiceLabel, new Color(0.12f, 0.09f, 0.05f), 20f, FontStyles.Bold, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.Currency, new Color(0.96f, 0.9f, 0.74f), 34f, FontStyles.Bold, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.Title, new Color(0.96f, 0.9f, 0.74f), 76f, FontStyles.Bold, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.Body, new Color(0.8f, 0.75f, 0.66f), 34f, FontStyles.Italic, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.Hint, new Color(0.62f, 0.58f, 0.5f), 26f, FontStyles.Normal, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.EliteLabel, new Color(0.85f, 0.6f, 1f), 20f, FontStyles.Bold, 0.2f, Color.black));

            // Lütuf ekranı ve yuvaları
            theme.AddIfMissing(Img(UIImageKey.BoonCard, new Color(0.09f, 0.08f, 0.11f, 0.96f), true));
            theme.AddIfMissing(Img(UIImageKey.BoonCardLocked, new Color(0.06f, 0.055f, 0.07f, 0.9f), true));
            theme.AddIfMissing(Img(UIImageKey.CardHighlight, gold, true));
            theme.AddIfMissing(Img(UIImageKey.BoonIconFallback, Color.white, true));
            theme.AddIfMissing(Img(UIImageKey.BoonSlot, new Color(0f, 0f, 0f, 0.5f), true));
            theme.AddIfMissing(Img(UIImageKey.ScreenDim, new Color(0.02f, 0.015f, 0.03f, 0.82f), false));
            theme.AddIfMissing(Txt(UITextKey.BoonTitle, new Color(0.96f, 0.9f, 0.74f), 30f, FontStyles.Bold, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.BoonBody, new Color(0.85f, 0.82f, 0.76f), 22f, FontStyles.Normal, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.BoonRequirement, new Color(0.62f, 0.58f, 0.5f), 18f, FontStyles.Bold, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.BoonFlavor, new Color(0.6f, 0.56f, 0.5f), 18f, FontStyles.Italic, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.ScreenTitle, gold, 56f, FontStyles.Bold, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.Prompt, new Color(0.8f, 0.75f, 0.66f), 24f, FontStyles.Normal, 0f, Color.black));
            theme.AddIfMissing(Txt(UITextKey.SlotLetter, new Color(0.08f, 0.06f, 0.04f), 24f, FontStyles.Bold, 0f, Color.black));

            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        private static UITheme.ImageStyle Img(UIImageKey key, Color fallback, bool rounded)
        {
            return new UITheme.ImageStyle { key = key, fallbackColor = fallback, roundedFallback = rounded };
        }

        private static UITheme.TextStyle Txt(UITextKey key, Color color, float size, FontStyles style, float outline, Color outlineColor)
        {
            return new UITheme.TextStyle { key = key, color = color, fontSize = size, fontStyle = style, outlineWidth = outline, outlineColor = outlineColor };
        }

        // ------------------------------------------------------------------ Prefablar

        /// <summary>UI prefablarını oluşturur. overwrite = false ise var olanlara dokunmaz. HUD prefabını döndürür.</summary>
        public static GameObject BuildPrefabs(bool overwrite)
        {
            EnsureTheme();
            EnsureFolder(UIPrefabDir);

            DiceIconView diceIcon = LoadOrBuild(DiceIconPath, overwrite, BuildDiceIcon).GetComponent<DiceIconView>();
            DamageNumberView damageNumber = LoadOrBuild(DamageNumberPath, overwrite, BuildDamageNumber).GetComponent<DamageNumberView>();
            EnemyHealthBarView enemyBar = LoadOrBuild(EnemyBarPath, overwrite, BuildEnemyBar).GetComponent<EnemyHealthBarView>();
            EliteLabelView eliteLabel = LoadOrBuild(EliteLabelPath, overwrite, BuildEliteLabel).GetComponent<EliteLabelView>();
            BoonCardView boonCard = LoadOrBuild(BoonCardPath, overwrite, BuildBoonCard).GetComponent<BoonCardView>();
            RectTransform boonSlot = (RectTransform)LoadOrBuild(BoonSlotPath, overwrite, BuildBoonSlot).transform;

            LoadOrBuild(HudPrefabPath, overwrite, () => BuildHud(diceIcon, damageNumber, enemyBar));

            // Eski HUD prefabında sonradan eklenen bağlantılar boşsa doldurulur (yerleşim değişiklikleri korunur)
            PatchHud(eliteLabel, boonCard, boonSlot);
            return AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        }

        private static void PatchHud(EliteLabelView eliteLabel, BoonCardView boonCard, RectTransform boonSlot)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            bool changed = false;

            // Lütuf seçim ekranı yoksa eklenir (ölüm ekranının altında kalır)
            if (root.GetComponentInChildren<BoonChoiceScreen>(true) == null)
            {
                GameObject screen = BuildBoonScreen(root.transform, boonCard);
                DeathScreen death = root.GetComponentInChildren<DeathScreen>(true);
                if (death != null) screen.transform.SetSiblingIndex(death.transform.GetSiblingIndex());
                changed = true;
            }

            // Sol alttaki Lütuf yuvaları yoksa eklenir
            if (root.GetComponentInChildren<BoonSlotsHUD>(true) == null)
            {
                Transform holder = root.transform.Find("BuffSlots_Asama7");
                GameObject slots = holder != null ? holder.gameObject : UIObject("BoonSlots", root.transform);
                slots.name = "BoonSlots";
                Corner(slots, new Vector2(0f, 0f), new Vector2(32f, 32f));
                HorizontalLayoutGroup row = slots.GetComponent<HorizontalLayoutGroup>();
                if (row == null) row = slots.AddComponent<HorizontalLayoutGroup>();
                row.spacing = 8f;
                row.childAlignment = TextAnchor.LowerLeft;
                row.childControlWidth = row.childControlHeight = true;
                row.childForceExpandWidth = row.childForceExpandHeight = false;
                if (slots.GetComponent<ContentSizeFitter>() == null) Fit(slots);
                BoonSlotsHUD hud = slots.AddComponent<BoonSlotsHUD>();
                Wire(hud, "slotPrefab", boonSlot);
                Wire(hud, "container", slots.transform);
                changed = true;
            }

            EnemyHealthBars bars = root.GetComponentInChildren<EnemyHealthBars>(true);
            if (bars != null)
            {
                SerializedObject so = new SerializedObject(bars);
                SerializedProperty p = so.FindProperty("labelPrefab");
                if (p.objectReferenceValue == null)
                {
                    p.objectReferenceValue = eliteLabel;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
            }

            if (changed) PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static GameObject BuildBoonCard()
        {
            GameObject root = UIObject("BoonCard", null);
            Size(root, 300f, 400f);
            Image hit = root.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f); // Fare olayları için görünmez yüzey
            LayoutElement le = root.AddComponent<LayoutElement>();
            le.preferredWidth = 300f;
            le.preferredHeight = 400f;

            GameObject body = UIObject("Body", root.transform);
            Stretch(body, 0f);

            GameObject frame = UIObject("Frame", body.transform);
            Stretch(frame, -7f);
            ThemedImage frameImage = Themed(frame, UIImageKey.CardHighlight);
            frame.SetActive(false);

            GameObject bg = UIObject("Background", body.transform);
            Stretch(bg, 0f);
            ThemedImage bgImage = Themed(bg, UIImageKey.BoonCard);

            GameObject stripe = UIObject("StatStripe", body.transform);
            TopBand(stripe, 6f, 8f, 10f);
            Image stripeImage = stripe.AddComponent<Image>();
            stripeImage.raycastTarget = false;

            GameObject icon = UIObject("Icon", body.transform);
            RectTransform iconRt = (RectTransform)icon.transform;
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 1f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, -62f);
            iconRt.sizeDelta = new Vector2(72f, 72f);
            ThemedImage iconImage = Themed(icon, UIImageKey.BoonIconFallback);

            TMP_Text title = Text(UIObject("Title", body.transform), UITextKey.BoonTitle, "Lütuf");
            TopBand(title.gameObject, 108f, 42f, 16f);
            title.textWrappingMode = TextWrappingModes.Normal;

            TMP_Text req = Text(UIObject("Requirement", body.transform), UITextKey.BoonRequirement, "Şart: Güç 10");
            TopBand(req.gameObject, 152f, 28f, 16f);

            TMP_Text desc = Text(UIObject("Description", body.transform), UITextKey.BoonBody, "Etki açıklaması");
            RectTransform descRt = (RectTransform)desc.transform;
            descRt.anchorMin = Vector2.zero;
            descRt.anchorMax = Vector2.one;
            descRt.offsetMin = new Vector2(18f, 74f);
            descRt.offsetMax = new Vector2(-18f, -188f);
            desc.alignment = TextAlignmentOptions.Top;
            desc.textWrappingMode = TextWrappingModes.Normal;

            TMP_Text flavor = Text(UIObject("Flavor", body.transform), UITextKey.BoonFlavor, "");
            BottomBand(flavor.gameObject, 40f, 34f, 16f);
            flavor.textWrappingMode = TextWrappingModes.Normal;

            TMP_Text key = Text(UIObject("KeyHint", body.transform), UITextKey.Prompt, "[1]");
            BottomBand(key.gameObject, 8f, 30f, 16f);

            GameObject flash = UIObject("Flash", body.transform);
            Stretch(flash, 0f);
            Image flashImage = flash.AddComponent<Image>();
            flashImage.color = new Color(1f, 1f, 1f, 0f);
            flashImage.raycastTarget = false;

            BoonCardView view = root.AddComponent<BoonCardView>();
            Wire(view, "background", bgImage);
            Wire(view, "highlightFrame", frameImage);
            Wire(view, "statStripe", stripeImage);
            Wire(view, "icon", iconImage.Image);
            Wire(view, "title", title);
            Wire(view, "requirement", req);
            Wire(view, "description", desc);
            Wire(view, "flavor", flavor);
            Wire(view, "keyHint", key);
            Wire(view, "flash", flashImage);
            Wire(view, "layout", le);
            Wire(view, "body", body.transform);
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("compactSize").vector2Value = new Vector2(200f, 225f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private static GameObject BuildBoonSlot()
        {
            GameObject root = UIObject("BoonSlot", null);
            Size(root, 56f, 56f);
            Themed(root, UIImageKey.BoonSlot);
            LayoutElement le = root.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 56f;

            GameObject icon = UIObject("Icon", root.transform);
            Stretch(icon, 6f);
            Themed(icon, UIImageKey.BoonIconFallback);
            icon.SetActive(false);

            GameObject letter = UIObject("Letter", root.transform);
            Stretch(letter, 0f);
            Text(letter, UITextKey.SlotLetter, "L");
            letter.SetActive(false);
            return root;
        }

        private static GameObject BuildBoonScreen(Transform parent, BoonCardView cardPrefab)
        {
            GameObject screen = UIObject("BoonChoiceScreen", parent);
            Stretch(screen, 0f);
            ThemedImage dim = Themed(screen, UIImageKey.ScreenDim);
            dim.Image.raycastTarget = true; // Arkadaki tıklamaları engeller
            screen.AddComponent<CanvasGroup>();

            TMP_Text title = Text(UIObject("Title", screen.transform), UITextKey.ScreenTitle, "LÜTUF SEÇ");
            MiddleBand(title.gameObject, 290f, 360f);

            GameObject row = UIObject("CardRow", screen.transform);
            RectTransform rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = rowRt.anchorMax = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(1880f, 460f);
            HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 28f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            TMP_Text prompt = Text(UIObject("Prompt", screen.transform), UITextKey.Prompt, "");
            MiddleBand(prompt.gameObject, -330f, -280f);

            BoonChoiceScreen component = screen.AddComponent<BoonChoiceScreen>();
            Wire(component, "cardPrefab", cardPrefab);
            Wire(component, "cardRow", row.transform);
            Wire(component, "titleText", title);
            Wire(component, "promptText", prompt);
            return screen;
        }

        /// <summary>Üstten verilen uzaklıkta, verilen yükseklikte yatay şerit.</summary>
        internal static void TopBand(GameObject go, float fromTop, float height, float side)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(side, -fromTop - height);
            rt.offsetMax = new Vector2(-side, -fromTop);
        }

        /// <summary>Alttan verilen uzaklıkta, verilen yükseklikte yatay şerit.</summary>
        internal static void BottomBand(GameObject go, float fromBottom, float height, float side)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.offsetMin = new Vector2(side, fromBottom);
            rt.offsetMax = new Vector2(-side, fromBottom + height);
        }

        /// <summary>Ekran ortasına göre (y alt, y üst) arasında tam genişlik şerit.</summary>
        internal static void MiddleBand(GameObject go, float yMin, float yMax)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(0f, yMin);
            rt.offsetMax = new Vector2(0f, yMax);
        }

        private static GameObject BuildEliteLabel()
        {
            GameObject root = UIObject("EliteLabel", null);
            Size(root, 360f, 32f);
            Text(root, UITextKey.EliteLabel, "ELİT");
            root.AddComponent<EliteLabelView>();
            return root;
        }

        internal static GameObject LoadOrBuild(string path, bool overwrite, System.Func<GameObject> build)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !overwrite) return existing;

            GameObject instance = build();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        private static GameObject BuildDiceIcon()
        {
            GameObject root = UIObject("DiceIcon", null);
            Size(root, 72f, 72f);
            ThemedImage slot = Themed(root, UIImageKey.DiceSlotEmpty);
            LayoutElement le = root.AddComponent<LayoutElement>();
            le.preferredWidth = 72f;
            le.preferredHeight = 72f;

            GameObject die = UIObject("Die", root.transform);
            Stretch(die, 8f);
            ThemedImage dieImage = Themed(die, UIImageKey.DiceInHand);

            GameObject label = UIObject("FacesLabel", die.transform);
            Stretch(label, 0f);
            TMP_Text labelText = Text(label, UITextKey.DiceLabel, "d6");

            GameObject timer = UIObject("CrackTimer", root.transform);
            RectTransform t = (RectTransform)timer.transform;
            t.anchorMin = new Vector2(0f, 0f);
            t.anchorMax = new Vector2(1f, 0f);
            t.offsetMin = new Vector2(8f, 4f);
            t.offsetMax = new Vector2(-8f, 10f);
            Themed(timer, UIImageKey.DiceCrackTimer);

            DiceIconView view = root.AddComponent<DiceIconView>();
            Wire(view, "slot", slot);
            Wire(view, "die", dieImage);
            Wire(view, "crackTimer", t);
            Wire(view, "facesLabel", labelText);
            return root;
        }

        private static GameObject BuildDamageNumber()
        {
            GameObject root = UIObject("DamageNumber", null);
            Size(root, 220f, 90f);
            Text(root, UITextKey.DamageNormal, "24");
            root.AddComponent<DamageNumberView>();
            return root;
        }

        private static GameObject BuildEnemyBar()
        {
            GameObject root = UIObject("EnemyHealthBar", null);
            Size(root, 90f, 12f);
            CanvasGroup group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Themed(root, UIImageKey.EnemyBarBack);

            GameObject trail = UIObject("Trail", root.transform);
            Stretch(trail, 2f);
            Themed(trail, UIImageKey.EnemyBarTrail);

            GameObject fill = UIObject("Fill", root.transform);
            Stretch(fill, 2f);
            Themed(fill, UIImageKey.EnemyBarFill);

            EnemyHealthBarView view = root.AddComponent<EnemyHealthBarView>();
            Wire(view, "fill", fill.transform);
            Wire(view, "trail", trail.transform);
            return root;
        }

        private static GameObject BuildHud(DiceIconView diceIcon, DamageNumberView damageNumber, EnemyHealthBarView enemyBar)
        {
            // Kök tuval
            GameObject root = new GameObject("GameHUD", typeof(RectTransform));
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            // Dünya katmanı: can barları ve uçan sayılar (panellerin altında kalır)
            GameObject world = UIObject("WorldLayer", root.transform);
            Stretch(world, 0f);

            GameObject bars = UIObject("EnemyHealthBars", world.transform);
            Stretch(bars, 0f);
            Wire(bars.AddComponent<EnemyHealthBars>(), "prefab", enemyBar);

            GameObject numbers = UIObject("DamageNumbers", world.transform);
            Stretch(numbers, 0f);
            Canvas numbersCanvas = numbers.AddComponent<Canvas>();
            numbersCanvas.overrideSorting = true;
            numbersCanvas.sortingOrder = 6;
            Wire(numbers.AddComponent<DamageNumbers>(), "prefab", damageNumber);

            // Zar göstergesi: sol üst
            GameObject dicePanel = UIObject("DicePanel", root.transform);
            Corner(dicePanel, new Vector2(0f, 1f), new Vector2(32f, -32f));
            Themed(dicePanel, UIImageKey.PanelBackground);
            HorizontalLayoutGroup diceLayout = dicePanel.AddComponent<HorizontalLayoutGroup>();
            diceLayout.padding = new RectOffset(12, 12, 12, 12);
            diceLayout.spacing = 10f;
            diceLayout.childControlWidth = diceLayout.childControlHeight = true;
            diceLayout.childForceExpandWidth = diceLayout.childForceExpandHeight = false;
            Fit(dicePanel);
            DiceHUD diceHud = dicePanel.AddComponent<DiceHUD>();
            Wire(diceHud, "iconPrefab", diceIcon);
            Wire(diceHud, "container", dicePanel.transform);

            // Kırıntı sayacı: sağ üst
            GameObject currencyPanel = UIObject("CurrencyPanel", root.transform);
            Corner(currencyPanel, new Vector2(1f, 1f), new Vector2(-32f, -32f));
            Themed(currencyPanel, UIImageKey.PanelBackground);
            HorizontalLayoutGroup curLayout = currencyPanel.AddComponent<HorizontalLayoutGroup>();
            curLayout.padding = new RectOffset(16, 20, 10, 10);
            curLayout.spacing = 12f;
            curLayout.childAlignment = TextAnchor.MiddleLeft;
            curLayout.childControlWidth = curLayout.childControlHeight = true;
            curLayout.childForceExpandWidth = curLayout.childForceExpandHeight = false;
            Fit(currencyPanel);

            GameObject icon = UIObject("Icon", currencyPanel.transform);
            Themed(icon, UIImageKey.CurrencyIcon);
            LayoutElement iconLe = icon.AddComponent<LayoutElement>();
            iconLe.preferredWidth = iconLe.preferredHeight = 36f;

            GameObject amount = UIObject("Amount", currencyPanel.transform);
            TMP_Text amountText = Text(amount, UITextKey.Currency, "0");
            amountText.alignment = TextAlignmentOptions.MidlineLeft;
            amount.AddComponent<LayoutElement>().minWidth = 60f;

            CurrencyCounter counter = currencyPanel.AddComponent<CurrencyCounter>();
            Wire(counter, "amountText", amountText);
            Wire(counter, "pulseTarget", icon.transform);

            // Lütuf yuvaları için ayrılmış yer: sol alt (Aşama 7)
            GameObject buffs = UIObject("BuffSlots_Asama7", root.transform);
            Corner(buffs, new Vector2(0f, 0f), new Vector2(32f, 32f));
            Size(buffs, 600f, 72f);

            // Ölüm ekranı
            GameObject death = UIObject("DeathScreen", root.transform);
            Stretch(death, 0f);
            Themed(death, UIImageKey.DeathBackground);
            death.AddComponent<CanvasGroup>();

            GameObject content = UIObject("Content", death.transform);
            Stretch(content, 0f);
            VerticalLayoutGroup v = content.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.MiddleCenter;
            v.spacing = 18f;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            TMP_Text title = Text(UIObject("Title", content.transform), UITextKey.Title, "Zarların kırıldı.");
            TMP_Text body = Text(UIObject("Body", content.transform), UITextKey.Body, "Kader seni geri çekiyor...");
            TMP_Text hint = Text(UIObject("Hint", content.transform), UITextKey.Hint, "[R] Yeniden dene");

            DeathScreen deathScreen = death.AddComponent<DeathScreen>();
            Wire(deathScreen, "titleText", title);
            Wire(deathScreen, "bodyText", body);
            Wire(deathScreen, "hintText", hint);

            return root;
        }

        // ------------------------------------------------------------------ Yardımcılar

        internal static GameObject UIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        internal static ThemedImage Themed(GameObject go, UIImageKey key)
        {
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            ThemedImage themed = go.AddComponent<ThemedImage>();
            themed.Key = key;
            themed.Apply();
            return themed;
        }

        internal static TMP_Text Text(GameObject go, UITextKey key, string value)
        {
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            ThemedText themed = go.AddComponent<ThemedText>();
            themed.Key = key;
            themed.Apply();
            return text;
        }

        internal static void Size(GameObject go, float width, float height)
        {
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
        }

        internal static void Stretch(GameObject go, float inset)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        internal static void Corner(GameObject go, Vector2 corner, Vector2 position)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.anchoredPosition = position;
        }

        internal static void Fit(GameObject go)
        {
            ContentSizeFitter fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        internal static void Wire(Object target, string property, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
