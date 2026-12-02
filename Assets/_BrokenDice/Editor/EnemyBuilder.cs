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
            EnemyProjectile chainBall = BuildProjectile("Projectile_ChainBall", projectileMat, 0.56f);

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
                a.projectileSpeed = 14f; a.telegraphLength = 13f; a.telegraphWidth = 0.95f; a.aimLockAt = 0.75f;
            });
            chainThrow.projectilePrefab = chainBall; // prefab bağlantısı her seferinde tazelenir
            EditorUtility.SetDirty(chainThrow);

            GroundAreaAttack corpseBlast = LoadOrCreate<GroundAreaAttack>(AttackDir + "/Attack_Ceset_Patlama.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 1.8f;
                a.windupTime = 0.7f; a.recoverTime = 0f; a.cooldown = 0f;
                a.radius = 3.4f; a.centerOnSelf = true; a.killSelf = true;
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
                d.maxHealth = 25; d.movement = EnemyMovementType.Chase; d.moveSpeed = 6.6f;
                d.speedRelativeToPlayer = 1.1f; // En hızlı düşman: oyuncudan %10 hızlı, dash ile kaçılır
                d.minCurrency = 1; d.maxCurrency = 2;
            });
            SetAttacksIfEmpty(corpse, corpseBlast);

            // Kalkanlı Gardiyan: önden zar sektirir, yavaş döner, saldırıdan sonra kalkanını indirir
            MeleeAttack shieldBash = LoadOrCreate<MeleeAttack>(AttackDir + "/Attack_Kalkanli_Itis.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 1.9f;
                a.windupTime = 0.6f; a.recoverTime = 1.4f; a.cooldown = 0f;
                a.moveFactorDuringWindup = 0.5f; a.hitReach = 2.6f;
            });
            EnemyDefinition shielded = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_KalkanliGardiyan.asset", d =>
            {
                d.displayName = "Kalkanlı Gardiyan";
                d.maxHealth = 55; d.movement = EnemyMovementType.Chase; d.moveSpeed = 2.8f;
                d.turnSpeed = 160f; // Yavaş döner: yanına geçmek mümkün olsun
                d.staggerResistance = 0.5f;
                d.minCurrency = 2; d.maxCurrency = 4;
            });
            SetAttacksIfEmpty(shielded, shieldBash);

            // Kemik Fare: küçük, hızlı, az canlı; sürü hâlinde gelir
            MeleeAttack ratBite = LoadOrCreate<MeleeAttack>(AttackDir + "/Attack_Fare_Isirik.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 1.2f;
                a.windupTime = 0.35f; a.recoverTime = 0.7f; a.cooldown = 0f;
                a.moveFactorDuringWindup = 0.6f; a.hitReach = 1.7f;
            });
            EnemyDefinition rat = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_KemikFare.asset", d =>
            {
                d.displayName = "Kemik Fare";
                d.maxHealth = 12; d.movement = EnemyMovementType.Chase; d.moveSpeed = 5.2f;
                d.turnSpeed = 900f;
                d.minCurrency = 0; d.maxCurrency = 1;
                d.healthBarHeight = 1.3f;
            });
            SetAttacksIfEmpty(rat, ratBite);

            AssetDatabase.SaveAssets();

            // ---- Prefablar
            Material guardMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman", new Color(0.62f, 0.22f, 0.20f));
            Material prisonerMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Mahkum", new Color(0.45f, 0.38f, 0.55f));
            Material corpseMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Ceset", new Color(0.42f, 0.55f, 0.28f));

            GameObject guardPrefab = BuildEnemy("Enemy_IskeletGardiyan", guard, guardMat, eyeMaterial, new Vector3(0.9f, 1f, 0.9f), 0.45f, null);
            GameObject prisonerPrefab = BuildEnemy("Enemy_ZincirliMahkum", prisoner, prisonerMat, eyeMaterial, new Vector3(0.75f, 1.05f, 0.75f), 0.4f, projectileMat);
            GameObject corpsePrefab = BuildEnemy("Enemy_PatlayanCeset", corpse, corpseMat, eyeMaterial, new Vector3(1.25f, 0.85f, 1.25f), 0.6f, null);

            Material shieldedMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Kalkanli", new Color(0.5f, 0.3f, 0.22f));
            Material shieldMat = DevArenaBuilder.GetOrCreateMaterial("GB_Kalkan", new Color(0.6f, 0.55f, 0.45f));
            Material ratMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Fare", new Color(0.8f, 0.76f, 0.66f));

            GameObject shieldedPrefab = BuildEnemy("Enemy_KalkanliGardiyan", shielded, shieldedMat, eyeMaterial, new Vector3(1f, 1.05f, 1f), 0.5f, null, root =>
            {
                // Agent dönüşü de yavaş olsun (yürürken de kalkanı hemen çeviremesin)
                root.GetComponent<NavMeshAgent>().angularSpeed = 160f;
                GameObject shield = Primitive(PrimitiveType.Cube, "Shield", root.transform, new Vector3(0f, 1.05f, 0.7f), new Vector3(1.5f, 1.7f, 0.18f), shieldMat);
                ShieldBearer bearer = root.AddComponent<ShieldBearer>();
                SerializedObject bs = new SerializedObject(bearer);
                bs.FindProperty("shield").objectReferenceValue = shield.transform;
                bs.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject ratPrefab = BuildEnemy("Enemy_KemikFare", rat, ratMat, eyeMaterial, new Vector3(0.45f, 0.35f, 0.7f), 0.3f, null, root =>
            {
                NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
                agent.stoppingDistance = 0.6f;
                agent.angularSpeed = 900f;

                // Vuruş alanı gövdeden uzun: zar 1,3 m yükseklikten uçtuğu için alçak fareye de değsin
                // (görünmez; sadece zarın ve oyuncunun çarpışması için)
                CapsuleCollider hitbox = root.GetComponent<CapsuleCollider>();
                hitbox.radius = 0.45f;
                hitbox.height = 2f;
                hitbox.center = new Vector3(0f, 1f, 0f);
            });

            // Sıra önemli: 0 Gardiyan, 1 Mahkûm, 2 Ceset, 3 Kalkanlı, 4 Fare
            return new[] { guardPrefab, prisonerPrefab, corpsePrefab, shieldedPrefab, ratPrefab };
        }

        // ------------------------------------------------------------------ Çürük Orman düşmanları

        /// <summary>Çürük Orman'ın düşmanları. Sıra: 0 Mantar Kulu, 1 Diken Kuşu, 2 Bölünen Balçık, 3 Küçük Balçık, 4 Kök Sarmaşık.</summary>
        public static GameObject[] BuildForest(Material eyeMaterial, out EnemyProjectile spore)
        {
            EnsureFolder(AttackDir);
            EnsureFolder(EnemyPrefabDir);
            EnsureFolder(Root + "/Data/Enemies/DeathEffects");

            Material sporeMat = DevArenaBuilder.GetOrCreateMaterial("GB_Spor", new Color(0.55f, 0.8f, 0.3f), new Color(0.5f, 0.9f, 0.2f) * 1.2f);
            spore = BuildProjectile("Projectile_Spore", sporeMat, 0.5f);

            // ---- Saldırılar (sadece yoksa)
            ProjectileAttack sporeFan = LoadOrCreate<ProjectileAttack>(AttackDir + "/Attack_Mantar_Spor.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 13f; a.requiresLineOfSight = true;
                a.windupTime = 0.9f; a.recoverTime = 0.6f; a.cooldown = 2.4f;
                a.projectileSpeed = 10.5f; a.telegraphLength = 12f; a.telegraphWidth = 0.85f; a.aimLockAt = 0.7f;
                a.count = 3; a.spreadAngle = 40f;
            });
            sporeFan.projectilePrefab = spore;
            EditorUtility.SetDirty(sporeFan);

            ChargeAttack dive = LoadOrCreate<ChargeAttack>(AttackDir + "/Attack_Kus_Dalis.asset", a =>
            {
                a.minRange = 2f; a.maxRange = 9f;
                a.windupTime = 0.75f; a.recoverTime = 1f; a.cooldown = 2.5f;
                a.chargeDistance = 10f; a.chargeSpeed = 20f; a.hitRadius = 1.3f; a.telegraphWidth = 1.3f;
            });

            MeleeAttack slimeHit = LoadOrCreate<MeleeAttack>(AttackDir + "/Attack_Balcik_Vurus.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 1.5f;
                a.windupTime = 0.5f; a.recoverTime = 1f; a.cooldown = 0f;
                a.moveFactorDuringWindup = 0.3f; a.hitReach = 2.2f;
            });

            GroundAreaAttack rootGrab = LoadOrCreate<GroundAreaAttack>(AttackDir + "/Attack_Sarmasik_Kok.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 9f;
                a.windupTime = 0.9f; a.recoverTime = 0.8f; a.cooldown = 3f;
                a.radius = 2.1f; a.centerOnSelf = false; a.followTargetUntil = 0.35f;
                a.rootPlayerSeconds = 1f; a.impactShake = 0.2f;
            });

            // ---- Tanımlar (sadece yoksa)
            EnemyDefinition mushroom = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_MantarKulu.asset", d =>
            {
                d.displayName = "Mantar Kulu";
                d.maxHealth = 45; d.movement = EnemyMovementType.Stationary; d.moveSpeed = 0f;
                d.turnSpeed = 240f; d.staggerResistance = 1f;
                d.minCurrency = 2; d.maxCurrency = 3; d.healthBarHeight = 2.6f;
            });
            SetAttacksIfEmpty(mushroom, sporeFan);

            EnemyDefinition bird = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_DikenKusu.asset", d =>
            {
                d.displayName = "Diken Kuşu";
                d.maxHealth = 24; d.movement = EnemyMovementType.KeepDistance; d.moveSpeed = 4.6f;
                d.preferredDistance = 7f; d.retreatDistance = 4f; d.leadChance = 0f;
                d.minCurrency = 1; d.maxCurrency = 3; d.healthBarHeight = 2.2f;
            });
            SetAttacksIfEmpty(bird, dive);

            EnemyDefinition smallSlime = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_KucukBalcik.asset", d =>
            {
                d.displayName = "Küçük Balçık";
                d.maxHealth = 14; d.movement = EnemyMovementType.Chase; d.moveSpeed = 3.4f;
                d.minCurrency = 0; d.maxCurrency = 1; d.healthBarHeight = 1.4f;
            });
            SetAttacksIfEmpty(smallSlime, slimeHit);

            EnemyDefinition slime = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_BolunenBalcik.asset", d =>
            {
                d.displayName = "Bölünen Balçık";
                d.maxHealth = 40; d.movement = EnemyMovementType.Chase; d.moveSpeed = 2.6f;
                d.minCurrency = 1; d.maxCurrency = 2; d.healthBarHeight = 2f;
            });
            SetAttacksIfEmpty(slime, slimeHit);

            EnemyDefinition vine = LoadOrCreate<EnemyDefinition>(DataDir + "/Enemy_KokSarmasik.asset", d =>
            {
                d.displayName = "Kök Sarmaşık";
                d.maxHealth = 35; d.movement = EnemyMovementType.Stationary; d.moveSpeed = 0f;
                d.turnSpeed = 360f; d.staggerResistance = 1f;
                d.minCurrency = 1; d.maxCurrency = 3; d.healthBarHeight = 2.4f;
            });
            SetAttacksIfEmpty(vine, rootGrab);
            AssetDatabase.SaveAssets();

            // ---- Prefablar (gri kutu, her seferinde yenilenir)
            Material mushroomMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Mantar", new Color(0.62f, 0.45f, 0.62f));
            Material capMat = DevArenaBuilder.GetOrCreateMaterial("GB_Mantar_Sapka", new Color(0.75f, 0.3f, 0.45f));
            Material birdMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Kus", new Color(0.35f, 0.42f, 0.3f));
            Material slimeMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Balcik", new Color(0.45f, 0.7f, 0.25f));
            Material vineMat = DevArenaBuilder.GetOrCreateMaterial("GB_Dusman_Sarmasik", new Color(0.3f, 0.45f, 0.2f));

            GameObject mushroomPrefab = BuildEnemy("Enemy_MantarKulu", mushroom, mushroomMat, eyeMaterial, new Vector3(0.9f, 0.9f, 0.9f), 0.5f, null, root =>
            {
                Primitive(PrimitiveType.Sphere, "Cap", root.transform, new Vector3(0f, 1.9f, 0f), new Vector3(1.9f, 0.8f, 1.9f), capMat);
            });

            GameObject birdPrefab = BuildEnemy("Enemy_DikenKusu", bird, birdMat, eyeMaterial, new Vector3(0.55f, 0.8f, 0.55f), 0.4f, null, root =>
            {
                Primitive(PrimitiveType.Cube, "Wings", root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(1.8f, 0.08f, 0.5f), birdMat);
                Primitive(PrimitiveType.Cube, "Beak", root.transform, new Vector3(0f, 1.25f, 0.45f), new Vector3(0.12f, 0.12f, 0.5f), eyeMaterial);
            });

            GameObject smallSlimePrefab = BuildEnemy("Enemy_KucukBalcik", smallSlime, slimeMat, eyeMaterial, new Vector3(0.55f, 0.4f, 0.55f), 0.35f, null, root =>
            {
                // Zar alçak düşmana da değsin (görünmez uzun vuruş alanı)
                CapsuleCollider hitbox = root.GetComponent<CapsuleCollider>();
                hitbox.radius = 0.45f; hitbox.height = 2f; hitbox.center = new Vector3(0f, 1f, 0f);
            });

            SplitOnDeath split = LoadOrCreate<SplitOnDeath>(Root + "/Data/Enemies/DeathEffects/Death_Balcik_Bolunme.asset", e => { e.count = 2; });
            split.childPrefab = smallSlimePrefab;
            EditorUtility.SetDirty(split);
            if (slime.deathEffects == null || slime.deathEffects.Length == 0)
            {
                slime.deathEffects = new EnemyDeathEffect[] { split };
                EditorUtility.SetDirty(slime);
            }

            GameObject slimePrefab = BuildEnemy("Enemy_BolunenBalcik", slime, slimeMat, eyeMaterial, new Vector3(1.1f, 0.75f, 1.1f), 0.6f, null);

            GameObject vinePrefab = BuildEnemy("Enemy_KokSarmasik", vine, vineMat, eyeMaterial, new Vector3(0.6f, 1.1f, 0.6f), 0.45f, null, root =>
            {
                Primitive(PrimitiveType.Cube, "Thorns", root.transform, new Vector3(0f, 1.2f, 0f), new Vector3(1.3f, 0.15f, 1.3f), vineMat).transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            });

            AssetDatabase.SaveAssets();
            return new[] { mushroomPrefab, birdPrefab, slimePrefab, smallSlimePrefab, vinePrefab };
        }

        /// <summary>Çürük Orman'ın bossu Çürük Cadı (veri sadece yoksa; prefab her seferinde yenilenir).</summary>
        public static GameObject BuildWitch(GameObject minion, EnemyProjectile projectile, Material eyeMaterial)
        {
            EnemyDefinition def = LoadOrCreate<EnemyDefinition>(DataDir + "/Boss_CurukCadi.asset", d =>
            {
                d.displayName = "Çürük Cadı";
                d.isBoss = true;
                d.bossSubtitle = "Çürüyüp yeniden büyüyen";
                d.maxHealth = 700; d.movement = EnemyMovementType.KeepDistance; d.moveSpeed = 3.6f;
                d.staggerResistance = 1f;
                d.minCurrency = 20; d.maxCurrency = 30;
                d.healthBarHeight = 3.6f;
            });

            Material bodyMat = DevArenaBuilder.GetOrCreateMaterial("GB_Boss_Cadi", new Color(0.3f, 0.36f, 0.22f));
            Material hatMat = DevArenaBuilder.GetOrCreateMaterial("GB_Boss_Cadi_Sapka", new Color(0.18f, 0.14f, 0.2f));

            GameObject prefab = BuildEnemy("Boss_CurukCadi", def, bodyMat, eyeMaterial, new Vector3(1f, 1.3f, 1f), 0.6f, null, root =>
            {
                Primitive(PrimitiveType.Cylinder, "HatBrim", root.transform, new Vector3(0f, 2.65f, 0f), new Vector3(1.6f, 0.05f, 1.6f), hatMat);
                Primitive(PrimitiveType.Capsule, "HatTop", root.transform, new Vector3(0f, 3.15f, 0f), new Vector3(0.6f, 0.6f, 0.6f), hatMat);
                NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
                agent.stoppingDistance = 0.5f;
                WitchBoss brain = root.AddComponent<WitchBoss>();
                SerializedObject bs = new SerializedObject(brain);
                bs.FindProperty("projectilePrefab").objectReferenceValue = projectile;
                bs.FindProperty("minionPrefab").objectReferenceValue = minion;
                bs.ApplyModifiedPropertiesWithoutUndo();
            });
            return prefab;
        }

        /// <summary>1-8 bölümünün mini bossu Zar Ustası (veri ve saldırılar sadece yoksa; prefablar her seferinde yenilenir).</summary>
        public static GameObject BuildDiceMaster(Material eyeMaterial)
        {
            EnsureFolder(AttackDir);
            EnsureFolder(EnemyPrefabDir);
            EnsureFolder(FxDir);

            // Küçük zar mermisi (küp görsel)
            Material dieProjectileMat = DevArenaBuilder.GetOrCreateMaterial("GB_Mermi_Zar", new Color(0.92f, 0.88f, 0.78f), new Color(0.95f, 0.76f, 0.31f) * 0.6f);
            EnemyProjectile dieProjectile = BuildProjectile("Projectile_Zar", dieProjectileMat, 0.42f, PrimitiveType.Cube);

            // Saldırı verileri (sadece yoksa oluşturulur; mermi prefab bağlantısı her seferinde tazelenir)
            ProjectileAttack diceFan = LoadOrCreate<ProjectileAttack>(AttackDir + "/Attack_ZarUstasi_Yelpaze.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 16f; a.requiresLineOfSight = false;
                a.windupTime = 0.75f; a.recoverTime = 0.75f; a.cooldown = 2f;
                a.projectileSpeed = 12.5f; a.telegraphLength = 13f; a.telegraphWidth = 0.9f; a.aimLockAt = 0.72f;
                a.count = 5; a.spreadAngle = 48f;
            });
            diceFan.projectilePrefab = dieProjectile;
            EditorUtility.SetDirty(diceFan);

            GroundAreaAttack diceRain = LoadOrCreate<GroundAreaAttack>(AttackDir + "/Attack_ZarUstasi_Yagmur.asset", a =>
            {
                a.minRange = 0f; a.maxRange = 16f;
                a.windupTime = 0.85f; a.recoverTime = 0.8f; a.cooldown = 3f;
                a.radius = 2.2f; a.centerOnSelf = false; a.followTargetUntil = 0f;
                a.killSelf = false; a.rootPlayerSeconds = 0f; a.impactShake = 0.22f;
            });

            // Mini boss tanımı: ad ve alt başlık yalnızca bu veri dosyasında tutulur
            EnemyDefinition def = LoadOrCreate<EnemyDefinition>(DataDir + "/Boss_ZarUstasi.asset", d =>
            {
                d.displayName = "Zar Ustası";
                d.isBoss = true;
                d.bossSubtitle = "Huysuz Oymacı";
                d.maxHealth = 420; d.movement = EnemyMovementType.KeepDistance; d.moveSpeed = 3.8f;
                d.preferredDistance = 8.5f; d.retreatDistance = 5f;
                d.staggerResistance = 1f;
                d.minCurrency = 0; d.maxCurrency = 0;
                d.healthBarHeight = 3f;
            });
            SetAttacksIfEmpty(def, diceFan, diceRain);
            AssetDatabase.SaveAssets();

            // Gri kutu görünüm: uzun ve sıska kapsül (çap 0.9, boy 2.4 → bodyScale = (0.9, 1.2, 0.9), radius = 0.45)
            Material bodyMat = DevArenaBuilder.GetOrCreateMaterial("GB_Boss_ZarUstasi", new Color(0.78f, 0.75f, 0.68f));
            GameObject prefab = BuildEnemy("Boss_ZarUstasi", def, bodyMat, eyeMaterial, new Vector3(0.9f, 1.2f, 0.9f), 0.45f, null, root =>
            {
                NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
                agent.stoppingDistance = 0.5f;

                DiceMasterBoss brain = root.AddComponent<DiceMasterBoss>();
                SerializedObject bs = new SerializedObject(brain);
                bs.FindProperty("diceFanAttack").objectReferenceValue = diceFan;
                bs.FindProperty("diceRainAttack").objectReferenceValue = diceRain;
                bs.ApplyModifiedPropertiesWithoutUndo();
            });
            return prefab;
        }

        /// <summary>
        /// 1-9 bossu Sahte Peygamber (veri sadece yoksa; prefab her seferinde yenilenir).
        /// Gri kutu: uzun, kırmızı cübbeli figür; altın yaka, omuzlar ve taç. Altın zar mermisi.
        /// </summary>
        public static GameObject BuildFalseProphet(Material eyeMaterial)
        {
            EnsureFolder(EnemyPrefabDir);
            EnsureFolder(FxDir);

            Material goldMat = DevArenaBuilder.GetOrCreateMaterial("GB_Peygamber_Altin", new Color(0.95f, 0.72f, 0.2f), new Color(0.95f, 0.7f, 0.2f) * 0.5f);
            Material robeMat = DevArenaBuilder.GetOrCreateMaterial("GB_Peygamber_Cubbe", new Color(0.55f, 0.08f, 0.08f));
            EnemyProjectile goldDie = BuildProjectile("Projectile_AltinZar", goldMat, 0.45f, PrimitiveType.Cube);

            EnemyDefinition def = LoadOrCreate<EnemyDefinition>(DataDir + "/Boss_SahtePeygamber.asset", d =>
            {
                d.displayName = "Sahte Peygamber";
                d.isBoss = true;
                d.bossSubtitle = "Hiç kaybetmeyen";
                d.maxHealth = 650; d.movement = EnemyMovementType.KeepDistance; d.moveSpeed = 3.6f;
                d.preferredDistance = 7.5f; d.retreatDistance = 4.5f;
                d.staggerResistance = 1f;
                d.minCurrency = 0; d.maxCurrency = 0;
                d.healthBarHeight = 4.2f;
            });

            // Uzun kapsül (çap 1, boy 3.2 → bodyScale = (1, 1.6, 1))
            GameObject prefab = BuildEnemy("Boss_SahtePeygamber", def, robeMat, eyeMaterial, new Vector3(1f, 1.6f, 1f), 0.55f, null, root =>
            {
                // Yere kadar inen cübbe eteği, altın kuşak, yaka, omuzlar ve taç
                Primitive(PrimitiveType.Cylinder, "CubbeEtegi", root.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.5f, 0.55f, 1.5f), robeMat);
                Primitive(PrimitiveType.Cylinder, "Kusak", root.transform, new Vector3(0f, 1.45f, 0f), new Vector3(1.08f, 0.08f, 1.08f), goldMat);
                Primitive(PrimitiveType.Cylinder, "Yaka", root.transform, new Vector3(0f, 2.55f, 0f), new Vector3(1.2f, 0.06f, 1.2f), goldMat);
                Primitive(PrimitiveType.Sphere, "Omuz_L", root.transform, new Vector3(-0.6f, 2.45f, 0f), Vector3.one * 0.45f, goldMat);
                Primitive(PrimitiveType.Sphere, "Omuz_R", root.transform, new Vector3(0.6f, 2.45f, 0f), Vector3.one * 0.45f, goldMat);
                Primitive(PrimitiveType.Cylinder, "Tac", root.transform, new Vector3(0f, 3.35f, 0f), new Vector3(0.6f, 0.18f, 0.6f), goldMat);
                GameObject gem = Primitive(PrimitiveType.Cube, "TacZari", root.transform, new Vector3(0f, 3.7f, 0f), Vector3.one * 0.3f, goldMat);
                gem.transform.localRotation = Quaternion.Euler(35f, 45f, 0f);

                NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
                agent.stoppingDistance = 0.5f;
                FalseProphetBoss brain = root.AddComponent<FalseProphetBoss>();
                SerializedObject bs = new SerializedObject(brain);
                bs.FindProperty("projectilePrefab").objectReferenceValue = goldDie;
                bs.FindProperty("loadedDieMaterial").objectReferenceValue = goldMat;
                bs.ApplyModifiedPropertiesWithoutUndo();
            });
            AssetDatabase.SaveAssets();
            return prefab;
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

        private static GameObject BuildEnemy(string name, EnemyDefinition definition, Material bodyMat, Material eyeMat, Vector3 bodyScale, float radius, Material propMat,
            System.Action<GameObject> customize = null)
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

            customize?.Invoke(root);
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

        private static EnemyProjectile BuildProjectile(string name, Material mat, float size, PrimitiveType shape = PrimitiveType.Sphere)
        {
            GameObject root = new GameObject(name);
            GameObject visual = Primitive(shape, "Visual", root.transform, Vector3.zero, Vector3.one * size, mat);
            if (shape == PrimitiveType.Cube) visual.transform.localRotation = Quaternion.Euler(25f, 35f, 0f);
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
