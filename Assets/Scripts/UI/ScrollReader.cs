using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WorldBeneathTheMoss.UI
{
    /// <summary>
    /// Full-screen reading panel: a darkened background plus the scroll's image.
    /// Opened and closed by <see cref="ScrollInteractor"/>. The player can't move while it's open.
    /// </summary>
    public class ScrollReader : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        [Tooltip("CanvasGroup on the panel root (it contains the dark background and the image).")]
        public CanvasGroup panel;
        [Tooltip("Shows the scroll's image.")]
        public Image image;
        [Tooltip("Seconds to fade the panel in/out.")]
        public float fadeTime = 0.25f;

        [Header("Sound")]
        [Tooltip("Plays the first time each scroll is opened.")]
        public AudioClip firstOpenClip;
        [Range(0f, 1f)] public float firstOpenVolume = 0.7f;

        Coroutine _fade;
        Scroll _current;
        AudioSource _audio;

        void Awake()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }

        void Start()
        {
            IsOpen = false;
            if (panel != null)
            {
                panel.alpha = 0f;
                panel.blocksRaycasts = false;
                panel.gameObject.SetActive(false);
            }
        }

        public void Open(Scroll scroll)
        {
            if (IsOpen || scroll == null) return;
            IsOpen = true;
            _current = scroll;

            if (image != null)
            {
                image.sprite = scroll.image;
                image.enabled = scroll.image != null;
                image.preserveAspect = true;
            }

            PlayerInputLock.Lock(this);
            if (!scroll.HasBeenRead && firstOpenClip != null) _audio.PlayOneShot(firstOpenClip, firstOpenVolume);
            scroll.NotifyOpened();
            FadeTo(1f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _current = null;
            PlayerInputLock.Unlock(this);
            FadeTo(0f);
        }

        void FadeTo(float target)
        {
            if (panel == null) return;
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Fade(target));
        }

        IEnumerator Fade(float target)
        {
            panel.gameObject.SetActive(true);
            panel.blocksRaycasts = target > 0f;
            float start = panel.alpha;
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                panel.alpha = Mathf.Lerp(start, target, t / fadeTime);
                yield return null;
            }
            panel.alpha = target;
            if (target <= 0f) panel.gameObject.SetActive(false);
            _fade = null;
        }

        void OnDestroy()
        {
            if (IsOpen) PlayerInputLock.Unlock(this);
            IsOpen = false;
        }
    }
}
