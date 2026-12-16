using UnityEngine;
using UnityEngine.EventSystems;

namespace WorldBeneathTheMoss.UI
{
    /// <summary>
    /// Shows the leaf ornaments next to a menu button while it is hovered or selected,
    /// and gently scales the button up.
    /// </summary>
    public class MenuButtonOrnaments : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Tooltip("Objects shown only while the button is highlighted (e.g. the leaf sprites).")]
        public GameObject[] ornaments;
        [Tooltip("Scale of the button while highlighted.")]
        public float highlightScale = 1.08f;
        public float speed = 12f;

        bool _highlighted;
        Vector3 _baseScale;

        void Awake() => _baseScale = transform.localScale;

        void OnEnable() => SetHighlighted(false, true);

        void Update()
        {
            Vector3 target = _baseScale * (_highlighted ? highlightScale : 1f);
            // unscaled: menus also work while the game is paused
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        }

        public void OnPointerEnter(PointerEventData e) => SetHighlighted(true);
        public void OnPointerExit(PointerEventData e) => SetHighlighted(false);
        public void OnSelect(BaseEventData e) => SetHighlighted(true);
        public void OnDeselect(BaseEventData e) => SetHighlighted(false);

        void SetHighlighted(bool on, bool instant = false)
        {
            _highlighted = on;
            if (ornaments != null)
                foreach (var o in ornaments) if (o != null) o.SetActive(on);
            if (instant) transform.localScale = _baseScale;
        }
    }
}
