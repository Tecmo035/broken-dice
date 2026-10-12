using System.Collections;
using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>Yakın vuruş: renk uyarısı dolar, sonra menzildeyse vurur.</summary>
    [CreateAssetMenu(menuName = "Broken Dice/Saldırı/Yakın Vuruş", fileName = "Attack_Melee_")]
    public class MeleeAttack : EnemyAttack
    {
        [Header("Yakın vuruş")]
        [Tooltip("Vuruş anında oyuncu bundan uzaktaysa ıskalar.")] public float hitReach = 2.5f;

        public override IEnumerator Perform(EnemyController enemy, PlayerRoot target)
        {
            yield return Windup(enemy, target, null);
            if (target == null) yield break;

            if (enemy.FlatDistanceTo(target.transform.position) <= hitReach)
            {
                target.Dice.TakeDamage(new DamageInfo(damage, target.transform.position + Vector3.up, enemy.gameObject));
            }
        }
    }
}
