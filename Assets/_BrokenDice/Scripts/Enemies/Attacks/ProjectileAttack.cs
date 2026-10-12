using System.Collections;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Mermi atışı: yerde nişan çizgisi çıkar, uyarının sonuna doğru nişan kilitlenir, sonra mermi fırlar.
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

        public override IEnumerator Perform(EnemyController enemy, PlayerRoot target)
        {
            Vector3 direction = enemy.FlatDirectionTo(target.transform.position);
            Telegraph line = Telegraph.Line(enemy.transform.position, direction, telegraphLength, telegraphWidth, windupTime);
            enemy.RegisterTelegraph(line);

            yield return Windup(enemy, target, progress =>
            {
                if (progress < aimLockAt) direction = enemy.FlatDirectionTo(target.transform.position);
                if (line != null) line.SetLine(enemy.transform.position, direction);
            });

            if (line != null) line.Finish();
            if (target == null || projectilePrefab == null) yield break;

            Vector3 spawn = enemy.ChestPosition + direction * 0.7f;
            EnemyProjectile projectile = Instantiate(projectilePrefab, spawn, Quaternion.LookRotation(direction));
            projectile.Launch(direction, projectileSpeed, damage, enemy.gameObject);
        }
    }
}
