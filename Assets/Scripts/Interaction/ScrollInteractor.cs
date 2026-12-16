using UnityEngine;
using UnityEngine.InputSystem;
using WorldBeneathTheMoss.UI;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Put it on the Player. E opens the closest scroll that is in range and on screen; E again closes it.
    /// </summary>
    public class ScrollInteractor : MonoBehaviour
    {
        public ScrollReader reader;
        [Tooltip("Used for the on-screen check. Leave empty to use Camera.main.")]
        public Camera viewCamera;
        public Key interactKey = Key.E;

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (reader == null) reader = FindAnyObjectByType<ScrollReader>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || reader == null || PauseMenu.IsPaused) return;
            if (!kb[interactKey].wasPressedThisFrame) return;

            if (ScrollReader.IsOpen)
            {
                reader.Close();
                return;
            }

            Scroll best = FindReadable();
            if (best != null) reader.Open(best);
        }

        /// <summary>Closest scroll in range and on screen, or null.</summary>
        public Scroll FindReadable()
        {
            Scroll best = null;
            float bestDist = float.MaxValue;
            Vector3 p = transform.position;
            foreach (var s in Scroll.All)
            {
                if (!s.IsInRange(p) || !s.IsOnScreen(viewCamera)) continue;
                float d = (s.Center - p).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = s; }
            }
            return best;
        }
    }
}
