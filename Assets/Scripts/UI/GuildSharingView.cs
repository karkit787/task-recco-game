using TaskReccoGame.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TaskReccoGame.UI
{
    public sealed class GuildSharingView : MonoBehaviour
    {
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _share;
        [SerializeField] private Button _notNow;
        [SerializeField] private Button _close;

        private void OnEnable()
        {
            _interaction.GuildChanged += Refresh;
            _share.onClick.AddListener(_interaction.ShareWithGuild);
            _notNow.onClick.AddListener(_interaction.DeclineGuild);
            _close.onClick.AddListener(Close);
            Refresh();
        }

        private void OnDisable()
        {
            if (_interaction != null)
            {
                _interaction.GuildChanged -= Refresh;
                _share.onClick.RemoveListener(_interaction.ShareWithGuild);
                _notNow.onClick.RemoveListener(_interaction.DeclineGuild);
                _close.onClick.RemoveListener(Close);
                _interaction.CloseGuild();
            }
            _panel.SetActive(false);
        }

        private void Close()
        {
            if (_interaction.CurrentGuildPage == PlayerInteraction.GuildPage.Sharing) _interaction.CloseGuild();
        }

        private void Refresh()
        {
            _panel.SetActive(_interaction.GuildOpen && _interaction.CurrentGuildPage == PlayerInteraction.GuildPage.Sharing);
            EventSystem.current?.SetSelectedGameObject(null);
        }
    }
}

