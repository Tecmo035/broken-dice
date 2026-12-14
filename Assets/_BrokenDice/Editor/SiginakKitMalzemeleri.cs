using System.IO;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Sığınak modüler setinin malzemelerini kurar: Poly Haven (CC0) dokularını içe aktarma ayarları,
    /// tema renkli URP Lit malzemeleri ve FBX'lerin bu malzemelere bağlanması.
    /// Blender'dan yeni FBX geldiğinde bu menüyü bir kez çalıştırmak yeterli.
    /// </summary>
    public static class SiginakKitMalzemeleri
    {
        private const string Kok = "Assets/_BrokenDice/Art/Environment/Siginak/";
        private const string DokuYolu = Kok + "Textures/";
        private const string MalzemeYolu = Kok + "Materials/";
        private const string ModelYolu = Kok + "Models/";

        // Blender tarafındaki ALBEDO_ORT ile aynı olmalı: işlenmiş albedo dokusunun doğrusal ortalaması
        private const float AlbedoOrtalama = 0.72f;

        private struct Tanim
        {
            public string Ad, Renk, Doku;
            public float Metal, Puruzsuzluk;
            public Tanim(string ad, string renk, string doku, float metal, float puruzsuzluk)
            {
                Ad = ad; Renk = renk; Doku = doku; Metal = metal; Puruzsuzluk = puruzsuzluk;
            }
        }

        // Renk teması (sRGB). Dokulu malzemelerde pürüzsüzlük, doku alfasının çarpanıdır.
        private static readonly Tanim[] Tanimlar =
        {
            new Tanim("BD_Tas_Acik",   "#CDBB9F", "Tas",   0f,    0.9f),
            new Tanim("BD_Tas_Orta",   "#AE9A80", "Tas",   0f,    0.9f),
            new Tanim("BD_Tas_Koyu",   "#8A7865", "Tas",   0f,    0.9f),
            new Tanim("BD_Tas_Kaide",  "#5E5249", "Tas",   0f,    0.9f),
            new Tanim("BD_Kapak",      "#B9AE9C", "Tas",   0f,    1f),
            new Tanim("BD_Harc",       "#2E2724", "Zemin", 0f,    0.6f),
            new Tanim("BD_Zemin_Acik", "#B4A792", "Zemin", 0f,    1f),
            new Tanim("BD_Zemin_Orta", "#978A77", "Zemin", 0f,    1f),
            new Tanim("BD_Zemin_Koyu", "#77695A", "Zemin", 0f,    1f),
            new Tanim("BD_Ahsap",      "#6B4428", "Ahsap", 0f,    0.55f),
            new Tanim("BD_Ahsap_Koyu", "#40271A", "Ahsap", 0f,    0.5f),
            new Tanim("BD_Altin",      "#E8B84A", null,    0.75f, 0.6f),
            new Tanim("BD_Bronz",      "#5A4A3A", null,    0.6f,  0.45f),
            new Tanim("BD_Lacivert",   "#2B3266", null,    0f,    0.4f),
        };

        [MenuItem("Broken Dice/Geliştirici/Sığınak Seti: Malzemeleri Kur", priority = 4)]
        public static void Kur()
        {
            DokulariAyarla();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var t in Tanimlar)
                MalzemeKur(t, shader);
            AssetDatabase.SaveAssets();
            int modelSayisi = ModelleriBagla();
            Debug.Log($"[Broken Dice] Sığınak seti: {Tanimlar.Length} malzeme kuruldu, {modelSayisi} model bağlandı.");
        }

        private static void DokulariAyarla()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { DokuYolu.TrimEnd('/') }))
            {
                string yol = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(yol) as TextureImporter;
                if (imp == null) continue;
                string ad = Path.GetFileNameWithoutExtension(yol);
                bool normal = ad.EndsWith("_Normal");
                bool renkli = ad.EndsWith("_Albedo");
                var tur = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool degisti = imp.textureType != tur || imp.sRGBTexture != renkli || imp.maxTextureSize != 1024
                               || imp.anisoLevel != 4 || imp.mipmapEnabled == false;
                if (!degisti) continue;
                imp.textureType = tur;
                imp.sRGBTexture = renkli;
                imp.maxTextureSize = 1024;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 4; // izometrik eğik bakışta zemin bulanıklaşmasın
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.SaveAndReimport();
            }
        }

        private static void MalzemeKur(Tanim t, Shader shader)
        {
            string yol = MalzemeYolu + t.Ad + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
            if (mat == null)
            {
                Directory.CreateDirectory(MalzemeYolu);
                mat = new Material(shader) { name = t.Ad };
                AssetDatabase.CreateAsset(mat, yol);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            ColorUtility.TryParseHtmlString(t.Renk, out Color srgb);
            Color renk = srgb;
            if (t.Doku != null)
            {
                // Doku ortalaması sabit olduğu için ton, tema rengini doğrusal uzayda geri verecek şekilde büyütülür
                Color lin = srgb.linear;
                lin = new Color(Mathf.Min(1f, lin.r / AlbedoOrtalama), Mathf.Min(1f, lin.g / AlbedoOrtalama), Mathf.Min(1f, lin.b / AlbedoOrtalama));
                renk = lin.gamma;
            }
            mat.SetColor("_BaseColor", renk);
            mat.SetFloat("_Metallic", t.Metal);
            mat.SetFloat("_Smoothness", t.Puruzsuzluk);

            Texture2D Doku(string tur) =>
                t.Doku == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(DokuYolu + t.Doku + "_" + tur + ".png");
            var albedo = Doku("Albedo");
            var normal = Doku("Normal");
            var ms = Doku("MetalPuruz");
            var ao = Doku("AO");

            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_MainTex", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 0.9f);
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetFloat("_OcclusionStrength", 0.8f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f); // pürüzsüzlük: metal haritasının alfası

            Anahtar(mat, "_NORMALMAP", normal != null);
            Anahtar(mat, "_METALLICSPECGLOSSMAP", ms != null);
            Anahtar(mat, "_OCCLUSIONMAP", ao != null);
            EditorUtility.SetDirty(mat);
        }

        private static void Anahtar(Material mat, string anahtar, bool acik)
        {
            if (acik) mat.EnableKeyword(anahtar);
            else mat.DisableKeyword(anahtar);
        }

        private static int ModelleriBagla()
        {
            int sayi = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelYolu.TrimEnd('/') }))
            {
                string yol = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(yol) as ModelImporter;
                if (imp == null) continue;
                bool degisti = false;
                if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; degisti = true; }
                if (imp.importTangents != ModelImporterTangents.CalculateMikk) { imp.importTangents = ModelImporterTangents.CalculateMikk; degisti = true; }
                var mevcut = imp.GetExternalObjectMap();
                foreach (var t in Tanimlar)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(MalzemeYolu + t.Ad + ".mat");
                    var kimlik = new AssetImporter.SourceAssetIdentifier(typeof(Material), t.Ad);
                    if (mevcut.TryGetValue(kimlik, out var bagli) && bagli == mat) continue;
                    imp.AddRemap(kimlik, mat);
                    degisti = true;
                }
                if (degisti) imp.SaveAndReimport();
                sayi++;
            }
            return sayi;
        }
    }
}
