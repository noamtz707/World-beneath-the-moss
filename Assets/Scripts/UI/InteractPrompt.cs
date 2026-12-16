using UnityEngine;
using UnityEngine.UI;

namespace WorldBeneathTheMoss.UI
{
    /// <summary>
    /// Small "[E]" key prompt that floats over the scroll you can read right now
    /// (same check as pressing E: in range and on screen). Hidden while reading or paused.
    /// Put it on a direct child of a full-screen canvas (Overlay or Screen Space - Camera), anchored at the center.
    /// </summary>
    // runs after FollowCamera.LateUpdate so it uses this frame's camera pose
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(CanvasGroup))]
    public class InteractPrompt : MonoBehaviour
    {
        public ScrollInteractor interactor;
        [Tooltip("Optional: shows the interactor's key (E) here.")]
        public Text keyLabel;
        [Tooltip("World-space offset above the scroll's center.")]
        public Vector3 worldOffset = new Vector3(0f, 0.7f, 0f);
        [Tooltip("Extra screen offset in canvas pixels.")]
        public Vector2 screenOffset = Vector2.zero;
        public float fadeSpeed = 10f;
        [Tooltip("Gentle up/down bob, in canvas pixels. 0 = none.")]
        public float bobAmount = 4f;
        public float bobSpeed = 3f;

        CanvasGroup _group;
        RectTransform _rect, _parent;
        Scroll _target;

        void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _rect = (RectTransform)transform;
            _parent = (RectTransform)transform.parent;
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            if (interactor == null) interactor = FindAnyObjectByType<ScrollInteractor>();
        }

        void Start()
        {
            if (keyLabel != null && interactor != null) keyLabel.text = interactor.interactKey.ToString();
        }

        void LateUpdate()
        {
            bool canShow = interactor != null && interactor.isActiveAndEnabled &&
                           !ScrollReader.IsOpen && !PauseMenu.IsPaused;
            Scroll s = canShow ? interactor.FindReadable() : null;
            if (s != null) _target = s;

            float targetAlpha = s != null ? 1f : 0f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, targetAlpha, fadeSpeed * Time.unscaledDeltaTime);

            // keep following the last target while fading out
            if (_target == null || _group.alpha <= 0f) return;
            Camera cam = interactor.viewCamera != null ? interactor.viewCamera : Camera.main;
            if (cam == null) return;

            // Viewport point (0..1) maps straight onto the full-screen parent rect. This never reads the
            // canvas's own transform, which on a camera canvas trails the camera by a frame.
            Vector3 vp = cam.WorldToViewportPoint(_target.Center + worldOffset);
            if (vp.z <= 0f) { _group.alpha = 0f; return; }
            Rect r = _parent.rect;
            Vector2 local = new Vector2(r.xMin + vp.x * r.width, r.yMin + vp.y * r.height);
            float bob = bobAmount > 0f ? Mathf.Sin(Time.unscaledTime * bobSpeed) * bobAmount : 0f;
            _rect.anchoredPosition = local + screenOffset + new Vector2(0f, bob);
        }
    }
}
