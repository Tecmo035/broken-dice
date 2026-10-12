using System.Collections;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>Yerde çember uyarısıyla gecikmeli patlama (Ölünce Patlayan elit özelliği).</summary>
    public class DelayedExplosion : MonoBehaviour
    {
        public static void Spawn(Vector3 position, float radius, float delay, int damage)
        {
            GameObject go = new GameObject("[DelayedExplosion]");
            go.transform.position = position;
            DelayedExplosion explosion = go.AddComponent<DelayedExplosion>();
            explosion.StartCoroutine(explosion.Run(position, radius, delay, damage));
        }

        private IEnumerator Run(Vector3 position, float radius, float delay, int damage)
        {
            Telegraph circle = Telegraph.Circle(position, radius, delay);
            yield return new WaitForSeconds(delay);
            if (circle != null) circle.Finish();

            PlayerRoot player = PlayerRoot.Instance;
            if (player != null)
            {
                Vector3 a = player.transform.position; a.y = 0f;
                Vector3 b = position; b.y = 0f;
                if (Vector3.Distance(a, b) <= radius + 0.3f)
                {
                    player.Dice.TakeDamage(new DamageInfo(damage, player.transform.position + Vector3.up, gameObject));
                }
            }

            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.4f, 0.15f);
            Destroy(gameObject);
        }
    }
}
