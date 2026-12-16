using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Makes a scroll gently float up and down, with a slight sway, around where it was placed.
    /// Put it on the scroll (the same object as <see cref="Scroll"/>). Children such as the
    /// particles move with it. Stops while the game is paused.
    /// </summary>
    public class ScrollFloat : MonoBehaviour
    {
        [Tooltip("How far it moves up and down from its start position, in units.")]
        public float height = 0.15f;
        [Tooltip("Seconds for one full up-and-down cycle.")]
        public float period = 3f;
        [Tooltip("Gentle tilt back and forth, in degrees. 0 = none.")]
        public float swayAngle = 4f;
        [Tooltip("Slow turn around the vertical axis, in degrees per second. 0 = none.")]
        public float spinSpeed = 0f;
        [Tooltip("Start each scroll at a different point of the cycle so they don't move in sync.")]
        public bool randomStart = true;

        Vector3 _startPos;
        Quaternion _startRot;
        float _phase;

        void Awake()
        {
            _startPos = transform.localPosition;
            _startRot = transform.localRotation;
            _phase = randomStart ? Random.Range(0f, Mathf.PI * 2f) : 0f;
        }

        void Update()
        {
            float t = Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, period) + _phase;

            transform.localPosition = _startPos + Vector3.up * (Mathf.Sin(t) * height);

            // tilt slightly out of step with the bob so it feels like drifting, not a piston
            float sway = Mathf.Sin(t * 0.5f + 1f) * swayAngle;
            float spin = Time.time * spinSpeed;
            transform.localRotation = Quaternion.Euler(0f, spin, 0f) * _startRot * Quaternion.Euler(sway, 0f, sway * 0.5f);
        }

        void OnDisable()
        {
            // put it back where it was placed
            transform.localPosition = _startPos;
            transform.localRotation = _startRot;
        }

        void OnValidate()
        {
            height = Mathf.Max(0f, height);
            period = Mathf.Max(0.1f, period);
        }
    }
}
