using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WorldBeneathTheMoss.UI
{
    /// <summary>
    /// Main menu: Play, Options (volume + Controls) and Quit. Hook the buttons' OnClick to these methods.
    /// Esc steps back: Controls → Options → Main.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Tooltip("Scene loaded by Play. Must be in the Build Profile scene list.")]
        public string gameScene = "SampleScene";
        public GameObject mainPanel;
        public GameObject optionsPanel;
        public GameObject controlsPanel;

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ShowMain();
        }

        void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (IsOpen(controlsPanel)) ShowOptions();
            else if (IsOpen(optionsPanel)) ShowMain();
        }

        public void Play() => SceneManager.LoadScene(gameScene);

        public void ShowMain() => Show(mainPanel);
        public void ShowOptions() => Show(optionsPanel);
        public void ShowControls() => Show(controlsPanel);

        public void Quit()
        {
            GameAudio.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // only one panel visible at a time
        void Show(GameObject panel)
        {
            SetActive(mainPanel, panel == mainPanel);
            SetActive(optionsPanel, panel == optionsPanel);
            SetActive(controlsPanel, panel == controlsPanel);
        }

        static void SetActive(GameObject go, bool on) { if (go != null) go.SetActive(on); }
        static bool IsOpen(GameObject go) => go != null && go.activeSelf;
    }
}
