using SlotGame.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.UI
{
    /// <summary>Music + SFX on/off toggle, remembered between sessions.</summary>
    public sealed class SoundToggleButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Text label;

        public void Configure(Button target, Text text)
        {
            button = target;
            label = text;
        }

        private void OnEnable()
        {
            if (button != null)
            {
                button.onClick.AddListener(Toggle);
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(Toggle);
            }
        }

        private void Toggle()
        {
            if (AudioService.Instance != null)
            {
                AudioService.Instance.ToggleMute();
            }

            Refresh();
        }

        private void Refresh()
        {
            if (label == null)
            {
                return;
            }

            bool muted = AudioService.Instance != null && AudioService.Instance.IsMuted;
            label.text = muted ? "SOUND OFF" : "SOUND ON";
        }
    }
}
