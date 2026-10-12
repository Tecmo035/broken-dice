using System.Collections;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Tüm düşman saldırılarının ortak tabanı (veri dosyası).
    /// Perform: uyarı (windup) + vuruş. Bekleme (recover) ve tekrar süresini EnemyController yönetir.
    /// Saldırı dosyaları birden fazla düşman tarafından paylaşılabilir; düşmana özel durum burada tutulmaz.
    /// </summary>
    public abstract class EnemyAttack : ScriptableObject
    {
        [Header("Menzil")]
        [Tooltip("Oyuncu bundan yakınsa bu saldırı seçilmez.")] public float minRange = 0f;
        [Tooltip("Oyuncu bundan uzaksa bu saldırı seçilmez.")] public float maxRange = 1.6f;
        [Tooltip("Arada duvar varsa saldırmasın mı?")] public bool requiresLineOfSight = false;

        [Header("Zamanlama")]
        [Tooltip("Uyarı süresi: oyuncunun kaçma penceresi.")] public float windupTime = 0.4f;
        [Tooltip("Saldırıdan sonra düşmanın bekleme süresi.")] public float recoverTime = 1f;
        [Tooltip("Aynı saldırının tekrar kullanılabilmesi için gereken süre.")] public float cooldown = 0f;

        [Header("Etki")]
        [Tooltip("Oyuncuda her isabet 1 zar çatlatır; 0'dan büyük olması yeterli.")] public int damage = 1;
        [Tooltip("Uyarı sırasında oyuncuya doğru ilerleme oranı (0 = durur).")] [Range(0f, 1f)] public float moveFactorDuringWindup = 0f;
        [Tooltip("Uyarı sırasında şişme miktarı (patlayan düşman için).")] public float swellAmount = 0f;

        public bool InRange(float distance) => distance >= minRange && distance <= maxRange;

        /// <summary>Uyarı ve vuruşu oynatır.</summary>
        public abstract IEnumerator Perform(EnemyController enemy, PlayerRoot target);

        /// <summary>Ortak uyarı döngüsü: düşmanı hedefe döndürür, ilerletir ve renk uyarısını doldurur.</summary>
        protected IEnumerator Windup(EnemyController enemy, PlayerRoot target, System.Action<float> onTick)
        {
            float t = 0f;
            while (t < windupTime)
            {
                if (target == null) yield break;

                float progress = windupTime > 0f ? t / windupTime : 1f;
                enemy.FaceTowards(target.transform.position);
                enemy.MoveTowards(target.transform.position, moveFactorDuringWindup);
                enemy.SetWindup(progress, swellAmount);
                onTick?.Invoke(progress);

                t += Time.deltaTime;
                yield return null;
            }

            enemy.SetWindup(0f, 0f);
            enemy.StopMoving();
        }
    }
}
