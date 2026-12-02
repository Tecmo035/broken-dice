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

            BuildPlatform(core.floor, core.wall, core.cover, core.accent);

            Npc("Tuccar", "TÜCCAR", "Kalıcı eşyalar", SanctuaryRole.Merchant, new Vector3(-9f, 0f, -1f), npcMerchant, core.accent);
            Npc("Egitmen", "EĞİTMEN", "Stat yükselt", SanctuaryRole.Trainer, new Vector3(9f, 0f, -1f), npcTrainer, core.accent);
            Npc("ZarUstasi", "ZAR USTASI", "Yüz yükseltme", SanctuaryRole.DiceMaster, new Vector3(-5f, 0f, 6.5f), npcDice, core.accent);
            Portal(new Vector3(5f, 0f, 8f), doorMat, portalMat);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 0.05f, -7f);

            DevArenaBuilder.AddCameraAndUI(player.transform, hudPrefab);
            Camera.main.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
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

        private static void BuildPlatform(Material floor, Material wall, Material cover, Material accent)
        {
            Transform root = new GameObject("Sanctuary").transform;

            // Uzayda süzülen kırık zar yüzü: kare platform, alçak kenarlar (zar üstünden geçer, oyuncu düşmez)
            const float size = 26f;
            float half = size / 2f;
            Box("Floor", root, new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size), floor);
            Box("Rim_N", root, new Vector3(0f, 0.4f, half + 0.4f), new Vector3(size + 1.6f, 0.8f, 0.8f), wall);
            Box("Rim_S", root, new Vector3(0f, 0.4f, -half - 0.4f), new Vector3(size + 1.6f, 0.8f, 0.8f), wall);
            Box("Rim_E", root, new Vector3(half + 0.4f, 0.4f, 0f), new Vector3(0.8f, 0.8f, size), wall);
            Box("Rim_W", root, new Vector3(-half - 0.4f, 0.4f, 0f), new Vector3(0.8f, 0.8f, size), wall);

            // Kırık köşe: platformun bir köşesi eksik görünsün
            Box("BrokenCorner", root, new Vector3(half - 2f, -0.9f, -half + 2f), new Vector3(5f, 1f, 5f), cover).transform.rotation = Quaternion.Euler(8f, 20f, -6f);

            // Ortada tanrının zarı: kaide + yavaş dönen büyük zar
            GameObject pedestal = Box("Pedestal", root, new Vector3(0f, 0.6f, 1.5f), new Vector3(2.6f, 1.2f, 2.6f), cover);
            GameObject die = GameObject.CreatePrimitive(PrimitiveType.Cube);
            die.name = "GodsDie";
            Object.DestroyImmediate(die.GetComponent<Collider>());
            die.transform.SetParent(root, false);
            die.transform.localPosition = new Vector3(0f, 2.8f, 1.5f);
            die.transform.localScale = Vector3.one * 1.6f;
            die.transform.localRotation = Quaternion.Euler(30f, 45f, 15f);
            die.GetComponent<MeshRenderer>().sharedMaterial = accent;
            Billboard spin = die.AddComponent<Billboard>();
            SetBool(spin, "faceCamera", false);
            SetVector(spin, "spin", new Vector3(10f, 22f, 6f));
            SetFloat(spin, "bobAmount", 0.2f);

            foreach (Transform child in root) GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic);
            GameObjectUtility.SetStaticEditorFlags(die, 0);

            // Tanrının Zarı: Yüz Gücü seçimi (kaideye yaklaşıp etkileşim)
            GameObject altar = new GameObject("GodsDieAltar");
            altar.transform.SetParent(root, false);
            altar.transform.localPosition = new Vector3(0f, 0f, 1.5f);
            Label(altar.transform, "TANRININ ZARI", "Yüz Güçleri", 4.6f);
            SanctuaryNpc npc = altar.AddComponent<SanctuaryNpc>();
            SerializedObject so = new SerializedObject(npc);
            so.FindProperty("displayName").stringValue = "Tanrının Zarı";
            so.FindProperty("actionVerb").stringValue = "Yüz Güçleri";
            so.FindProperty("role").enumValueIndex = (int)SanctuaryRole.FacePowers;
            so.FindProperty("facePlayer").boolValue = false;
            so.FindProperty("radius").floatValue = 2.8f;
            so.ApplyModifiedPropertiesWithoutUndo();

            AddShardAltar(altar);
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
            if (so.FindProperty("vfxLibrary").objectReferenceValue == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:VfxLibrary");
                if (guids.Length > 0)
                    so.FindProperty("vfxLibrary").objectReferenceValue = AssetDatabase.LoadAssetAtPath<BrokenDice.VFX.VfxLibrary>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Npc(string id, string displayName, string subtitle, SanctuaryRole role, Vector3 position, Material body, Material accent)
        {
            GameObject root = new GameObject("NPC_" + id);
            root.transform.position = position;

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

        private static void Portal(Vector3 position, Material frame, Material glow)
        {
            GameObject root = new GameObject("DungeonPortal");
            root.transform.position = position;

            Box("Pillar_L", root.transform, new Vector3(-1.5f, 1.75f, 0f), new Vector3(0.6f, 3.5f, 0.6f), frame);
            Box("Pillar_R", root.transform, new Vector3(1.5f, 1.75f, 0f), new Vector3(0.6f, 3.5f, 0.6f), frame);
            Box("Lintel", root.transform, new Vector3(0f, 3.7f, 0f), new Vector3(3.6f, 0.5f, 0.6f), frame);

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plane.name = "Glow";
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.transform.SetParent(root.transform, false);
            plane.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            plane.transform.localScale = new Vector3(2.4f, 3.4f, 0.1f);
            plane.GetComponent<MeshRenderer>().sharedMaterial = glow;

            Label(root.transform, "ZİNDAN KAPISI", "", 4.6f);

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
