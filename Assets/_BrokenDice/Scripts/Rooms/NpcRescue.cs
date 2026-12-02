using System;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Zindanda bulunacak NPC: hangi bölümde (dünya içi sıra), kim (SanctuaryRole adı) ve ne söylüyor.
    /// Bölümün rastgele bir ara odası güvenli NPC odası olur; konuşma bitene kadar kapı açılmaz.
    /// </summary>
    [Serializable]
    public class NpcRescue
    {
        [Tooltip("Dünya içi bölüm sırası (3 = 1-3).")] public int dungeonIndex = 3;
        [Tooltip("Sadece bu dünyada (1 = ilk dünya). 0 ise her dünyada.")] public int world = 1;
        [Tooltip("SanctuaryRole adı: Trainer, Merchant, DiceMaster.")] public string npcId = "Trainer";
        [Tooltip("Ekranda görünen ad.")] public string displayName = "EĞİTMEN";
        [Tooltip("Konuşma bitince çıkan bildirim.")] public string joinedMessage = "EĞİTMEN SIĞINAĞA KATILDI";
        public NpcDialogue dialogue;
        [Tooltip("Gri kutu gövde malzemesi (model gelene kadar).")] public Material bodyMaterial;
        [Tooltip("İsteğe bağlı model. Boşsa kapsül kullanılır.")] public GameObject visualPrefab;
    }
}
