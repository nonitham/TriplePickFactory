using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>
    /// One pickable item on the board (lives on the Item prefab).
    /// The root holds position, rotation and a circular hit area;
    /// the child "visual" carries the drop-in, wiggle and hover animations.
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, ICanvasRaycastFilter
    {
        [Tooltip("Child that is scaled/rotated by animations.")]
        public RectTransform visual;
        [Tooltip("Image that shows the item picture.")]
        public Image icon;
        [Tooltip("Icon size relative to the item's hit circle.")]
        [Range(0.5f, 1.2f)] public float iconFraction = 0.92f;
        [Tooltip("Tint for items covered by other items.")]
        public Color shadedTint = new Color(.62f, .62f, .62f, 1f);
        public float hoverScale = 1.1f;

        public RectTransform Rect { get { return (RectTransform)transform; } }
        public Action Clicked;

        float animScale = 1f, animRot = 0f, animAlpha = 1f;
        Vector2 animOffset = Vector2.zero;
        float hoverT, shadeT;
        bool hovered, shaded, hinting, placed;
        Coroutine moveCo, animCo;

        public void SetSprite(Sprite s) { icon.sprite = s; }

        void Update()
        {
            hoverT = Mathf.MoveTowards(hoverT, hovered ? 1f : 0f, Time.deltaTime / 0.12f);
            shadeT = Mathf.MoveTowards(shadeT, shaded ? 1f : 0f, Time.deltaTime / 0.25f);

            float s = animScale * (hinting ? 1f : Mathf.Lerp(1f, hoverScale, hoverT));
            visual.localScale = new Vector3(s, s, 1f);
            visual.localEulerAngles = new Vector3(0f, 0f, animRot);
            visual.anchoredPosition = animOffset;

            var c = Color.Lerp(Color.white, shadedTint, shadeT);
            c.a = animAlpha;
            icon.color = c;
        }

        // ---------- layout ----------
        /// <summary>rotDeg uses the HTML convention (positive = clockwise).</summary>
        public void Place(Vector2 pos, float rotDeg, float size, bool animate)
        {
            Rect.sizeDelta = new Vector2(size, size);
            visual.sizeDelta = new Vector2(size * iconFraction, size * iconFraction);
            float z = -rotDeg;
            if (moveCo != null) { StopCoroutine(moveCo); moveCo = null; }
            if (!animate || !placed)
            {
                Rect.anchoredPosition = pos;
                Rect.localEulerAngles = new Vector3(0f, 0f, z);
                placed = true;
                return;
            }
            moveCo = StartCoroutine(MoveRoutine(pos, z));
        }

        IEnumerator MoveRoutine(Vector2 to, float toRot)
        {
            Vector2 from = Rect.anchoredPosition;
            float fromRot = Rect.localEulerAngles.z;
            yield return Kit.Tween(0.45f, p =>
            {
                float e = Kit.Bezier(.3f, .8f, .3f, 1f, p);
                Rect.anchoredPosition = Vector2.LerpUnclamped(from, to, e);
                Rect.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(fromRot, toRot, e));
            });
            moveCo = null;
        }

        public void SetShaded(bool value) { shaded = value; }

        // ---------- animations ----------
        public void PlayEnter(float delay)
        {
            StopAnim();
            animCo = StartCoroutine(EnterRoutine(delay));
        }

        IEnumerator EnterRoutine(float delay)
        {
            var start = new Vector2(0f, 40f);
            animAlpha = 0f; animScale = .2f; animOffset = start;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            yield return Kit.Tween(0.45f, p =>
            {
                float e = Kit.Bezier(.3f, 1.5f, .5f, 1f, p);
                animScale = Mathf.LerpUnclamped(.2f, 1f, e);
                animOffset = Vector2.LerpUnclamped(start, Vector2.zero, e);
                animAlpha = Mathf.Clamp01(e);
            });
            ResetAnim();
        }

        public void PlayHint()
        {
            StopAnim();
            animCo = StartCoroutine(HintRoutine());
        }

        IEnumerator HintRoutine()
        {
            hinting = true;
            for (int k = 0; k < 3; k++)
            {
                yield return Kit.Tween(0.5f, p =>
                {
                    if (p < .25f)
                    {
                        float q = Kit.EaseInOut(p / .25f);
                        animRot = Mathf.Lerp(0f, 14f, q); animScale = Mathf.Lerp(1.1f, 1.2f, q);
                    }
                    else if (p < .75f)
                    {
                        float q = Kit.EaseInOut((p - .25f) / .5f);
                        animRot = Mathf.Lerp(14f, -14f, q); animScale = 1.2f;
                    }
                    else
                    {
                        float q = Kit.EaseInOut((p - .75f) / .25f);
                        animRot = Mathf.Lerp(-14f, 0f, q); animScale = Mathf.Lerp(1.2f, 1.1f, q);
                    }
                });
            }
            ResetAnim();
        }

        void StopAnim()
        {
            if (animCo != null) StopCoroutine(animCo);
            ResetAnim();
        }

        void ResetAnim()
        {
            animCo = null;
            hinting = false;
            animScale = 1f; animRot = 0f; animAlpha = 1f; animOffset = Vector2.zero;
        }

        // ---------- input ----------
        public void OnPointerClick(PointerEventData e)
        {
            if (Clicked != null) Clicked();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!Application.isMobilePlatform) hovered = true;
        }

        public void OnPointerExit(PointerEventData e) { hovered = false; }

        // Round hit area, like the CSS border-radius:50%
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera cam)
        {
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, screenPoint, cam, out lp)) return false;
            float r = Rect.rect.width * .5f;
            return lp.sqrMagnitude <= r * r;
        }
    }
}
