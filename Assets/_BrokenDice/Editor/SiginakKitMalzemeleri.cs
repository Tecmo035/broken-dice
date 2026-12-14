using System.Collections.Generic;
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
            public string Ad, Renk, Doku, Klasor, Isima;
            public float Metal, Puruzsuzluk, IsimaGucu;
            public bool Seffaf;
            public Tanim(string ad, string renk, string doku, float metal, float puruzsuzluk, string klasor = "", bool seffaf = false,
                string isima = null, float isimaGucu = 0f)
            {
                Ad = ad; Renk = renk; Doku = doku; Metal = metal; Puruzsuzluk = puruzsuzluk; Klasor = klasor; Seffaf = seffaf;
                Isima = isima; IsimaGucu = isimaGucu;
            }
        }

        // Renk teması (sRGB): mahzen grisi taş, sıcak ahşap ve altın eşyalar öne çıksın diye. Dokulu malzemelerde pürüzsüzlük, doku alfasının çarpanıdır.
        private static readonly Tanim[] Tanimlar =
        {
            new Tanim("BD_Tas_Acik",   "#B3ADA3", "Tas",   0f,    0.9f),
            new Tanim("BD_Tas_Orta",   "#98918A", "Tas",   0f,    0.9f),
            new Tanim("BD_Tas_Koyu",   "#7A736C", "Tas",   0f,    0.9f),
            new Tanim("BD_Tas_Kaide",  "#57514C", "Tas",   0f,    0.9f),
            new Tanim("BD_Kapak",      "#ADA89F", "Tas",   0f,    1f),
            new Tanim("BD_Harc",       "#34322F", "Zemin", 0f,    0.6f),
            new Tanim("BD_Zemin_Acik", "#807D78", "Zemin", 0f,    1f),
            new Tanim("BD_Zemin_Orta", "#75726D", "Zemin", 0f,    1f),
            new Tanim("BD_Zemin_Koyu", "#6A6762", "Zemin", 0f,    1f),
            new Tanim("BD_Ahsap",      "#6B4428", "Ahsap", 0f,    0.55f),
            new Tanim("BD_Ahsap_Koyu", "#40271A", "Ahsap", 0f,    0.5f),
            new Tanim("BD_Altin",      "#E8B84A", null,    0.75f, 0.6f),
            new Tanim("BD_Bronz",      "#5A4A3A", null,    0.6f,  0.45f),
            new Tanim("BD_Lacivert",   "#2B3266", null,    0f,    0.4f),
            new Tanim("BD_Demir",      "#5B5755", "Demir", 0f,    1f),
            new Tanim("BD_Saman",      "#C9A45C", "Saman", 0f,    0.6f),
            new Tanim("BD_Cuval",      "#A88A5C", "Cuval", 0f,    0.5f),
            new Tanim("BD_Parca_Kakma", "#1A1A22", null,   0f,    0.5f),
            new Tanim("BD_Portal_Isik", "#7A40FF", null,   0f,    0.8f),
            // Kutsal zar: hafif ışıyan altın gövde, mavi ışıyan noktalar, içinden altın ışık sızan çatlak, rün halkaları
            new Tanim("BD_Zar_Altin",  "#E8B84A", null,    0.85f, 0.75f, isima: "#E8A93A", isimaGucu: 0.1f),
            new Tanim("BD_Zar_Nokta",  "#14206A", null,    0f,    0.6f,  isima: "#2450FF", isimaGucu: 2f),
            new Tanim("BD_Zar_Catlak", "#FFE6A8", null,    0f,    0.5f,  isima: "#FFC24A", isimaGucu: 8f),
            new Tanim("BD_Zar_Run",    "#FFD27A", null,    0f,    0.5f,  isima: "#FFC85A", isimaGucu: 4f),
        };

        /// <summary>Tema tanımları + Textures/Hazir altındaki Poly Haven modellerinin malzemeleri (renk dokudan gelir).</summary>
        private static List<Tanim> TumTanimlar()
        {
            var liste = new List<Tanim>(Tanimlar);
            if (!AssetDatabase.IsValidFolder(DokuYolu + "Hazir")) return liste;
            foreach (var guid in AssetDatabase.FindAssets("_Albedo t:Texture2D", new[] { DokuYolu + "Hazir" }))
            {
                string ad = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
                if (!ad.EndsWith("_Albedo")) continue;
                ad = ad.Substring(0, ad.Length - "_Albedo".Length);
                bool cam = ad.EndsWith("_glass");
                liste.Add(new Tanim(ad, "#FFFFFF", "Hazir/" + ad, 0f, 1f, "Hazir/", cam));
            }
            return liste;
        }

        [MenuItem("Broken Dice/Geliştirici/Sığınak Seti: Malzemeleri Kur", priority = 4)]
        public static void Kur()
        {
            DokulariAyarla();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var tanimlar = TumTanimlar();
            foreach (var t in tanimlar)
                MalzemeKur(t, shader);
            AssetDatabase.SaveAssets();
            int modelSayisi = ModelleriBagla(tanimlar);
            Debug.Log($"[Broken Dice] Sığınak seti: {tanimlar.Count} malzeme kuruldu, {modelSayisi} model bağlandı.");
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
            string yol = MalzemeYolu + t.Klasor + t.Ad + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
            if (mat == null)
            {
                Directory.CreateDirectory(MalzemeYolu + t.Klasor);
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

            Texture2D Doku(string tur)
            {
                if (t.Doku == null) return null;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(DokuYolu + t.Doku + "_" + tur + ".png");
                return tex != null ? tex : AssetDatabase.LoadAssetAtPath<Texture2D>(DokuYolu + t.Doku + "_" + tur + ".jpg");
            }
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

            SeffafAyarla(mat, t.Seffaf);
            IsimaAyarla(mat, t);
            Anahtar(mat, "_NORMALMAP", normal != null);
            Anahtar(mat, "_METALLICSPECGLOSSMAP", ms != null);
            Anahtar(mat, "_OCCLUSIONMAP", ao != null);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>Işıyan malzemeler: HDR emission rengi (güç = pozlama katı), bloom ile parlar.</summary>
        private static void IsimaAyarla(Material mat, Tanim t)
        {
            bool isir = t.Isima != null && t.IsimaGucu > 0f;
            Color e = Color.black;
            if (isir && ColorUtility.TryParseHtmlString(t.Isima, out Color c))
                e = (c.linear * t.IsimaGucu).gamma;   // SetColor sRGB bekler; doğrusal HDR değeri buna çevrilir
            mat.SetColor("_EmissionColor", e);
            mat.globalIlluminationFlags = isir ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            Anahtar(mat, "_EMISSION", isir);
        }

        /// <summary>Fener camı gibi yarı saydam malzemeler (URP Lit, alfa karışımı).</summary>
        private static void SeffafAyarla(Material mat, bool seffaf)
        {
            mat.SetFloat("_Surface", seffaf ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", seffaf ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlend", seffaf ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_ZWrite", seffaf ? 0f : 1f);
            mat.SetOverrideTag("RenderType", seffaf ? "Transparent" : "Opaque");
            mat.renderQueue = seffaf ? (int)UnityEngine.Rendering.RenderQueue.Transparent : -1;
            Anahtar(mat, "_SURFACE_TYPE_TRANSPARENT", seffaf);
            if (seffaf)
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = 0.35f;
                mat.SetColor("_BaseColor", c);
            }
        }

        private static void Anahtar(Material mat, string anahtar, bool acik)
        {
            if (acik) mat.EnableKeyword(anahtar);
            else mat.DisableKeyword(anahtar);
        }

        private static int ModelleriBagla(List<Tanim> tanimlar)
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
                foreach (var t in tanimlar)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(MalzemeYolu + t.Klasor + t.Ad + ".mat");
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
