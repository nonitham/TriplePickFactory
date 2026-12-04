using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>One tray slot. Put it on each slot object and assign the icon Image.</summary>
    public class TraySlot : MonoBehaviour
    {
        [Tooltip("Image that shows the item sitting in this slot. Hidden when the slot is empty.")]
        public Image icon;

        public RectTransform Rect { get { return (RectTransform)transform; } }

        // runtime animation bookkeeping (not saved)
        [System.NonSerialized] public int shownId = -1;
        [System.NonSerialized] public string mode;
        [System.NonSerialized] public Coroutine co;
    }
}
