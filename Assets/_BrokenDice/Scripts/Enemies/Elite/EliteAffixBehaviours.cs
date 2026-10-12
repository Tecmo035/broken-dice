using System.Collections.Generic;
using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>Zırhlı: zarın düşük sonuçları hasar vermez ("SEKTİ"). Zar Ustası yükseltmesini değerli kılar.</summary>
    public class ArmoredAffix : MonoBehaviour, IDieDamageModifier
    {
        private float fraction = 0.34f;

        public void Setup(float armorFraction) => fraction = armorFraction;

        public void ModifyDieDamage(int roll, int faces, ref int damage, ref string label)
        {
            int threshold = Mathf.Max(1, Mathf.FloorToInt(faces * fraction));
            if (roll <= threshold)
            {
                damage = 0;
                label = "SEKTİ";
            }
        }
    }

    /// <summary>Zar Yutan: kafasında dönen zarı sonuçtan sonra bir süre bırakmaz. Ölürse zar hemen döner.</summary>
    public class DiceEaterAffix : MonoBehaviour, IDieHoldHandler
    {
        private float holdTime = 2f;

        public void Setup(float time) => holdTime = time;

        public float GetHoldTime() => holdTime;
    }

    /// <summary>Sayı Laneti: sadece tek ya da sadece çift sonuçlar hasar verir (doğarken rastgele seçilir).</summary>
    public class ParityAffix : MonoBehaviour, IDieDamageModifier
    {
        private bool oddOnly;
        private bool initialized;

        public string Label
        {
            get { EnsureInit(); return oddOnly ? "Tek Sayı" : "Çift Sayı"; }
        }

        private void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            oddOnly = Random.value < 0.5f;
        }

        public void ModifyDieDamage(int roll, int faces, ref int damage, ref string label)
        {
            EnsureInit();
            bool isOdd = roll % 2 == 1;
            if (isOdd != oddOnly)
            {
                damage = 0;
                label = oddOnly ? "SADECE TEK" : "SADECE ÇİFT";
            }
        }
    }

    /// <summary>Çağırıcı: belirli aralıklarla etrafına küçük yaratıklar çağırır (yerde uyarı çemberiyle).</summary>
    public class SummonerAffix : MonoBehaviour
    {
        private GameObject minionPrefab;
        private float interval = 6f;
        private int count = 2;
        private int maxMinions = 4;
        private float timer;
        private int pending;
        private EnemyController owner;
        private readonly List<EnemyController> minions = new List<EnemyController>();

        public void Setup(GameObject prefab, float summonInterval, int summonCount, int max)
        {
            minionPrefab = prefab;
            interval = summonInterval;
            count = summonCount;
            maxMinions = max;
            timer = interval * 0.5f;
            owner = GetComponent<EnemyController>();
        }

        private void Update()
        {
            if (minionPrefab == null || owner == null || owner.IsDead) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = interval;

            minions.RemoveAll(m => m == null || m.IsDead);
            for (int i = 0; i < count && minions.Count + pending < maxMinions; i++)
            {
                Vector2 ring = Random.insideUnitCircle.normalized * 2f;
                Vector3 position = transform.position + new Vector3(ring.x, 0f, ring.y);
                pending++;
                SpawnWarning.Spawn(minionPrefab, position, 0.6f, spawned =>
                {
                    pending--;
                    if (spawned == null) return;
                    spawned.MakeMinion();
                    minions.Add(spawned);
                });
            }
        }
    }
}
