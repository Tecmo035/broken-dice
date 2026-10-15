using System.Collections;
using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Dalış / hücum: yerde çizgi uyarısı çıkar, uyarının sonuna doğru yön kilitlenir, sonra düşman çizgi boyunca
    /// hızla atılır. Yolunda oyuncuya değerse bir zar çatlatır. Yana kaçan ya da dash atan kurtulur.
    /// Kullanım: Diken Kuşu.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Saldırı/Hücum", fileName = "Attack_Charge_")]
    public class ChargeAttack : EnemyAttack
    {
        [Header("Hücum")]
        public float chargeDistance = 9f;
        public float chargeSpeed = 22f;
        [Tooltip("Hücum sırasında oyuncuya değme mesafesi.")] public float hitRadius = 1f;
        public float telegraphWidth = 1f;
        [Tooltip("Uyarının bu oranından sonra yön kilitlenir.")] [Range(0f, 1f)] public float aimLockAt = 0.7f;

        public override IEnumerator Perform(EnemyController enemy, PlayerRoot target)
        {
            Vector3 direction = enemy.FlatDirectionTo(target.transform.position);
            Telegraph line = Telegraph.Line(enemy.transform.position, direction, chargeDistance, telegraphWidth, windupTime);
            enemy.RegisterTelegraph(line);

            yield return Windup(enemy, target, progress =>
            {
                if (progress < aimLockAt && target != null) direction = enemy.FlatDirectionTo(target.transform.position);
                if (line != null) line.SetLine(enemy.transform.position, direction);
            });
            if (line != null) line.Finish();
            if (target == null) yield break;

            // Atılma: NavMesh üstünde kalarak çizgi boyunca hızla ilerler
            NavMeshAgent agent = enemy.Agent;
            float travelled = 0f;
            bool hit = false;
            while (travelled < chargeDistance && enemy != null && !enemy.IsDead)
            {
                float step = chargeSpeed * Time.deltaTime;
                Vector3 before = enemy.transform.position;
                if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(direction * step);
                else enemy.transform.position += direction * step;
                float moved = (enemy.transform.position - before).magnitude;
                travelled += step;
                enemy.FaceTowards(enemy.transform.position + direction);

                if (!hit && target != null)
                {
                    Vector3 a = target.transform.position; a.y = 0f;
                    Vector3 b = enemy.transform.position; b.y = 0f;
                    if (Vector3.Distance(a, b) <= hitRadius)
                    {
                        hit = true;
                        target.Dice.TakeDamage(new DamageInfo(damage, target.transform.position + Vector3.up, enemy.gameObject));
                    }
                }

                // Duvara dayandıysa durur
                if (moved < step * 0.2f) break;
                yield return null;
            }
            enemy.StopMoving();
        }
    }
}
