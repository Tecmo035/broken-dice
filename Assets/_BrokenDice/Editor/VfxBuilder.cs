using System.IO;
using BrokenDice.Dice;
using BrokenDice.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// 1. faz zar görsel efektlerini (dokular, URP Particles/Unlit additive materyaller,
    /// 6 parçacık prefabı ve VfxLibrary varlığı) kodla üreten editör aracı.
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

        /// <summary>Oluşturulan efekt kütüphanesi asset yolu.</summary>
        public const string LibraryPath = DataDir + "/VfxLibrary.asset";

        /// <summary>Zarın uçuş izi (TrailRenderer) için kullanılan additive materyal yolu.</summary>
        public const string TrailMaterialPath = MaterialDir + "/Mat_Vfx_Trail.mat";

        private const string SoftCircleTexPath = TextureDir + "/Tex_Vfx_SoftCircle.png";
        private const string SparkTexPath = TextureDir + "/Tex_Vfx_Spark.png";
        private const string BeamTexPath = TextureDir + "/Tex_Vfx_Beam.png";

        private const string SoftAdditiveMatPath = MaterialDir + "/Mat_Vfx_SoftAdditive.mat";
        private const string SparkAdditiveMatPath = MaterialDir + "/Mat_Vfx_SparkAdditive.mat";
        private const string BeamAdditiveMatPath = MaterialDir + "/Mat_Vfx_BeamAdditive.mat";

        private const int TextureSize = 64;

        // Oyuncu paleti: altın (#F2C24F) ve kritik parlak altın/beyaz
        private static readonly Color PlayerGold = new Color(0.95f, 0.76f, 0.31f, 1f);
        private static readonly Color CritGoldWhite = new Color(1f, 0.91f, 0.58f, 1f);
        private static readonly Color WallGrey = new Color(0.72f, 0.76f, 0.82f, 1f);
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
            return CreateOrUpdateAdditiveMaterial(TrailMaterialPath, null);
        }

        /// <summary>
        /// Yumuşak daire, kıvılcım ve ışık sütunu dokularını, additive materyalleri,
        /// 6 parçacık prefabını ve VfxLibrary asset'ini üretir; mevcut Die prefabına bağlar.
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

            // 2. URP Particles/Unlit (Additive) materyaller
            Material softMat = CreateOrUpdateAdditiveMaterial(SoftAdditiveMatPath, softCircleTex);
            Material sparkMat = CreateOrUpdateAdditiveMaterial(SparkAdditiveMatPath, sparkTex);
            Material beamMat = CreateOrUpdateAdditiveMaterial(BeamAdditiveMatPath, beamTex);
            Material trailMat = CreateOrUpdateAdditiveMaterial(TrailMaterialPath, null);

            // 3. 6 efekt prefabı (her biri en fazla ~40 parçacık)
            GameObject launchPrefab = BuildLaunchPrefab(sparkMat, softMat);
            GameObject impactEnemyPrefab = BuildImpactEnemyPrefab(sparkMat, softMat);
            GameObject impactWallPrefab = BuildImpactWallPrefab(sparkMat, softMat);
            GameObject resolvePrefab = BuildResolvePrefab(sparkMat, softMat);
            GameObject resolveCritPrefab = BuildResolveCriticalPrefab(sparkMat, softMat, beamMat);
            GameObject catchPrefab = BuildCatchPrefab(sparkMat, softMat);

            // 4. VfxLibrary ScriptableObject
            VfxLibrary library = GetOrCreateLibrary();
            library.SetEntries(
                new VfxEntry(launchPrefab, PlayerGold, 1f, 0.38f),
                new VfxEntry(impactEnemyPrefab, PlayerGold, 1f, 0.50f),
                new VfxEntry(impactWallPrefab, WallGrey, 0.85f, 0.35f),
                new VfxEntry(resolvePrefab, PlayerGold, 1f, 0.48f),
                new VfxEntry(resolveCritPrefab, CritGoldWhite, 1.15f, 0.82f),
                new VfxEntry(catchPrefab, PlayerGold, 0.9f, 0.35f));

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            // 5. Mevcut Die prefabına DieVfx ve TrailRenderer bağlantısı
            WireExistingDiePrefab(library, trailMat);

            Debug.Log($"[Broken Dice] Zar efektleri oluşturuldu (6 efekt): {LibraryPath}");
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
                    // İnce uzun kıvılcım + parlak çekirdek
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
                // Alttan hızlı parlayıp yukarıya yumuşak sönen dikey ışık sütunu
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

        // ------------------------------------------------------------------ Materyaller

        private static Material CreateOrUpdateAdditiveMaterial(string path, Texture2D mainTex)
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

            // URP Particles/Unlit Transparent + Additive
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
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

        // ------------------------------------------------------------------ 6 Efekt Prefabı (<= 40 parçacık)

        private static GameObject BuildLaunchPrefab(Material sparkMat, Material softMat)
        {
            GameObject root = CreateVfxRoot("Vfx_Launch");

            // Kıvılcımlar: 12 parçacık (maks 14)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.32f, 0.14f, 0.28f, 2.4f, 5.2f, 0.08f, 0.16f, 14, 0f, Color.white);
            SetSingleBurst(sparks, 0f, 12);
            SetSphereShape(sparks, 0.12f);
            SetFadeOutColor(sparks, 1f, 0.35f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.2f, 0.15f);

            // Küçük çıkış parlaması: 1 parçacık (maks 2)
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

            // Düşman çarpma kıvılcımları: 18 parçacık (maks 20)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.42f, 0.16f, 0.34f, 3.4f, 7.2f, 0.10f, 0.20f, 20, 0.45f, Color.white);
            SetSingleBurst(sparks, 0f, 18);
            SetSphereShape(sparks, 0.18f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.4f, 0.18f);

            // Toz patlaması: 8 parçacık (maks 10)
            Color dustBase = new Color(0.85f, 0.78f, 0.68f, 0.48f);
            ParticleSystem dust = CreateChildSystem(root.transform, "Dust", Vector3.zero, 0.45f, 0.24f, 0.44f, 1.0f, 2.6f, 0.36f, 0.62f, 10, -0.05f, dustBase);
            SetSingleBurst(dust, 0f, 8);
            SetSphereShape(dust, 0.24f);
            SetFadeOutColor(dust, 0.65f, 0.25f);
            SetExpandFadeSize(dust, 0.55f, 1.35f);
            SetDrag(dust, 2.6f);
            ConfigureRenderer(dust, softMat, ParticleSystemRenderMode.Billboard);

            // Çarpma çekirdek parlaması: 1 parçacık (maks 2)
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

            // Küçük gri duvar kıvılcımları: 9 parçacık (maks 10)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.30f, 0.12f, 0.25f, 2.0f, 4.6f, 0.06f, 0.13f, 10, 0.8f, Color.white);
            SetSingleBurst(sparks, 0f, 9);
            SetSphereShape(sparks, 0.10f);
            SetFadeOutColor(sparks, 0.9f, 0.3f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 1.9f, 0.12f);

            // Hafif taş tozu: 4 parçacık (maks 4)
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

            // Normal sonuç altın patlaması: 16 parçacık (maks 18)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.42f, 0.18f, 0.36f, 2.8f, 5.8f, 0.10f, 0.20f, 18, 0.25f, Color.white);
            SetSingleBurst(sparks, 0f, 16);
            SetSphereShape(sparks, 0.20f);
            SetFadeOutColor(sparks, 1f, 0.4f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 2.3f, 0.16f);

            // Zar çevresinde kısa parlama: 2 parçacık (maks 4)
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

            // 1. Büyük altın patlama: 16 parçacık (maks 18)
            ParticleSystem burst = ConfigureBaseSystem(root, 0.55f, 0.22f, 0.42f, 4.5f, 8.8f, 0.14f, 0.28f, 18, 0.3f, Color.white);
            SetSingleBurst(burst, 0f, 16);
            SetSphereShape(burst, 0.25f);
            SetFadeOutColor(burst, 1f, 0.45f);
            SetTaperSize(burst, 1f, 0f);
            ConfigureRenderer(burst, sparkMat, ParticleSystemRenderMode.Stretch, 2.8f, 0.2f);

            // 2. Yukarı doğru kısa ışık sütunu: 2 parçacık (maks 2)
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

            // 3. Kıvılcım yağmuru: 15 parçacık (maks 16)
            ParticleSystem rain = CreateChildSystem(root.transform, "SparkRain", Vector3.zero, 0.75f, 0.40f, 0.68f, 3.2f, 6.2f, 0.09f, 0.17f, 16, 1.65f, Color.white);
            SetSingleBurst(rain, 0.03f, 15);
            SetUpwardConeShape(rain, 38f, 0.28f);
            SetFadeOutColor(rain, 1f, 0.55f);
            SetTaperSize(rain, 1f, 0.1f);
            ConfigureRenderer(rain, sparkMat, ParticleSystemRenderMode.Stretch, 2.4f, 0.18f);

            // 4. Parlak merkez patlaması: 1 parçacık (maks 2) -> Toplam maks: 18 + 2 + 16 + 2 = 38 <= 40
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

            // Elde küçük altın kıvılcım: 10 parçacık (maks 10)
            ParticleSystem sparks = ConfigureBaseSystem(root, 0.30f, 0.12f, 0.24f, 1.4f, 3.2f, 0.07f, 0.14f, 10, 0f, Color.white);
            SetSingleBurst(sparks, 0f, 10);
            SetSphereShape(sparks, 0.15f);
            SetFadeOutColor(sparks, 0.95f, 0.3f);
            SetTaperSize(sparks, 1f, 0f);
            ConfigureRenderer(sparks, sparkMat, ParticleSystemRenderMode.Stretch, 1.9f, 0.14f);

            // Elde yumuşak altın parlama: 1 parçacık (maks 2)
            ParticleSystem glow = CreateChildSystem(root.transform, "CatchGlow", Vector3.zero, 0.20f, 0.14f, 0.18f, 0f, 0f, 0.60f, 0.72f, 2, 0f, Color.white);
            SetSingleBurst(glow, 0f, 1);
            SetFadeOutColor(glow, 0.9f, 0.15f);
            SetExpandFadeSize(glow, 0.45f, 1.25f);
            ConfigureRenderer(glow, softMat, ParticleSystemRenderMode.Billboard);

            return SaveVfxPrefab(root, PrefabDir + "/Vfx_Catch.prefab");
        }

        // ------------------------------------------------------------------ Parçacık yardımcıları

        private static GameObject CreateVfxRoot(string name)
        {
            GameObject root = new GameObject(name);
            root.AddComponent<PooledVfx>();
            return root;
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

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
