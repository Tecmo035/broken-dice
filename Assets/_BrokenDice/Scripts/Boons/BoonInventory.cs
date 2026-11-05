using System;
using System.Collections.Generic;
using BrokenDice.Combat;
using BrokenDice.Dice;
using UnityEngine;

namespace BrokenDice.Boons
{
    /// <summary>
    /// Oyuncunun güç kaynaklarını birleştirir: statların kalıcı bonusları + takılı kalıcı eşyalar (Sığınak)
    /// + o zindandaki Lütuflar (8 yuva). Zindan bitince ya da ölünce sıfırlanır
    /// (oyuncu sahneyle birlikte yeniden oluştuğu için kendiliğinden).
    /// Her değişiklikte çarpanlar tabana döndürülüp tüm Lütuflar yeniden uygulanır.
    /// </summary>
    [RequireComponent(typeof(CombatModifiers))]
    public class BoonInventory : MonoBehaviour
    {
        public const int SlotCount = 8;

        private readonly List<BoonDefinition> boons = new List<BoonDefinition>();
        private readonly List<RelicDefinition> relics = new List<RelicDefinition>();
        private bool applyingItem;
        private CombatModifiers modifiers;
        private DiceHand hand;

        /// <summary>Lütuf listesi değişince (HUD için).</summary>
        public event Action Changed;

        public IReadOnlyList<BoonDefinition> Boons => boons;
        /// <summary>Takılı kalıcı eşyalar (Lütuf yuvası tutmaz).</summary>
        public IReadOnlyList<RelicDefinition> Relics => relics;
        public bool IsFull => boons.Count >= SlotCount;
        public bool Has(BoonDefinition boon) => boons.Contains(boon);

        private void Awake()
        {
            modifiers = GetComponent<CombatModifiers>();
            hand = GetComponent<DiceHand>();
        }

        private void Start()
        {
            // Bosslardan kazanılan kalıcı güçler bölüme takılı başlar (stat şartı aranmaz)
            foreach (BoonDefinition power in BrokenDice.Core.GameProgress.EquippedFacePowers())
            {
                if (power != null && !boons.Contains(power) && !IsFull) boons.Add(power);
            }
            RefreshRelics();
            BrokenDice.Core.PlayerStats.Changed += Recalculate;
            BrokenDice.Core.Loadout.Changed += RefreshRelics;
        }

        private void OnDestroy()
        {
            BrokenDice.Core.PlayerStats.Changed -= Recalculate;
            BrokenDice.Core.Loadout.Changed -= RefreshRelics;
        }

        /// <summary>Takılı kalıcı eşyaları Loadout'tan okur ve her şeyi yeniden hesaplar.</summary>
        public void RefreshRelics()
        {
            relics.Clear();
            foreach (RelicDefinition r in BrokenDice.Core.Loadout.EquippedRelics) if (r != null) relics.Add(r);
            Recalculate();
        }

        /// <summary>Lütuf ekler. Yuvalar doluysa false döner (önce Replace kullanılmalı).</summary>
        public bool Add(BoonDefinition boon)
        {
            if (boon == null || boons.Contains(boon) || IsFull) return false;
            boons.Add(boon);
            Recalculate();
            return true;
        }

        /// <summary>Yuvadaki bir Lütufu yenisiyle değiştirir.</summary>
        public bool Replace(int slot, BoonDefinition boon)
        {
            if (boon == null || slot < 0 || slot >= boons.Count || boons.Contains(boon)) return false;
            boons[slot] = boon;
            Recalculate();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici paneli: bütün Lütuf yuvalarını boşaltır (Yüz Güçleri dahil; eşyalar kalır).</summary>
        public void DevClear()
        {
            boons.Clear();
            Recalculate();
        }
#endif

        /// <summary>Çarpanları tabana döndürür ve tüm Lütufları yeniden uygular.</summary>
        public void Recalculate()
        {
            if (modifiers == null) modifiers = GetComponent<CombatModifiers>();
            if (hand == null) hand = GetComponent<DiceHand>();

            modifiers.ResetToBase();
            BrokenDice.Core.PlayerStats.ApplyBonuses(modifiers);

            applyingItem = true;
            foreach (RelicDefinition relic in relics)
            {
                if (relic == null || relic.effects == null) continue;
                foreach (BoonEffect effect in relic.effects) Apply(effect);
            }
            applyingItem = false;

            foreach (BoonDefinition boon in boons)
            {
                if (boon == null || boon.effects == null) continue;
                foreach (BoonEffect effect in boon.effects) Apply(effect);
            }
            modifiers.Clamp();

            Changed?.Invoke();
        }

        private void Apply(BoonEffect e)
        {
            switch (e.type)
            {
                // Hasar yüzdesi: eşyalar formüldeki "Eşya", Lütuflar "Lütuf" çarpanına yazılır
                case BoonEffectType.DamagePercent:
                    if (applyingItem) modifiers.ItemMultiplier += e.value;
                    else modifiers.BuffMultiplier += e.value;
                    break;
                case BoonEffectType.CriticalMultiplier: modifiers.CriticalMultiplier += e.value; break;
                case BoonEffectType.CritFaceBonus: modifiers.CritFaceBonus += Mathf.RoundToInt(e.value); break;
                case BoonEffectType.MinRoll: modifiers.MinRoll = Mathf.Max(modifiers.MinRoll, Mathf.RoundToInt(e.value)); break;
                case BoonEffectType.ThrowSpeedPercent: modifiers.ThrowSpeedMultiplier += e.value; break;
                case BoonEffectType.SpinTimePercent: modifiers.SpinTimeMultiplier -= e.value; break;
                case BoonEffectType.StrengthFlat: modifiers.StrengthBonus += e.value; break;
                case BoonEffectType.InvulnerabilitySeconds: modifiers.InvulnerabilityBonus += e.value; break;
                case BoonEffectType.CrackedLifetimeSeconds: modifiers.CrackedLifetimeBonus += e.value; break;
                case BoonEffectType.DashCooldownPercent: modifiers.DashCooldownMultiplier -= e.value; break;
                case BoonEffectType.CurrencyPercent: modifiers.CurrencyGainMultiplier += e.value; break;
                case BoonEffectType.RootOnHit: modifiers.RootOnHitSeconds = Mathf.Max(modifiers.RootOnHitSeconds, e.value); break;
                case BoonEffectType.Ricochet: modifiers.RicochetCount += Mathf.RoundToInt(e.value); break;
                case BoonEffectType.CritExplosion: modifiers.CritExplosionRadius = Mathf.Max(modifiers.CritExplosionRadius, e.value); break;
                case BoonEffectType.PoisonOnHit: modifiers.PoisonDamagePerSecond += e.value; break;
                case BoonEffectType.SpinAura: modifiers.SpinAuraDamage += e.value; break;
                case BoonEffectType.CrackedMine: modifiers.CrackedMineDamage += e.value; break;
                case BoonEffectType.RotPool: modifiers.RotPoolDamage = Mathf.Max(modifiers.RotPoolDamage, e.value); break;
            }
        }
    }
}
