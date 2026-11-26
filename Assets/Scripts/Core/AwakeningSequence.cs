using UnityEngine;

namespace Distortion.Quest
{
    public readonly struct AwakeningFrame
    {
        public readonly float Opening;
        public readonly float Darkness;

        public AwakeningFrame(float opening, float darkness)
        {
            Opening = opening;
            Darkness = darkness;
        }
    }

    public static class AwakeningSequence
    {
        public const float DefaultDuration = 3.2f;

        public static AwakeningFrame Evaluate(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            if (t <= .13f) return new AwakeningFrame(0, 1);
            if (t <= .35f)
            {
                float p = Ease((t - .13f) / .22f);
                return new AwakeningFrame(Mathf.Lerp(0, .28f, p), Mathf.Lerp(1, .35f, p));
            }
            if (t <= .48f)
            {
                float p = Ease((t - .35f) / .13f);
                return new AwakeningFrame(Mathf.Lerp(.28f, .025f, p), Mathf.Lerp(.35f, .82f, p));
            }
            if (t <= .96f)
            {
                float p = Ease((t - .48f) / .48f);
                return new AwakeningFrame(Mathf.Lerp(.025f, 1, p), Mathf.Lerp(.82f, 0, p));
            }
            return new AwakeningFrame(1, 0);
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }
    }
}
