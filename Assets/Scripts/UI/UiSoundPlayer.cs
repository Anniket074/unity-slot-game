using SlotGame.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.UI
{
    /// <summary>Clicks for every button in the scene, so the UI never feels dead.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class UiSoundPlayer : MonoBehaviour
    {
        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
        }

        private void OnEnable()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }

            if (_button != null)
            {
                _button.onClick.AddListener(PlayClick);
            }
        }

        private void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(PlayClick);
            }
        }

        private void PlayClick()
        {
            if (AudioService.Instance != null)
            {
                // Every button click is a user gesture, which is the earliest point a browser
                // lets audio start - so the music begins on the first button the player touches.
                AudioService.Instance.EnsureStarted();
                AudioService.Instance.Play(Sfx.Button, 0.5f);
            }
        }
    }
}
