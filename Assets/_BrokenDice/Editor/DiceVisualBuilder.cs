using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BrokenDice.Core;
using BrokenDice.Dice;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Zar modellerini, dokularını, URP/Lit materyallerini, ölçeklenmiş model prefablarını
    /// ve rakam yönlerini (DiceVisualLibrary) kuran editör aracı.
    /// Menü: Broken Dice > Veri > Zar Görsellerini Kur
    /// </summary>
    public static class DiceVisualBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string ArtDir = Root + "/Art/Dice";
        private const string LabelsJsonPath = ArtDir + "/_dice_labels.json";
        private const string MaterialDir = Root + "/Materials/Dice";
        private const string PrefabDir = Root + "/Prefabs/Dice";
        private const string DataDir = Root + "/Data/Dice";

        /// <summary>Oluşturulan zar görsel kütüphanesi asset yolu.</summary>
        public const string LibraryPath = DataDir + "/DiceVisualLibrary.asset";

        private const string DiePrefabPath = PrefabDir + "/Die.prefab";
        private const string CrackedDiePrefabPath = PrefabDir + "/CrackedDie.prefab";

        /// <summary>Oyundaki hedef zar boyutu (en büyük eksen uzunluğu).</summary>
        public const float TargetDieSize = 0.45f;

        private const float BarycentricEpsilon = -1e-4f;
        private const float MaxUvFallbackDistanceSq = 0.02f * 0.02f;

        private static readonly int[] SupportedFaces = Loadout.FaceSequence;

        [MenuItem("Broken Dice/Veri/Zar Görsellerini Kur", priority = 45)]
        public static void BuildMenu()
        {
            DiceVisualLibrary library = BuildAll();
            if (library != null) Selection.activeObject = library;
        }

        /// <summary>
        /// Kütüphane varsa ve tüm 6 zar doluysa mevcut olanı döndürür; yoksa sıfırdan kurar.
        /// DevArenaBuilder prefabları yeniden üretirken bunu kullanır.
        /// </summary>
        public static DiceVisualLibrary EnsureLibrary()
        {
            DiceVisualLibrary existing = AssetDatabase.LoadAssetAtPath<DiceVisualLibrary>(LibraryPath);
            if (existing != null && IsLibraryComplete(existing)) return existing;
            return BuildAll();
        }

        /// <summary>
        /// İçe aktarma ayarlarını uygular, materyalleri ve ölçeklenmiş model prefablarını üretir,
        /// UV etiketlerinden rakam yönlerini hesaplayıp DiceVisualLibrary'ye yazar.
        /// </summary>
        public static DiceVisualLibrary BuildAll()
        {
            EnsureFolder(MaterialDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(DataDir);

            ApplyImportSettingsToAllDiceAssets();

            Dictionary<string, List<LabelRecord>> allLabels = LoadLabelsJson();
            DiceVisualLibrary library = GetOrCreateLibrary();

            List<DiceVisualEntry> entries = new List<DiceVisualEntry>(SupportedFaces.Length);

            foreach (int faces in SupportedFaces)
            {
                string key = "D" + faces;
                string folder = ArtDir + "/" + key;
                string fbxPath = folder + "/" + key + ".fbx";

                if (!File.Exists(fbxPath))
                {
                    Debug.LogError($"[Broken Dice] Zar modeli bulunamadı: {fbxPath}");
                    continue;
                }

                Texture2D baseColor = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{key}_BaseColor.png");
                Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{key}_Normal.png");
                Texture2D metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{key}_MetallicSmoothness.png");

                Material normalMat = CreateOrUpdateMaterial(
                    $"{MaterialDir}/Mat_{key}.mat",
                    baseColor,
                    normalMap,
                    metallicSmoothness,
                    Color.white,
                    1f,
                    true,
                    library.EmissionIntensity);

                Material crackedMat = CreateOrUpdateMaterial(
                    $"{MaterialDir}/Mat_{key}_Cracked.mat",
                    baseColor,
                    normalMap,
                    metallicSmoothness,
                    library.CrackedTint,
                    library.CrackedSmoothness,
                    false,
                    0f);

                allLabels.TryGetValue(key, out List<LabelRecord> labels);
                MeshAnalysisResult analysis = AnalyzeModelAndComputeDirections(fbxPath, faces, labels);

                GameObject modelPrefab = BuildNormalizedModelPrefab(
                    fbxPath,
                    $"{PrefabDir}/DieModel_{key}.prefab",
                    key,
                    normalMat,
                    analysis.center,
                    analysis.scale);

                entries.Add(new DiceVisualEntry(
                    faces,
                    modelPrefab,
                    normalMat,
                    crackedMat,
                    analysis.faceDirections,
                    analysis.faceUpDirections));
            }

            library.SetEntries(entries);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            WireLibraryToExistingGameplayPrefabs(library);

            Debug.Log($"[Broken Dice] Zar görsel kütüphanesi kuruldu ({entries.Count} zar): {LibraryPath}");
            return library;
        }

        // ------------------------------------------------------------------ İçe aktarma ayarları

        /// <summary>Art/Dice altındaki tüm doku ve FBX dosyalarını kurallara göre yeniden içe aktarır.</summary>
        public static void ApplyImportSettingsToAllDiceAssets()
        {
            foreach (int faces in SupportedFaces)
            {
                string key = "D" + faces;
                string folder = ArtDir + "/" + key;

                ReimportTextureIfNeeded($"{folder}/{key}_BaseColor.png", TextureImporterType.Default, true, false);
                ReimportTextureIfNeeded($"{folder}/{key}_Normal.png", TextureImporterType.NormalMap, false, false);
                ReimportTextureIfNeeded($"{folder}/{key}_MetallicSmoothness.png", TextureImporterType.Default, false, true);
                ReimportModelIfNeeded($"{folder}/{key}.fbx", false);
            }
        }

        private static void ReimportTextureIfNeeded(string path, TextureImporterType type, bool sRgb, bool preserveAlpha)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            bool dirty = importer.maxTextureSize != 1024
                || importer.textureType != type
                || importer.sRGBTexture != sRgb
                || (preserveAlpha && importer.alphaSource != TextureImporterAlphaSource.FromInput);

            if (!dirty) return;

            importer.maxTextureSize = 1024;
            importer.textureType = type;
            importer.sRGBTexture = sRgb;
            if (preserveAlpha) importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.SaveAndReimport();
        }

        private static void ReimportModelIfNeeded(string path, bool readable)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;

            bool dirty = importer.importAnimation
                || importer.animationType != ModelImporterAnimationType.None
                || importer.importCameras
                || importer.importLights
                || importer.addCollider
                || importer.materialImportMode != ModelImporterMaterialImportMode.None
                || importer.isReadable != readable;

            if (!dirty) return;

            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.isReadable = readable;
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------ Materyaller

        private static Material CreateOrUpdateMaterial(
            string path,
            Texture2D baseColor,
            Texture2D normalMap,
            Texture2D metallicSmoothness,
            Color tint,
            float smoothnessScale,
            bool enableEmission,
            float emissionIntensity)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            // Metallic iş akışı ve Smoothness kaynağı = Metallic Alpha (0)
            if (mat.HasProperty("_WorkflowMode")) mat.SetFloat("_WorkflowMode", 1f);
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseColor);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalMap);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                if (normalMap != null) mat.EnableKeyword("_NORMALMAP");
                else mat.DisableKeyword("_NORMALMAP");
            }

            if (mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothnessScale);
                if (metallicSmoothness != null) mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                else mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (enableEmission && baseColor != null && emissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", baseColor);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * emissionIntensity);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", null);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ Mesh analizi ve rakam yönleri

        private struct MeshAnalysisResult
        {
            public Vector3 center;
            public float scale;
            public Vector3[] faceDirections;
            public Vector3[] faceUpDirections;
        }

        private struct MeshSnapshot
        {
            public Vector3[] vertices;
            public Vector2[] uvs;
            public int[] triangles;
            public Matrix4x4 toRoot;
        }

        private static MeshAnalysisResult AnalyzeModelAndComputeDirections(string fbxPath, int faces, List<LabelRecord> labels)
        {
            MeshAnalysisResult result = new MeshAnalysisResult
            {
                center = Vector3.zero,
                scale = 1f,
                faceDirections = new Vector3[faces],
                faceUpDirections = new Vector3[faces],
            };

            // Editörde mesh verisini okuyabilmek için sadece analiz boyunca geçici Read/Write açılır
            DiceAssetPostprocessor.TemporaryReadableModelPath = fbxPath;
            try
            {
                ReimportModelIfNeeded(fbxPath, true);

                GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null)
                {
                    Debug.LogError($"[Broken Dice] FBX yüklenemedi: {fbxPath}");
                    return result;
                }

                GameObject tempRoot = new GameObject("TempDiceAnalysis");
                try
                {
                    // FBX kökünün kendi yerel dönüş/ölçek değerlerini korumak için sıfırlamadan yerleştir
                    UnityEngine.Object.Instantiate(fbxAsset, tempRoot.transform, false);

                    List<MeshSnapshot> snapshots = CollectMeshSnapshots(tempRoot.transform);
                    if (snapshots.Count == 0)
                    {
                        Debug.LogError($"[Broken Dice] FBX içinde okunabilir mesh yok: {fbxPath}");
                        return result;
                    }

                    // AABB (ölçek için) ve alan ağırlıklı merkez (pivot ve yön hesabı için) hesaplanır
                    ComputeBoundsAndCentroid(snapshots, out Vector3 boundsMin, out Vector3 boundsMax, out Vector3 centroid);
                    Vector3 size = boundsMax - boundsMin;
                    float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));

                    result.center = centroid;
                    result.scale = maxDim > 1e-6f ? (TargetDieSize / maxDim) : 1f;

                    ComputeFaceDirections(snapshots, centroid, faces, labels, result.faceDirections, result.faceUpDirections);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tempRoot);
                }
            }
            finally
            {
                DiceAssetPostprocessor.TemporaryReadableModelPath = null;
                ReimportModelIfNeeded(fbxPath, false);
            }

            return result;
        }

        private static List<MeshSnapshot> CollectMeshSnapshots(Transform root)
        {
            List<MeshSnapshot> list = new List<MeshSnapshot>();
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 rootWorldToLocal = root.worldToLocalMatrix;

            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null) continue;

                Vector3[] verts = mesh.vertices;
                Vector2[] uvs = mesh.uv;
                int[] tris = mesh.triangles;
                if (verts == null || verts.Length == 0 || tris == null || tris.Length < 3) continue;

                list.Add(new MeshSnapshot
                {
                    vertices = verts,
                    uvs = uvs,
                    triangles = tris,
                    toRoot = rootWorldToLocal * filters[i].transform.localToWorldMatrix,
                });
            }

            return list;
        }

        private static void ComputeBoundsAndCentroid(
            List<MeshSnapshot> snapshots,
            out Vector3 min,
            out Vector3 max,
            out Vector3 centroid)
        {
            min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            Vector3 weightedCenterSum = Vector3.zero;
            float totalArea = 0f;

            for (int s = 0; s < snapshots.Count; s++)
            {
                MeshSnapshot snap = snapshots[s];
                Vector3[] verts = snap.vertices;
                int[] tris = snap.triangles;
                Matrix4x4 m = snap.toRoot;

                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 p = m.MultiplyPoint3x4(verts[v]);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 p0 = m.MultiplyPoint3x4(verts[tris[t]]);
                    Vector3 p1 = m.MultiplyPoint3x4(verts[tris[t + 1]]);
                    Vector3 p2 = m.MultiplyPoint3x4(verts[tris[t + 2]]);
                    float area = 0.5f * Vector3.Cross(p1 - p0, p2 - p0).magnitude;
                    if (area <= 1e-10f) continue;

                    weightedCenterSum += ((p0 + p1 + p2) / 3f) * area;
                    totalArea += area;
                }
            }

            if (totalArea > 1e-6f) centroid = weightedCenterSum / totalArea;
            else if (min.x < float.PositiveInfinity) centroid = (min + max) * 0.5f;
            else centroid = Vector3.zero;
        }

        private static void ComputeFaceDirections(
            List<MeshSnapshot> snapshots,
            Vector3 modelCenter,
            int faces,
            List<LabelRecord> labels,
            Vector3[] outDirections,
            Vector3[] outUpDirections)
        {
            Vector3[] dirSums = new Vector3[faces];
            Vector3[] upSums = new Vector3[faces];
            int[] counts = new int[faces];

            if (labels != null)
            {
                for (int i = 0; i < labels.Count; i++)
                {
                    LabelRecord label = labels[i];
                    if (!TryParseLabelValue(label.text, faces, out int value)) continue;

                    if (!TryEvaluateUvOnMeshes(snapshots, label.centerUv, label.upUv, out Vector3 worldPos, out Vector3 upVec))
                    {
                        Debug.LogWarning($"[Broken Dice] D{faces} zarında '{label.text}' etiketi için UV0={label.centerUv} üçgeni bulunamadı.");
                        continue;
                    }

                    Vector3 dir = worldPos - modelCenter;
                    if (dir.sqrMagnitude < 1e-8f) continue;

                    int idx = value - 1;
                    dirSums[idx] += dir.normalized;
                    if (upVec.sqrMagnitude > 1e-8f) upSums[idx] += upVec.normalized;
                    counts[idx]++;
                }
            }

            for (int v = 1; v <= faces; v++)
            {
                int idx = v - 1;
                if (counts[idx] == 0 || dirSums[idx].sqrMagnitude < 1e-8f)
                {
                    Debug.LogWarning($"[Broken Dice] D{faces} zarı için {v} değerinin yönü bulunamadı!");
                    outDirections[idx] = Vector3.zero;
                    outUpDirections[idx] = Vector3.zero;
                    continue;
                }

                Vector3 faceDir = dirSums[idx].normalized;
                outDirections[idx] = faceDir;

                // Tek etiketli yüzlerde (D6-D20) rakamın dik yukarı yönünü sakla; D4'te (3 etiket/köşe) boş bırak
                if (counts[idx] == 1 && upSums[idx].sqrMagnitude > 1e-8f)
                {
                    Vector3 projectedUp = Vector3.ProjectOnPlane(upSums[idx], faceDir);
                    outUpDirections[idx] = projectedUp.sqrMagnitude > 1e-8f ? projectedUp.normalized : Vector3.zero;
                }
                else
                {
                    outUpDirections[idx] = Vector3.zero;
                }
            }
        }

        private static bool TryParseLabelValue(string text, int faces, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;

            string trimmed = text.Trim();
            if (faces == 10 && trimmed == "0")
            {
                value = 10;
                return true;
            }

            if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                && parsed >= 1
                && parsed <= faces)
            {
                value = parsed;
                return true;
            }

            return false;
        }

        /// <summary>
        /// UV0 içinde hedef noktayı içeren üçgeni bulur; barycentric ile 3B noktayı ve
        /// varsa UV 'u' vektörüne karşılık gelen 3B yukarı vektörünü hesaplar.
        /// </summary>
        private static bool TryEvaluateUvOnMeshes(
            List<MeshSnapshot> snapshots,
            Vector2 targetUv,
            Vector2 labelUpUv,
            out Vector3 positionInRoot,
            out Vector3 upInRoot)
        {
            positionInRoot = Vector3.zero;
            upInRoot = Vector3.zero;

            bool hasFallback = false;
            float bestFallbackDistSq = MaxUvFallbackDistanceSq;
            Vector3 fallbackPos = Vector3.zero;
            Vector3 fallbackUp = Vector3.zero;

            for (int s = 0; s < snapshots.Count; s++)
            {
                MeshSnapshot snap = snapshots[s];
                Vector3[] verts = snap.vertices;
                Vector2[] uvs = snap.uvs;
                int[] tris = snap.triangles;
                if (uvs == null || uvs.Length != verts.Length) continue;

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];

                    Vector2 a = uvs[i0];
                    Vector2 b = uvs[i1];
                    Vector2 c = uvs[i2];

                    if (TryBarycentric(targetUv, a, b, c, out float w0, out float w1, out float w2))
                    {
                        if (w0 >= BarycentricEpsilon && w1 >= BarycentricEpsilon && w2 >= BarycentricEpsilon)
                        {
                            NormalizeClampedWeights(ref w0, ref w1, ref w2);
                            Vector3 pMesh = w0 * verts[i0] + w1 * verts[i1] + w2 * verts[i2];
                            positionInRoot = snap.toRoot.MultiplyPoint3x4(pMesh);
                            upInRoot = ComputeUpVectorInRoot(snap.toRoot, verts[i0], verts[i1], verts[i2], a, b, c, labelUpUv);
                            return true;
                        }
                    }

                    // Tam eşleşme çıkmazsa (UV kenar yuvarlaması) en yakın üçgeni yedek olarak tut
                    ClosestPointOnTriangle2D(targetUv, a, b, c, out float cw0, out float cw1, out float cw2, out float distSq);
                    if (distSq < bestFallbackDistSq)
                    {
                        bestFallbackDistSq = distSq;
                        hasFallback = true;
                        Vector3 pMesh = cw0 * verts[i0] + cw1 * verts[i1] + cw2 * verts[i2];
                        fallbackPos = snap.toRoot.MultiplyPoint3x4(pMesh);
                        fallbackUp = ComputeUpVectorInRoot(snap.toRoot, verts[i0], verts[i1], verts[i2], a, b, c, labelUpUv);
                    }
                }
            }

            if (hasFallback)
            {
                positionInRoot = fallbackPos;
                upInRoot = fallbackUp;
                return true;
            }

            return false;
        }

        private static bool TryBarycentric(Vector2 p, Vector2 a, Vector2 b, Vector2 c, out float w0, out float w1, out float w2)
        {
            Vector2 v0 = b - a;
            Vector2 v1 = c - a;
            Vector2 v2 = p - a;

            float denom = v0.x * v1.y - v1.x * v0.y;
            if (Mathf.Abs(denom) < 1e-10f)
            {
                w0 = w1 = w2 = 0f;
                return false;
            }

            float invDenom = 1f / denom;
            w1 = (v2.x * v1.y - v1.x * v2.y) * invDenom;
            w2 = (v0.x * v2.y - v2.x * v0.y) * invDenom;
            w0 = 1f - w1 - w2;
            return true;
        }

        private static void NormalizeClampedWeights(ref float w0, ref float w1, ref float w2)
        {
            w0 = Mathf.Max(0f, w0);
            w1 = Mathf.Max(0f, w1);
            w2 = Mathf.Max(0f, w2);
            float sum = w0 + w1 + w2;
            if (sum > 1e-6f)
            {
                w0 /= sum;
                w1 /= sum;
                w2 /= sum;
            }
        }

        private static Vector3 ComputeUpVectorInRoot(
            Matrix4x4 toRoot,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector2 t0,
            Vector2 t1,
            Vector2 t2,
            Vector2 upUv)
        {
            if (upUv.sqrMagnitude < 1e-12f) return Vector3.zero;

            Vector2 dt1 = t1 - t0;
            Vector2 dt2 = t2 - t0;
            float det = dt1.x * dt2.y - dt1.y * dt2.x;
            if (Mathf.Abs(det) < 1e-10f) return Vector3.zero;

            float invDet = 1f / det;
            float s = (dt2.y * upUv.x - dt2.x * upUv.y) * invDet;
            float t = (-dt1.y * upUv.x + dt1.x * upUv.y) * invDet;

            Vector3 dpMesh = s * (p1 - p0) + t * (p2 - p0);
            return toRoot.MultiplyVector(dpMesh);
        }

        private static void ClosestPointOnTriangle2D(
            Vector2 p,
            Vector2 a,
            Vector2 b,
            Vector2 c,
            out float w0,
            out float w1,
            out float w2,
            out float distSq)
        {
            if (TryBarycentric(p, a, b, c, out w0, out w1, out w2) && w0 >= 0f && w1 >= 0f && w2 >= 0f)
            {
                distSq = 0f;
                return;
            }

            float dAB = ClosestPointOnSegment2D(p, a, b, out float tAB);
            float dBC = ClosestPointOnSegment2D(p, b, c, out float tBC);
            float dCA = ClosestPointOnSegment2D(p, c, a, out float tCA);

            if (dAB <= dBC && dAB <= dCA)
            {
                w0 = 1f - tAB;
                w1 = tAB;
                w2 = 0f;
                distSq = dAB;
            }
            else if (dBC <= dCA)
            {
                w0 = 0f;
                w1 = 1f - tBC;
                w2 = tBC;
                distSq = dBC;
            }
            else
            {
                w0 = tCA;
                w1 = 0f;
                w2 = 1f - tCA;
                distSq = dCA;
            }
        }

        private static float ClosestPointOnSegment2D(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            t = lenSq > 1e-12f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            Vector2 closest = a + ab * t;
            return (p - closest).sqrMagnitude;
        }

        // ------------------------------------------------------------------ Ölçeklenmiş model prefabı

        private static GameObject BuildNormalizedModelPrefab(
            string fbxPath,
            string prefabPath,
            string key,
            Material material,
            Vector3 modelCenter,
            float scale)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) return null;

            GameObject root = new GameObject("DieModel_" + key);
            try
            {
                GameObject holder = new GameObject("Model");
                holder.transform.SetParent(root.transform, false);
                holder.transform.localScale = Vector3.one * scale;
                holder.transform.localPosition = -modelCenter * scale;

                GameObject modelInstance = UnityEngine.Object.Instantiate(fbxAsset, holder.transform, false);
                modelInstance.name = key;

                // Güvenlik: varsa gereksiz collider/kamera/ışık/animator bileşenlerini temizle
                foreach (Collider col in root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                foreach (Animator anim in root.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(anim);
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(cam);
                foreach (Light light in root.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(light);

                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterial = material;
                }

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static DiceVisualLibrary GetOrCreateLibrary()
        {
            DiceVisualLibrary library = AssetDatabase.LoadAssetAtPath<DiceVisualLibrary>(LibraryPath);
            if (library != null) return library;

            library = ScriptableObject.CreateInstance<DiceVisualLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            return library;
        }

        private static bool IsLibraryComplete(DiceVisualLibrary library)
        {
            if (library == null) return false;

            foreach (int faces in SupportedFaces)
            {
                if (!library.TryGetEntry(faces, out DiceVisualEntry entry)) return false;
                if (entry.ModelPrefab == null || entry.Material == null || entry.CrackedMaterial == null) return false;
                if (entry.FaceDirections == null || entry.FaceDirections.Length != faces) return false;

                for (int i = 0; i < faces; i++)
                {
                    if (entry.FaceDirections[i].sqrMagnitude < 0.5f) return false;
                }
            }

            return true;
        }

        private static void WireLibraryToExistingGameplayPrefabs(DiceVisualLibrary library)
        {
            WirePrefabLibrary<ThrownDie>(DiePrefabPath, library);
            WirePrefabLibrary<CrackedDiePickup>(CrackedDiePrefabPath, library);
        }

        private static void WirePrefabLibrary<T>(string prefabPath, DiceVisualLibrary library) where T : Component
        {
            if (!File.Exists(prefabPath)) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                T component = contents.GetComponent<T>();
                if (component != null)
                {
                    SerializedObject so = new SerializedObject(component);
                    SerializedProperty prop = so.FindProperty("visualLibrary");
                    if (prop != null)
                    {
                        prop.objectReferenceValue = library;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                    }
                }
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

        // ------------------------------------------------------------------ _dice_labels.json okuyucu

        private struct LabelRecord
        {
            public string text;
            public Vector2 centerUv;
            public Vector2 upUv;
        }

        private static Dictionary<string, List<LabelRecord>> LoadLabelsJson()
        {
            Dictionary<string, List<LabelRecord>> result = new Dictionary<string, List<LabelRecord>>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(LabelsJsonPath))
            {
                Debug.LogError($"[Broken Dice] Etiket JSON dosyası bulunamadı: {LabelsJsonPath}");
                return result;
            }

            string json = File.ReadAllText(LabelsJsonPath);
            object parsed = SimpleJson.Parse(json);
            if (!(parsed is Dictionary<string, object> root))
            {
                Debug.LogError($"[Broken Dice] Etiket JSON biçimi geçersiz: {LabelsJsonPath}");
                return result;
            }

            foreach (KeyValuePair<string, object> kv in root)
            {
                // D10.001 (D100 onluk zarı) yok sayılır
                if (string.Equals(kv.Key, "D10.001", StringComparison.OrdinalIgnoreCase)) continue;
                if (!(kv.Value is List<object> arr)) continue;

                List<LabelRecord> records = new List<LabelRecord>(arr.Count);
                for (int i = 0; i < arr.Count; i++)
                {
                    if (!(arr[i] is Dictionary<string, object> item)) continue;
                    if (!item.TryGetValue("t", out object tObj) || tObj == null) continue;
                    if (!item.TryGetValue("c", out object cObj) || !TryReadVector2(cObj, out Vector2 cUv)) continue;

                    Vector2 uUv = Vector2.zero;
                    if (item.TryGetValue("u", out object uObj)) TryReadVector2(uObj, out uUv);

                    records.Add(new LabelRecord
                    {
                        text = tObj.ToString(),
                        centerUv = cUv,
                        upUv = uUv,
                    });
                }

                result[kv.Key] = records;
            }

            return result;
        }

        private static bool TryReadVector2(object raw, out Vector2 vec)
        {
            vec = Vector2.zero;
            if (!(raw is List<object> list) || list.Count < 2) return false;
            if (!TryToFloat(list[0], out float x) || !TryToFloat(list[1], out float y)) return false;
            vec = new Vector2(x, y);
            return true;
        }

        private static bool TryToFloat(object value, out float result)
        {
            if (value is double d) { result = (float)d; return true; }
            if (value is long l) { result = l; return true; }
            if (value is float f) { result = f; return true; }
            if (value is int i) { result = i; return true; }
            result = 0f;
            return false;
        }

        /// <summary>Harici paket gerektirmeyen hafif JSON ayrıştırıcı (bilimsel gösterim ve InvariantCulture destekli).</summary>
        private sealed class SimpleJson
        {
            private readonly string text;
            private int pos;

            private SimpleJson(string text) => this.text = text;

            public static object Parse(string json)
            {
                if (string.IsNullOrEmpty(json)) return null;
                SimpleJson parser = new SimpleJson(json);
                return parser.ParseValue();
            }

            private void SkipWhitespace()
            {
                while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
            }

            private object ParseValue()
            {
                SkipWhitespace();
                if (pos >= text.Length) return null;

                char c = text[pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't' && text.IndexOf("true", pos, StringComparison.Ordinal) == pos) { pos += 4; return true; }
                if (c == 'f' && text.IndexOf("false", pos, StringComparison.Ordinal) == pos) { pos += 5; return false; }
                if (c == 'n' && text.IndexOf("null", pos, StringComparison.Ordinal) == pos) { pos += 4; return null; }
                return ParseNumber();
            }

            private Dictionary<string, object> ParseObject()
            {
                Dictionary<string, object> dict = new Dictionary<string, object>();
                pos++; // '{'
                SkipWhitespace();
                if (pos < text.Length && text[pos] == '}') { pos++; return dict; }

                while (pos < text.Length)
                {
                    SkipWhitespace();
                    string key = ParseString();
                    SkipWhitespace();
                    if (pos < text.Length && text[pos] == ':') pos++;
                    dict[key] = ParseValue();
                    SkipWhitespace();
                    if (pos < text.Length && text[pos] == ',') { pos++; continue; }
                    if (pos < text.Length && text[pos] == '}') { pos++; break; }
                    break;
                }

                return dict;
            }

            private List<object> ParseArray()
            {
                List<object> list = new List<object>();
                pos++; // '['
                SkipWhitespace();
                if (pos < text.Length && text[pos] == ']') { pos++; return list; }

                while (pos < text.Length)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (pos < text.Length && text[pos] == ',') { pos++; continue; }
                    if (pos < text.Length && text[pos] == ']') { pos++; break; }
                    break;
                }

                return list;
            }

            private string ParseString()
            {
                if (pos >= text.Length || text[pos] != '"') return string.Empty;
                pos++; // '"'
                System.Text.StringBuilder sb = new System.Text.StringBuilder();

                while (pos < text.Length)
                {
                    char c = text[pos++];
                    if (c == '"') break;
                    if (c == '\\' && pos < text.Length)
                    {
                        char esc = text[pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            default: sb.Append(esc); break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                return sb.ToString();
            }

            private double ParseNumber()
            {
                int start = pos;
                while (pos < text.Length)
                {
                    char c = text[pos];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') pos++;
                    else break;
                }

                string token = text.Substring(start, pos - start);
                return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0d;
            }
        }
    }
}
