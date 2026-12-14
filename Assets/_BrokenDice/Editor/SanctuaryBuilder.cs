using System.Collections.Generic;
using System.Linq;
using BrokenDice.Boons;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.Sanctuary;
using BrokenDice.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Son Sığınak'ı (lobi) gri kutu olarak kurar: yüzen platform, tanrının zarı, üç dost karakter ve zindan kapısı.
    /// Menü: Broken Dice > Geliştirici > Sığınak Oluştur
    ///
    /// - Tüccar: kalıcı eşya marketi (stat şartlı, 6 yuva)
    /// - Eğitmen: stat yükseltme
    /// - Zar Ustası: zarları tek tek yüz yükseltme (d4 → d6 → d8 → d10 → d12 → d20)
    /// Eşyalar ve fiyatlar Resources/Sanctuary/SanctuaryCatalog dosyasındadır (sadece yoksa oluşturulur; ayarların korunur).
    /// </summary>
    public static class SanctuaryBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string ScenePath = Root + "/Scenes/Sanctuary.unity";
        private const string RelicDir = Root + "/Data/Relics";
        private const string CatalogPath = Root + "/Resources/Sanctuary/SanctuaryCatalog.asset";
        private const string UIPrefabPath = UIBuilder.UIPrefabDir + "/SanctuaryUI.prefab";

        [MenuItem("Broken Dice/Geliştirici/Sığınak Oluştur", priority = 2)]
        public static void BuildSanctuary()
        {
            if (!UIBuilder.CheckTextMeshPro()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            DevArenaBuilder.CoreAssets core = DevArenaBuilder.BuildCoreAssets();
            EnsureCatalog();
            GameObject uiPrefab = BuildUIPrefab();

            Material npcMerchant = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Tuccar", new Color(0.55f, 0.35f, 0.75f));
            Material npcTrainer = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Egitmen", new Color(0.8f, 0.3f, 0.25f));
            Material npcDice = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_ZarUstasi", new Color(0.9f, 0.88f, 0.8f));
            Material portalMat = DevArenaBuilder.GetOrCreateMaterial("GB_Portal", new Color(0.35f, 0.2f, 0.6f), new Color(0.5f, 0.25f, 1f) * 1.5f);
            Material doorMat = DevArenaBuilder.GetOrCreateMaterial("GB_Kapi", new Color(0.36f, 0.26f, 0.18f));

            // Yeni sahne açılınca bellekteki prefab referansları boşalabildiği için dosyadan yeniden yüklenir
            string playerPath = AssetDatabase.GetAssetPath(core.player);
            string hudPath = AssetDatabase.GetAssetPath(core.hud);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
            GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath);
            uiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIPrefabPath);

            BuildLayout(core.floor, core.wall, core.cover, core.accent, doorMat);

            // Kat planındaki yerler (kare koordinatı: sütun, satır; kuzey yukarıda)
            Npc("Egitmen", "EĞİTMEN", "Stat yükselt", SanctuaryRole.Trainer, Grid(23.5f, 3.5f), 180f, npcTrainer, core.accent);
            TrainingDummy(Grid(21f, 3f), core.cover, doorMat);
            Npc("ZarUstasi", "ZAR USTASI", "Yüz yükseltme", SanctuaryRole.DiceMaster, Grid(41f, 4f), 200f, npcDice, core.accent);
            Anvil(Grid(43f, 3f), core.cover, core.accent);
            Npc("Tuccar", "TÜCCAR", "Kalıcı eşyalar", SanctuaryRole.Merchant, Grid(24.5f, 21.5f), 20f, npcMerchant, core.accent);
            MerchantCounter(Grid(24.5f, 21.5f), 20f, doorMat);
            Portal(Grid(46.3f, 13f), -90f, doorMat, portalMat);
            Decor();

            // Yeni karakterler (model yok: yer tutucu şekiller, model gelince "Gorunus" altı değişir)
            Fox(Grid(33.5f, 16f));
            WhisperSpirit(Grid(15f, 16.5f));
            MaskedStranger(Grid(8f, 6.5f));

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = Grid(5.5f, 10f) + Vector3.up * 0.05f;
            player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            DevArenaBuilder.AddCameraAndUI(player.transform, hudPrefab);
            Camera.main.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
            // Sığınak savaşsız bir merkez: kamera daha yakın, eşyalar ve karakterler okunur olsun
            var rig = Camera.main.GetComponent<BrokenDice.CameraSystem.IsometricCameraRig>();
            if (rig != null)
            {
                var rigSo = new SerializedObject(rig);
                rigSo.FindProperty("orthographicSize").floatValue = SanctuaryOrthoSize;
                rigSo.ApplyModifiedPropertiesWithoutUndo();
            }
            if (KitAvailable) SanctuaryLighting();
            PrefabUtility.InstantiatePrefab(uiPrefab);

            EditorSceneManager.SaveScene(scene, ScenePath);
            DevArenaBuilder.AddSceneToBuildSettings(ScenePath);
            MenuBuilder.ArrangeBuildOrder();
            Selection.activeGameObject = player;
            Debug.Log("[Broken Dice] Sığınak kuruldu: " + ScenePath + "  |  E / kolda X: konuş  ·  Zindan kapısı açık olan en yüksek bölüme götürür. Test için: Broken Dice > Geliştirici > Kayıt: +1000 Kırıntı");
        }

        // ------------------------------------------------------------------ Kayıt araçları

        [MenuItem("Broken Dice/Geliştirici/Kayıt: +1000 Kırıntı", priority = 30)]
        public static void AddCurrency()
        {
            if (!Application.isPlaying) SaveSystem.Load();
            Currency.Add(1000);
            SaveSystem.Save();
            Debug.Log($"[Broken Dice] +1000 Kırıntı. Toplam: {Currency.Amount}");
        }

        [MenuItem("Broken Dice/Geliştirici/Kayıt: Sıfırla", priority = 31)]
        public static void ResetSave()
        {
            if (!EditorUtility.DisplayDialog("Kayıt sıfırlansın mı?", "Kırıntılar, statlar, zarlar, eşyalar ve açılan zindanlar silinir.", "Sıfırla", "Vazgeç")) return;
            SaveSystem.Delete();
            Debug.Log("[Broken Dice] Kayıt silindi: " + SaveSystem.FilePath);
        }

        [MenuItem("Broken Dice/Geliştirici/Kayıt: Dosyayı Göster", priority = 32)]
        public static void RevealSave()
        {
            if (!System.IO.File.Exists(SaveSystem.FilePath)) SaveSystem.Save();
            EditorUtility.RevealInFinder(SaveSystem.FilePath);
        }

        [MenuItem("Broken Dice/Geliştirici/Ekonomi Günlüğünü Göster", priority = 33)]
        public static void RevealEconomyLog()
        {
            if (!System.IO.File.Exists(RunStats.FilePath))
            {
                EditorUtility.DisplayDialog("Ekonomi günlüğü yok", "Henüz biten bir koşu yok. Bir bölümü bitir ya da öl; her koşu bir satır ekler.", "Tamam");
                return;
            }
            EditorUtility.RevealInFinder(RunStats.FilePath);
        }

        // ------------------------------------------------------------------ Katalog ve eşyalar

        public static SanctuaryCatalog EnsureCatalog()
        {
            UIBuilder.EnsureFolder(RelicDir);
            UIBuilder.EnsureFolder(Root + "/Resources/Sanctuary");

            List<RelicDefinition> all = new List<RelicDefinition>
            {
                // Güç: hasar
                Relic("KemikYumruk", "Kemik Yumruk", "Taban hasarın +2 olur.", "Biri bunu taşırken ölmüş. Sen daha dikkatli ol.", StatType.Strength, 6, 80,
                    E(BoonEffectType.StrengthFlat, 2f)),
                Relic("AgirEl", "Ağır El", "Bütün zar hasarın %10 artar.", "", StatType.Strength, 10, 180,
                    E(BoonEffectType.DamagePercent, 0.1f)),
                Relic("KirikOrs", "Kırık Örs", "Taban hasar +5, kritikler ×2,25 vurur.", "Kırık ama hâlâ döver.", StatType.Strength, 15, 350,
                    E(BoonEffectType.StrengthFlat, 5f), E(BoonEffectType.CriticalMultiplier, 0.25f)),
                Relic("DevinZari", "Devin Zarı", "Bütün zar hasarın %25 artar.", "Sahibi büyüktü. Mezarı da.", StatType.Strength, 20, 600,
                    E(BoonEffectType.DamagePercent, 0.25f)),

                // Çeviklik: hız ve dash
                Relic("TuyBilek", "Tüy Bilek", "Zarın %10 daha hızlı gidip döner.", "", StatType.Agility, 6, 80,
                    E(BoonEffectType.ThrowSpeedPercent, 0.1f)),
                Relic("RuzgarPelerini", "Rüzgâr Pelerini", "Dash bekleme süresi %15 kısalır.", "Rüzgâr dahil değil.", StatType.Agility, 10, 180,
                    E(BoonEffectType.DashCooldownPercent, 0.15f)),
                Relic("SessizAdim", "Sessiz Adım", "Zar %15 hızlanır, dash bekleme süresi %10 kısalır.", "", StatType.Agility, 15, 350,
                    E(BoonEffectType.ThrowSpeedPercent, 0.15f), E(BoonEffectType.DashCooldownPercent, 0.1f)),
                Relic("GolgeKanat", "Gölge Kanat", "Dash bekleme süresi %30 kısalır, dokunulmazlık +0,15 sn.", "Gölgeler de kaçar.", StatType.Agility, 20, 600,
                    E(BoonEffectType.DashCooldownPercent, 0.3f), E(BoonEffectType.InvulnerabilitySeconds, 0.15f)),

                // Zekâ: zar sonucu ve kritik
                Relic("SayiciGozluk", "Sayıcı Gözlük", "Zarın dönme süresi %10 kısalır.", "Sayıları daha erken görürsün.", StatType.Intellect, 6, 80,
                    E(BoonEffectType.SpinTimePercent, 0.1f)),
                Relic("KaderDefteri", "Kader Defteri", "En düşük atış 1 değil 2'dir.", "Bazı sayfalar yırtılmış. 1'ler orada yazıyordu.", StatType.Intellect, 10, 180,
                    E(BoonEffectType.MinRoll, 2f)),
                Relic("UcuncuGoz", "Üçüncü Göz", "Zarın en yüksek iki yüzü de kritik sayılır.", "", StatType.Intellect, 15, 350,
                    E(BoonEffectType.CritFaceBonus, 1f)),
                Relic("KehanetTasi", "Kehanet Taşı", "Dönme süresi %20 kısalır, kritikler ×2,5 vurur.", "Sonucu biliyor. Söylemiyor.", StatType.Intellect, 20, 600,
                    E(BoonEffectType.SpinTimePercent, 0.2f), E(BoonEffectType.CriticalMultiplier, 0.5f)),

                // Dayanıklılık: hayatta kalma
                Relic("KemikTilsim", "Kemik Tılsım", "Vurulduktan sonraki dokunulmazlık +0,2 sn.", "", StatType.Vitality, 6, 80,
                    E(BoonEffectType.InvulnerabilitySeconds, 0.2f)),
                Relic("SabirTespihi", "Sabır Tespihi", "Çatlak zarlar yerde 1,5 sn daha bekler.", "Her boncuk bir saniye.", StatType.Vitality, 10, 180,
                    E(BoonEffectType.CrackedLifetimeSeconds, 1.5f)),
                Relic("TasDeri", "Taş Deri", "Dokunulmazlık +0,35 sn, çatlak zarlar 1 sn daha bekler.", "", StatType.Vitality, 15, 350,
                    E(BoonEffectType.InvulnerabilitySeconds, 0.35f), E(BoonEffectType.CrackedLifetimeSeconds, 1f)),
                Relic("OlumsuzMuhur", "Ölümsüz Mühür", "Dokunulmazlık +0,5 sn, çatlak zarlar 2 sn daha bekler.", "Adı abartı. Ama az.", StatType.Vitality, 20, 600,
                    E(BoonEffectType.InvulnerabilitySeconds, 0.5f), E(BoonEffectType.CrackedLifetimeSeconds, 2f)),

                // Şartsız: ekonomi
                Relic("PasliSikke", "Paslı Sikke", "Toplanan Kırıntılar %10 artar.", "Lanetli mi? Hayır hayır, 'karakterli' diyelim.", StatType.None, 0, 60,
                    E(BoonEffectType.CurrencyPercent, 0.1f)),
                Relic("TalihSikkesi", "Talih Sikkesi", "Kırıntılar %20, hasar %5 artar.", "", StatType.None, 0, 250,
                    E(BoonEffectType.CurrencyPercent, 0.2f), E(BoonEffectType.DamagePercent, 0.05f)),
            };

            SanctuaryCatalog catalog = AssetDatabase.LoadAssetAtPath<SanctuaryCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<SanctuaryCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            // Elle eklenenler korunur, eksik varsayılanlar eklenir
            List<RelicDefinition> list = new List<RelicDefinition>();
            if (catalog.relics != null) foreach (RelicDefinition r in catalog.relics) if (r != null && !list.Contains(r)) list.Add(r);
            foreach (RelicDefinition r in all) if (!list.Contains(r)) list.Add(r);
            catalog.relics = list.ToArray();

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static RelicDefinition Relic(string file, string name, string description, string flavor, StatType stat, int value, int price, params BoonEffect[] effects)
        {
            string path = RelicDir + "/Relic_" + file + ".asset";
            RelicDefinition relic = AssetDatabase.LoadAssetAtPath<RelicDefinition>(path);
            if (relic != null) return relic;

            relic = ScriptableObject.CreateInstance<RelicDefinition>();
            relic.displayName = name;
            relic.description = description;
            relic.flavor = flavor;
            relic.requiredStat = stat;
            relic.requiredValue = value;
            relic.price = price;
            relic.effects = effects;
            AssetDatabase.CreateAsset(relic, path);
            return relic;
        }

        private static BoonEffect E(BoonEffectType type, float value) => new BoonEffect { type = type, value = value };

        // ------------------------------------------------------------------ Arayüz

        private static GameObject BuildUIPrefab()
        {
            UIBuilder.EnsureTheme();
            GameObject cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIBuilder.BoonCardPath);
            BoonCardView card = cardPrefab != null ? cardPrefab.GetComponent<BoonCardView>() : null;

            GameObject prefab = UIBuilder.LoadOrBuild(UIPrefabPath, false, () =>
            {
                GameObject root = new GameObject("SanctuaryUI", typeof(RectTransform));
                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10; // Oyun arayüzünün üstünde
                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                root.AddComponent<GraphicRaycaster>();

                // Etkileşim ipucu: alt orta
                GameObject box = UIBuilder.UIObject("InteractPrompt", root.transform);
                RectTransform boxRt = (RectTransform)box.transform;
                boxRt.anchorMin = boxRt.anchorMax = boxRt.pivot = new Vector2(0.5f, 0f);
                boxRt.anchoredPosition = new Vector2(0f, 120f);
                boxRt.sizeDelta = new Vector2(720f, 64f);
                UIBuilder.Themed(box, UIImageKey.PanelBackground);
                TMP_Text prompt = UIBuilder.Text(UIBuilder.UIObject("Text", box.transform), UITextKey.Prompt, "[E] Konuş");
                UIBuilder.Stretch(prompt.gameObject, 8f);
                box.SetActive(false);

                RelicShopScreen merchant = BuildScreen<RelicShopScreen>(root.transform, "MerchantScreen", card);
                TrainerScreen trainer = BuildScreen<TrainerScreen>(root.transform, "TrainerScreen", card);
                DiceMasterScreen dice = BuildScreen<DiceMasterScreen>(root.transform, "DiceMasterScreen", card);
                DungeonSelectScreen select = BuildScreen<DungeonSelectScreen>(root.transform, "DungeonSelectScreen", card);
                FacePowerScreen faces = BuildScreen<FacePowerScreen>(root.transform, "FacePowerScreen", card);

                SanctuaryHub hub = root.AddComponent<SanctuaryHub>();
                UIBuilder.Wire(hub, "merchantScreen", merchant);
                UIBuilder.Wire(hub, "trainerScreen", trainer);
                UIBuilder.Wire(hub, "diceMasterScreen", dice);
                UIBuilder.Wire(hub, "dungeonSelectScreen", select);
                UIBuilder.Wire(hub, "facePowerScreen", faces);
                UIBuilder.Wire(hub, "promptText", prompt);
                UIBuilder.Wire(hub, "promptRoot", box);
                return root;
            });

            PatchUIPrefab(card);
            return AssetDatabase.LoadAssetAtPath<GameObject>(UIPrefabPath);
        }

        /// <summary>
        /// Var olan Sığınak arayüzüne sonradan eklenen ekranları ekler (yıldız haritası, Yüz Gücü seçimi).
        /// Elle yaptığın yerleşim değişiklikleri korunur.
        /// </summary>
        private static void PatchUIPrefab(BoonCardView card)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(UIPrefabPath);
            SanctuaryHub hub = root.GetComponent<SanctuaryHub>();
            bool changed = false;

            DungeonSelectScreen select = root.GetComponentInChildren<DungeonSelectScreen>(true);
            if (select == null)
            {
                select = BuildScreen<DungeonSelectScreen>(root.transform, "DungeonSelectScreen", card);
                changed = true;
            }
            FacePowerScreen faces = root.GetComponentInChildren<FacePowerScreen>(true);
            if (faces == null)
            {
                faces = BuildScreen<FacePowerScreen>(root.transform, "FacePowerScreen", card);
                changed = true;
            }

            if (hub != null)
            {
                SerializedObject so = new SerializedObject(hub);
                if (so.FindProperty("dungeonSelectScreen").objectReferenceValue == null) { so.FindProperty("dungeonSelectScreen").objectReferenceValue = select; changed = true; }
                if (so.FindProperty("facePowerScreen").objectReferenceValue == null) { so.FindProperty("facePowerScreen").objectReferenceValue = faces; changed = true; }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // İpucu kutusu ekranların üstünde kalmasın: en alta (öne) değil, ekranların arkasına
            Transform prompt = root.transform.Find("InteractPrompt");
            if (prompt != null) prompt.SetAsFirstSibling();

            if (changed) PrefabUtility.SaveAsPrefabAsset(root, UIPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static T BuildScreen<T>(Transform parent, string name, BoonCardView cardPrefab) where T : SanctuaryScreen
        {
            GameObject screen = UIBuilder.UIObject(name, parent);
            UIBuilder.Stretch(screen, 0f);
            ThemedImage dim = UIBuilder.Themed(screen, UIImageKey.ScreenDim);
            dim.Image.raycastTarget = true; // Arkadaki tıklamaları engeller
            screen.AddComponent<CanvasGroup>();

            TMP_Text title = UIBuilder.Text(UIBuilder.UIObject("Title", screen.transform), UITextKey.ScreenTitle, name);
            UIBuilder.MiddleBand(title.gameObject, 340f, 410f);

            TMP_Text tabs = UIBuilder.Text(UIBuilder.UIObject("Tabs", screen.transform), UITextKey.Prompt, "");
            UIBuilder.MiddleBand(tabs.gameObject, 280f, 330f);
            tabs.richText = true;

            GameObject row = UIBuilder.UIObject("CardRow", screen.transform);
            RectTransform rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = rowRt.anchorMax = new Vector2(0.5f, 0.5f);
            rowRt.anchoredPosition = new Vector2(0f, 20f);
            rowRt.sizeDelta = new Vector2(1880f, 460f);
            HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 24f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            TMP_Text info = UIBuilder.Text(UIBuilder.UIObject("Info", screen.transform), UITextKey.Prompt, "");
            UIBuilder.MiddleBand(info.gameObject, -300f, -250f);
            info.richText = true;

            TMP_Text prompt = UIBuilder.Text(UIBuilder.UIObject("Prompt", screen.transform), UITextKey.Hint, "");
            UIBuilder.MiddleBand(prompt.gameObject, -380f, -330f);

            T component = screen.AddComponent<T>();
            UIBuilder.Wire(component, "cardPrefab", cardPrefab);
            UIBuilder.Wire(component, "cardRow", row.transform);
            UIBuilder.Wire(component, "titleText", title);
            UIBuilder.Wire(component, "tabsText", tabs);
            UIBuilder.Wire(component, "infoText", info);
            UIBuilder.Wire(component, "promptText", prompt);
            return component;
        }

        // ------------------------------------------------------------------ Sahne

        // Kat planı (Harita Çizimleri, 00-Siginak-plani): 1 kare = 1 birim, toplam 47 x 24.
        // Kare koordinatı: sütun soldan (batı) 0–47, satır yukarıdan (kuzey) 0–24.
        // Dünya: Tanrısal Zar (sütun 31, satır 13) merkezde; +X doğu, +Z kuzey.
        //   Ana salon     kuzey yarısı sütun 15–47 / satır 0–12 (kuzeybatı köşesi yuvarlak), güney yarısı sütun 20–47 / satır 12–24
        //   Giriş koridoru sütun 3–15 / satır 8–12 · Kilitli niş sütun 5–11 / satır 5–8 · Kostüm odası sütun 10–20 / satır 12–20
        // Kamera güneybatıdan bakar: kuzey ve doğu duvarları yüksek, güney ve batı kenarları alçak, iç duvarlar orta.
        private const float GridOriginCol = 31f;
        private const float GridOriginRow = 13f;
        private const float WallTall = 3.5f;
        private const float WallMid = 1.4f;
        private const float WallLow = 0.8f;
        private const float WallThickness = 0.5f;
        private const float CornerRadius = 5f;

        /// <summary>Kare koordinatını dünya konumuna çevirir.</summary>
        private static Vector3 Grid(float col, float row) => new Vector3(col - GridOriginCol, 0f, GridOriginRow - row);

        private static void BuildLayout(Material floor, Material wall, Material cover, Material accent, Material door)
        {
            Transform root = new GameObject("Sanctuary").transform;
            Transform floors = new GameObject("Zemin").transform;
            floors.SetParent(root, false);
            Transform walls = new GameObject("Duvarlar").transform;
            walls.SetParent(root, false);

            // ---- Modüler çevre seti: gri kutular görünmez çarpışma olarak kalır, görüntü modellerden gelir
            BeginKit(root);

            // ---- Zemin (üst yüzey y = 0; parçalar üst üste binmez, z-fighting olmaz)
            Floor(floors, "Salon_Kuzey", 20f, 0f, 47f, 12f, floor);
            Floor(floors, "Salon_KuzeyBati", 15f, CornerRadius, 20f, 12f, floor);
            // Yuvarlak köşe: her satırda yay içinde kalan kısım (karolar aşağıda tek tek)
            for (int r = 0; r < (int)CornerRadius; r++)
            {
                float dy = CornerRadius - (r + 0.5f);
                float inset = CornerRadius - Mathf.Sqrt(CornerRadius * CornerRadius - dy * dy);
                Floor(floors, "Salon_Kose_" + r, 15f + inset, r, 20f, r + 1f, floor, false);
            }
            CornerTiles();
            Floor(floors, "Salon_Guney", 20f, 12f, 47f, 24f, floor);
            Floor(floors, "Koridor", 3f, 8f, 15f, 12f, floor);
            Floor(floors, "KilitliNis", 5f, 5f, 11f, 8f, cover);
            Floor(floors, "KostumOdasi", 10f, 12f, 20f, 20f, cover);

            // ---- Dış duvarlar
            WallH(walls, "Salon_KuzeyDuvar", 20f, 47f, 0f, WallTall, wall);
            // Doğu duvarı kesintisiz: zindan girişi (satır 11–15) duvara yaslanır, arkası boşluğa açılmaz
            WallV(walls, "Salon_DoguDuvar", 47f, 0f, 24f, WallTall, wall);
            WallH(walls, "Salon_GuneyDuvar_Bati", 20f, 23f, 24f, WallLow, wall);
            WallH(walls, "Salon_GuneyDuvar_Dogu", 26f, 47f, 24f, WallLow, wall);
            WallH(walls, "DukkanKapisi_Esik", 23f, 26f, 24f, WallLow, wall, false);   // dükkân kapısı süs: geçit yok, görüntüsü kapı
            WallV(walls, "Salon_BatiDuvar_Kuzey", 15f, CornerRadius, 8f, WallLow, wall);
            WallV(walls, "Salon_BatiDuvar_Guney", 20f, 20f, 24f, WallLow, wall);
            CornerArc(walls, wall);

            // Koridorun kuzey duvarı salon girişinin önünde kalır: orta yükseklik, görüşü kapatmasın
            WallH(walls, "Koridor_KuzeyDuvar_Bati", 3f, 5f, 8f, WallMid, wall);
            WallH(walls, "Koridor_KuzeyDuvar_Dogu", 11f, 15f, 8f, WallMid, wall);
            WallV(walls, "Koridor_BatiDuvar", 3f, 8f, 12f, WallLow, wall, false);     // giriş kapısı süs: görüntüsü kapı
            WallH(walls, "Koridor_GuneyDuvar", 3f, 10f, 12f, WallLow, wall);

            WallV(walls, "Nis_BatiDuvar", 5f, 5f, 8f, WallLow, wall);
            WallH(walls, "Nis_KuzeyDuvar", 5f, 11f, 5f, WallTall, wall);
            WallV(walls, "Nis_DoguDuvar", 11f, 5f, 8f, WallTall, wall);

            WallV(walls, "Kostum_BatiDuvar", 10f, 12f, 20f, WallLow, wall);
            WallH(walls, "Kostum_GuneyDuvar", 10f, 20f, 20f, WallLow, wall);

            // ---- İç duvarlar (3 kare kapılar)
            WallH(walls, "Kostum_KuzeyDuvar_Bati", 10f, 11f, 12f, WallMid, wall);
            WallH(walls, "Kostum_KuzeyDuvar_Dogu", 14f, 20f, 12f, WallMid, wall);  // sütun 11–14: koridor kapısı
            WallV(walls, "Kostum_DoguDuvar_Kuzey", 20f, 12f, 15f, WallMid, wall);
            WallV(walls, "Kostum_DoguDuvar_Guney", 20f, 18f, 20f, WallMid, wall);  // satır 15–18: salon kapısı

            // Duvar uçlarına ve köşelere sütunlar (birleşim yerlerini kapatır)
            PlacePillars();

            // Kapı işaretleri (sarı şerit) ve süs kapılar; kapının ön yüzü kameraya (güneybatıya) bakar
            DoorStrip(root, "Kapi_KoridorKostum", Grid(12.5f, 12f), new Vector3(3f, 0.02f, 0.5f), accent);
            DoorStrip(root, "Kapi_KostumSalon", Grid(20f, 16.5f), new Vector3(0.5f, 0.02f, 3f), accent);
            DoorStrip(root, "Kapi_KoridorSalon", Grid(15f, 10f), new Vector3(0.5f, 0.02f, 4f), accent);
            DoorFrame(root, "GirisKapisi", Grid(3f, 10f), -90f);
            DoorFrame(root, "DukkanKapisi", Grid(24.5f, 24f), 180f);

            // Kilitli niş: Maskeli Yabancı bulunana kadar parmaklıkla kapalı
            Transform gate = new GameObject("Nis_KilitliParmaklik").transform;
            gate.SetParent(root, false);
            for (int i = 0; i < 7; i++)
                HideIfKit(Box("Parmaklik_" + i, gate, Grid(5f + i, 8f) + new Vector3(0f, 1f, 0f), new Vector3(0.15f, 2f, 0.15f), KitMaterial("BD_Bronz", door)));
            HideIfKit(Box("Parmaklik_Ust", gate, Grid(8f, 8f) + new Vector3(0f, 2f, 0f), new Vector3(6.2f, 0.2f, 0.2f), KitMaterial("BD_Bronz", door)));
            if (KitAvailable) Kit("Esyalar/Nis_Parmaklik", Grid(8f, 8f), 0f, gate);
            Box("Parmaklik_Engel", gate, Grid(8f, 8f) + new Vector3(0f, 1f, 0f), new Vector3(6f, 2f, 0.2f), door).GetComponent<MeshRenderer>().enabled = false;

            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                if (t != root) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

            // ---- Ortada Tanrısal Zar: kaide + yavaş dönen büyük zar; Parça Sunağı da burada
            Vector3 center = Grid(31f, 13f);
            HideIfKit(Box("Pedestal", root, center + new Vector3(0f, 0.6f, 0f), new Vector3(2.6f, 1.2f, 2.6f), cover));
            if (KitAvailable) Kit("Esyalar/Kutsal_Kaide", center, 0f);
            GameObject die = GameObject.CreatePrimitive(PrimitiveType.Cube);
            die.name = "GodsDie";
            Object.DestroyImmediate(die.GetComponent<Collider>());
            die.transform.SetParent(root, false);
            die.transform.localPosition = center + new Vector3(0f, 2.8f, 0f);
            die.transform.localScale = Vector3.one * 1.6f;
            die.transform.localRotation = Quaternion.Euler(30f, 45f, 15f);
            die.GetComponent<MeshRenderer>().sharedMaterial = accent;
            // Modelli zar: küp gizlenir, ölçü modelin kendisinde (1,6 m)
            if (KitAvailable && Kit("Esyalar/Kutsal_Zar", Vector3.zero, 0f, die.transform) != null)
            {
                die.GetComponent<MeshRenderer>().enabled = false;
                die.transform.localScale = Vector3.one;
            }
            Billboard spin = die.AddComponent<Billboard>();
            SetBool(spin, "faceCamera", false);
            SetVector(spin, "spin", new Vector3(10f, 22f, 6f));
            SetFloat(spin, "bobAmount", 0.2f);
            if (KitAvailable) HolyDieEffects(root, center);

            // Tanrının Zarı: Yüz Gücü seçimi (kaideye yaklaşıp etkileşim)
            GameObject altar = new GameObject("GodsDieAltar");
            altar.transform.SetParent(root, false);
            altar.transform.localPosition = center;
            Label(altar.transform, "TANRISAL ZAR", "Yüz Güçleri · Parça Sunağı", KitAvailable ? 5.6f : 4.6f);
            SanctuaryNpc npc = altar.AddComponent<SanctuaryNpc>();
            SerializedObject so = new SerializedObject(npc);
            so.FindProperty("displayName").stringValue = "Tanrısal Zar";
            so.FindProperty("actionVerb").stringValue = "Yüz Güçleri";
            so.FindProperty("role").enumValueIndex = (int)SanctuaryRole.FacePowers;
            so.FindProperty("facePlayer").boolValue = false;
            so.FindProperty("radius").floatValue = 2.8f;
            so.ApplyModifiedPropertiesWithoutUndo();

            AddShardAltar(altar);
        }

        // ------------------------------------------------------------------ Modüler çevre seti

        // Blender'da üretilen Sığınak seti (Modeller_Cevre/Siginak). Modellerin çarpışması yoktur;
        // gri kutular çarpışma için kalır, sadece görünmez olur.
        private const string KitPath = "Assets/_BrokenDice/Art/Environment/Siginak/";
        // İzometrik uzaklıkta okunsunlar diye eşyalar gerçek ölçüden biraz büyük kurulur
        private const float PropScale = 1.3f;
        private const float DecorScale = 1.35f;
        private const float SanctuaryOrthoSize = 6.5f;
        private static Transform kitRoot;
        private static System.Random kitRng;
        // Duvar uç noktaları (yarım kare hassasiyetinde) → orada biten en yüksek duvar
        private static readonly Dictionary<Vector2Int, float> pillarPoints = new Dictionary<Vector2Int, float>();

        private static void BeginKit(Transform root)
        {
            kitRoot = new GameObject("Gorunus").transform;
            kitRoot.SetParent(root, false);
            kitRng = new System.Random(1903);
            pillarPoints.Clear();
        }

        /// <summary>Setten bir modeli yerleştirir (prefab bağlantısı korunur). Model yoksa uyarır, gri kutu görünür kalır.</summary>
        private static GameObject Kit(string model, Vector3 position, float yaw, Transform parent = null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath + "Models/" + model + ".fbx");
            if (prefab == null)
            {
                Debug.LogWarning("[Broken Dice] Sığınak modeli bulunamadı: " + model);
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent != null ? parent : kitRoot, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static Material KitMaterial(string name, Material fallback)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(KitPath + "Materials/" + name + ".mat");
            return m != null ? m : fallback;
        }

        private static bool KitAvailable => AssetDatabase.LoadAssetAtPath<GameObject>(KitPath + "Models/Duvar_Yuksek_2m.fbx") != null;

        /// <summary>Gri kutuyu görünmez çarpışmaya çevirir (set yoksa görünür bırakır).</summary>
        private static void HideIfKit(GameObject box)
        {
            if (KitAvailable) box.GetComponent<MeshRenderer>().enabled = false;
        }

        private static string HeightName(float height) => height >= 3f ? "Yuksek" : height >= 1.2f ? "Orta" : "Alcak";

        /// <summary>Kare dikdörtgenini kaplayan zemin: görünmez çarpışma kutusu (üst yüzey y = 0), altında koyu derz ve karolar.</summary>
        private static void Floor(Transform parent, string name, float col0, float row0, float col1, float row1, Material material, bool tiles = true)
        {
            Vector3 a = Grid(col0, row0);
            Vector3 b = Grid(col1, row1);
            Vector3 c = (a + b) * 0.5f;
            Vector3 size = new Vector3(Mathf.Abs(b.x - a.x), 1f, Mathf.Abs(b.z - a.z));
            GameObject box = Box(name, parent, new Vector3(c.x, -0.5f, c.z), size, material);
            if (!KitAvailable) return;
            HideIfKit(box);
            // Karoların arasından görünen koyu derz
            GameObject derz = Box(name + "_Derz", kitRoot, new Vector3(c.x, -0.13f, c.z), new Vector3(size.x, 0.16f, size.z), KitMaterial("BD_Harc", material));
            Object.DestroyImmediate(derz.GetComponent<Collider>());
            if (tiles) TileRect(Mathf.RoundToInt(col0), Mathf.RoundToInt(row0), Mathf.RoundToInt(col1), Mathf.RoundToInt(row1));
        }

        /// <summary>Dikdörtgeni 2x2 karolarla döşer, tek kalan sıra/sütunu 1x1 ile tamamlar.</summary>
        private static void TileRect(int col0, int row0, int col1, int row1)
        {
            string[] variants = { "Zemin_Karo_2x2_A", "Zemin_Karo_2x2_B", "Zemin_Karo_2x2_C" };
            for (int r = row0; r < row1; r += 2)
            {
                for (int c = col0; c < col1; c += 2)
                {
                    bool fullW = c + 2 <= col1, fullH = r + 2 <= row1;
                    if (fullW && fullH)
                    {
                        string model = kitRng.NextDouble() < 0.04 ? "Zemin_Karo_2x2_Zar" : variants[kitRng.Next(variants.Length)];
                        Kit(model, Grid(c + 1f, r + 1f), 90f * kitRng.Next(4));
                        continue;
                    }
                    for (int dr = 0; dr < (fullH ? 2 : 1); dr++)
                        for (int dc = 0; dc < (fullW ? 2 : 1); dc++)
                            Kit("Zemin_Karo_1x1", Grid(c + dc + 0.5f, r + dr + 0.5f), 90f * kitRng.Next(4));
                }
            }
        }

        /// <summary>Yuvarlak köşedeki karolar: merkezi yayın içinde kalan 1x1 kareler (kalan boşluğu derz doldurur).</summary>
        private static void CornerTiles()
        {
            if (!KitAvailable) return;
            for (int r = 0; r < (int)CornerRadius; r++)
                for (int c = 15; c < 20; c++)
                {
                    float dx = 20f - (c + 0.5f), dy = CornerRadius - (r + 0.5f);
                    if (Mathf.Sqrt(dx * dx + dy * dy) <= CornerRadius - 0.3f)
                        Kit("Zemin_Karo_1x1", Grid(c + 0.5f, r + 0.5f), 90f * kitRng.Next(4));
                }
        }

        /// <summary>Yatay (doğu-batı) duvar: satır çizgisi üzerinde sütun col0'dan col1'e. Uçlar köşeleri kapatacak kadar uzar.</summary>
        private static void WallH(Transform parent, string name, float col0, float col1, float row, float height, Material material, bool visual = true)
        {
            Vector3 c = (Grid(col0, row) + Grid(col1, row)) * 0.5f;
            GameObject box = Box(name, parent, new Vector3(c.x, height * 0.5f, c.z), new Vector3(Mathf.Abs(col1 - col0) + WallThickness, height, WallThickness), material);
            HideIfKit(box);
            WallPieces(col0, row, col1 - col0, true, height, visual);
        }

        /// <summary>Dikey (kuzey-güney) duvar: sütun çizgisi üzerinde satır row0'dan row1'e.</summary>
        private static void WallV(Transform parent, string name, float col, float row0, float row1, float height, Material material, bool visual = true)
        {
            Vector3 c = (Grid(col, row0) + Grid(col, row1)) * 0.5f;
            GameObject box = Box(name, parent, new Vector3(c.x, height * 0.5f, c.z), new Vector3(WallThickness, height, Mathf.Abs(row1 - row0) + WallThickness), material);
            HideIfKit(box);
            WallPieces(col, row0, row1 - row0, false, height, visual);
        }

        /// <summary>Duvarı 2 m ve 1 m parçalarla doldurur; iki ucu sütun noktası olarak kaydeder.</summary>
        private static void WallPieces(float col, float row, float length, bool horizontal, float height, bool visual)
        {
            if (!KitAvailable) return;
            AddPillarPoint(col, row, height);
            AddPillarPoint(horizontal ? col + length : col, horizontal ? row : row + length, height);
            if (!visual) return;
            int n = Mathf.RoundToInt(length);
            int twos = n / 2;
            bool one = n % 2 == 1;
            int oneAt = one ? kitRng.Next(twos + 1) : -1;
            string h = HeightName(height);
            float x = 0f;
            for (int i = 0; i <= twos; i++)
            {
                if (i == oneAt)
                {
                    PlaceWall("Duvar_" + h + "_1m", col, row, x + 0.5f, horizontal);
                    x += 1f;
                }
                if (i < twos)
                {
                    PlaceWall("Duvar_" + h + "_2m", col, row, x + 1f, horizontal);
                    x += 2f;
                }
            }
        }

        private static void PlaceWall(string model, float col, float row, float along, bool horizontal)
        {
            Vector3 p = horizontal ? Grid(col + along, row) : Grid(col, row + along);
            Kit(model, p, horizontal ? 0f : 90f);
        }

        private static void AddPillarPoint(float col, float row, float height)
        {
            Vector2Int key = new Vector2Int(Mathf.RoundToInt(col * 2f), Mathf.RoundToInt(row * 2f));
            float old;
            if (!pillarPoints.TryGetValue(key, out old) || height > old) pillarPoints[key] = height;
        }

        private static void PlacePillars()
        {
            if (!KitAvailable) return;
            Transform group = new GameObject("Sutunlar").transform;
            group.SetParent(kitRoot, false);
            foreach (KeyValuePair<Vector2Int, float> p in pillarPoints)
                Kit("Sutun_" + HeightName(p.Value), Grid(p.Key.x * 0.5f, p.Key.y * 0.5f), 0f, group);
        }

        /// <summary>Salonun yuvarlak kuzeybatı köşesi: çarpışma için kısa düz parçalar, görüntü için iki yarım yay modeli.</summary>
        private static void CornerArc(Transform parent, Material material)
        {
            const int segments = 6;
            Vector3 pivot = Grid(15f + CornerRadius, CornerRadius); // çemberin merkezi
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * 0.5f + i * Mathf.PI * 0.5f / segments;
                float a1 = Mathf.PI * 0.5f + (i + 1) * Mathf.PI * 0.5f / segments;
                Vector3 p0 = pivot + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * CornerRadius;
                Vector3 p1 = pivot + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * CornerRadius;
                Vector3 mid = (p0 + p1) * 0.5f;
                float length = Vector3.Distance(p0, p1) + WallThickness * 0.5f;
                // Köşe kuzeybatıda: kuzeye yakın parçalar yüksek, batıya yakınlar orta (kamerayı kapatmasın)
                float height = i < segments / 2 ? WallTall : WallMid;
                GameObject seg = Box("Salon_Kose_Duvar_" + i, parent, new Vector3(mid.x, height * 0.5f, mid.z), new Vector3(length, height, WallThickness), material);
                seg.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, p1 - p0).normalized);
                seg.transform.localScale = new Vector3(length, height, WallThickness);
                HideIfKit(seg);
            }
            if (!KitAvailable) return;
            // Yay modeli Unity'de merkezin güneybatı çeyreğini kaplar (180°–225°); döndürülerek kuzey (90°–135°) ve batı (135°–180°) yarıları kurulur
            Kit("Duvar_Yuksek_YuvarlakKose_R5_45", pivot, 90f);
            Kit("Duvar_Orta_YuvarlakKose_R5_45", pivot, 45f);
            AddPillarPoint(20f, 0f, WallTall);
            AddPillarPoint(15f, CornerRadius, WallMid);
            float a = Mathf.PI * 0.75f;
            Kit("Sutun_Yuksek", pivot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * CornerRadius, 45f);
        }

        /// <summary>Zemine gömülü ince sarı kapı şeridi (planda sarı kapılar).</summary>
        private static void DoorStrip(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject strip = Box(name, parent, position + new Vector3(0f, size.y * 0.5f, 0f), size, KitMaterial("BD_Altin", material));
            Object.DestroyImmediate(strip.GetComponent<Collider>());
        }

        /// <summary>Süs kapı: kemerli ahşap kapı modeli (geçit yok; arkasındaki duvar çarpışmayı sağlar). Modelin ön yüzü +Z'dir.</summary>
        private static void DoorFrame(Transform parent, string name, Vector3 position, float yaw)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            Kit("Kapi_Kemerli", Vector3.zero, yaw, root);
        }

        private static void TrainingDummy(Vector3 position, Material body, Material wood)
        {
            Transform root = new GameObject("EgitimKuklasi").transform;
            root.position = position;
            root.localScale = Vector3.one * PropScale;
            HideIfKit(Box("Direk", root, new Vector3(0f, 0.9f, 0f), new Vector3(0.25f, 1.8f, 0.25f), wood));
            HideIfKit(Box("Govde", root, new Vector3(0f, 1.3f, 0f), new Vector3(0.6f, 0.8f, 0.4f), body));
            HideIfKit(Box("Kollar", root, new Vector3(0f, 1.45f, 0f), new Vector3(1.3f, 0.18f, 0.18f), wood));
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Bas";
            head.transform.SetParent(root, false);
            head.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            head.transform.localScale = Vector3.one * 0.45f;
            head.GetComponent<MeshRenderer>().sharedMaterial = body;
            HideIfKit(head);
            // Hedefli ön yüz kameraya (güney-güneybatı) baksın
            if (KitAvailable) Kit("Esyalar/Egitim_Kuklasi", Vector3.zero, 200f, root);
        }

        /// <summary>Zar Ustası'nın örsü.</summary>
        private static void Anvil(Vector3 position, Material stone, Material accent)
        {
            Transform root = new GameObject("Ors").transform;
            root.position = position;
            root.localScale = Vector3.one * PropScale;
            HideIfKit(Box("Kutuk", root, new Vector3(0f, 0.35f, 0f), new Vector3(0.9f, 0.7f, 0.9f), stone));
            HideIfKit(Box("Ors_Govde", root, new Vector3(0f, 0.85f, 0f), new Vector3(1.3f, 0.3f, 0.55f), accent));
            HideIfKit(Box("Ors_Uc", root, new Vector3(0.75f, 0.88f, 0f), new Vector3(0.4f, 0.18f, 0.3f), accent));
            if (!KitAvailable) return;
            Kit("Esyalar/Ors", Vector3.zero, 180f, root);   // boynuz doğuya
            // Çekiç örsün yüzeyinde yatar (sap ucu pivot, model boyu +Z yönüne uzanır)
            GameObject hammer = Kit("Hazir/cross_pein_hammer", new Vector3(-0.35f, 1.07f, -0.12f), 0f, root);
            if (hammer != null) hammer.transform.localRotation = Quaternion.Euler(0f, 70f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            Kit("Hazir/wooden_bucket_01", new Vector3(-0.95f, 0f, -0.55f), 30f, root);

            // Yeni dövülmüş demirin kızıllığı: alçak turuncu ışık ve yükselen korlar
            Light heat = SiginakEfektleri.PointLight("OrsIsigi", root, new Vector3(0f, 1.35f, 0f), new Color(1f, 0.45f, 0.18f), 3.5f, 1.6f);
            LightFlicker flicker = heat.gameObject.AddComponent<LightFlicker>();
            SetFloat(flicker, "flickerAmount", 0.25f);
            SetFloat(flicker, "flickerSpeed", 9f);
            Material emberMat = SiginakEfektleri.HdrParticleMaterial("Mat_Ors_Kor", "Mat_Vfx_SoftAdditive", new Color(1f, 0.42f, 0.12f), 5f);
            ParticleSystem embers = SiginakEfektleri.Loop("Korlar", root, new Vector3(0f, 1.1f, 0f), emberMat, 3f, new Vector2(0.8f, 1.6f),
                new Vector2(0.2f, 0.5f), new Vector2(0.03f, 0.06f), Color.white, 20);
            SiginakEfektleri.Sphere(embers, 0.3f);
            SiginakEfektleri.FadeInOut(embers);
            SiginakEfektleri.Drift(embers, 0.6f, 0f);
            SiginakEfektleri.Noise(embers, 0.3f, 1f);
        }

        /// <summary>
        /// Kutsal zarın büyüsü: zarla aynı süzülen iki dönen rün halkası, ışık halesi, altın tozlar,
        /// çatlaktan sıçrayan kıvılcımlar, kaideden yükselen mavi huzme ve nabız gibi atan ışıklar.
        /// </summary>
        private static void HolyDieEffects(Transform root, Vector3 center)
        {
            Vector3 dieCenter = center + new Vector3(0f, 2.8f, 0f);
            Transform fx = new GameObject("KutsalZarEfekt").transform;
            fx.SetParent(root, false);
            fx.localPosition = dieCenter;

            // Halkalar zarla aynı ritimde süzülür (aynı süzülme miktarı ve hızı), böylece zara değmez
            Transform rings = new GameObject("Halkalar").transform;
            rings.SetParent(fx, false);
            Billboard bob = rings.gameObject.AddComponent<Billboard>();
            SetBool(bob, "faceCamera", false);
            SetFloat(bob, "bobAmount", 0.2f);
            Ring("Esyalar/Kutsal_Zar_Halka_A", rings, new Vector3(18f, 0f, 12f), new Vector3(0f, 28f, 0f));
            Ring("Esyalar/Kutsal_Zar_Halka_B", rings, new Vector3(-24f, 40f, -14f), new Vector3(0f, -19f, 0f));

            Color gold = new Color(1f, 0.78f, 0.38f);
            Color goldWhite = new Color(1f, 0.9f, 0.65f);
            Color blue = new Color(0.35f, 0.55f, 1f);

            // Arkadaki yumuşak hale
            Material haloMat = SiginakEfektleri.HdrParticleMaterial("Mat_Zar_Hale", "Mat_Vfx_SoftAdditive", gold, 1.2f);
            ParticleSystem halo = SiginakEfektleri.Loop("Hale", fx, Vector3.zero, haloMat, 1.2f, new Vector2(3.5f, 3.5f),
                Vector2.zero, new Vector2(4.4f, 4.8f), new Color(1f, 1f, 1f, 0.1f), 6, ParticleSystemSimulationSpace.Local);
            SiginakEfektleri.FadeInOut(halo);
            SiginakEfektleri.SizeOverLife(halo, 0.92f, 1.08f);

            // Çevrede süzülüp dolanan altın tozlar
            Material moteMat = SiginakEfektleri.HdrParticleMaterial("Mat_Zar_Toz", "Mat_Vfx_SoftAdditive", gold, 4f);
            ParticleSystem motes = SiginakEfektleri.Loop("AltinToz", fx, Vector3.zero, moteMat, 16f, new Vector2(3f, 5f),
                new Vector2(0.02f, 0.12f), new Vector2(0.07f, 0.16f), Color.white, 120);
            SiginakEfektleri.Sphere(motes, 2.1f, 0.5f);
            SiginakEfektleri.FadeInOut(motes);
            SiginakEfektleri.Drift(motes, 0.22f, 0.45f);
            SiginakEfektleri.Noise(motes, 0.15f, 0.6f);

            // Çatlaktan sıçrayan kıvılcımlar
            Material sparkMat = SiginakEfektleri.HdrParticleMaterial("Mat_Zar_Kivilcim", "Mat_Vfx_SparkAdditive", goldWhite, 5f);
            ParticleSystem sparks = SiginakEfektleri.Loop("Kivilcim", fx, Vector3.zero, sparkMat, 5f, new Vector2(0.4f, 0.8f),
                new Vector2(0.6f, 1.4f), new Vector2(0.05f, 0.1f), Color.white, 30);
            SiginakEfektleri.Sphere(sparks, 0.85f, 0.1f);
            SiginakEfektleri.FadeInOut(sparks);
            SiginakEfektleri.SizeOverLife(sparks, 1f, 0.2f);
            SiginakEfektleri.Stretch(sparks, 1.5f, 0.12f);

            // Kaideden zara yükselen mavi huzme
            Material beamMat = SiginakEfektleri.HdrParticleMaterial("Mat_Zar_Huzme", "Mat_Vfx_BeamAdditive", blue, 2f);
            ParticleSystem beam = SiginakEfektleri.Loop("Huzme", fx, new Vector3(0f, -0.4f, 0f), beamMat, 0.5f, new Vector2(4f, 4f),
                Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.35f), 4, ParticleSystemSimulationSpace.Local);
            SiginakEfektleri.VerticalBeam(beam, 1.5f, 3.4f);
            SiginakEfektleri.FadeInOut(beam);

            // Işıklar: zardan sıcak altın nabız, kaidede soğuk mavi
            Light dieLight = SiginakEfektleri.PointLight("ZarIsigi", fx, Vector3.zero, new Color(1f, 0.78f, 0.45f), 9f, 3.5f);
            LightFlicker pulse = dieLight.gameObject.AddComponent<LightFlicker>();
            SetFloat(pulse, "pulseAmount", 0.18f);
            SetFloat(pulse, "pulseSpeed", 0.35f);
            SiginakEfektleri.PointLight("SunakIsigi", fx, new Vector3(0f, -1.5f, 0f), blue, 4f, 2f);
        }

        /// <summary>Eğik eksende kendi çevresinde dönen rün halkası.</summary>
        private static void Ring(string model, Transform parent, Vector3 tilt, Vector3 spin)
        {
            Transform axis = new GameObject(model.Substring(model.LastIndexOf('/') + 1)).transform;
            axis.SetParent(parent, false);
            axis.localRotation = Quaternion.Euler(tilt);
            GameObject ring = Kit(model, Vector3.zero, 0f, axis);
            if (ring == null) return;
            Billboard turn = ring.AddComponent<Billboard>();
            SetBool(turn, "faceCamera", false);
            SetVector(turn, "spin", spin);
        }

        /// <summary>Tüccarın önündeki tezgâh: görünmez çarpışma kutusu + model (set yoksa ahşap kutu).</summary>
        private static void MerchantCounter(Vector3 merchant, float yaw, Material wood)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Transform root = new GameObject("TuccarTezgahi").transform;
            root.position = merchant + rot * new Vector3(0f, 0f, 1.3f);
            root.rotation = rot;
            root.localScale = Vector3.one * 1.15f;
            HideIfKit(Box("Carpisma", root, new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 1f, 0.8f), wood));
            if (KitAvailable) Kit("Esyalar/Tuccar_Tezgahi", Vector3.zero, 0f, root);
        }

        /// <summary>Poly Haven (CC0) hazır modelleriyle süsleme. Büyük eşyalara çarpışma kutusu eklenir.</summary>
        private static void Decor()
        {
            if (!KitAvailable) return;
            Transform root = new GameObject("Dekor").transform;
            root.SetParent(kitRoot, false);
            GameObject Put(string model, float col, float row, float yaw, bool solid = true)
            {
                GameObject go = Kit("Hazir/" + model, Grid(col, row), yaw, root);
                if (go == null) return null;
                go.transform.localScale = Vector3.one * DecorScale;
                if (!solid) return go;
                Bounds b = new Bounds(go.transform.position, Vector3.zero);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                BoxCollider c = go.AddComponent<BoxCollider>();
                c.center = go.transform.InverseTransformPoint(b.center);
                c.size = Quaternion.Inverse(go.transform.rotation) * b.size;
                c.size = new Vector3(Mathf.Abs(c.size.x), Mathf.Abs(c.size.y), Mathf.Abs(c.size.z));
                return go;
            }
            // Fener: içinde titreyen alev ışığı; şamdan: küçük mum ışığı
            void Lantern(float col, float row, float yaw) =>
                FlameLight(Put("wooden_lantern_01", col, row, yaw, false), 0.42f, 5.5f, 2.4f, 0.55f);
            void Candle(float col, float row) =>
                FlameLight(Put("wooden_candlestick", col, row, 0f, false), 0.47f, 3f, 1.2f, 0.3f);
            // Tüccar köşesi
            Put("treasure_chest", 22.5f, 23.0f, 8f);
            Put("wooden_crate_01", 20.9f, 22.7f, 0f);
            Put("wine_barrel_01", 27.1f, 23.2f, 15f);
            Put("wine_barrel_01", 28.6f, 23.2f, 70f);
            Put("wicker_basket_01", 22.0f, 21.6f, 25f);
            // Eğitmen köşesi
            Put("wooden_crate_02", 21.0f, 0.9f, 90f);
            Put("wooden_stool_02", 25.8f, 1.3f, 30f);
            Put("wooden_bucket_01", 26.9f, 0.9f, 0f);
            // Zar Ustası köşesi
            Put("wine_barrel_01", 45.9f, 1.1f, 40f);
            Put("wooden_crate_01", 43.9f, 0.8f, 5f);
            Lantern(26.2f, 21.8f, 10f);
            Lantern(22.7f, 0.8f, 30f);
            // Zindan kapısının iki yanında fenerler
            Lantern(45.4f, 10.3f, 20f);
            Lantern(45.4f, 15.7f, -15f);
            // Kostüm odası
            Put("wicker_basket_01", 10.8f, 19.2f, 10f);
            Put("wooden_stool_02", 12.1f, 19.3f, 60f);
            Lantern(19.3f, 12.8f, 0f);
            Candle(13.6f, 19.5f);
            Candle(16.4f, 19.5f);
            // Kilitli niş
            Candle(5.6f, 5.6f);
            Candle(10.4f, 5.6f);
            Lantern(6.0f, 7.3f, 0f);
        }

        /// <summary>Fener/şamdan alevi: titreyen sıcak ışık ve içte yumuşak parıltı.</summary>
        private static void FlameLight(GameObject holder, float height, float range, float intensity, float glowSize)
        {
            if (holder == null) return;
            Vector3 local = new Vector3(0f, height, 0f);
            Light light = SiginakEfektleri.PointLight("AlevIsigi", holder.transform, local, new Color(1f, 0.6f, 0.28f), range, intensity);
            LightFlicker flicker = light.gameObject.AddComponent<LightFlicker>();
            SetFloat(flicker, "pulseAmount", 0.04f);
            SetFloat(flicker, "pulseSpeed", 0.3f);
            SetFloat(flicker, "flickerAmount", 0.14f);
            SetFloat(flicker, "flickerSpeed", 6f);
            Material glowMat = SiginakEfektleri.HdrParticleMaterial("Mat_Alev_Parilti", "Mat_Vfx_SoftAdditive", new Color(1f, 0.55f, 0.22f), 3f);
            ParticleSystem glow = SiginakEfektleri.Loop("AlevParilti", holder.transform, local, glowMat, 2f, new Vector2(1.2f, 1.2f),
                Vector2.zero, new Vector2(glowSize, glowSize * 1.1f), new Color(1f, 1f, 1f, 0.75f), 4, ParticleSystemSimulationSpace.Local);
            SiginakEfektleri.FadeInOut(glow);
        }

        /// <summary>
        /// Mahzen ışıklandırması: kısık soğuk ana ışık, üç tonlu koyu ortam ışığı, sahne geneli post-process
        /// (bloom ışıyan yüzeyleri parlatır). Sıcak ışık havuzlarını fenerler, zar ve örs verir.
        /// </summary>
        private static void SanctuaryLighting()
        {
            SiginakEfektleri.CellarAmbient();
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.intensity = 0.95f;
                l.color = new Color(0.9f, 0.92f, 1f);
                l.shadowStrength = 0.85f;
            }

            GameObject volumeGo = new GameObject("PostProcess");
            Volume volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = SiginakEfektleri.SanctuaryProfile();

            UniversalAdditionalCameraData data = Camera.main.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }

        // ------------------------------------------------------------------ Yeni karakterler

        /// <summary>Kor (tilki): salonun ortasında, Tanrısal Zar'ın yanında dolaşır; sevilebilir.</summary>
        private static void Fox(Vector3 position)
        {
            Material fur = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Kor", new Color(0.95f, 0.45f, 0.12f));
            Material white = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Kor_Beyaz", new Color(0.95f, 0.92f, 0.86f));
            Material dark = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Kor_Koyu", new Color(0.12f, 0.09f, 0.08f));

            GameObject root = new GameObject("NPC_Kor");
            root.transform.position = position;
            Transform visual = new GameObject("Gorunus").transform;
            visual.SetParent(root.transform, false);

            // Yer tutucu tilki: gövde, baş, burun, kulaklar, bacaklar, kuyruk (collider yok: oyuncuyu itmez)
            Part("Govde", visual, new Vector3(0f, 0.38f, 0f), new Vector3(0.42f, 0.34f, 0.8f), fur);
            Part("Gogus", visual, new Vector3(0f, 0.34f, 0.3f), new Vector3(0.3f, 0.26f, 0.22f), white);
            Part("Bas", visual, new Vector3(0f, 0.62f, 0.45f), new Vector3(0.36f, 0.3f, 0.32f), fur);
            Part("Burun", visual, new Vector3(0f, 0.57f, 0.66f), new Vector3(0.16f, 0.13f, 0.18f), white);
            Part("BurunUcu", visual, new Vector3(0f, 0.6f, 0.76f), new Vector3(0.06f, 0.06f, 0.04f), dark);
            Part("Kulak_Sol", visual, new Vector3(-0.11f, 0.84f, 0.42f), new Vector3(0.1f, 0.18f, 0.06f), dark);
            Part("Kulak_Sag", visual, new Vector3(0.11f, 0.84f, 0.42f), new Vector3(0.1f, 0.18f, 0.06f), dark);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.13f : 0.13f;
                float z = i < 2 ? 0.25f : -0.25f;
                Part("Bacak_" + i, visual, new Vector3(x, 0.12f, z), new Vector3(0.09f, 0.24f, 0.09f), dark);
            }
            Transform tail = new GameObject("Kuyruk").transform;
            tail.SetParent(visual, false);
            tail.localPosition = new Vector3(0f, 0.45f, -0.4f);
            Part("Kuyruk_Govde", tail, new Vector3(0f, 0.05f, -0.28f), new Vector3(0.2f, 0.2f, 0.55f), fur);
            Part("Kuyruk_Uc", tail, new Vector3(0f, 0.08f, -0.6f), new Vector3(0.16f, 0.16f, 0.16f), white);

            Label(root.transform, "KOR", "", 1.6f);

            FoxCompanion fox = root.AddComponent<FoxCompanion>();
            SerializedObject so = new SerializedObject(fox);
            so.FindProperty("displayName").stringValue = "Kor";
            so.FindProperty("actionVerb").stringValue = "Sev";
            so.FindProperty("radius").floatValue = 1.8f;
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("tail").objectReferenceValue = tail;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Fısıltı Ruhu: kostüm odasında süzülen hikâye anlatıcısı.</summary>
        private static void WhisperSpirit(Vector3 position)
        {
            Material glow = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_FisiltiRuhu", new Color(0.55f, 0.75f, 0.95f), new Color(0.35f, 0.6f, 1f) * 1.2f);
            GameObject root = new GameObject("NPC_FisiltiRuhu");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            // Yerden yüksekte süzülen, yavaşça inip kalkan ruh (yer tutucu)
            Transform visual = new GameObject("Gorunus").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.5f, 0f);
            Billboard bob = visual.gameObject.AddComponent<Billboard>();
            SetBool(bob, "faceCamera", false);
            SetFloat(bob, "bobAmount", 0.25f);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Govde";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(visual, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.8f, 0.7f);
            body.GetComponent<MeshRenderer>().sharedMaterial = glow;
            Material eyes = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_FisiltiRuhu_Goz", new Color(0.08f, 0.12f, 0.25f));
            Part("Goz_Sol", visual, new Vector3(-0.12f, 1.2f, 0.33f), new Vector3(0.1f, 0.14f, 0.06f), eyes);
            Part("Goz_Sag", visual, new Vector3(0.12f, 1.2f, 0.33f), new Vector3(0.1f, 0.14f, 0.06f), eyes);

            Light light = new GameObject("Isik").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            light.type = LightType.Point;
            light.color = new Color(0.5f, 0.7f, 1f);
            light.range = 5f;
            light.intensity = 1.5f;

            Label(root.transform, "FISILTI RUHU", "Hikâyeler · Kostümler yakında", 2.9f);

            SanctuaryTalker talker = root.AddComponent<SanctuaryTalker>();
            SetTalker(talker, "Fısıltı Ruhu", "FISILTI RUHU", 2.6f,
                new[]
                {
                    Stage(1,
                        "Şşş... Korkma, Elçi. Ben sadece bir fısıltıyım; bu Sığınak kadar eskiyim.",
                        "Tanrısal Zar bir zamanlar bütündü. Her yüzü bir diyarı ayakta tutardı.",
                        "Kırıldığında parçaları diyarlara saçıldı. Şimdi her birini bir canavar bekliyor.",
                        "Parçaları topla. Sunak onları hatırlıyor, sen de hatırlayacaksın.",
                        "Bu oda eskiden bir giyinme odasıydı. Kıyafetler bir gün geri dönecek; şimdilik sadece toz var."),
                    Stage(4,
                        "Eğitmen'i buldun demek. İki yüz yıldır kapısını kilitleyip kendi kendine ders anlatıyordu.",
                        "Mahzen'in derinlerinde başka kayıp ruhlar da var. Kimi kapıyı kendisi kilitler, kimi kilitlenir."),
                    Stage(6,
                        "Tüccar da geldi. Fiyatlarına bakma; o da iki yüz yıldır müşteri bekliyordu."),
                    Stage(10,
                        "Peygamber'le karşılaştın. Kendine peygamber diyen herkes gibi o da zarı okuyabildiğini sanıyor.",
                        "Asıl yüzü Yıkık Katedral'de saklı. O güne kadar daha çok parça toplaman gerek.",
                        "Zar Ustası'na iyi bak. Senin için duvarı yıktı; bunu kolay kolay kimseye yapmaz."),
                    Stage(19,
                        "Çürük Orman'ın kokusu hâlâ üstünde. Sunak parlıyor; parçalar birbirini çağırıyor."),
                },
                new[]
                {
                    "Rüzgâr yok ama perdeler kıpırdıyor... O benim.",
                    "Kıyafet mi? Yakında, Elçi. Terzi henüz yolda.",
                    "Zar her atıldığında bir şey hatırlarım. Çoğu zaman ne olduğunu unuturum.",
                    "Kor'u sevdin mi bugün? Sevmezsen küser.",
                });
        }

        /// <summary>Maskeli Yabancı: kilitli nişte, parmaklıkların arkasından ipucu verir.</summary>
        private static void MaskedStranger(Vector3 position)
        {
            Material cloak = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_MaskeliYabanci", new Color(0.16f, 0.14f, 0.2f));
            Material mask = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Maske", new Color(0.92f, 0.9f, 0.84f));
            Material eyes = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Maske_Goz", new Color(0.6f, 0.2f, 0.9f), new Color(0.6f, 0.2f, 1f) * 2f);

            GameObject root = new GameObject("NPC_MaskeliYabanci");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Transform visual = new GameObject("Gorunus").transform;
            visual.SetParent(root.transform, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Pelerin";
            body.transform.SetParent(visual, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.GetComponent<MeshRenderer>().sharedMaterial = cloak;
            Part("Maske", visual, new Vector3(0f, 1.55f, 0.42f), new Vector3(0.42f, 0.5f, 0.12f), mask);
            Part("Goz_Sol", visual, new Vector3(-0.1f, 1.62f, 0.49f), new Vector3(0.08f, 0.05f, 0.03f), eyes);
            Part("Goz_Sag", visual, new Vector3(0.1f, 1.62f, 0.49f), new Vector3(0.08f, 0.05f, 0.03f), eyes);

            Label(root.transform, "MASKELİ YABANCI", "İpuçları", 2.7f);

            SanctuaryTalker talker = root.AddComponent<SanctuaryTalker>();
            SetTalker(talker, "Maskeli Yabancı", "MASKELİ YABANCI", 3.2f,
                new[]
                {
                    Stage(1,
                        "Parmaklıklara bu kadar yaklaşma. Neden burada olduğumu ben de bilmiyorum.",
                        "Ama sana bir şey söyleyebilirim: zarlarını geri çağırmayı unutan Elçi'nin eli boş kalır.",
                        "Git şimdi. Konuşacak çok vaktimiz olacak."),
                    Stage(4,
                        "Kilitli kapılar her zaman kötü haber değildir. Bazen arkasında bir dost bekler."),
                    Stage(10,
                        "Peygamber'in iki yüzü var. İkincisini gördüğünde bir adım geri çekilmeyi bil."),
                },
                new[]
                {
                    "Saldırı tuşunu basılı tut. Ağır atış daha uzağa gider ve çevresine de vurur.",
                    "Yerdeki uyarı dolduğu an saldırı gelir. Dolmadan dışına çık.",
                    "Zarın en yüksek yüzü gelirse vuruş kritik olur. Büyük zar, büyük umut.",
                    "Kaçınma hakların sınırlı. Hepsini bir anda harcayan, sonra koşamaz.",
                    "Çatlak zar gördüğünde çabuk topla; sonsuza kadar beklemez.",
                    "Öfke barın dolunca seni bekler. Kalabalık bir odaya saklamak iyi fikirdir.",
                });
        }

        private static SanctuaryTalkerStage Stage(int fromDungeon, params string[] lines) => new SanctuaryTalkerStage { fromDungeon = fromDungeon, lines = lines };

        private struct SanctuaryTalkerStage
        {
            public int fromDungeon;
            public string[] lines;
        }

        private static void SetTalker(SanctuaryTalker talker, string displayName, string speaker, float radius, SanctuaryTalkerStage[] stages, string[] idle)
        {
            SerializedObject so = new SerializedObject(talker);
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("actionVerb").stringValue = "Konuş";
            so.FindProperty("radius").floatValue = radius;
            so.FindProperty("speakerName").stringValue = speaker;
            SerializedProperty list = so.FindProperty("stages");
            list.arraySize = stages.Length;
            for (int i = 0; i < stages.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("fromDungeon").intValue = stages[i].fromDungeon;
                SetStrings(e.FindPropertyRelative("lines"), stages[i].lines);
            }
            SetStrings(so.FindProperty("idleLines"), idle);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetStrings(SerializedProperty array, string[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        /// <summary>Collider'sız görünüş parçası (yer tutucu karakterler için).</summary>
        private static GameObject Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = Box(name, parent, position, scale, material);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        // ------------------------------------------------------------------ Parça Sunağı ve demo sonu

        /// <summary>
        /// Var olan Sığınak sahnesine Parça Sunağı'nı ve demo sonu sekansını ekler (sahne yeniden kurulmaz,
        /// elle yaptığın değişiklikler korunur). Zaten varsa sadece malzemeleri tamamlar.
        /// </summary>
        [MenuItem("Broken Dice/Geliştirici/Sığınak: Parça Sunağını Ekle", priority = 3)]
        public static void PatchShardAltar()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                Debug.LogWarning("[Broken Dice] Sığınak sahnesi yok. Önce Broken Dice > Geliştirici > Sığınak Oluştur.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject altar = GameObject.Find("GodsDieAltar");
            if (altar == null)
            {
                Debug.LogWarning("[Broken Dice] Sığınak sahnesinde GodsDieAltar bulunamadı. Sığınak Oluştur ile sahneyi yeniden kur.");
                return;
            }
            AddShardAltar(altar);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Broken Dice] Parça Sunağı ve demo sonu sekansı Sığınak'a eklendi.");
        }

        private static void AddShardAltar(GameObject altar)
        {
            ShardAltar shardAltar = altar.GetComponent<ShardAltar>();
            if (shardAltar == null) shardAltar = altar.AddComponent<ShardAltar>();
            if (altar.GetComponent<DemoEndSequence>() == null) altar.AddComponent<DemoEndSequence>();

            Material socket = DevArenaBuilder.GetOrCreateMaterial("GB_ParcaYuvasi", new Color(0.22f, 0.2f, 0.24f));
            Material empty = DevArenaBuilder.GetOrCreateMaterial("GB_ParcaYuvasi_Bos", new Color(0.1f, 0.1f, 0.12f));
            Material shard = DevArenaBuilder.GetOrCreateMaterial("GB_Parca_Altin", new Color(1f, 0.78f, 0.3f), new Color(1f, 0.7f, 0.2f) * 2.5f);

            SerializedObject so = new SerializedObject(shardAltar);
            if (so.FindProperty("socketMaterial").objectReferenceValue == null) so.FindProperty("socketMaterial").objectReferenceValue = socket;
            if (so.FindProperty("emptyMaterial").objectReferenceValue == null) so.FindProperty("emptyMaterial").objectReferenceValue = empty;
            if (so.FindProperty("shardMaterial").objectReferenceValue == null) so.FindProperty("shardMaterial").objectReferenceValue = shard;
            if (so.FindProperty("socketPrefab").objectReferenceValue == null)
                so.FindProperty("socketPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath + "Models/Esyalar/Parca_Yuvasi.fbx");
            if (so.FindProperty("shardPrefab").objectReferenceValue == null)
                so.FindProperty("shardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath + "Models/Esyalar/Parca_Kristal.fbx");
            if (so.FindProperty("vfxLibrary").objectReferenceValue == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:VfxLibrary");
                if (guids.Length > 0)
                    so.FindProperty("vfxLibrary").objectReferenceValue = AssetDatabase.LoadAssetAtPath<BrokenDice.VFX.VfxLibrary>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Npc(string id, string displayName, string subtitle, SanctuaryRole role, Vector3 position, float yaw, Material body, Material accent)
        {
            GameObject root = new GameObject("NPC_" + id);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Gövde (collider kalır: oyuncu içinden geçmesin)
            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Body";
            capsule.transform.SetParent(root.transform, false);
            capsule.transform.localPosition = new Vector3(0f, 1f, 0f);
            capsule.GetComponent<MeshRenderer>().sharedMaterial = body;

            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
            face.name = "FacingIndicator";
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(root.transform, false);
            face.transform.localPosition = new Vector3(0f, 1.5f, 0.45f);
            face.transform.localScale = new Vector3(0.3f, 0.15f, 0.2f);
            face.GetComponent<MeshRenderer>().sharedMaterial = accent;

            Label(root.transform, displayName, subtitle, 2.7f);

            SanctuaryNpc npc = root.AddComponent<SanctuaryNpc>();
            SerializedObject so = new SerializedObject(npc);
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("actionVerb").stringValue = "Konuş";
            so.FindProperty("role").enumValueIndex = (int)role;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Portal(Vector3 position, float yaw, Material frame, Material glow)
        {
            GameObject root = new GameObject("DungeonPortal");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            HideIfKit(Box("Pillar_L", root.transform, new Vector3(-1.5f, 1.75f, 0f), new Vector3(0.6f, 3.5f, 0.6f), frame));
            HideIfKit(Box("Pillar_R", root.transform, new Vector3(1.5f, 1.75f, 0f), new Vector3(0.6f, 3.5f, 0.6f), frame));
            HideIfKit(Box("Lintel", root.transform, new Vector3(0f, 3.7f, 0f), new Vector3(3.6f, 0.5f, 0.6f), frame));

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plane.name = "Glow";
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.transform.SetParent(root.transform, false);
            plane.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            plane.transform.localScale = new Vector3(2.4f, 3.4f, 0.1f);
            plane.GetComponent<MeshRenderer>().sharedMaterial = glow;

            // Kemerli taş kapı; ışıyan yüzeyi kemer biçiminde, portal malzemesiyle
            GameObject arch = KitAvailable ? Kit("Esyalar/Zindan_Kapisi", Vector3.zero, 0f, root.transform) : null;
            if (arch != null)
            {
                plane.GetComponent<MeshRenderer>().enabled = false;
                foreach (MeshRenderer r in arch.GetComponentsInChildren<MeshRenderer>())
                    if (r.name.EndsWith("_Isik")) r.sharedMaterial = glow;
            }

            Label(root.transform, "ZİNDAN GİRİŞİ", "", arch != null ? 5.5f : 4.6f);
            if (arch != null)
            {
                // Kapıdan salona taşan mor ışık ve kemerden yükselen büyü tozları
                Light light = SiginakEfektleri.PointLight("PortalIsigi", root.transform, new Vector3(0f, 1.9f, 1f), new Color(0.6f, 0.35f, 1f), 7f, 3f);
                LightFlicker pulse = light.gameObject.AddComponent<LightFlicker>();
                SetFloat(pulse, "pulseAmount", 0.2f);
                SetFloat(pulse, "pulseSpeed", 0.25f);
                Material moteMat = SiginakEfektleri.HdrParticleMaterial("Mat_Portal_Toz", "Mat_Vfx_SoftAdditive", new Color(0.65f, 0.4f, 1f), 4f);
                ParticleSystem motes = SiginakEfektleri.Loop("PortalToz", root.transform, new Vector3(0f, 1.7f, 0.25f), moteMat, 10f,
                    new Vector2(2f, 3.5f), new Vector2(0.03f, 0.15f), new Vector2(0.06f, 0.14f), Color.white, 60);
                SiginakEfektleri.BoxShape(motes, new Vector3(2.2f, 3f, 0.3f));
                SiginakEfektleri.FadeInOut(motes);
                SiginakEfektleri.Drift(motes, 0.35f, 0f);
                SiginakEfektleri.Noise(motes, 0.25f, 0.8f);
            }

            DungeonPortal portal = root.AddComponent<DungeonPortal>();
            SerializedObject so = new SerializedObject(portal);
            so.FindProperty("displayName").stringValue = "Zindan";
            so.FindProperty("actionVerb").stringValue = "Zindana gir";
            so.FindProperty("dungeonScene").stringValue = "TestDungeon";
            so.FindProperty("radius").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Karakterin üstünde kameraya bakan ad yazısı.</summary>
        private static void Label(Transform parent, string title, string subtitle, float height)
        {
            GameObject label = new GameObject("NameLabel");
            label.transform.SetParent(parent, false);
            label.transform.localPosition = new Vector3(0f, height, 0f);
            TextMeshPro text = label.AddComponent<TextMeshPro>();
            text.text = string.IsNullOrEmpty(subtitle) ? title : $"{title}\n<size=60%><color=#b9ad93>{subtitle}</color></size>";
            text.fontSize = 4f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.96f, 0.9f, 0.74f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(8f, 2f);
            label.AddComponent<Billboard>();
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void SetBool(Object target, string property, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string property, float value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetVector(Object target, string property, Vector3 value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).vector3Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Sığınak oyunun giriş sahnesi olsun diye Build Settings'in en başına eklenir.</summary>
        private static void AddSceneFirst(string path)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
