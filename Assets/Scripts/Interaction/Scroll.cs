using System.Collections.Generic;
using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// A readable paper/map in the world. Press E near it (and with it on screen) to read it.
    /// Until it's read for the first time it glows and emits particles; opening it fades both out.
    /// </summary>
    public class Scroll : MonoBehaviour
    {
        public static readonly List<Scroll> All = new List<Scroll>();

        [Header("Content")]
        [Tooltip("Image shown in the reading panel.")]
        public Sprite image;

        [Header("Interaction")]
        [Tooltip("How close the player must be (units, from the scroll's center).")]
        public float interactRadius = 2.5f;
        [Tooltip("The scroll must be inside the screen, this far from the edges (0 = anywhere on screen, 0.4 = only the very center).")]
        [Range(0f, 0.45f)] public float screenMargin = 0.1f;

        [Header("Unread Highlight")]
        [Tooltip("Glow on the scroll mesh. Faded to 0 the first time it's read.")]
        public EmissionControl glow;
        [Tooltip("Particles around the scroll. Stopped the first time it's read (live particles finish their life).")]
        public ParticleSystem particles;
        public float glowFadeTime = 0.6f;

        public bool HasBeenRead { get; private set; }

        Renderer _renderer;

        /// <summary>World-space center used for distance and on-screen checks.</summary>
        public Vector3 Center => _renderer != null ? _renderer.bounds.center : transform.position;

        void Awake() => _renderer = GetComponentInChildren<Renderer>();

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public bool IsInRange(Vector3 playerPosition) =>
            (Center - playerPosition).sqrMagnitude <= interactRadius * interactRadius;

        public bool IsOnScreen(Camera cam)
        {
            if (cam == null) return true;
            Vector3 vp = cam.WorldToViewportPoint(Center);
            return vp.z > 0f &&
                   vp.x >= screenMargin && vp.x <= 1f - screenMargin &&
                   vp.y >= screenMargin && vp.y <= 1f - screenMargin;
        }

        /// <summary>Called by the reader when this scroll is opened.</summary>
        public void NotifyOpened()
        {
            if (HasBeenRead) return;
            HasBeenRead = true;
            if (glow != null) glow.FadeTo(0f, glowFadeTime);
            if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.5f, 0.6f);
            var r = GetComponentInChildren<Renderer>();
            Gizmos.DrawWireSphere(r != null ? r.bounds.center : transform.position, interactRadius);
        }
    }
}
