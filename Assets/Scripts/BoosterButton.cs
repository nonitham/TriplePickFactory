using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>A booster button (Undo / Shuffle / Hint) with a count badge.</summary>
    public class BoosterButton : MonoBehaviour
    {
        public Button button;
        [Tooltip("Optional. Used to fade the button when it can't be used.")]
        public CanvasGroup group;
        [Tooltip("Text in the badge that shows how many uses are left.")]
        public Text count;
        [Range(0f, 1f)] public float disabledAlpha = .45f;

        public void Set(int remaining, bool usable)
        {
            if (count != null) count.text = remaining.ToString();
            if (button != null) button.interactable = usable;
            if (group != null) group.alpha = usable ? 1f : disabledAlpha;
        }
    }
}
