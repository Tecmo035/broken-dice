using System.Collections;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Mermi atışı: yerde nişan çizgisi çıkar, uyarının sonuna doğru nişan kilitlenir, sonra mermi fırlar.
    /// Kilitlenmeden sonra oyuncu yana kaçarak kurtulabilir.
    /// Bazen (düşman tanımındaki ihtimalle) oyuncunun gideceği yere nişan alır; çizgi bunu gösterdiği için adildir.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Saldırı/Mermi", fileName = "Attack_Projectile_")]
    public class ProjectileAttack : EnemyAttack
    {
        [Header("Mermi")]
        public EnemyProjectile projectilePrefab;
        public float projectileSpeed = 12f;

        [Header("Nişan çizgisi")]
        public float telegraphLength = 12f;
        public float telegraphWidth = 0.6f;
        [Tooltip("Uyarının bu oranından sonra nişan oyuncuyu takip etmeyi bırakır.")] [Range(0f, 1f)] public float aimLockAt = 0.75f;
        [Tooltip("Önceden nişanda oyuncunun hareketinin ne kadarı hesaba katılır.")] [Range(0f, 1.5f)] public float leadAmount = 0.8f;

        [Header("Yelpaze")]
        [Tooltip("Aynı anda atılan mermi sayısı (1 = tek mermi).")] [Min(1)] public int count = 1;
        [Tooltip("Mermiler arasındaki toplam açı (derece).")] public float spreadAngle = 30f;

        public override IEnumerator Perform(EnemyController enemy, PlayerRoot target)
        {
            // Önceden nişan: bu atışta oyuncunun gideceği yer mi hedeflenecek?
            float chance = enemy.Definition != null ? enemy.Definition.leadChance : 0f;
            // Oyuncu savunmasızken (dash yok, elde zar yok...) atıcılar çoğunlukla gideceği yere nişan alır
            if (EnemyCoordinator.PlayerVulnerable && chance > 0f) chance = Mathf.Max(chance, 0.75f);
            bool lead = Random.value < chance;
            Vector3 direction = enemy.FlatDirectionTo(AimPoint(enemy, target, lead));
            Telegraph line = Telegraph.Line(enemy.transform.position, direction, telegraphLength, telegraphWidth, windupTime);
            enemy.RegisterTelegraph(line);

            yield return Windup(enemy, target, progress =>
            {
                if (progress < aimLockAt && target != null) direction = enemy.FlatDirectionTo(AimPoint(enemy, target, lead));
                if (line != null) line.SetLine(enemy.transform.position, direction);
            });

            if (line != null) line.Finish();
            if (target == null || projectilePrefab == null) yield break;

            // Yelpaze: mermiler ortadaki yönün iki yanına eşit açılarla dağılır
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (float)(count - 1)) : 0f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * direction;
                Vector3 spawn = enemy.ChestPosition + dir * 0.7f;
                EnemyProjectile projectile = Instantiate(projectilePrefab, spawn, Quaternion.LookRotation(dir));
                projectile.Launch(dir, projectileSpeed, damage, enemy.gameObject);
            }
        }

        /// <summary>Nişan noktası: oyuncunun kendisi ya da mermi varana kadar gideceği tahmini yer.</summary>
        private Vector3 AimPoint(EnemyController enemy, PlayerRoot target, bool lead)
        {
            Vector3 p = target.transform.position;
            if (!lead || target.Motor == null || projectileSpeed <= 0f) return p;
            float travel = enemy.FlatDistanceTo(p) / projectileSpeed;
            Vector3 v = target.Motor.Velocity;
            v.y = 0f;
            return p + v * travel * leadAmount;
        }
    }
}
