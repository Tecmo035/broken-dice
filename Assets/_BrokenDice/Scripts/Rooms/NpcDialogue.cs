using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>Bir NPC'nin satır satır konuşması (ScriptableObject: metinler kod değişmeden düzenlenir).</summary>
    [CreateAssetMenu(menuName = "Broken Dice/Diyalog", fileName = "Diyalog_")]
    public class NpcDialogue : ScriptableObject
    {
        [Tooltip("Diyalog kutusunda görünen konuşmacı adı.")] public string speakerName = "EĞİTMEN";
        [TextArea(2, 5), Tooltip("Sırayla gösterilen satırlar.")] public string[] lines = { "..." };
    }
}
