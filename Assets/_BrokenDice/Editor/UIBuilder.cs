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
        private const string UIPrefabDir = Root + "/Prefabs/UI";
        private const string ArtDir = Root + "/Art/UI";
        public const string HudPrefabPath = UIPrefabDir + "/GameHUD.prefab";
        private const string DiceIconPath = UIPrefabDir + "/DiceIcon.prefab";
        private const string DamageNumberPath = UIPrefabDir + "/DamageNumber.prefab";
        private const string EnemyBarPath = UIPrefabDir + "/EnemyHealthBar.prefab";
        private const string EliteLabelPath = UIPrefabDir + "/EliteLabel.prefab";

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

            LoadOrBuild(HudPrefabPath, overwrite, () => BuildHud(diceIcon, damageNumber, enemyBar));

            // Eski HUD prefabında sonradan eklenen bağlantılar boşsa doldurulur (yerleşim değişiklikleri korunur)
            PatchHud(eliteLabel);
            return AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        }

        private static void PatchHud(EliteLabelView eliteLabel)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            bool changed = false;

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

        private static GameObject BuildEliteLabel()
        {
            GameObject root = UIObject("EliteLabel", null);
            Size(root, 360f, 32f);
            Text(root, UITextKey.EliteLabel, "ELİT");
            root.AddComponent<EliteLabelView>();
            return root;
        }

        private static GameObject LoadOrBuild(string path, bool overwrite, System.Func<GameObject> build)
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

        private static GameObject UIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        private static ThemedImage Themed(GameObject go, UIImageKey key)
        {
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            ThemedImage themed = go.AddComponent<ThemedImage>();
            themed.Key = key;
            themed.Apply();
            return themed;
        }

        private static TMP_Text Text(GameObject go, UITextKey key, string value)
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

        private static void Size(GameObject go, float width, float height)
        {
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(GameObject go, float inset)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Corner(GameObject go, Vector2 corner, Vector2 position)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.anchoredPosition = position;
        }

        private static void Fit(GameObject go)
        {
            ContentSizeFitter fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static void Wire(Object target, string property, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
