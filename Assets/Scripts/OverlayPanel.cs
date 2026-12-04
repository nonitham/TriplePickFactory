using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>
    /// The pop-up card (intro, board cleared, tray full).
    /// Buttons are cloned from the two inactive template buttons, so style those in the editor.
    /// </summary>
    public class OverlayPanel : MonoBehaviour
    {
        public RectTransform card;
        public CanvasGroup cardGroup;
        public Image icon;
        public Text title;
        public Text body;
        [Tooltip("Parent the cloned buttons go into (usually has a VerticalLayoutGroup).")]
        public RectTransform buttonsRoot;
        [Tooltip("Inactive template for the main (green) button. Needs a Button and a child Text.")]
        public Button primaryButtonTemplate;
        [Tooltip("Inactive template for the secondary (yellow) button.")]
        public Button altButtonTemplate;

        public struct Choice
        {
            public string label;
            public bool alt;
            public Action onClick;
            public Choice(string label, bool alt, Action onClick) { this.label = label; this.alt = alt; this.onClick = onClick; }
        }

        readonly List<GameObject> spawned = new List<GameObject>();

        public bool IsShowing { get { return gameObject.activeSelf; } }

        public void Show(Sprite iconSprite, string titleText, string bodyText, Choice[] choices)
        {
            foreach (var go in spawned) if (go != null) { go.SetActive(false); Destroy(go); }
            spawned.Clear();

            if (icon != null) { icon.sprite = iconSprite; icon.gameObject.SetActive(iconSprite != null); }
            if (title != null) title.text = titleText;
            if (body != null) body.text = bodyText;

            foreach (var c in choices)
            {
                var template = c.alt && altButtonTemplate != null ? altButtonTemplate : primaryButtonTemplate;
                var b = Instantiate(template, buttonsRoot);
                b.gameObject.SetActive(true);
                b.onClick.RemoveAllListeners();
                var label = b.GetComponentInChildren<Text>(true);
                if (label != null) label.text = c.label;
                var fn = c.onClick;
                b.onClick.AddListener(() => fn());
                spawned.Add(b.gameObject);
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (card != null) LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            StopAllCoroutines();
            StartCoroutine(Kit.Tween(.35f, p =>
            {
                float e = Kit.Bezier(.3f, 1.5f, .5f, 1f, p);
                if (card != null)
                {
                    float s = Mathf.LerpUnclamped(.6f, 1f, e);
                    card.localScale = new Vector3(s, s, 1f);
                }
                if (cardGroup != null) cardGroup.alpha = Mathf.Clamp01(e);
            }));
            if (spawned.Count > 0)
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null) es.SetSelectedGameObject(spawned[0]);
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
