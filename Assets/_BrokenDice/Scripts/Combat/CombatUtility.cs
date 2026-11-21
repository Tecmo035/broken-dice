using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Enemies;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>Alan hasarı gibi birden fazla sistemin kullandığı ortak dövüş işlemleri (Lütuflar, tuzaklar).</summary>
    public static class CombatUtility
    {
        private static readonly Collider[] Overlaps = new Collider[64];
        private static readonly HashSet<IDamageable> Hit = new HashSet<IDamageable>();

        public static readonly Color ExplosionColor = new Color(1f, 0.55f, 0.15f, 0.9f);
        public static readonly Color PoisonColor = new Color(0.45f, 0.9f, 0.3f, 0.9f);

        /// <summary>
        /// Patlama: yarıçaptaki her hasar alabilen nesneye bir kez hasar verir.
        /// hurtPlayer = false ise oyuncu etkilenmez (oyuncunun kendi Lütufları). exclude: hasar almayacak hedef.
        /// Oyuncu her isabette (miktardan bağımsız) bir zar kaybeder.
        /// </summary>
        public static int Explode(Vector3 center, float radius, int enemyDamage, GameObject source, bool hurtPlayer, IDamageable exclude = null, float shake = 0.25f)
        {
            RingPulse.Spawn(center, radius, ExplosionColor, 0.35f, 0.22f);
            if (shake > 0f && IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(shake, 0.15f);

            Hit.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, radius, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            int damaged = 0;
            for (int i = 0; i < count; i++)
            {
                IDamageable d = Overlaps[i] != null ? Overlaps[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || d == exclude || !d.IsAlive || !Hit.Add(d)) continue;

                bool isPlayer = Overlaps[i].GetComponentInParent<PlayerRoot>() != null;
                if (isPlayer && !hurtPlayer) continue;

                int amount = isPlayer ? 1 : Mathf.Max(1, enemyDamage);
                Transform target = d is Component c ? c.transform : null;
                Vector3 point = (target != null ? target.position : center) + Vector3.up * 1.2f;
                if (d.TakeDamage(new DamageInfo(amount, point, source, false)))
                {
                    damaged++;
                    if (!isPlayer) DamageNumbers.ShowDamage(point, amount, false, target);
                }
            }
            return damaged;
        }

        /// <summary>Verilen noktaya en yakın canlı düşman (hariç tutulan dışında). Yoksa null.</summary>
        public static EnemyController NearestEnemy(Vector3 point, float maxDistance, Transform exclude)
        {
            EnemyController best = null;
            float bestSq = maxDistance * maxDistance;
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || e.IsDead || e.transform == exclude) continue;
                Vector3 d = e.transform.position - point;
                d.y = 0f;
                if (d.sqrMagnitude < bestSq) { bestSq = d.sqrMagnitude; best = e; }
            }
            return best;
        }
    }
}
