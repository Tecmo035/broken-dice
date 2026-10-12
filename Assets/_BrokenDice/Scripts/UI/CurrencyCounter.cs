using BrokenDice.Core;
using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Kader Kırıntısı sayacı. Kırıntı toplanınca hafifçe zıplar.</summary>
    public class CurrencyCounter : MonoBehaviour
    {
        [SerializeField] private TMP_Text amountText;
        [SerializeField, Tooltip("Toplayınca büyüyüp küçülecek nesne.")] private RectTransform pulseTarget;
        [SerializeField] private float pulseStrength = 0.25f;

        private float pulse;

        private void OnEnable()
        {
            Currency.Changed += OnChanged;
            Refresh(Currency.Amount);
        }

        private void OnDisable()
        {
            Currency.Changed -= OnChanged;
        }

        private void OnChanged(int amount, int delta)
        {
            Refresh(amount);
            if (delta > 0) pulse = 1f;
        }

        private void Refresh(int amount)
        {
            if (amountText != null) amountText.text = amount.ToString();
        }

        private void Update()
        {
            if (pulse <= 0f || pulseTarget == null) return;
            pulse = Mathf.Max(0f, pulse - Time.unscaledDeltaTime * 5f);
            pulseTarget.localScale = Vector3.one * (1f + pulseStrength * pulse);
        }
    }
}
