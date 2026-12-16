using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WorldBeneathTheMoss.UI
{
    /// <summary>
    /// In-game pause: Esc opens/closes the panel, freezes time and shows the cursor.
    /// The panel holds the volume slider and the "Go to Main Menu" button (OnClick → GoToMainMenu).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        public GameObject panel;
        public Key pauseKey = Key.Escape;
        [Tooltip("Scene loaded by the Go to Main Menu button.")]
        public string mainMenuScene = "MainMenu";
        [Tooltip("Esc closes this reader when a scroll is open (instead of pausing). Found automatically if empty.")]
        public ScrollReader reader;

        CursorLockMode _prevLock;
        bool _prevVisible;

        void Start()
        {
            if (panel != null) panel.SetActive(false);
            IsPaused = false;
            if (reader == null) reader = FindAnyObjectByType<ScrollReader>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb[pauseKey].wasPressedThisFrame) return;

            // reading a scroll: Esc only closes it, the pause menu stays shut
            if (ScrollReader.IsOpen)
            {
                if (reader != null) reader.Close();
                return;
            }

            if (IsPaused) Resume(); else Pause();
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;
            if (panel != null) panel.SetActive(true);
            Time.timeScale = 0f;
            PlayerInputLock.Lock(this);

            _prevLock = Cursor.lockState;
            _prevVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            if (panel != null) panel.SetActive(false);
            Time.timeScale = 1f;
            PlayerInputLock.Unlock(this);
            Cursor.lockState = _prevLock;
            Cursor.visible = _prevVisible;
        }

        public void GoToMainMenu()
        {
            Resume();
            SceneManager.LoadScene(mainMenuScene);
        }

        void OnDestroy()
        {
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = 1f;
            PlayerInputLock.Unlock(this);
        }
    }
}
