using System.Collections;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Yere alan saldırısı: yerde çember uyarısı dolar, dolunca içindekiler hasar alır.
    /// Kullanım: Patlayan Ceset (kendi etrafında + kendini yok eder), Kök Sarmaşık (oyuncunun altında), dalış saldırıları.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Saldırı/Alan", fileName = "Attack_Area_")]
    public class GroundAreaAttack : EnemyAttack
    {
        [Header("Alan")]
        public float radius = 2.5f;
        [Tooltip("Açıksa çember düşmanın etrafında, kapalıysa oyuncunun bulunduğu yerde çıkar.")] public bool centerOnSelf = false;
        [Tooltip("Oyuncunun altında çıkan çember, uyarının bu oranına kadar oyuncuyu takip eder.")] [Range(0f, 1f)] public float followTargetUntil = 0.3f;
        [Tooltip("Vuruştan sonra düşman kendini yok etsin mi (patlayan düşman)? Bu durumda ödül düşmez.")] public bool killSelf = false;
        [Tooltip("İsabet eden oyuncu bu kadar saniye yerinden kıpırdayamaz (dash ile kurtulabilir). 0 = yok. Kök Sarmaşık.")] public float rootPlayerSeconds = 0f;

        [Header("His")]
        public float impactShake = 0.35f;

        public override IEnumerator Perform(EnemyController enemy, PlayerRoot target)
        {
            Vector3 center = centerOnSelf ? enemy.transform.position : target.transform.position;
            Telegraph circle = Telegraph.Circle(center, radius, windupTime);
            enemy.RegisterTelegraph(circle);

            yield return Windup(enemy, target, progress =>
            {
                if (centerOnSelf) center = enemy.transform.position;
                else if (progress < followTargetUntil && target != null) center = target.transform.position;
                if (circle != null) circle.SetCircle(center, radius);
            });

            if (circle != null) circle.Finish();

            if (target != null)
            {
                Vector3 a = target.transform.position; a.y = 0f;
                Vector3 b = center; b.y = 0f;
                // Oyuncunun gövde yarıçapı kadar pay verilir
                if (Vector3.Distance(a, b) <= radius + 0.3f)
                {
                    target.Dice.TakeDamage(new DamageInfo(damage, target.transform.position + Vector3.up, enemy.gameObject));
                    if (rootPlayerSeconds > 0f && target.Motor != null) target.Motor.Root(rootPlayerSeconds);
                }
            }

            if (impactShake > 0f && IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(impactShake, 0.15f);
            if (killSelf) enemy.Kill(false);
        }
    }
}
