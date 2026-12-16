using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Background music that loops without a gap or a jump: each repeat starts on a second
    /// AudioSource <see cref="crossfade"/> seconds before the previous one ends, and the two are
    /// crossfaded (equal power) over that time.
    /// Survives scene loads: put one in every scene; if a MusicPlayer with the same clip is already
    /// playing, the new one is discarded and the music carries on uninterrupted. A different clip
    /// replaces the old music. Keeps playing while the game is paused.
    /// Follows the master volume slider like every other sound.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        static MusicPlayer _instance;

        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.45f;
        [Tooltip("Seconds each repeat overlaps (and crossfades with) the end of the previous one.")]
        public float crossfade = 2f;
        [Tooltip("Seconds to fade in when the music first starts.")]
        public float startFade = 2f;

        readonly AudioSource[] _sources = new AudioSource[2];
        readonly double[] _startAt = new double[2];
        int _next;
        double _nextStart;
        double _firstStart = -1; // dsp time of the very first start, which uses startFade

        void Awake()
        {
            if (_instance != null)
            {
                if (_instance.clip == clip)
                {
                    Destroy(gameObject); // same music already playing, keep it going
                    return;
                }
                Destroy(_instance.gameObject); // this scene has different music
            }
            _instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            for (int i = 0; i < 2; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.clip = clip;
                s.playOnAwake = false;
                s.loop = false;
                s.spatialBlend = 0f;
                s.ignoreListenerPause = true;
                s.priority = 0;
                s.volume = 0f;
                _sources[i] = s;
                _startAt[i] = double.MaxValue;
            }
        }

        void Start()
        {
            if (_instance != this || clip == null) return;
            _nextStart = AudioSettings.dspTime + 0.1;
            ScheduleNext();
        }

        void Update()
        {
            if (_instance != this || clip == null) return;

            // queue the next repeat a little ahead of time so it starts sample-accurately
            double now = AudioSettings.dspTime;
            if (now > _nextStart - 1.0) ScheduleNext();

            float length = clip.length;
            for (int i = 0; i < 2; i++)
            {
                double t = now - _startAt[i];
                if (t < 0 || t > length) { _sources[i].volume = 0f; continue; }

                float fadeIn = _startAt[i] == _firstStart ? startFade : crossfade;
                float a = fadeIn > 0f ? Mathf.Clamp01((float)t / fadeIn) : 1f;
                float b = crossfade > 0f ? Mathf.Clamp01((length - (float)t) / crossfade) : 1f;
                // equal-power curves keep the loudness steady through the overlap
                _sources[i].volume = volume * Mathf.Sin(a * Mathf.PI * 0.5f) * Mathf.Sin(b * Mathf.PI * 0.5f);
            }
        }

        void ScheduleNext()
        {
            var s = _sources[_next];
            s.PlayScheduled(_nextStart);
            _startAt[_next] = _nextStart;
            if (_firstStart < 0) _firstStart = _nextStart;
            _nextStart += Mathf.Max(0.5f, clip.length - crossfade);
            _next = 1 - _next;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
