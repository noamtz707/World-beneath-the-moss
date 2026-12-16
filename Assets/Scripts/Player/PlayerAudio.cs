using UnityEngine;
using WorldBeneathTheMoss.UI;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Ghost sounds: jump and landing one-shots, plus a footstep loop on grass that switches to a
    /// splashing loop while walking in water. Put it next to <see cref="GhostController"/>.
    ///
    /// To keep it from sounding repetitive, the loops never just play the clip end to end: they
    /// play short segments from random points of the clip, each with its own pitch and volume,
    /// and every next segment starts on a second AudioSource and crossfades in before the current
    /// one ends. One-shots get a random pitch and volume that never repeats the previous one closely.
    ///
    /// Everything goes through the AudioListener, so the master volume slider applies.
    /// Use the normalized clips in Assets/Audio/Normalized.
    /// </summary>
    [RequireComponent(typeof(GhostController))]
    public class PlayerAudio : MonoBehaviour
    {
        [Header("Jump")]
        public AudioClip jumpClip;
        [Range(0f, 1f)] public float jumpVolume = 0.55f;

        [Header("Landing")]
        public AudioClip landClip;
        [Range(0f, 1f)] public float landVolume = 0.8f;
        [Tooltip("Landings slower than this (units/s) are silent: gliding down, small bumps.")]
        public float silentBelowFallSpeed = 3.5f;
        [Tooltip("Landings at this fall speed or faster play at full volume.")]
        public float fullVolumeFallSpeed = 14f;
        [Tooltip("Minimum seconds between two landing sounds.")]
        public float landCooldown = 0.2f;

        [Header("Footsteps (loops)")]
        public AudioClip walkClip;
        [Range(0f, 1f)] public float walkVolume = 0.28f;
        public AudioClip waterClip;
        [Tooltip("The water clip is quieter after normalizing (its splashes are very spiky), so it sits higher here.")]
        [Range(0f, 1f)] public float waterVolume = 1f;
        [Tooltip("Horizontal speed below which the steps are silent.")]
        public float minMoveSpeed = 0.3f;
        [Tooltip("Pitch of the step loops at sprint speed (1 at walking speed).")]
        [Range(1f, 1.5f)] public float sprintPitch = 1.15f;
        [Tooltip("Seconds to fade the step loops in/out when starting/stopping.")]
        public float loopFadeTime = 0.15f;

        [Header("Variation")]
        [Tooltip("Random pitch range (+/-) of the jump and landing sounds.")]
        [Range(0f, 0.3f)] public float oneShotPitchJitter = 0.18f;
        [Tooltip("Random pitch range (+/-) of each loop segment.")]
        [Range(0f, 0.3f)] public float loopPitchJitter = 0.07f;
        [Tooltip("Random volume cut of each sound/segment: 0.15 = between 85% and 100%.")]
        [Range(0f, 0.5f)] public float volumeJitter = 0.15f;
        [Tooltip("Random left/right placement (+/-) of each loop segment.")]
        [Range(0f, 0.5f)] public float panJitter = 0.1f;
        [Tooltip("Shortest and longest piece of a loop clip played before moving to another random point.")]
        public Vector2 segmentLength = new Vector2(2.5f, 5f);
        [Tooltip("Seconds the next segment overlaps (crossfades with) the current one.")]
        public float segmentCrossfade = 0.5f;

        GhostController _ghost;
        AudioSource _jump, _land;
        VariedLoop _walk, _water;
        float _lastLandTime = -999f;
        float _lastJumpPitch = 1f, _lastLandPitch = 1f;
        bool _paused;

        void Awake()
        {
            _ghost = GetComponent<GhostController>();
            _jump = CreateSource();
            _land = CreateSource();
            _walk = new VariedLoop(this, walkClip);
            _water = new VariedLoop(this, waterClip);
        }

        void OnEnable()
        {
            _ghost.Jumped += OnJumped;
            _ghost.Landed += OnLanded;
        }

        void OnDisable()
        {
            _ghost.Jumped -= OnJumped;
            _ghost.Landed -= OnLanded;
            _walk.Stop();
            _water.Stop();
        }

        AudioSource CreateSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f; // the camera always follows the ghost, keep it centred
            return s;
        }

        // ---------- one-shots ----------
        void OnJumped()
        {
            if (jumpClip == null) return;
            _jump.pitch = _lastJumpPitch = FreshPitch(_lastJumpPitch, oneShotPitchJitter);
            _jump.PlayOneShot(jumpClip, jumpVolume * RandomVolume());
        }

        void OnLanded(float fallSpeed)
        {
            if (landClip == null || fallSpeed < silentBelowFallSpeed) return;
            if (Time.time - _lastLandTime < landCooldown) return;
            _lastLandTime = Time.time;

            float t = Mathf.InverseLerp(silentBelowFallSpeed, fullVolumeFallSpeed, fallSpeed);
            // harder landings sound a little lower and heavier
            float pitch = FreshPitch(_lastLandPitch, oneShotPitchJitter);
            _lastLandPitch = pitch;
            _land.pitch = pitch * Mathf.Lerp(1.05f, 0.95f, t);
            _land.PlayOneShot(landClip, landVolume * Mathf.Lerp(0.25f, 1f, t) * RandomVolume());
        }

        /// <summary>Random pitch around 1 that is at least a third of the range away from the previous one.</summary>
        static float FreshPitch(float previous, float jitter)
        {
            if (jitter <= 0f) return 1f;
            float p = 1f;
            for (int i = 0; i < 4; i++)
            {
                p = 1f + Random.Range(-jitter, jitter);
                if (Mathf.Abs(p - previous) > jitter / 3f) break;
            }
            return p;
        }

        float RandomVolume() => 1f - Random.Range(0f, volumeJitter);

        // ---------- loops ----------
        void Update()
        {
            // game paused (timeScale 0): freeze the player sounds, resume where they were
            if (PauseMenu.IsPaused != _paused)
            {
                _paused = PauseMenu.IsPaused;
                SetPaused(_jump, _paused);
                SetPaused(_land, _paused);
                _walk.SetPaused(_paused);
                _water.SetPaused(_paused);
            }
            if (_paused) return;

            Vector3 v = _ghost.Velocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            bool stepping = _ghost.IsGrounded && speed > minMoveSpeed;
            bool inWater = WaterLevel.PlayerInWater;

            float amount = Mathf.Clamp01(speed / Mathf.Max(0.01f, _ghost.moveSpeed));
            float speedPitch = Mathf.Lerp(1f, sprintPitch,
                Mathf.InverseLerp(_ghost.moveSpeed, _ghost.sprintSpeed, speed));

            float dt = Time.deltaTime;
            _walk.Update(stepping && !inWater ? walkVolume * amount : 0f, speedPitch, dt);
            _water.Update(stepping && inWater ? waterVolume * amount : 0f, speedPitch, dt);
        }

        static void SetPaused(AudioSource s, bool paused)
        {
            if (paused) s.Pause(); else s.UnPause();
        }

        /// <summary>
        /// Plays random segments of a clip on two alternating AudioSources, crossfading each new
        /// segment in before the current one ends. Each segment has its own pitch, volume and pan.
        /// </summary>
        class VariedLoop
        {
            readonly PlayerAudio _owner;
            readonly AudioClip _clip;
            readonly AudioSource[] _src = new AudioSource[2];
            readonly float[] _gain = new float[2];      // crossfade gain of each source
            readonly float[] _segPitch = new float[2];
            readonly float[] _segVolume = new float[2];
            readonly float[] _segEnd = new float[2];    // clip time at which the segment ends
            int _current = -1;
            float _level;                                // overall level (movement + fade in/out)
            float _lastStart = -999f, _lastPitch = 1f;

            public VariedLoop(PlayerAudio owner, AudioClip clip)
            {
                _owner = owner;
                _clip = clip;
                for (int i = 0; i < 2; i++)
                {
                    _src[i] = owner.CreateSource();
                    _src[i].clip = clip;
                    _src[i].volume = 0f;
                }
            }

            public void Update(float target, float speedPitch, float dt)
            {
                if (_clip == null) return;

                float rate = 1f / Mathf.Max(0.01f, _owner.loopFadeTime);
                _level = Mathf.MoveTowards(_level, target, rate * dt);

                if (_level <= 0f)
                {
                    if (_current >= 0) Stop();
                    return;
                }

                if (_current < 0)
                {
                    StartSegment(0, instant: true);
                }
                else
                {
                    // start the next segment before this one runs out
                    var cur = _src[_current];
                    float lead = _owner.segmentCrossfade * _segPitch[_current] * speedPitch;
                    if (!cur.isPlaying || cur.time >= _segEnd[_current] - lead)
                        StartSegment(1 - _current, instant: false);
                }

                float fadeRate = 1f / Mathf.Max(0.01f, _owner.segmentCrossfade);
                for (int i = 0; i < 2; i++)
                {
                    float goal = i == _current ? 1f : 0f;
                    _gain[i] = Mathf.MoveTowards(_gain[i], goal, fadeRate * dt);
                    var s = _src[i];
                    if (i != _current && _gain[i] <= 0f)
                    {
                        if (s.isPlaying) s.Stop();
                        continue;
                    }
                    // equal-power so the crossfade doesn't dip
                    s.volume = _level * _segVolume[i] * Mathf.Sin(_gain[i] * Mathf.PI * 0.5f);
                    s.pitch = _segPitch[i] * speedPitch;
                }
            }

            void StartSegment(int index, bool instant)
            {
                float len = Mathf.Min(Random.Range(_owner.segmentLength.x, _owner.segmentLength.y), _clip.length * 0.5f);
                float maxStart = Mathf.Max(0f, _clip.length - len - 0.05f);

                // a random point that is not where the previous segment began
                float start = 0f;
                for (int tries = 0; tries < 5; tries++)
                {
                    start = Random.Range(0f, maxStart);
                    if (Mathf.Abs(start - _lastStart) > len) break;
                }
                _lastStart = start;

                _lastPitch = FreshPitch(_lastPitch, _owner.loopPitchJitter);
                _segPitch[index] = _lastPitch;
                _segVolume[index] = _owner.RandomVolume();
                _segEnd[index] = start + len;

                var s = _src[index];
                s.panStereo = Random.Range(-_owner.panJitter, _owner.panJitter);
                s.time = start;
                s.volume = 0f;
                if (!s.isPlaying) s.Play();
                _gain[index] = instant ? 1f : 0f;
                _current = index;
            }

            public void Stop()
            {
                foreach (var s in _src) s.Stop();
                _gain[0] = _gain[1] = 0f;
                _current = -1;
            }

            public void SetPaused(bool paused)
            {
                foreach (var s in _src) PlayerAudio.SetPaused(s, paused);
            }
        }
    }
}
