using BrokenDice.Combat;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Düşman üzerindeki süreli etkiler (şimdilik zehir). İlk ihtiyaçta düşmana kendiliğinden eklenir:
    /// EnemyStatusEffects.Poison(düşman, saniyelik hasar, süre).
    /// Zehir üst üste binmez; yeni zehir süreyi yeniler ve güçlü olan hasar geçerli olur.
    /// </summary>
    public class EnemyStatusEffects : MonoBehaviour
    {
        private const float TickInterval = 0.5f;

        private Health health;
        private float poisonDps;
        private float poisonTime;
        private float tickTimer;
        private float carry;

        public bool IsPoisoned => poisonTime > 0f;

        public static void Poison(EnemyController enemy, float damagePerSecond, float duration)
        {
            if (enemy == null || enemy.IsDead || damagePerSecond <= 0f || duration <= 0f) return;
            EnemyStatusEffects status = enemy.GetComponent<EnemyStatusEffects>();
            if (status == null) status = enemy.gameObject.AddComponent<EnemyStatusEffects>();
            status.ApplyPoison(damagePerSecond, duration);
        }

        private void Awake() => health = GetComponent<Health>();

        private void ApplyPoison(float dps, float duration)
        {
            if (poisonTime <= 0f) tickTimer = TickInterval;
            poisonDps = Mathf.Max(poisonDps, dps);
            poisonTime = Mathf.Max(poisonTime, duration);
        }

        private void Update()
        {
            if (poisonTime <= 0f || health == null || !health.IsAlive) return;

            poisonTime -= Time.deltaTime;
            tickTimer -= Time.deltaTime;
            if (tickTimer > 0f) return;
            tickTimer = TickInterval;

            // Küsuratlar birikir: düşük zehir de zamanla hasar verir
            carry += poisonDps * TickInterval;
            int amount = Mathf.FloorToInt(carry);
            if (amount <= 0) return;
            carry -= amount;

            // Kaynak düşmanın kendisi: zehir sendeletmez
            Vector3 point = transform.position + Vector3.up * 1.4f;
            if (health.TakeDamage(new DamageInfo(amount, point, gameObject, false)))
            {
                DamageNumbers.ShowDamage(point, amount, UITextKey.EliteLabel, 0.9f, transform);
            }

            if (poisonTime <= 0f) { poisonDps = 0f; carry = 0f; }
        }
    }
}
