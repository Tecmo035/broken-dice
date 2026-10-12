using BrokenDice.Combat;
using BrokenDice.Core;
using BrokenDice.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Düşman veri dosyalarını, saldırı dosyalarını, uyarı (telegraph) prefablarını ve düşman prefablarını kurar.
    /// Veri dosyaları (Data/Enemies) SADECE yoksa oluşturulur: Inspector'da yaptığın denge ayarları korunur.
    /// Prefablar gri kutu olduğu için her seferinde yeniden oluşturulur.
    /// </summary>
    public static class EnemyBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string DataDir = Root + "/Data/Enemies";
        private const string AttackDir = DataDir + "/Attacks";
        private const string EnemyPrefabDir = Root + "/Prefabs/Enemies";
        private const string FxDir = Root + "/Prefabs/FX";
        private const string CombatAssetsPath = Root + "/Resources/Combat/CombatAssets.asset";
        private const string MaterialDir = Root + "/Materials/Greybox";

        /// <summary>Hepsini kurar ve test arenasında kullanılacak düşman prefablarını döndürür.</summary>
        public static GameObject[] BuildAll(CurrencyPickup currencyPrefab, Material eyeMaterial)
        {
            EnsureFolder(AttackDir);
            EnsureFolder(EnemyPrefabDir);
            EnsureFolder(FxDir);
            EnsureFolder(Root + "/Resources/Combat");

            // ---- Uyarı prefabları ve ortak varlıklar
            Material warnOutline = GetOrCreateTransparent("GB_Uyari", new Color(1f, 0.25f, 0.12f, 0.22f));
            Material warnFill = GetOrCreateTransparent("GB_UyariDolu", new Color(1f, 0.3f, 0.1f, 0.45f));
            Telegraph circle = BuildTelegraph("Telegraph_Circle", Telegraph.Shape.Circle, warnOutline, warnFill);
            Telegraph line = BuildTelegraph("Telegraph_Line", Telegraph.Shape.Line, warnOutline, warnFill);

            CombatAssets assets = AssetDatabase.LoadAssetAtPath<CombatAssets>(CombatAssetsPath);
            if (assets == null)
            {
                assets = ScriptableObject.CreateInstance<CombatAssets>();
                AssetDatabase.CreateAsset(assets, CombatAssetsPath);
            }
            assets.telegraphCircle = circle;
            assets.telegraphLine = line;
            assets.currencyPrefab = currencyPrefab;
            EditorUtility.SetDirty(assets);

            Material projectileMat = DevArenaBuilder.GetOrCreateMaterial("GB_Mermi", new Color(0.9f, 0.35f, 0.15f), new Color(1f, 0.35f, 0.1f) * 1.2f);
            EnemyProjectile chainBall = BuildProjectile("Projectile_ChainBall", projectileMat, 0.4f);

            // ---- Saldırı verileri (sadece yoksa oluşturulur)
            MeleeAttack guardSwing = LoadOrCreate<MeleeAttack>(AttackDir + "/Attack_Gardiyan_Vurus.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 1.6f;
                a.windupTime = 0.4f; a.recoverTime = 1f; a.cooldown = 0f;
                a.moveFactorDuringWindup = 0.35f; a.hitReach = 2.5f;
            });

            ProjectileAttack chainThrow = LoadOrCreate<ProjectileAttack>(AttackDir + "/Attack_Mahkum_Zincir.asset", a =>
            {
                a.minRange = 2.5f; a.maxRange = 11f; a.requiresLineOfSight = true;
                a.windupTime = 0.8f; a.recoverTime = 0.6f; a.cooldown = 2.2f;
                a.projectileSpeed = 12f; a.telegraphLength = 13f; a.telegraphWidth = 0.7f; a.aimLockAt = 0.75f;
            });
            chainThrow.projectilePrefab = chainBall; // prefab bağlantısı her seferinde tazelenir
            EditorUtility.SetDirty(chainThrow);

            GroundAreaAttack corpseBlast = LoadOrCreate<GroundAreaAttack>(AttackDir + "/Attack_Ceset_Patlama.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 1.8f;
                a.windupTime = 1f; a.recoverTime = 0f; a.cooldown = 0f;
                a.radius = 2.6f; a.centerOnSelf = true; a.killSelf = true;
                a.swellAmount = 0.45f; a.impactShake = 0.45f;
            });

            // ---- Düşman tanımları (sadece yoksa oluşturulur)
            EnemyDefinition guard = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_IskeletGardiyan.asset", d =>
            {
                d.displayName = "İskelet Gardiyan";
                d.maxHealth = 40; d.movement = EnemyMovementType.Chase; d.moveSpeed = 3.4f;
                d.minCurrency = 1; d.maxCurrency = 3;
            });
            SetAttacksIfEmpty(guard, guardSwing);

            EnemyDefinition prisoner = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_ZincirliMahkum.asset", d =>
            {
                d.displayName = "Zincirli Mahkûm";
                d.maxHealth = 30; d.movement = EnemyMovementType.KeepDistance; d.moveSpeed = 3f;
                d.preferredDistance = 8f; d.retreatDistance = 5f;
                d.minCurrency = 1; d.maxCurrency = 3;
            });
            SetAttacksIfEmpty(prisoner, chainThrow);

            EnemyDefinition corpse = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_PatlayanCeset.asset", d =>
            {
                d.displayName = "Patlayan Ceset";
                d.maxHealth = 25; d.movement = EnemyMovementType.Chase; d.moveSpeed = 2.4f;
                d.minCurrency = 1; d.maxCurrency = 2;
            });
            SetAttacksIfEmpty(corpse, corpseBlast);

            AssetDatabase.SaveAssets();

            // ---- Prefablar
            Material guardMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman", new Color(0.62f, 0.22f, 0.20f));
            Material prisonerMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Mahkum", new Color(0.45f, 0.38f, 0.55f));
            Material corpseMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Ceset", new Color(0.42f, 0.55f, 0.28f));

            GameObject guardPrefab = BuildEnemy("Enemy_IskeletGardiyan", guard, guardMat, eyeMaterial, new Vector3(0.9f, 1f, 0.9f), 0.45f, null);
            GameObject prisonerPrefab = BuildEnemy("Enemy_ZincirliMahkum", prisoner, prisonerMat, eyeMaterial, new Vector3(0.75f, 1.05f, 0.75f), 0.4f, projectileMat);
            GameObject corpsePrefab = BuildEnemy("Enemy_PatlayanCeset", corpse, corpseMat, eyeMaterial, new Vector3(1.25f, 0.85f, 1.25f), 0.6f, null);

            return new[] { guardPrefab, prisonerPrefab, corpsePrefab };
        }

        // ------------------------------------------------------------------ Elit havuzu ve test karşılaşması

        private const string EliteDir = DataDir + "/Elite";
        private const string EncounterDir = Root + "/Data/Encounters";

        /// <summary>7 elit özelliği ve test arenası için 3 dalgalık karşılaşmayı kurar (sadece yoksa).</summary>
        public static EncounterDefinition BuildTestEncounter(GameObject[] enemies)
        {
            EnsureFolder(EliteDir);
            EnsureFolder(EncounterDir);

            GameObject guard = enemies[0], prisoner = enemies[1], corpse = enemies[2];

            EliteAffix[] pool =
            {
                Affix("Affix_Hizli", EliteAffixType.Swift, "Hızlı"),
                Affix("Affix_KalinDerili", EliteAffixType.Tough, "Kalın Derili"),
                Affix("Affix_Olunce_Patlayan", EliteAffixType.Volatile, "Ölünce Patlar"),
                Affix("Affix_Cagirici", EliteAffixType.Summoner, "Çağırıcı"),
                Affix("Affix_Zirhli", EliteAffixType.Armored, "Zırhlı"),
                Affix("Affix_ZarYutan", EliteAffixType.DiceEater, "Zar Yutan"),
                Affix("Affix_SayiLaneti", EliteAffixType.Parity, "Sayı Laneti"),
            };

            // Çağırıcının yaratığı her seferinde güncel Gardiyan prefabına bağlanır
            pool[3].minionPrefab = guard;
            EditorUtility.SetDirty(pool[3]);

            EncounterDefinition encounter = LoadOrCreate<EncounterDefinition>(EncounterDir + "/Encounter_Test.asset", e =>
            {
                e.waves = new[]
                {
                    Wave(1.5f, 0.15f, 1, Entry(guard, 3)),
                    Wave(1f, 0.3f, 1, Entry(guard, 2), Entry(prisoner, 2)),
                    Wave(1f, 0.5f, 0, Entry(prisoner, 2), Entry(corpse, 2), Entry(guard, 1)),
                };
                e.maxAffixesPerElite = 2;
            });

            if (encounter.elitePool == null || encounter.elitePool.Length == 0)
            {
                encounter.elitePool = pool;
                EditorUtility.SetDirty(encounter);
            }

            AssetDatabase.SaveAssets();
            return encounter;
        }

        private static EliteAffix Affix(string file, EliteAffixType type, string displayName)
        {
            return LoadOrCreate<EliteAffix>(EliteDir + "/" + file + ".asset", a =>
            {
                a.type = type;
                a.displayName = displayName;
            });
        }

        private static EncounterDefinition.Wave Wave(float delay, float eliteChance, int nextAt, params EncounterDefinition.WaveEntry[] entries)
        {
            return new EncounterDefinition.Wave { delayBefore = delay, eliteChance = eliteChance, nextWaveWhenAliveAtMost = nextAt, entries = entries };
        }

        private static EncounterDefinition.WaveEntry Entry(GameObject prefab, int count)
        {
            return new EncounterDefinition.WaveEntry { enemyPrefab = prefab, count = count };
        }

        // ------------------------------------------------------------------ Prefab kurucular

        private static GameObject BuildEnemy(string name, EnemyDefinition definition, Material bodyMat, Material eyeMat, Vector3 bodyScale, float radius, Material propMat)
        {
            GameObject root = new GameObject(name);

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = 2f * bodyScale.y;
            agent.baseOffset = 0f;
            agent.stoppingDistance = 1.2f;
            agent.acceleration = 40f;
            agent.angularSpeed = 720f;

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, bodyScale.y, 0f);
            col.height = 2f * bodyScale.y;
            col.radius = radius;

            root.AddComponent<Health>();

            GameObject body = Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, bodyScale.y, 0f), bodyScale, bodyMat);
            Primitive(PrimitiveType.Cube, "Eyes", root.transform, new Vector3(0f, bodyScale.y * 1.55f, radius * 0.85f), new Vector3(radius, 0.12f, 0.12f), eyeMat);

            // Mahkûm elinde zincir topu taşır (silüetten tanınsın diye)
            if (propMat != null)
            {
                Primitive(PrimitiveType.Sphere, "ChainBall", root.transform, new Vector3(radius + 0.25f, bodyScale.y * 0.9f, 0.2f), Vector3.one * 0.45f, propMat);
            }

            EnemyController controller = root.AddComponent<EnemyController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("definition").objectReferenceValue = definition;
            SerializedProperty renderers = so.FindProperty("bodyRenderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            so.FindProperty("visualRoot").objectReferenceValue = body.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return Save(root, EnemyPrefabDir + "/" + name + ".prefab");
        }

        private static Telegraph BuildTelegraph(string name, Telegraph.Shape shape, Material outlineMat, Material fillMat)
        {
            GameObject root = new GameObject(name);
            PrimitiveType type = shape == Telegraph.Shape.Circle ? PrimitiveType.Cylinder : PrimitiveType.Cube;
            float thickness = shape == Telegraph.Shape.Circle ? 0.005f : 0.01f;

            Primitive(type, "Outline", root.transform, Vector3.zero, new Vector3(1f, thickness, 1f), outlineMat);
            GameObject fill = Primitive(type, "Fill", root.transform, new Vector3(0f, 0.005f, 0f), new Vector3(1f, thickness * 1.2f, 1f), fillMat);

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            Telegraph telegraph = root.AddComponent<Telegraph>();
            SerializedObject so = new SerializedObject(telegraph);
            so.FindProperty("shape").enumValueIndex = (int)shape;
            so.FindProperty("fill").objectReferenceValue = fill.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return Save(root, FxDir + "/" + name + ".prefab").GetComponent<Telegraph>();
        }

        private static EnemyProjectile BuildProjectile(string name, Material mat, float size)
        {
            GameObject root = new GameObject(name);
            GameObject visual = Primitive(PrimitiveType.Sphere, "Visual", root.transform, Vector3.zero, Vector3.one * size, mat);
            EnemyProjectile projectile = root.AddComponent<EnemyProjectile>();
            SerializedObject so = new SerializedObject(projectile);
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.FindProperty("radius").floatValue = size * 0.6f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save(root, FxDir + "/" + name + ".prefab").GetComponent<EnemyProjectile>();
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static T LoadOrCreate<T>(string path, System.Action<T> setup) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            setup(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SetAttacksIfEmpty(EnemyDefinition definition, params EnemyAttack[] attacks)
        {
            if (definition.attacks != null && definition.attacks.Length > 0) return;
            definition.attacks = attacks;
            EditorUtility.SetDirty(definition);
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>URP'de yarı saydam, ışıktan etkilenmeyen materyal (yer uyarıları için).</summary>
        private static Material GetOrCreateTransparent(string name, Color color)
        {
            string path = MaterialDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Transparent");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }

            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);

            EditorUtility.SetDirty(m);
            return m;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
