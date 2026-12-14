using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Sığınak'ın ortam efektleri (kodla kurulan parçacık sistemleri ve HDR parçacık malzemeleri).
    /// Dokular VfxBuilder'ın ürettiği yumuşak daire / kıvılcım / huzme dokularıdır.
    /// </summary>
    public static class SiginakEfektleri
    {
        private const string VfxMaterialDir = "Assets/_BrokenDice/Materials/VFX/";
        private const string MalzemeYolu = "Assets/_BrokenDice/Art/Environment/Siginak/Materials/Efekt/";

        /// <summary>VFX malzemesinin kopyası, taban rengi HDR (bloom için 1'in üstünde).</summary>
        public static Material HdrParticleMaterial(string name, string sourceName, Color color, float intensity)
        {
            VfxBuilder.EnsureLibrary();
            Material source = AssetDatabase.LoadAssetAtPath<Material>(VfxMaterialDir + sourceName + ".mat");
            if (source == null)
            {
                Debug.LogWarning("[Broken Dice] VFX malzemesi bulunamadı: " + sourceName);
                return null;
            }
            string path = MalzemeYolu + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Directory.CreateDirectory(MalzemeYolu);
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(source);
            }
            // SetColor sRGB bekler: doğrusal HDR değeri gamaya çevrilerek verilir
            Color hdr = color.linear * intensity;
            hdr.a = 1f;
            mat.SetColor("_BaseColor", hdr.gamma);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Sürekli yayılan, ön ısıtmalı (sahne açılınca dolu görünen) parçacık sistemi.</summary>
        public static ParticleSystem Loop(string name, Transform parent, Vector3 localPosition, Material mat,
            float rate, Vector2 lifetime, Vector2 speed, Vector2 size, Color color, int maxParticles,
            ParticleSystemSimulationSpace space = ParticleSystemSimulationSpace.World)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            main.maxParticles = maxParticles;
            main.simulationSpace = space;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        public static void BoxShape(ParticleSystem ps, Vector3 size)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
        }

        public static void Sphere(ParticleSystem ps, float radius, float thickness = 1f)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = thickness;
        }

        /// <summary>Yumuşak belirip kaybolma (alfa 0 → tepe → 0).</summary>
        public static void FadeInOut(ParticleSystem ps, float peak = 1f)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.25f), new GradientAlphaKey(peak, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        public static void SizeOverLife(ParticleSystem ps, float start, float end)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, start, 1f, end));
        }

        /// <summary>Yukarı süzülme + merkez çevresinde dolanma.</summary>
        public static void Drift(ParticleSystem ps, float up, float orbit)
        {
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(up);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(orbit);
        }

        public static void Noise(ParticleSystem ps, float strength, float frequency)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = 0.3f;
        }

        public static void Stretch(ParticleSystem ps, float lengthScale, float velocityScale)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = lengthScale;
            renderer.velocityScale = velocityScale;
        }

        /// <summary>Dikey duran (kameraya dönen ama dik kalan) huzme parçacığı; boyut 3B (genişlik, yükseklik).</summary>
        public static void VerticalBeam(ParticleSystem ps, float width, float height)
        {
            var main = ps.main;
            main.startSize3D = true;
            main.startSizeX = width;
            main.startSizeY = height;
            main.startSizeZ = 1f;
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.VerticalBillboard;
        }

        private const string ProfilYolu = "Assets/_BrokenDice/Art/Environment/Siginak/Siginak_PostProcess.asset";

        /// <summary>
        /// Sığınak'ın post-process profili: ışıyan yüzeyler için bloom, nötr ton eşleme, hafif kontrast,
        /// soğuk gölge / sıcak ışık ayrımı ve kenar karartması. Var olan profil güncellenir.
        /// </summary>
        public static VolumeProfile SanctuaryProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilYolu);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilYolu);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet(out T c))
                {
                    c = profile.Add<T>(true);
                    c.name = typeof(T).Name;
                    AssetDatabase.AddObjectToAsset(c, profile);
                }
                c.active = true;
                return c;
            }

            Bloom bloom = Get<Bloom>();
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);

            Tonemapping tone = Get<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments color = Get<ColorAdjustments>();
            // Pozlama bilerek boş: oyuncunun parlaklık ayarı (SettingsRuntime) onu öncelikle ezer
            color.postExposure.overrideState = false;
            color.contrast.Override(12f);
            color.saturation.Override(8f);

            SplitToning split = Get<SplitToning>();
            split.shadows.Override(new Color(0.46f, 0.48f, 0.54f));
            split.highlights.Override(new Color(0.58f, 0.52f, 0.43f));
            split.balance.Override(-15f);

            Vignette vignette = Get<Vignette>();
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>Mahzen ortam ışığı: yukarıdan soğuk, yerden koyu sıcak; yansımalar kısık.</summary>
        public static void CellarAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.3f, 0.31f, 0.36f);
            RenderSettings.ambientEquatorColor = new Color(0.21f, 0.21f, 0.23f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.08f, 0.07f);
            RenderSettings.reflectionIntensity = 0.6f;
        }

        /// <summary>Noktasal ışık; isteğe bağlı nabız / titreme bileşeniyle.</summary>
        public static Light PointLight(string name, Transform parent, Vector3 localPosition, Color color, float range, float intensity)
        {
            Light light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = localPosition;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }
    }
}
