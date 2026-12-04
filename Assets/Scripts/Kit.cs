using System;
using System.Collections;
using UnityEngine;

namespace TriplePick
{
    /// <summary>Easing curves (CSS cubic-bezier) and coroutine tweens.</summary>
    public static class Kit
    {
        /// <summary>CSS cubic-bezier(x1,y1,x2,y2) evaluated at progress x (0..1).</summary>
        public static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            float lo = 0f, hi = 1f, t = x;
            for (int i = 0; i < 20; i++)
            {
                t = (lo + hi) * .5f;
                if (Bz(x1, x2, t) < x) lo = t; else hi = t;
            }
            return Bz(y1, y2, t);
        }

        static float Bz(float a, float b, float t)
        {
            float u = 1f - t;
            return 3f * u * u * t * a + 3f * u * t * t * b + t * t * t;
        }

        public static float EaseOut(float t) { return Bezier(0f, 0f, .58f, 1f, t); }
        public static float EaseIn(float t) { return Bezier(.42f, 0f, 1f, 1f, t); }
        public static float EaseInOut(float t) { return Bezier(.42f, 0f, .58f, 1f, t); }

        /// <summary>Calls step(0..1) every frame for the given duration, then step(1).</summary>
        public static IEnumerator Tween(float duration, Action<float> step, float delay = 0f, Action done = null)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            float t = 0f;
            while (t < duration)
            {
                step(t / duration);
                yield return null;
                t += Time.deltaTime;
            }
            step(1f);
            if (done != null) done();
        }

        public static IEnumerator Delay(float seconds, Action action)
        {
            yield return new WaitForSeconds(seconds);
            action();
        }
    }
}
