using System.Collections;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Mermi atışı: yerde nişan çizgisi çıkar, uyarının sonuna doğru nişan kilitlenir, sonra mermi fırlar.
    /// Nişan her zaman oyuncunun kendisini takip eder (öngörü yok), belirli bir hızla yumuşakça döner.
    /// Kilitlenmeden sonra oyuncu yana kaçarak kurtulabilir.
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
        [Tooltip("Nişan çizgisinin oyuncuya doğru dönme hızı (derece/sn). Çizgi anında atlamaz, bu hızla yumuşakça döner.")] public float aimTurnRate = 540f;

        [Header("Yelpaze")]
        [Tooltip("Aynı anda atılan mermi sayısı (1 = tek mermi).")] [Min(1)] public int count = 1;
        [Tooltip("Mermiler arasındaki toplam açı (derece).")] public float spreadAngle = 30f;

        public override IEnumerator Perform(EnemyController enemy, PlayerRoot target)
        {
            // Nişan doğrudan oyuncunun kendisine
            Vector3 direction = enemy.FlatDirectionTo(target.transform.position);
            Telegraph line = Telegraph.Line(enemy.transform.position, direction, telegraphLength, telegraphWidth, windupTime);
            enemy.RegisterTelegraph(line);

            yield return Windup(enemy, target, progress =>
            {
                // Kilitlenmeye kadar çizgi oyuncuya doğru sabit hızla döner (anında atlamaz, titremez); sonra sabit kalır
                if (progress < aimLockAt && target != null)
                {
                    Vector3 desired = enemy.FlatDirectionTo(target.transform.position);
                    direction = Vector3.RotateTowards(direction, desired, aimTurnRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
                }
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
    }
}
