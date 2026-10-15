using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Varsayılan Lütufları (sayısal + davranış değiştiren) ve Lütuf Kataloğu'nu oluşturur (sadece yoksa; Inspector'daki ayarların korunur).
    /// Yeni Lütuf: Create > Broken Dice > Lütuf, sonra Resources/Boons/BoonCatalog listesine ekle.
    /// </summary>
    public static class BoonBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string BoonDir = Root + "/Data/Boons";
        private const string CatalogPath = Root + "/Resources/Boons/BoonCatalog.asset";

        [MenuItem("Broken Dice/Veri/Lütufları Oluştur", priority = 40)]
        public static void BuildMenu()
        {
            Selection.activeObject = EnsureBoons();
        }

        public static BoonCatalog EnsureBoons()
        {
            EnsureFolder(BoonDir);
            EnsureFolder(Root + "/Resources/Boons");

            List<BoonDefinition> all = new List<BoonDefinition>
            {
                Boon("KeskinKenar", "Keskin Kenar", "Bütün zar hasarın %15 artar.", "Köşesi bilenmiş bir kader.", StatType.None, 0,
                    E(BoonEffectType.DamagePercent, 0.15f)),
                Boon("AgirZar", "Ağır Zar", "Taban hasarın +4 olur.", "", StatType.Strength, 5,
                    E(BoonEffectType.StrengthFlat, 4f)),
                Boon("KorTalih", "Kör Talih", "En düşük atış 1 değil 2'dir.", "Şans da acıyabilir.", StatType.None, 0,
                    E(BoonEffectType.MinRoll, 2f)),
                Boon("AltinciHis", "Altıncı His", "Zarın en yüksek iki yüzü de kritik sayılır.", "", StatType.Intellect, 8,
                    E(BoonEffectType.CritFaceBonus, 1f)),
                Boon("KanliTura", "Kanlı Tura", "Kritik vuruşlar ×2 yerine ×2,75 vurur.", "", StatType.Strength, 8,
                    E(BoonEffectType.CriticalMultiplier, 0.75f)),
                Boon("RuzgarAtisi", "Rüzgâr Atışı", "Zarın %25 daha hızlı gidip döner.", "", StatType.Agility, 5,
                    E(BoonEffectType.ThrowSpeedPercent, 0.25f)),
                Boon("CabukDonus", "Çabuk Dönüş", "Zar düşmanın üstünde %25 daha kısa döner.", "", StatType.Intellect, 5,
                    E(BoonEffectType.SpinTimePercent, 0.25f)),
                Boon("KemikKabuk", "Kemik Kabuk", "Vurulduktan sonraki dokunulmazlık +0,4 sn.", "", StatType.Vitality, 5,
                    E(BoonEffectType.InvulnerabilitySeconds, 0.4f)),
                Boon("SabirliZar", "Sabırlı Zar", "Çatlak zarlar yerde 2 sn daha bekler.", "", StatType.None, 0,
                    E(BoonEffectType.CrackedLifetimeSeconds, 2f)),
                Boon("GolgeAdim", "Gölge Adım", "Dash bekleme süresi %35 kısalır.", "", StatType.Agility, 8,
                    E(BoonEffectType.DashCooldownPercent, 0.35f)),
                Boon("KaderToplayici", "Kader Toplayıcı", "Toplanan Kırıntılar %30 artar.", "", StatType.None, 0,
                    E(BoonEffectType.CurrencyPercent, 0.3f)),
                Boon("HirsliVurus", "Hırslı Vuruş", "Hasar %30 artar ama dokunulmazlık 0,2 sn kısalır.", "Açgözlülüğün bir bedeli var.", StatType.Strength, 10,
                    E(BoonEffectType.DamagePercent, 0.3f), E(BoonEffectType.InvulnerabilitySeconds, -0.2f)),
                Boon("UstaAtici", "Usta Atıcı", "Zar %15 hızlanır, hasar %10 artar.", "", StatType.Agility, 10,
                    E(BoonEffectType.ThrowSpeedPercent, 0.15f), E(BoonEffectType.DamagePercent, 0.1f)),
                Boon("BilgeGoz", "Bilge Göz", "Dönme süresi %15 kısalır, en yüksek iki yüz kritik sayılır.", "", StatType.Intellect, 12,
                    E(BoonEffectType.SpinTimePercent, 0.15f), E(BoonEffectType.CritFaceBonus, 1f)),
                Boon("DemirZar", "Demir Zar", "Taban hasarın +8 olur.", "", StatType.Strength, 12,
                    E(BoonEffectType.StrengthFlat, 8f)),
                Boon("Kacak", "Kaçak", "Dash bekleme süresi %20 kısalır, dokunulmazlık +0,2 sn.", "", StatType.Agility, 6,
                    E(BoonEffectType.DashCooldownPercent, 0.2f), E(BoonEffectType.InvulnerabilitySeconds, 0.2f)),
                Boon("AltinDokunus", "Altın Dokunuş", "Kırıntılar %20, hasar %5 artar.", "", StatType.None, 0,
                    E(BoonEffectType.CurrencyPercent, 0.2f), E(BoonEffectType.DamagePercent, 0.05f)),
                Boon("InatciRuh", "İnatçı Ruh", "Çatlak zarlar 1,5 sn daha bekler, dokunulmazlık +0,3 sn.", "", StatType.Vitality, 10,
                    E(BoonEffectType.CrackedLifetimeSeconds, 1.5f), E(BoonEffectType.InvulnerabilitySeconds, 0.3f)),
                // Davranış değiştirenler: zarın nasıl çalıştığını değiştirir
                Boon("SekenZar", "Seken Zar", "Zar sonuçtan sonra yakındaki bir düşmana seker ve orada yeniden atılır (%60 hasar).", "Bir zar, iki kader.", StatType.Agility, 7,
                    E(BoonEffectType.Ricochet, 1f)),
                Boon("PatlayanTalih", "Patlayan Talih", "Kritik vuruş patlar: yakındaki düşmanlar vuruşun yarısı kadar hasar alır.", "Şans bulaşıcıdır.", StatType.Strength, 7,
                    E(BoonEffectType.CritExplosion, 2.5f)),
                Boon("ZehirliKemik", "Zehirli Kemik", "Zarın vurduğu düşman 3 sn boyunca saniyede 4 zehir hasarı alır.", "", StatType.Intellect, 5,
                    E(BoonEffectType.PoisonOnHit, 4f)),
                Boon("DonenBicak", "Dönen Bıçak", "Düşmanın üstünde dönen zar, çevresindeki düşmanlara sürekli hasar verir.", "Kenarları keskin bir sabırsızlık.", StatType.Agility, 5,
                    E(BoonEffectType.SpinAura, 3f)),
                Boon("KemikMayin", "Kemik Mayın", "Toplanmayan çatlak zar kaybolurken patlar ve çevresine 25 hasar verir.", "Kırılan bile işe yarar.", StatType.Vitality, 5,
                    E(BoonEffectType.CrackedMine, 25f)),
                Boon("Kumarbaz", "Kumarbaz", "Kritikler ×3,5 vurur ama normal hasar %10 azalır.", "Hepsi ya da hiçbiri.", StatType.Intellect, 10,
                    E(BoonEffectType.CriticalMultiplier, 1.5f), E(BoonEffectType.DamagePercent, -0.1f)),
            };

            BoonCatalog catalog = AssetDatabase.LoadAssetAtPath<BoonCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<BoonCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            // Katalog boşsa doldurulur; elle eklenenler korunur, eksik varsayılanlar eklenir
            List<BoonDefinition> list = new List<BoonDefinition>();
            if (catalog.boons != null) foreach (BoonDefinition b in catalog.boons) if (b != null && !list.Contains(b) && !GivesMaxDice(b)) list.Add(b);
            foreach (BoonDefinition b in all) if (!list.Contains(b)) list.Add(b);
            catalog.boons = list.ToArray();

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static BoonDefinition Boon(string file, string name, string description, string flavor, StatType stat, int value, params BoonEffect[] effects)
        {
            string path = BoonDir + "/Boon_" + file + ".asset";
            BoonDefinition boon = AssetDatabase.LoadAssetAtPath<BoonDefinition>(path);
            if (boon != null) return boon;

            boon = ScriptableObject.CreateInstance<BoonDefinition>();
            boon.displayName = name;
            boon.description = description;
            boon.flavor = flavor;
            boon.requiredStat = stat;
            boon.requiredValue = value;
            boon.effects = effects;
            AssetDatabase.CreateAsset(boon, path);
            return boon;
        }

        // Maksimum zar artık geçici ödül olamaz (sadece lobideki dost NPC'ler verir); eski kayıtlar katalogdan atılır
        private static bool GivesMaxDice(BoonDefinition b)
        {
            if (b.effects == null) return false;
            foreach (BoonEffect e in b.effects) if (e.type == BoonEffectType.ExtraMaxDice) return true;
            return false;
        }

        private static BoonEffect E(BoonEffectType type, float value) => new BoonEffect { type = type, value = value };

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
