using UnityEngine;

namespace Distortion.Quest
{
    public sealed class CameraMotion
    {
        private readonly Camera camera;
        private readonly QuestDefinition definition;
        private float shakeTime;
        private Vector2 focus;
        private float zoom = 1;

        public CameraMotion(Camera camera, QuestDefinition definition)
        {
            this.camera = camera;
            this.definition = definition;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.rect = new Rect(0, 0, 1, 1);
        }

        public void Shake() => shakeTime = definition.shakeDuration;
        public void StopShake() => shakeTime = 0;
        public void SetZoom(float factor, Vector2 center)
        {
            zoom = Mathf.Max(1, factor);
            focus = center;
        }

        public void Reset()
        {
            StopShake();
            SetZoom(1, Vector2.zero);
            Tick(0);
        }

        public void Tick(float dt)
        {
            float aspect = Screen.width / Mathf.Max(1f, Screen.height);
            camera.aspect = aspect;
            float initial = Mathf.Max(RoomView.Height / 2, RoomView.Width / (2 * aspect));
            camera.orthographicSize = initial / zoom;
            Vector2 shake = Vector2.zero;
            if (shakeTime > 0)
            {
                shakeTime = Mathf.Max(0, shakeTime - dt);
                float t = 1 - shakeTime / definition.shakeDuration;
                float envelope = definition.shakeEnvelope?.Evaluate(t) ?? (1 - t);
                float phase = Time.unscaledTime * 25f;
                shake = new Vector2(Mathf.Sin(phase), Mathf.Cos(phase * 1.4f)) * (definition.shakeAmplitude * envelope);
            }
            camera.transform.position = new Vector3(focus.x + shake.x, focus.y + shake.y, -10);
        }
    }
}
