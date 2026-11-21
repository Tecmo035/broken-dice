using System.IO;
using BrokenDice.Dice;
using BrokenDice.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// 1. ve 2. faz zar görsel efektlerini (dokular, URP Particles/Unlit additive ve alpha materyaller,
    /// 18 parçacık/çizgi prefabı ve VfxLibrary varlığı) kodla üreten editör aracı.
    /// Menü: Broken Dice > Görsel > Efektleri Oluştur
    /// </summary>
    public static class VfxBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string TextureDir = Root + "/Textures/VFX";
        private const string MaterialDir = Root + "/Materials/VFX";
        private const string PrefabDir = Root + "/Prefabs/VFX";
        private const string DataDir = Root + "/Data/VFX";
        private const string DiePrefabPath = Root + "/Prefabs/Dice/Die.prefab";
        private const string CrackedDiePrefabPath = Root + "/Prefabs/Dice/CrackedDie.prefab";
        private const string PlayerPrefabPath = Root + "/Prefabs/Player.prefab";

        /// <summary>Oluşturulan efekt kütüphanesi asset yolu.</summary>
        public const string LibraryPath = DataDir + "/VfxLibrary.asset";

        /// <summary>Zarın uçuş izi (TrailRenderer) ve ışık çizgileri için kullanılan additive materyal yolu.</summary>
        public const string TrailMaterialPath = MaterialDir + "/Mat_Vfx_Trail.mat";

        private const string SoftCircleTexPath = TextureDir + "/Tex_Vfx_SoftCircle.png";
        private const string SparkTexPath = TextureDir + "/Tex_Vfx_Spark.png";
        private const string BeamTexPath = TextureDir + "/Tex_Vfx_Beam.png";
        private const string RingTexPath = TextureDir + "/Tex_Vfx_Ring.png";
        private const string BoneShardTexPath = TextureDir + "/Tex_Vfx_BoneShard.png";

        private const string SoftAdditiveMatPath = MaterialDir + "/Mat_Vfx_SoftAdditive.mat";
        private const string SparkAdditiveMatPath = MaterialDir + "/Mat_Vfx_SparkAdditive.mat";
        private const string BeamAdditiveMatPath = MaterialDir + "/Mat_Vfx_BeamAdditive.mat";
        private const string RingAdditiveMatPath = MaterialDir + "/Mat_Vfx_RingAdditive.mat";
        private const string BoneShardAlphaMatPath = MaterialDir + "/Mat_Vfx_BoneShardAlpha.mat";
        private const string SoftAlphaMatPath = MaterialDir + "/Mat_Vfx_SoftAlpha.mat";

        private const int TextureSize = 64;

        // Renk paleti: oyuncu altın (#F2C24F), kritik/ÜÇLÜ parlak altın-beyaz, çatlama kızıl (#A3122A)
        private static readonly Color PlayerGold = new Color(0.95f, 0.76f, 0.31f, 1f);
        private static readonly Color DashGold = new Color(1f, 0.87f, 0.46f, 1f);
        private static readonly Color ComboGold = new Color(0.98f, 0.82f, 0.38f, 1f);
        private static readonly Color StraightGold = new Color(1f, 0.88f, 0.48f, 1f);
        private static readonly Color CritGoldWhite = new Color(1f, 0.91f, 0.58f, 1f);
        private static readonly Color TripleGoldWhite = new Color(1f, 0.95f, 0.74f, 1f);
        private static readonly Color WallGrey = new Color(0.72f, 0.76f, 0.82f, 1f);
        private static readonly Color CrackCrimson = new Color(0.639f, 0.071f, 0.165f, 1f);
        private static readonly Color CrackedPulseCrimson = new Color(0.639f, 0.071f, 0.165f, 0.75f);
        private static readonly Color BoneIvory = new Color(0.91f, 0.87f, 0.78f, 0.96f);
        private static readonly Color ExpiredGreyDust = new Color(0.60f, 0.62f, 0.66f, 0.85f);
        private static readonly Color ShieldSteelBlue = new Color(0.76f, 0.90f, 1f, 1f);
        private static readonly Color TrailCrimson = new Color(0.82f, 0.16f, 0.16f, 1f);
        private static readonly Color TrailOrange = new Color(0.96f, 0.46f, 0.18f, 1f);

        [MenuItem("Broken Dice/Görsel/Efektleri Oluştur", priority = 46)]
        public static void BuildMenu()
        {
            VfxLibrary library = BuildAll();
            if (library != null) Selection.activeObject = library;
        }

        /// <summary>
        /// Kütüphane ve iz materyali tam ise mevcut kütüphaneyi döndürür; eksikse baştan üretir.
        /// DevArenaBuilder ve EditMode testleri bunu kullanır.
        /// </summary>
        public static VfxLibrary EnsureLibrary()
        {
            VfxLibrary existing = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            Material trailMat = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
            if (existing != null && existing.HasAllEffectsAssigned() && trailMat != null)
            {
                return existing;
            }
            return BuildAll();
        }

        /// <summary>Uçuş izi materyalini yükler; yoksa üretir.</summary>
        public static Material EnsureTrailMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
            if (mat != null) return mat;

            EnsureFolder(MaterialDir);
            return CreateOrUpdateParticleMaterial(TrailMaterialPath, null, true);
        }

        /// <summary>
        /// Tüm dokuları, URP Particles/Unlit materyallerini, 18 efekt prefabını ve VfxLibrary asset'ini üretir;
        /// mevcut Die, CrackedDie ve Player prefablarına bileşen ve kütüphane referanslarını bağlar.
        /// </summary>
        public static VfxLibrary BuildAll()
        {
            EnsureFolder(TextureDir);
            EnsureFolder(MaterialDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(DataDir);

            // 1. Prosedürel dokular
            Texture2D softCircleTex = CreateOrUpdateTexture(SoftCircleTexPath, GenerateSoftCirclePixels);
            Texture2D sparkTex = CreateOrUpdateTexture(SparkTexPath, GenerateSparkPixels);
            Texture2D beamTex = CreateOrUpdateTexture(BeamTexPath, GenerateBeamPixels);
            Texture2D ringTex = CreateOrUpdateTexture(RingTexPath, GenerateRingPixels);
            Texture2D boneShardTex = CreateOrUpdateTexture(BoneShardTexPath, GenerateBoneShardPixels);

            // 2. URP Particles/Unlit materyaller (additive + kemik/toz için alpha blend)
            Material softMat = CreateOrUpdateParticleMaterial(SoftAdditiveMatPath, softCircleTex, true);
            Material sparkMat = CreateOrUpdateParticleMaterial(SparkAdditiveMatPath, sparkTex, true);
            Material beamMat = CreateOrUpdateParticleMaterial(BeamAdditiveMatPath, beamTex, true);
            Material ringMat = CreateOrUpdateParticleMaterial(RingAdditiveMatPath, ringTex, true);
            Material trailMat = CreateOrUpdateParticleMaterial(TrailMaterialPath, null, true);
            Material boneShardMat = CreateOrUpdateParticleMaterial(BoneShardAlphaMatPath, boneShardTex, false);
            Material softAlphaMat = CreateOrUpdateParticleMaterial(SoftAlphaMatPath, softCircleTex, false);

            // 3. Faz 1 efekt prefabları (her biri <= 40 parçacık)
            GameObject launchPrefab = BuildLaunchPrefab(sparkMat, softMat);
            GameObject impactEnemyPrefab = BuildImpactEnemyPrefab(sparkMat, softMat);
            GameObject impactWallPrefab = BuildImpactWallPrefab(sparkMat, softMat);
            GameObject resolvePrefab = BuildResolvePrefab(sparkMat, softMat);
            GameObject resolveCritPrefab = BuildResolveCriticalPrefab(sparkMat, softMat, beamMat);
            GameObject catchPrefab = BuildCatchPrefab(sparkMat, softMat);

            // 4. Faz 2 efekt prefabları (her biri <= 40 parçacık)
            GameObject impactDashPrefab = BuildImpactDashPrefab(sparkMat, softMat, ringMat);
            GameObject comboPairPrefab = BuildComboPairPrefab(sparkMat, softMat, trailMat);
            GameObject comboStraightPrefab = BuildComboStraightPrefab(sparkMat, softMat, ringMat);
            GameObject comboStraightChainPrefab = BuildComboStraightChainPrefab(sparkMat, softMat, trailMat);
            GameObject comboTriplePrefab = BuildComboTriplePrefab(sparkMat, softMat, beamMat);
            GameObject dieCrackedPrefab = BuildDieCrackedPrefab(sparkMat, softMat, boneShardMat);
            GameObject crackedDiePulsePrefab = BuildCrackedDiePulsePrefab(sparkMat, softMat, ringMat);
            GameObject crackedRestoredPrefab = BuildCrackedRestoredPrefab(sparkMat, softMat, ringMat);
            GameObject crackedExpiredPrefab = BuildCrackedExpiredPrefab(softAlphaMat);
            GameObject shieldDeflectPrefab = BuildShieldDeflectPrefab(sparkMat, softMat);
            GameObject ricochetTrailPrefab = BuildRicochetTrailPrefab(sparkMat, trailMat);
            GameObject spinRingPrefab = BuildSpinRingPrefab(ringMat, sparkMat);

            // 5. VfxLibrary ScriptableObject
            VfxLibrary library = GetOrCreateLibrary();
            library.SetEntry(VfxType.Launch, new VfxEntry(launchPrefab, PlayerGold, 1f, 0.38f));
            library.SetEntry(VfxType.ImpactEnemy, new VfxEntry(impactEnemyPrefab, PlayerGold, 1f, 0.50f));
            library.SetEntry(VfxType.ImpactWall, new VfxEntry(impactWallPrefab, WallGrey, 0.85f, 0.35f));
            library.SetEntry(VfxType.Resolve, new VfxEntry(resolvePrefab, PlayerGold, 1f, 0.48f));
            library.SetEntry(VfxType.ResolveCritical, new VfxEntry(resolveCritPrefab, CritGoldWhite, 1.15f, 0.82f));
            library.SetEntry(VfxType.Catch, new VfxEntry(catchPrefab, PlayerGold, 0.9f, 0.35f));

            library.SetEntry(VfxType.ImpactDash, new VfxEntry(impactDashPrefab, DashGold, 1.38f, 0.72f));
            library.SetEntry(VfxType.ComboPair, new VfxEntry(comboPairPrefab, ComboGold, 1.05f, 0.48f));
            library.SetEntry(VfxType.ComboStraight, new VfxEntry(comboStraightPrefab, StraightGold, 1.15f, 0.58f));
            library.SetEntry(VfxType.ComboStraightChain, new VfxEntry(comboStraightChainPrefab, StraightGold, 1f, 0.22f));
            library.SetEntry(VfxType.ComboTriple, new VfxEntry(comboTriplePrefab, TripleGoldWhite, 1.35f, 0.95f));
            library.SetEntry(VfxType.DieCracked, new VfxEntry(dieCrackedPrefab, CrackCrimson, 1f, 0.62f));
            library.SetEntry(VfxType.CrackedDiePulse, new VfxEntry(crackedDiePulsePrefab, CrackedPulseCrimson, 0.95f, 0.55f));
            library.SetEntry(VfxType.CrackedPickupRestored, new VfxEntry(crackedRestoredPrefab, PlayerGold, 1f, 0.45f));
            library.SetEntry(VfxType.CrackedPickupExpired, new VfxEntry(crackedExpiredPrefab, ExpiredGreyDust, 1f, 0.65f));
            library.SetEntry(VfxType.ShieldDeflect, new VfxEntry(shieldDeflectPrefab, ShieldSteelBlue, 1f, 0.42f));
            library.SetEntry(VfxType.RicochetTrail, new VfxEntry(ricochetTrailPrefab, ComboGold, 1f, 0.15f));
            library.SetEntry(VfxType.SpinRing, new VfxEntry(spinRingPrefab, new Color(0.95f, 0.76f, 0.31f, 0.8f), 1f, 1.2f));
            library.SetTripleScreenFlashDefaults(true, 0.16f, 0.14f, TripleGoldWhite);

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            // 6. Mevcut prefab bağlantıları
            WireExistingDiePrefab(library, trailMat);
            WireExistingCrackedDiePrefab(library);
            WireExistingPlayerPrefab(library);

            Debug.Log($"[Broken Dice] Zar efektleri oluşturuldu ({VfxLibrary.EffectCount} efekt): {LibraryPath}");
            return library;
        }

        /// <summary>Zar uçuş izi için altından kızıla geçen, ucu incelen ~0,25 sn TrailRenderer ayarlarını uygular.</summary>
        public static void ConfigureFlightTrail(TrailRenderer trail, Material trailMaterial)
        {
            if (trail == null) return;

            trail.time = 0.25f;
            trail.minVertexDistance = 0.08f;
            trail.emitting = false;
            trail.autodestruct = false;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.numCornerVertices = 2;
            trail.numCapVertices = 2;
            if (trailMaterial != null) trail.sharedMaterial = trailMaterial;

            AnimationCurve widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.24f),
                new Keyframe(0.55f, 0.11f),
                new Keyframe(1f, 0f));
            trail.widthCurve = widthCurve;
            trail.widthMultiplier = 1f;

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(PlayerGold, 0f),
                    new GradientColorKey(TrailOrange, 0.45f),
                    new GradientColorKey(TrailCrimson, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.65f, 0.55f),
                    new GradientAlphaKey(0f, 1f),
                });
            trail.colorGradient = gradient;
        }

        // ------------------------------------------------------------------ Dokular

        private delegate Color32[] PixelGenerator(int size);

        private static Texture2D CreateOrUpdateTexture(string assetPath, PixelGenerator generator)
        {
            Texture2D tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            tex.SetPixels32(generator(TextureSize));
            tex.Apply(false, false);

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 128;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Color32[] GenerateSoftCirclePixels(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float v = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * 2f - 1f;
                    float dist = Mathf.Sqrt(u * u + v * v);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            return pixels;
        }

        private static Color32[] GenerateSparkPixels(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float v = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * 2f - 1f;
                    float streak = Mathf.Clamp01(1f - Mathf.Sqrt((u * 3.2f) * (u * 3.2f) + (v * 1.05f) * (v * 1.05f)));
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 2.1f);
                    float alpha = Mathf.Clamp01(Mathf.Pow(streak, 1.8f) + Mathf.Pow(core, 2.5f) * 0.75f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            return pixels;
        }

        private static Color32[] GenerateBeamPixels(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv;
                float bottomFade = Mathf.Clamp01(ny * 4f);
                float topFade = Mathf.Pow(Mathf.Clamp01(1f - ny), 1.4f);
                float vertical = bottomFade * topFade;

                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * 2f - 1f;
                    float horizontal = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 2.2f);
                    float alpha = Mathf.Clamp01(horizontal * vertical);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            return pixels;
        }

        private static Color32[] GenerateRingPixels(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float v = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * 2f - 1f;
                    float dist = Mathf.Sqrt(u * u + v * v);
                    // İnce parlak halka + hafif dönme okunabilirliği için iki karşılıklı çentik vurgusu
                    float ringDist = Mathf.Abs(dist - 0.76f);
                    float ring = Mathf.Pow(Mathf.Clamp01(1f - ringDist / 0.13f), 1.8f);
                    float angle = Mathf.Atan2(v, u);
                    float accent = 0.72f + 0.28f * Mathf.Abs(Mathf.Cos(angle * 2f));
                    float alpha = Mathf.Clamp01(ring * accent);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            return pixels;
        }

        private static Color32[] GenerateBoneShardPixels(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float v = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * 2f - 1f;
                    // Köşeli kemik kıymığı silüeti (asimetrik elmas/kama biçimi)
                    float d1 = Mathf.Abs(u * 1.45f) + Mathf.Abs(v * 0.95f);
                    float d2 = Mathf.Abs((u + 0.18f) * 1.1f - v * 0.45f) + Mathf.Abs(v * 0.85f);
                    float shape = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01((0.88f - shape) * 10f);
                    // Hafif gölgelendirme: parça kenarları biraz koyu, çekirdeği parlak kemik tonu
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 255f, Mathf.Clamp01(1f - shape)));
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(shade, shade, shade, a);
                }
            }

            return pixels;
        }

        // ------------------------------------------------------------------ Materyaller

        private static Material CreateOrUpdateParticleMaterial(string path, Texture2D mainTex, bool additive)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            // URP Particles/Unlit: Transparent + Additive veya Alpha Blend
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ Faz 1 Efekt Prefabları (<= 40 parçacık)

        private static GameObject BuildLaunchPrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_Launch");

            ParticleSystem sparks = ConfigureBaseSystem(root, 0.32f, 0.14f, 0.28f, 2.4f, 5.2f, 0.08f, 0.16f, 14, 0f, Color.white);
            SetSingleBurst(sparks, 0f, 12);
            SetSphereShape(sparks, 0.12f);
            SetFadeOutColor(sparks, 1f, 0.35f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.2f, 0.15f);

            ParticleSystem flash = CreateChildSystem(root.transform, "Flash", Vector3.zero, 0.16f, 0.12f, 0.14f, 0f, 0f, 0.55f, 0.65f, 2, 0f, Color.white);
            SetSingleBurst(flash, 0f, 1);
            SetFadeOutColor(flash, 0.9f, 0f);
            SetExpandFadeSize(flash, 0.45f, 1.25f);
            ConfigureRenderer(flash, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_Launch.prefab");
        }

        private static GameObject BuildImpactEnemyPrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ImpactEnemy");

            ParticleSystem sparks = ConfigureBaseSystem(root, 0.42f, 0.16f, 0.34f, 3.4f, 7.2f, 0.10f, 0.20f, 20, 0.45f, Color.white);
            SetSingleBurst(sparks, 0f, 18);
            SetSphereShape(sparks, 0.18f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.4f, 0.18f);

            Color dustBase = new Color(0.85f, 0.78f, 0.68f, 0.48f);
            ParticleSystem dust = CreateChildSystem(root.transform, "Dust", Vector3.zero, 0.45f, 0.24f, 0.44f, 1.0f, 2.6f, 0.36f, 0.62f, 10, -0.05f, dustBase);
            SetSingleBurst(dust, 0f, 8);
            SetSphereShape(dust, 0.24f);
            SetFadeOutColor(dust, 0.65f, 0.25f);
            SetExpandFadeSize(dust, 0.55f, 1.35f);
            SetDrag(dust, 2.6f);
            ConfigureRenderer(dust, softMat, ParticleSystemRenderMode.Billboard);

            ParticleSystem core = CreateChildSystem(root.transform, "CoreFlash", Vector3.zero, 0.14f, 0.08f, 0.11f, 0f, 0f, 0.85f, 0.95f, 2, 0f, Color.white);
            SetSingleBurst(core, 0f, 1);
            SetFadeOutColor(core, 1f, 0f);
            SetExpandFadeSize(core, 0.6f, 1.3f);
            ConfigureRenderer(core, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ImpactEnemy.prefab");
        }

        private static GameObject BuildImpactWallPrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ImpactWall");

            ParticleSystem sparks = ConfigureBaseSystem(root, 0.30f, 0.12f, 0.25f, 2.0f, 4.6f, 0.06f, 0.13f, 10, 0.8f, Color.white);
            SetSingleBurst(sparks, 0f, 9);
            SetSphereShape(sparks, 0.10f);
            SetFadeOutColor(sparks, 0.9f, 0.3f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 1.9f, 0.12f);

            Color wallDustBase = new Color(0.80f, 0.82f, 0.86f, 0.38f);
            ParticleSystem dust = CreateChildSystem(root.transform, "WallDust", Vector3.zero, 0.32f, 0.16f, 0.30f, 0.6f, 1.6f, 0.20f, 0.36f, 4, 0f, wallDustBase);
            SetSingleBurst(dust, 0f, 4);
            SetSphereShape(dust, 0.12f);
            SetFadeOutColor(dust, 0.55f, 0.2f);
            SetExpandFadeSize(dust, 0.5f, 1.25f);
            SetDrag(dust, 2.2f);
            ConfigureRenderer(dust, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ImpactWall.prefab");
        }

        private static GameObject BuildResolvePrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_Resolve");

            ParticleSystem sparks = ConfigureBaseSystem(root, 0.42f, 0.18f, 0.36f, 2.8f, 5.8f, 0.10f, 0.20f, 18, 0.25f, Color.white);
            SetSingleBurst(sparks, 0f, 16);
            SetSphereShape(sparks, 0.20f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.3f, 0.16f);

            ParticleSystem glow = CreateChildSystem(root.transform, "GlowFlash", Vector3.zero, 0.22f, 0.14f, 0.20f, 0f, 0f, 0.95f, 1.25f, 4, 0f, Color.white);
            SetSingleBurst(glow, 0f, 2);
            SetFadeOutColor(glow, 0.95f, 0.15f);
            SetExpandFadeSize(glow, 0.5f, 1.35f);
            ConfigureRenderer(glow, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_Resolve.prefab");
        }

        private static GameObject BuildResolveCriticalPrefab(Material sparkMat, Material softMat, Material beamMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ResolveCritical");

            ParticleSystem burst = ConfigureBaseSystem(root, 0.55f, 0.22f, 0.42f, 4.5f, 8.8f, 0.14f, 0.28f, 18, 0.3f, Color.white);
            SetSingleBurst(burst, 0f, 16);
            SetSphereShape(burst, 0.25f);
            SetFadeOutColor(burst, 1f, 0.45f);
            SetTaperSize(burst, 1f, 0f);
            ConfigureRenderer(burst, sparkMat, ParticleSystemRenderMode.Stretch, 2.8f, 0.2f);

            ParticleSystem pillar = CreateChildSystem(root.transform, "LightPillar", Vector3.up * 1.1f, 0.38f, 0.28f, 0.34f, 0.4f, 0.8f, 1f, 1f, 2, 0f, Color.white);
            ParticleSystem.MainModule pillarMain = pillar.main;
            pillarMain.startSize3D = true;
            pillarMain.startSizeX = new ParticleSystem.MinMaxCurve(0.85f);
            pillarMain.startSizeY = new ParticleSystem.MinMaxCurve(3.6f);
            pillarMain.startSizeZ = new ParticleSystem.MinMaxCurve(0.85f);
            SetSingleBurst(pillar, 0f, 2);
            SetUpwardConeShape(pillar, 0f, 0.06f);
            SetFadeOutColor(pillar, 1f, 0.25f);
            SetPillarSizeCurve(pillar);
            ConfigureRenderer(pillar, beamMat, ParticleSystemRenderMode.VerticalBillboard);

            ParticleSystem rain = CreateChildSystem(root.transform, "SparkRain", Vector3.zero, 0.75f, 0.40f, 0.68f, 3.2f, 6.2f, 0.09f, 0.17f, 16, 1.65f, Color.white);
            SetSingleBurst(rain, 0.03f, 15);
            SetUpwardConeShape(rain, 38f, 0.28f);
            SetFadeOutColor(rain, 1f, 0.55f);
            SetTaperSize(rain, 1f, 0.1f);
            ConfigureRenderer(rain, sparkMat, ParticleSystemRenderMode.Stretch, 2.4f, 0.18f);

            ParticleSystem core = CreateChildSystem(root.transform, "CoreFlash", Vector3.zero, 0.22f, 0.14f, 0.18f, 0f, 0f, 1.6f, 1.85f, 2, 0f, Color.white);
            SetSingleBurst(core, 0f, 1);
            SetFadeOutColor(core, 1f, 0.1f);
            SetExpandFadeSize(core, 0.55f, 1.45f);
            ConfigureRenderer(core, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ResolveCritical.prefab");
        }

        private static GameObject BuildCatchPrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_Catch");

            ParticleSystem sparks = ConfigureBaseSystem(root, 0.30f, 0.12f, 0.24f, 1.4f, 3.2f, 0.07f, 0.14f, 10, 0f, Color.white);
            SetSingleBurst(sparks, 0f, 10);
            SetSphereShape(sparks, 0.15f);
            SetFadeOutColor(sparks, 0.95f, 0.3f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 1.9f, 0.14f);

            ParticleSystem glow = CreateChildSystem(root.transform, "CatchGlow", Vector3.zero, 0.20f, 0.14f, 0.18f, 0f, 0f, 0.60f, 0.72f, 2, 0f, Color.white);
            SetSingleBurst(glow, 0f, 1);
            SetFadeOutColor(glow, 0.9f, 0.15f);
            SetExpandFadeSize(glow, 0.45f, 1.25f);
            ConfigureRenderer(glow, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_Catch.prefab");
        }

        // ------------------------------------------------------------------ Faz 2 Efekt Prefabları (<= 40 parçacık)

        /// <summary>Dash atışı çarpması: Faz 1 düşman çarpmasının daha büyük, daha uzun ve daha güçlü hâli (maks 36 parçacık).</summary>
        private static GameObject BuildImpactDashPrefab(Material sparkMat, Material softMat, Material ringMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ImpactDash");

            // Geniş ve hızlı altın-beyaz kıvılcımlar: 20 parçacık (maks 22)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.62f, 0.24f, 0.50f, 4.6f, 9.5f, 0.13f, 0.26f, 22, 0.4f, Color.white);
            SetSingleBurst(sparks, 0f, 20);
            SetSphereShape(sparks, 0.25f);
            SetFadeOutColor(sparks, 1f, 0.45f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.9f, 0.22f);

            // Daha yoğun toz dalgası: 8 parçacık (maks 10)
            Color dustBase = new Color(0.92f, 0.84f, 0.70f, 0.55f);
            ParticleSystem dust = CreateChildSystem(root.transform, "DashDust", Vector3.zero, 0.64f, 0.34f, 0.60f, 1.5f, 3.6f, 0.48f, 0.82f, 10, -0.05f, dustBase);
            SetSingleBurst(dust, 0f, 8);
            SetSphereShape(dust, 0.32f);
            SetFadeOutColor(dust, 0.72f, 0.3f);
            SetExpandFadeSize(dust, 0.55f, 1.45f);
            SetDrag(dust, 2.4f);
            ConfigureRenderer(dust, softMat, ParticleSystemRenderMode.Billboard);

            // Güçlü çekirdek parlaması: 1 parçacık (maks 2)
            ParticleSystem core = CreateChildSystem(root.transform, "CoreFlash", Vector3.zero, 0.22f, 0.14f, 0.18f, 0f, 0f, 1.25f, 1.45f, 2, 0f, Color.white);
            SetSingleBurst(core, 0f, 1);
            SetFadeOutColor(core, 1f, 0.1f);
            SetExpandFadeSize(core, 0.55f, 1.4f);
            ConfigureRenderer(core, softMat, ParticleSystemRenderMode.Billboard);

            // Kısa şok halkası: 1 parçacık (maks 2) -> Toplam maks: 22 + 10 + 2 + 2 = 36 <= 40
            ParticleSystem ring = CreateChildSystem(root.transform, "ImpactRing", Vector3.zero, 0.34f, 0.24f, 0.30f, 0f, 0f, 1.65f, 1.85f, 2, 0f, Color.white);
            SetSingleBurst(ring, 0f, 1);
            SetFadeOutColor(ring, 0.9f, 0.15f);
            SetExpandFadeSize(ring, 0.25f, 1.5f);
            ConfigureRenderer(ring, ringMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ImpactDash.prefab");
        }

        /// <summary>ÇİFT: iki zar konumunda eşzamanlı altın parlama + aralarında kısa ışık çizgisi + kıvılcım patlaması (maks 20 parçacık).</summary>
        private static GameObject BuildComboPairPrefab(Material sparkMat, Material softMat, Material trailMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ComboPair");

            // Kıvılcım patlaması: 16 parçacık (maks 18)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.44f, 0.18f, 0.38f, 3.0f, 6.2f, 0.10f, 0.20f, 18, 0.25f, Color.white);
            SetSingleBurst(sparks, 0f, 16);
            SetSphereShape(sparks, 0.20f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.4f, 0.18f);

            // Altın parlama: 1 parçacık (maks 2) -> Toplam maks: 20 <= 40
            ParticleSystem flash = CreateChildSystem(root.transform, "PairFlash", Vector3.zero, 0.26f, 0.16f, 0.22f, 0f, 0f, 1.15f, 1.35f, 2, 0f, Color.white);
            SetSingleBurst(flash, 0f, 1);
            SetFadeOutColor(flash, 1f, 0.15f);
            SetExpandFadeSize(flash, 0.45f, 1.4f);
            ConfigureRenderer(flash, softMat, ParticleSystemRenderMode.Billboard);

            // İki zar arasındaki kısa ışık çizgisi
            LineRenderer line = AddBeamLine(root, trailMat, 0.14f);
            ConfigurePooledVfxOptions(root.GetComponent<PooledVfx>(), null, line, false, 0.14f, false);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ComboPair.prefab");
        }

        /// <summary>SERİ merkez orta patlama: kıvılcım + altın halka + yükselen korlar (maks 34 parçacık).</summary>
        private static GameObject BuildComboStraightPrefab(Material sparkMat, Material softMat, Material ringMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ComboStraight");

            // Merkez altın kıvılcımları: 18 parçacık (maks 20)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.50f, 0.20f, 0.42f, 3.8f, 7.6f, 0.12f, 0.22f, 20, 0.3f, Color.white);
            SetSingleBurst(sparks, 0f, 18);
            SetSphereShape(sparks, 0.24f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.6f, 0.2f);

            // Merkez parlaması: 1 parçacık (maks 2)
            ParticleSystem core = CreateChildSystem(root.transform, "CoreFlash", Vector3.zero, 0.24f, 0.14f, 0.20f, 0f, 0f, 1.45f, 1.65f, 2, 0f, Color.white);
            SetSingleBurst(core, 0f, 1);
            SetFadeOutColor(core, 1f, 0.15f);
            SetExpandFadeSize(core, 0.5f, 1.4f);
            ConfigureRenderer(core, softMat, ParticleSystemRenderMode.Billboard);

            // Yatay şok halkası: 1 parçacık (maks 2)
            ParticleSystem ring = CreateChildSystem(root.transform, "StraightRing", Vector3.zero, 0.38f, 0.28f, 0.34f, 0f, 0f, 2.4f, 2.6f, 2, 0f, Color.white);
            SetSingleBurst(ring, 0f, 1);
            SetFadeOutColor(ring, 0.9f, 0.2f);
            SetExpandFadeSize(ring, 0.2f, 1.45f);
            ConfigureRenderer(ring, ringMat, ParticleSystemRenderMode.HorizontalBillboard);

            // Yukarı savrulan korlar: 8 parçacık (maks 10) -> Toplam maks: 34 <= 40
            ParticleSystem embers = CreateChildSystem(root.transform, "Embers", Vector3.zero, 0.55f, 0.28f, 0.50f, 2.2f, 4.8f, 0.08f, 0.15f, 10, 0.9f, Color.white);
            SetSingleBurst(embers, 0.02f, 8);
            SetUpwardConeShape(embers, 42f, 0.25f);
            SetFadeOutColor(embers, 1f, 0.5f);
            SetTaperSize(embers, 1f, 0.1f);
            ConfigureRenderer(embers, sparkMat, ParticleSystemRenderMode.Stretch, 2.0f, 0.14f);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ComboStraight.prefab");
        }

        /// <summary>SERİ zarlar arası hızlı kıvılcım zinciri: kayan ışık çizgisi + ileri kıvılcımlar (maks 16 parçacık).</summary>
        private static GameObject BuildComboStraightChainPrefab(Material sparkMat, Material softMat, Material trailMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ComboStraightChain");

            // Zar yönüne (+Z) akan hızlı kıvılcımlar: 12 parçacık (maks 14)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.22f, 0.10f, 0.20f, 4.5f, 8.5f, 0.08f, 0.16f, 14, 0f, Color.white);
            SetSingleBurst(sparks, 0f, 12);
            SetForwardConeShape(sparks, 22f, 0.08f);
            SetFadeOutColor(sparks, 1f, 0.35f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.8f, 0.22f);

            // Başlangıç düğümü parlaması: 1 parçacık (maks 2) -> Toplam maks: 16 <= 40
            ParticleSystem node = CreateChildSystem(root.transform, "NodeFlash", Vector3.zero, 0.16f, 0.10f, 0.14f, 0f, 0f, 0.65f, 0.80f, 2, 0f, Color.white);
            SetSingleBurst(node, 0f, 1);
            SetFadeOutColor(node, 0.95f, 0.1f);
            SetExpandFadeSize(node, 0.5f, 1.3f);
            ConfigureRenderer(node, softMat, ParticleSystemRenderMode.Billboard);

            // Bir zardan diğerine hızla kayan altın ışık çizgisi
            LineRenderer line = AddBeamLine(root, trailMat, 0.16f);
            ConfigurePooledVfxOptions(root.GetComponent<PooledVfx>(), null, line, true, 0.16f, false);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ComboStraightChain.prefab");
        }

        /// <summary>ÜÇLÜ: büyük altın-beyaz patlama, yukarı ışık sütunu ve yere yayılan kıvılcım yağmuru (maks 38 parçacık).</summary>
        private static GameObject BuildComboTriplePrefab(Material sparkMat, Material softMat, Material beamMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ComboTriple");

            // 1. Büyük merkez patlama: 15 parçacık (maks 16)
            ParticleSystem burst = ConfigureBaseSystem(root, 0.65f, 0.26f, 0.52f, 5.2f, 10.5f, 0.16f, 0.30f, 16, 0.35f, Color.white);
            SetSingleBurst(burst, 0f, 15);
            SetSphereShape(burst, 0.32f);
            SetFadeOutColor(burst, 1f, 0.45f);
            SetTaperSize(burst, 1f, 0f);
            ConfigureRenderer(burst, sparkMat, ParticleSystemRenderMode.Stretch, 3.0f, 0.22f);

            // 2. Yukarı güçlü ışık sütunu: 2 parçacık (maks 2)
            ParticleSystem pillar = CreateChildSystem(root.transform, "TripleLightPillar", Vector3.up * 1.4f, 0.50f, 0.36f, 0.46f, 0.4f, 0.9f, 1f, 1f, 2, 0f, Color.white);
            ParticleSystem.MainModule pillarMain = pillar.main;
            pillarMain.startSize3D = true;
            pillarMain.startSizeX = new ParticleSystem.MinMaxCurve(1.15f);
            pillarMain.startSizeY = new ParticleSystem.MinMaxCurve(4.8f);
            pillarMain.startSizeZ = new ParticleSystem.MinMaxCurve(1.15f);
            SetSingleBurst(pillar, 0f, 2);
            SetUpwardConeShape(pillar, 0f, 0.08f);
            SetFadeOutColor(pillar, 1f, 0.3f);
            SetPillarSizeCurve(pillar);
            ConfigureRenderer(pillar, beamMat, ParticleSystemRenderMode.VerticalBillboard);

            // 3. Yere yayılan kıvılcım yağmuru: 16 parçacık (maks 18)
            ParticleSystem rain = CreateChildSystem(root.transform, "TripleSparkRain", Vector3.up * 0.2f, 0.88f, 0.50f, 0.84f, 3.8f, 7.2f, 0.11f, 0.20f, 18, 1.95f, Color.white);
            SetSingleBurst(rain, 0.03f, 16);
            SetUpwardConeShape(rain, 48f, 0.38f);
            SetFadeOutColor(rain, 1f, 0.58f);
            SetTaperSize(rain, 1f, 0.12f);
            ConfigureRenderer(rain, sparkMat, ParticleSystemRenderMode.Stretch, 2.5f, 0.19f);

            // 4. Parlak altın-beyaz çekirdek parlaması: 1 parçacık (maks 2) -> Toplam maks: 16 + 2 + 18 + 2 = 38 <= 40
            ParticleSystem core = CreateChildSystem(root.transform, "CoreFlash", Vector3.zero, 0.28f, 0.18f, 0.24f, 0f, 0f, 2.1f, 2.4f, 2, 0f, Color.white);
            SetSingleBurst(core, 0f, 1);
            SetFadeOutColor(core, 1f, 0.15f);
            SetExpandFadeSize(core, 0.5f, 1.55f);
            ConfigureRenderer(core, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ComboTriple.prefab");
        }

        /// <summary>Zar çatlaması: kızıl parlama + 10 kemik parçası (fiziksiz parçacık) + kısa kızıl kıvılcım (maks 30 parçacık).</summary>
        private static GameObject BuildDieCrackedPrefab(Material sparkMat, Material softMat, Material boneShardMat)
        {
            GameObject root = CreateVfxRoot("Vfx_DieCracked");

            // 1. Kısa kızıl kıvılcım: 14 parçacık (maks 16)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.38f, 0.14f, 0.30f, 3.0f, 6.2f, 0.09f, 0.18f, 16, 0.6f, Color.white);
            SetSingleBurst(sparks, 0f, 14);
            SetSphereShape(sparks, 0.18f);
            SetFadeOutColor(sparks, 1f, 0.35f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.2f, 0.16f);

            // 2. 8–12 küçük kemik parçası (fizik yok, kendi kemik rengini koruyan parçacık): 10 parçacık (maks 12)
            ParticleSystem shards = CreateChildSystem(root.transform, "BoneShards", Vector3.zero, 0.60f, 0.38f, 0.58f, 2.4f, 5.2f, 0.14f, 0.24f, 12, 2.4f, BoneIvory);
            ParticleSystem.MainModule shardsMain = shards.main;
            shardsMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            SetSingleBurst(shards, 0f, 10);
            SetUpwardConeShape(shards, 55f, 0.16f);
            SetFadeOutColor(shards, 1f, 0.65f);
            SetTaperSize(shards, 1f, 0.35f);
            SetAngularVelocity(shards, -420f, 420f);
            ConfigureRenderer(shards, boneShardMat, ParticleSystemRenderMode.Billboard);

            // 3. Kızıl parlama: 1 parçacık (maks 2) -> Toplam maks: 16 + 12 + 2 = 30 <= 40
            ParticleSystem flash = CreateChildSystem(root.transform, "CrimsonFlash", Vector3.zero, 0.24f, 0.14f, 0.20f, 0f, 0f, 1.25f, 1.45f, 2, 0f, Color.white);
            SetSingleBurst(flash, 0f, 1);
            SetFadeOutColor(flash, 0.95f, 0.15f);
            SetExpandFadeSize(flash, 0.45f, 1.4f);
            ConfigureRenderer(flash, softMat, ParticleSystemRenderMode.Billboard);

            ConfigurePooledVfxOptions(root.GetComponent<PooledVfx>(), new[] { shards }, null, false, 0.1f, false);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_DieCracked.prefab");
        }

        /// <summary>Yerdeki çatlak zar: bekleme süresince sönük kızıl nabız (maks 10 parçacık).</summary>
        private static GameObject BuildCrackedDiePulsePrefab(Material sparkMat, Material softMat, Material ringMat)
        {
            GameObject root = CreateVfxRoot("Vfx_CrackedDiePulse");

            // Zeminde genişleyen sönük kızıl halka: 1 parçacık (maks 2)
            ParticleSystem ring = ConfigureBaseSystem(root, 0.52f, 0.42f, 0.50f, 0f, 0f, 1.35f, 1.45f, 2, 0f, Color.white);
            SetSingleBurst(ring, 0f, 1);
            SetFadeOutColor(ring, 0.72f, 0.25f);
            SetExpandFadeSize(ring, 0.32f, 1.25f);
            ConfigureRenderer(ring, ringMat, ParticleSystemRenderMode.HorizontalBillboard);

            // Zeminde yumuşak kızıl parlama: 1 parçacık (maks 2)
            ParticleSystem glow = CreateChildSystem(root.transform, "GroundGlow", Vector3.zero, 0.46f, 0.36f, 0.44f, 0f, 0f, 0.95f, 1.1f, 2, 0f, Color.white);
            SetSingleBurst(glow, 0f, 1);
            SetFadeOutColor(glow, 0.55f, 0.2f);
            SetExpandFadeSize(glow, 0.55f, 1.15f);
            ConfigureRenderer(glow, softMat, ParticleSystemRenderMode.HorizontalBillboard);

            // Sönük yükselen kızıl kıvılcımlar: 5 parçacık (maks 6) -> Toplam maks: 10 <= 40
            ParticleSystem embers = CreateChildSystem(root.transform, "CrimsonEmbers", Vector3.up * 0.06f, 0.50f, 0.28f, 0.46f, 0.6f, 1.5f, 0.06f, 0.11f, 6, -0.2f, Color.white);
            SetSingleBurst(embers, 0f, 5);
            SetUpwardConeShape(embers, 32f, 0.24f);
            SetFadeOutColor(embers, 0.8f, 0.35f);
            SetTaperSize(embers, 1f, 0f);
            ConfigureRenderer(embers, sparkMat, ParticleSystemRenderMode.Stretch, 1.6f, 0.1f);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_CrackedDiePulse.prefab");
        }

        /// <summary>Yerdeki çatlak zar toplanınca oluşan altın parlama (maks 20 parçacık).</summary>
        private static GameObject BuildCrackedRestoredPrefab(Material sparkMat, Material softMat, Material ringMat)
        {
            GameObject root = CreateVfxRoot("Vfx_CrackedRestored");

            // Yükselen altın kıvılcımlar: 14 parçacık (maks 16)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.42f, 0.18f, 0.38f, 2.2f, 4.8f, 0.09f, 0.17f, 16, -0.35f, Color.white);
            SetSingleBurst(sparks, 0f, 14);
            SetUpwardConeShape(sparks, 40f, 0.24f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.2f, 0.15f);

            // Altın çekirdek parlaması: 1 parçacık (maks 2)
            ParticleSystem glow = CreateChildSystem(root.transform, "RestoreGlow", Vector3.up * 0.1f, 0.26f, 0.18f, 0.24f, 0f, 0f, 1.15f, 1.30f, 2, 0f, Color.white);
            SetSingleBurst(glow, 0f, 1);
            SetFadeOutColor(glow, 1f, 0.18f);
            SetExpandFadeSize(glow, 0.45f, 1.35f);
            ConfigureRenderer(glow, softMat, ParticleSystemRenderMode.Billboard);

            // Altın toplama halkası: 1 parçacık (maks 2) -> Toplam maks: 20 <= 40
            ParticleSystem ring = CreateChildSystem(root.transform, "RestoreRing", Vector3.zero, 0.34f, 0.24f, 0.30f, 0f, 0f, 1.55f, 1.70f, 2, 0f, Color.white);
            SetSingleBurst(ring, 0f, 1);
            SetFadeOutColor(ring, 0.9f, 0.15f);
            SetExpandFadeSize(ring, 0.25f, 1.35f);
            ConfigureRenderer(ring, ringMat, ParticleSystemRenderMode.HorizontalBillboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_CrackedRestored.prefab");
        }

        /// <summary>Yerdeki çatlak zar süresi dolup kaybolunca dağılan gri toz (maks 22 parçacık).</summary>
        private static GameObject BuildCrackedExpiredPrefab(Material softAlphaMat)
        {
            GameObject root = CreateVfxRoot("Vfx_CrackedExpired");

            // Yavaşça dağılan gri toz bulutları: 10 parçacık (maks 12)
            ParticleSystem dust = ConfigureBaseSystem(root, 0.62f, 0.36f, 0.60f, 0.7f, 1.9f, 0.36f, 0.62f, 12, -0.18f, Color.white);
            SetSingleBurst(dust, 0f, 10);
            SetUpwardConeShape(dust, 55f, 0.22f);
            SetFadeOutColor(dust, 0.78f, 0.3f);
            SetExpandFadeSize(dust, 0.45f, 1.45f);
            SetDrag(dust, 2.2f);
            ConfigureRenderer(dust, softAlphaMat, ParticleSystemRenderMode.Billboard);

            // İnce kül zerreleri: 8 parçacık (maks 10) -> Toplam maks: 22 <= 40
            Color ashColor = new Color(0.75f, 0.77f, 0.80f, 0.7f);
            ParticleSystem ash = CreateChildSystem(root.transform, "AshSpecks", Vector3.up * 0.05f, 0.58f, 0.30f, 0.55f, 0.8f, 2.2f, 0.10f, 0.18f, 10, -0.1f, ashColor);
            SetSingleBurst(ash, 0f, 8);
            SetUpwardConeShape(ash, 60f, 0.18f);
            SetFadeOutColor(ash, 0.8f, 0.35f);
            SetTaperSize(ash, 1f, 0.1f);
            SetDrag(ash, 1.8f);
            ConfigureRenderer(ash, softAlphaMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_CrackedExpired.prefab");
        }

        /// <summary>Kalkandan sekme: sekme yönüne (+Z) doğru metalik beyaz-mavi kıvılcım (maks 30 parçacık).</summary>
        private static GameObject BuildShieldDeflectPrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_ShieldDeflect");

            // Sekme yönüne doğru fırlayan metalik kıvılcımlar: 18 parçacık (maks 20)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.40f, 0.16f, 0.34f, 4.5f, 9.2f, 0.08f, 0.17f, 20, 0.75f, Color.white);
            SetSingleBurst(sparks, 0f, 18);
            SetForwardConeShape(sparks, 30f, 0.08f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.7f, 0.2f);

            // Keskin beyaz-mavi metalik çarpma parlaması: 1 parçacık (maks 2)
            ParticleSystem glint = CreateChildSystem(root.transform, "MetallicGlint", Vector3.zero, 0.16f, 0.09f, 0.13f, 0f, 0f, 0.85f, 1.0f, 2, 0f, Color.white);
            SetSingleBurst(glint, 0f, 1);
            SetFadeOutColor(glint, 1f, 0.1f);
            SetExpandFadeSize(glint, 0.5f, 1.35f);
            ConfigureRenderer(glint, softMat, ParticleSystemRenderMode.Billboard);

            // Kısa sıçrayan çelik kıvılcımlar: 6 parçacık (maks 8) -> Toplam maks: 30 <= 40
            ParticleSystem scatter = CreateChildSystem(root.transform, "ScatterGlints", Vector3.zero, 0.34f, 0.14f, 0.28f, 2.2f, 4.6f, 0.06f, 0.12f, 8, 1.1f, Color.white);
            SetSingleBurst(scatter, 0f, 6);
            SetForwardConeShape(scatter, 65f, 0.12f);
            SetFadeOutColor(scatter, 0.9f, 0.3f);
            SetTaperSize(scatter, 1f, 0f);
            ConfigureRenderer(scatter, sparkMat, ParticleSystemRenderMode.Stretch, 2.0f, 0.14f);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_ShieldDeflect.prefab");
        }

        /// <summary>Seken Zar: iki düşman arasında 0,15 sn ince altın ışık çizgisi + hafif kıvılcım (maks 12 parçacık).</summary>
        private static GameObject BuildRicochetTrailPrefab(Material sparkMat, Material trailMat)
        {
            GameObject root = CreateVfxRoot("Vfx_RicochetTrail");

            // Sekme yönünde ince altın kıvılcımlar: 10 parçacık (maks 12) -> Toplam maks: 12 <= 40
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.16f, 0.08f, 0.15f, 3.2f, 6.8f, 0.06f, 0.12f, 12, 0f, Color.white);
            SetSingleBurst(sparks, 0f, 10);
            SetForwardConeShape(sparks, 18f, 0.06f);
            SetFadeOutColor(sparks, 1f, 0.35f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.4f, 0.18f);

            LineRenderer line = AddBeamLine(root, trailMat, 0.09f);
            ConfigurePooledVfxOptions(root.GetComponent<PooledVfx>(), null, line, false, 0.09f, false);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_RicochetTrail.prefab");
        }

        /// <summary>Dönme halkası: zar düşmanın üstünde dönerken altında yavaş dönen ince altın halka (maks 8 parçacık).</summary>
        private static GameObject BuildSpinRingPrefab(Material ringMat, Material sparkMat)
        {
            GameObject root = CreateVfxRoot("Vfx_SpinRing");

            // Yavaş dönen yatay ince altın halka (döngüsel): maks 2 parçacık
            ParticleSystem ring = ConfigureBaseSystem(root, 1.2f, 1.2f, 1.2f, 0f, 0f, 0.92f, 0.92f, 2, 0f, Color.white);
            ParticleSystem.MainModule ringMain = ring.main;
            ringMain.loop = true;
            ringMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            ParticleSystem.EmissionModule ringEmission = ring.emission;
            ringEmission.rateOverTime = 1.2f;
            SetSmoothLoopFade(ring, 0.85f);
            SetAngularVelocity(ring, 55f, 55f);
            ConfigureRenderer(ring, ringMat, ParticleSystemRenderMode.HorizontalBillboard);

            // Halka çevresinde hafif altın zerreler: maks 6 parçacık -> Toplam maks: 8 <= 40
            ParticleSystem motes = CreateChildSystem(root.transform, "OrbitMotes", Vector3.zero, 1.2f, 0.45f, 0.75f, 0.15f, 0.4f, 0.05f, 0.09f, 6, -0.05f, Color.white);
            ParticleSystem.MainModule motesMain = motes.main;
            motesMain.loop = true;
            motesMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            ParticleSystem.EmissionModule motesEmission = motes.emission;
            motesEmission.rateOverTime = 4.5f;
            SetCircleShape(motes, 0.42f);
            SetSmoothLoopFade(motes, 0.75f);
            SetTaperSize(motes, 1f, 0.2f);
            ConfigureRenderer(motes, sparkMat, ParticleSystemRenderMode.Billboard);

            ConfigurePooledVfxOptions(root.GetComponent<PooledVfx>(), null, null, false, 0.1f, true);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_SpinRing.prefab");
        }

        // ------------------------------------------------------------------ Parçacık ve çizgi yardımcıları

        private static GameObject CreateVfxRoot(string name)
        {
            GameObject root = new GameObject(name);
            root.AddComponent<PooledVfx>();
            return root;
        }

        private static LineRenderer AddBeamLine(GameObject target, Material material, float width)
        {
            LineRenderer line = target.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.loop = false;
            line.enabled = false;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.75f),
                new Keyframe(0.5f, 1f),
                new Keyframe(1f, 0.75f));
            return line;
        }

        private static void ConfigurePooledVfxOptions(
            PooledVfx pooledVfx,
            ParticleSystem[] preserveColorSystems,
            LineRenderer beamLine,
            bool animateBeamTravel,
            float baseLineWidth,
            bool isLoopingEffect)
        {
            if (pooledVfx == null) return;

            SerializedObject so = new SerializedObject(pooledVfx);
            SerializedProperty preserveProp = so.FindProperty("preserveColorSystems");
            if (preserveProp != null)
            {
                int count = preserveColorSystems != null ? preserveColorSystems.Length : 0;
                preserveProp.arraySize = count;
                for (int i = 0; i < count; i++)
                {
                    preserveProp.GetArrayElementAtIndex(i).objectReferenceValue = preserveColorSystems[i];
                }
            }

            so.FindProperty("beamLine").objectReferenceValue = beamLine;
            so.FindProperty("animateBeamTravel").boolValue = animateBeamTravel;
            so.FindProperty("baseLineWidth").floatValue = baseLineWidth;
            so.FindProperty("isLoopingEffect").boolValue = isLoopingEffect;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ParticleSystem CreateChildSystem(
            Transform parent,
            string name,
            Vector3 localPos,
            float duration,
            float minLife,
            float maxLife,
            float minSpeed,
            float maxSpeed,
            float minSize,
            float maxSize,
            int maxParticles,
            float gravity,
            Color startColor)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPos;
            return ConfigureBaseSystem(child, duration, minLife, maxLife, minSpeed, maxSpeed, minSize, maxSize, maxParticles, gravity, startColor);
        }

        private static ParticleSystem ConfigureBaseSystem(
            GameObject target,
            float duration,
            float minLife,
            float maxLife,
            float minSpeed,
            float maxSpeed,
            float minSize,
            float maxSize,
            int maxParticles,
            float gravity,
            Color startColor)
        {
            ParticleSystem ps = target.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.None;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = startColor;
            main.gravityModifier = gravity;
            main.maxParticles = maxParticles;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            return ps;
        }

        private static void SetSingleBurst(ParticleSystem ps, float time, short count)
        {
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(time, count) });
        }

        private static void SetSphereShape(ParticleSystem ps, float radius)
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
        }

        private static void SetCircleShape(ParticleSystem ps, float radius)
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0.25f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void SetForwardConeShape(ParticleSystem ps, float angle, float radius)
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
            shape.rotation = Vector3.zero;
        }

        private static void SetUpwardConeShape(ParticleSystem ps, float angle, float radius)
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void SetFadeOutColor(ParticleSystem ps, float startAlpha, float holdTime)
        {
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(startAlpha, 0f),
                    new GradientAlphaKey(startAlpha * 0.85f, Mathf.Clamp(holdTime, 0.05f, 0.85f)),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private static void SetSmoothLoopFade(ParticleSystem ps, float peakAlpha)
        {
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(peakAlpha, 0.25f),
                    new GradientAlphaKey(peakAlpha, 0.75f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private static void SetAngularVelocity(ParticleSystem ps, float minDegPerSec, float maxDegPerSec)
        {
            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(minDegPerSec * Mathf.Deg2Rad, maxDegPerSec * Mathf.Deg2Rad);
        }

        private static void SetTaperSize(ParticleSystem ps, float start, float end)
        {
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, start),
                new Keyframe(1f, end));
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void SetExpandFadeSize(ParticleSystem ps, float start, float end)
        {
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, start),
                new Keyframe(0.35f, end * 0.9f),
                new Keyframe(1f, end));
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void SetPillarSizeCurve(ParticleSystem ps)
        {
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.separateAxes = true;

            AnimationCurve widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.2f, 1.1f),
                new Keyframe(1f, 0.05f));
            AnimationCurve heightCurve = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.25f, 1f),
                new Keyframe(1f, 1.15f));

            sol.x = new ParticleSystem.MinMaxCurve(1f, widthCurve);
            sol.y = new ParticleSystem.MinMaxCurve(1f, heightCurve);
            sol.z = new ParticleSystem.MinMaxCurve(1f, widthCurve);
        }

        private static void SetDrag(ParticleSystem ps, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.drag = drag;
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = false;
        }

        private static void ConfigureRenderer(
            ParticleSystem ps,
            Material material,
            ParticleSystemRenderMode mode,
            float lengthScale = 1f,
            float velocityScale = 0f)
        {
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer == null) return;

            renderer.renderMode = mode;
            renderer.lengthScale = lengthScale;
            renderer.velocityScale = velocityScale;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static GameObject SaveVfxPrefab(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Varlık ve prefab bağlantıları

        private static VfxLibrary GetOrCreateLibrary()
        {
            VfxLibrary library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (library != null) return library;

            library = ScriptableObject.CreateInstance<VfxLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            return library;
        }

        private static void WireExistingDiePrefab(VfxLibrary library, Material trailMaterial)
        {
            if (!File.Exists(DiePrefabPath)) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(DiePrefabPath);
            try
            {
                ThrownDie die = contents.GetComponent<ThrownDie>();
                if (die == null) return;

                TrailRenderer trail = contents.GetComponent<TrailRenderer>();
                if (trail == null) trail = contents.AddComponent<TrailRenderer>();
                ConfigureFlightTrail(trail, trailMaterial);

                DieVfx dieVfx = contents.GetComponent<DieVfx>();
                if (dieVfx == null) dieVfx = contents.AddComponent<DieVfx>();

                SerializedObject so = new SerializedObject(dieVfx);
                so.FindProperty("die").objectReferenceValue = die;
                so.FindProperty("vfxLibrary").objectReferenceValue = library;
                so.FindProperty("flightTrail").objectReferenceValue = trail;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, DiePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void WireExistingCrackedDiePrefab(VfxLibrary library)
        {
            if (!File.Exists(CrackedDiePrefabPath)) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(CrackedDiePrefabPath);
            try
            {
                CrackedDiePickup pickup = contents.GetComponent<CrackedDiePickup>();
                if (pickup == null) return;

                CrackedDieVfx crackedVfx = contents.GetComponent<CrackedDieVfx>();
                if (crackedVfx == null) crackedVfx = contents.AddComponent<CrackedDieVfx>();

                SerializedObject so = new SerializedObject(crackedVfx);
                so.FindProperty("pickup").objectReferenceValue = pickup;
                so.FindProperty("vfxLibrary").objectReferenceValue = library;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, CrackedDiePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void WireExistingPlayerPrefab(VfxLibrary library)
        {
            if (!File.Exists(PlayerPrefabPath)) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                DiceHand hand = contents.GetComponent<DiceHand>();
                if (hand == null) return;

                DiceHandVfx handVfx = contents.GetComponent<DiceHandVfx>();
                if (handVfx == null) handVfx = contents.AddComponent<DiceHandVfx>();

                SerializedObject so = new SerializedObject(handVfx);
                so.FindProperty("diceHand").objectReferenceValue = hand;
                so.FindProperty("vfxLibrary").objectReferenceValue = library;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
