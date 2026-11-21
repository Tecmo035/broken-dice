using System.Collections.Generic;
using BrokenDice.Combat;
using BrokenDice.Enemies;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Diken tuzağı: oyuncu plakanın üstüne basınca tetiklenir, plaka kızarır (uyarı) ve kısa süre sonra dikenler çıkar.
    /// Dikenler çıktığı anda plakanın üstündeki herkes hasar alır: oyuncu hâlâ üstündeyse bir zar kaybeder,
    /// düşmanlar ağır hasar alır. Böylece oyuncu tuzağın üstünden geçip arkasından gelen düşmanları dikenlere çekebilir.
    /// Dash sırasında oyuncu etkilenmez. Çalıştıktan sonra kısa süre tekrar tetiklenmez.
    /// </summary>
    public class SpikeTrap : MonoBehaviour
    {
        [SerializeField, Tooltip("Plakanın yarı boyutu (x, z), yerel ölçüde.")] private Vector2 halfSize = new Vector2(1f, 1f);
        [SerializeField, Tooltip("Tuzağın boyut çarpanı (plaka, dikenler ve hasar alanı birlikte büyür).")] private float sizeMultiplier = 1.5f;
        [SerializeField, Tooltip("Basıldıktan sonra dikenlerin çıkmasına kalan süre (uyarı).")] private float warnTime = 0.6f;
        [SerializeField, Tooltip("Dikenlerin yukarıda kaldığı süre.")] private float activeTime = 0.6f;
        [SerializeField, Tooltip("Çalıştıktan sonra tekrar tetiklenebilmesi için bekleme.")] private float rearmTime = 1.2f;
        [SerializeField, Tooltip("Düşmanlara verilen hasar.")] private int enemyDamage = 30;
        [SerializeField, Tooltip("Düşmanlar da basınca tetiklensin mi?")] private bool enemiesTrigger = false;

        [Header("Görsel")]
        [SerializeField] private Renderer plate;
        [SerializeField, Tooltip("Yukarı çıkan diken görseli.")] private Transform spikes;
        [SerializeField] private Color idleColor = new Color(0.3f, 0.28f, 0.27f);
        [SerializeField] private Color warnColor = new Color(1f, 0.35f, 0.1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private enum Phase { Idle, Warn, Active, Rearm }
        private Phase phase = Phase.Idle;
        private float timer;
        private MaterialPropertyBlock block;
        private readonly HashSet<Object> hitThisCycle = new HashSet<Object>();

        private void Start()
        {
            block = new MaterialPropertyBlock();
            if (sizeMultiplier > 0f && !Mathf.Approximately(sizeMultiplier, 1f)) transform.localScale = Vector3.one * sizeMultiplier;
            SetSpikes(0f);
            SetColor(idleColor, 0f);
        }

        private void Update()
        {
            switch (phase)
            {
                case Phase.Idle:
                    if (Triggered()) { phase = Phase.Warn; timer = warnTime; }
                    break;

                case Phase.Warn:
                    timer -= Time.deltaTime;
                    float p = 1f - Mathf.Clamp01(timer / warnTime);
                    // Uyarı sonuna doğru hızlanan yanıp sönme
                    float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(12f, 34f, p));
                    SetColor(Color.Lerp(idleColor, warnColor, p), blink * p);
                    SetSpikes(p * 0.12f); // dikenler hafifçe uç verir
                    if (timer <= 0f)
                    {
                        phase = Phase.Active;
                        timer = activeTime;
                        hitThisCycle.Clear();
                        SetSpikes(1f);
                        SetColor(warnColor, 1f);
                        RingPulse.Spawn(transform.position, halfSize.x * transform.localScale.x * 1.2f, new Color(0.9f, 0.85f, 0.8f, 0.8f), 0.25f, 0.12f);
                    }
                    break;

                case Phase.Active:
                    timer -= Time.deltaTime;
                    DamageOccupants();
                    if (timer <= 0f)
                    {
                        phase = Phase.Rearm;
                        timer = rearmTime;
                        SetSpikes(0f);
                        SetColor(idleColor, 0f);
                    }
                    break;

                case Phase.Rearm:
                    timer -= Time.deltaTime;
                    if (timer <= 0f) phase = Phase.Idle;
                    break;
            }
        }

        /// <summary>Oyuncu (isteğe bağlı düşmanlar da) plakaya bastı mı?</summary>
        private bool Triggered()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null && player.Dice.IsAlive && Inside(player.transform.position)) return true;
            if (!enemiesTrigger) return false;
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e != null && !e.IsDead && Inside(e.transform.position)) return true;
            }
            return false;
        }

        private void DamageOccupants()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null && Inside(player.transform.position) && hitThisCycle.Add(player))
            {
                player.Dice.TakeDamage(new DamageInfo(1, player.transform.position + Vector3.up, gameObject));
            }

            foreach (EnemyController e in EnemyController.Active.ToArray())
            {
                if (e == null || e.IsDead || !Inside(e.transform.position) || !hitThisCycle.Add(e)) continue;
                Vector3 point = e.transform.position + Vector3.up * 1.2f;
                if (e.Health.TakeDamage(new DamageInfo(enemyDamage, point, gameObject)))
                {
                    DamageNumbers.ShowDamage(point, enemyDamage, false, e.transform);
                    DamageNumbers.Show(point + Vector3.up * 0.5f, "DİKEN", UITextKey.Hint, 0.9f, 40f);
                }
            }
        }

        private bool Inside(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            return Mathf.Abs(local.x) <= halfSize.x && Mathf.Abs(local.z) <= halfSize.y;
        }

        private void SetSpikes(float amount)
        {
            if (spikes != null) spikes.localScale = new Vector3(1f, Mathf.Max(0.01f, amount), 1f);
        }

        private void SetColor(Color color, float glow)
        {
            if (plate == null) return;
            plate.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(EmissionId, warnColor * glow);
            plate.SetPropertyBlock(block);
        }
    }
}
